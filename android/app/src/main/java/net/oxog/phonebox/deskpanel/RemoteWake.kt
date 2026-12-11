package net.oxog.phonebox.deskpanel

import java.io.BufferedReader
import java.io.InputStreamReader
import java.net.Inet4Address
import java.net.Inet6Address
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.ServerSocket
import java.net.Socket
import java.util.concurrent.Executors

/**
 * Remote wake: while the panel runs, the phone serves a small page on port [PORT] that only Tailscale peers (and the
 * phone itself) may open. Another phone on the same tailnet opens http://<this phone's Tailscale address>:8790 and
 * taps Wake: this phone, which sits on the PC's own network, sends the Wake-on-LAN magic packet (see [WakeOnLan]).
 * Magic packets are broadcasts and never cross Tailscale on their own, so the panel phone does it for the remote one.
 */
class RemoteWake(private val wol: WakeOnLan, private val link: AgentLink) {

    @Volatile private var server: ServerSocket? = null
    private val pool = Executors.newFixedThreadPool(3)

    fun start() {
        if (server != null) return
        Thread({
            // the Tailscale address may come later (VPN not up yet) and may change, so listen on every address and
            // check the peer instead
            while (!pool.isShutdown) {
                try {
                    ServerSocket().use { s ->
                        s.reuseAddress = true
                        s.bind(InetSocketAddress(PORT))
                        server = s
                        while (!pool.isShutdown) {
                            val c = s.accept()
                            try { pool.execute { handle(c) } } catch (_: Exception) { c.close() }
                        }
                    }
                } catch (_: Exception) {
                }
                server = null
                if (!pool.isShutdown) try { Thread.sleep(5000) } catch (_: InterruptedException) { return@Thread }
            }
        }, "RemoteWake").apply { isDaemon = true }.start()
    }

    fun close() {
        pool.shutdownNow()
        try { server?.close() } catch (_: Exception) {}
    }

    private fun handle(c: Socket): Unit = c.use {
        try {
            c.soTimeout = 5000
            if (!allowed(c.inetAddress)) return@use
            val reader = BufferedReader(InputStreamReader(c.getInputStream(), Charsets.ISO_8859_1))
            val parts = (reader.readLine() ?: return@use).split(" ")
            if (parts.size < 2) return@use
            while (!reader.readLine().isNullOrEmpty()) { /* headers: nothing needed */ }
            val method = parts[0]
            val path = parts[1].substringBefore('?')
            val (code, type, body) = when {
                method == "GET" && path == "/" -> Triple(200, "text/html; charset=utf-8", PAGE)
                method == "GET" && path == "/status" -> Triple(200, "application/json", status())
                method == "POST" && path == "/wake" -> {
                    val r = wol.wake()
                    Triple(r.code, "application/json", r.body.bufferedReader().use { it.readText() })
                }
                else -> Triple(404, "text/plain", "not found")
            }
            val bytes = body.toByteArray(Charsets.UTF_8)
            val head = "HTTP/1.1 $code ${if (code == 200) "OK" else "Error"}\r\nContent-Type: $type\r\n" +
                "Content-Length: ${bytes.size}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"
            c.getOutputStream().apply { write(head.toByteArray(Charsets.ISO_8859_1)); write(bytes); flush() }
        } catch (_: Exception) {
        }
    }

    /** Is the PC up? The agent answering means yes; nothing answering means off (or the agent is not running). */
    private fun status(): String {
        val on = try { link.tryRequest("GET", "/api/wol")?.let { it.body.close(); it.code in 200..499 } == true } catch (_: Exception) { false }
        return "{\"pc\":${if (on) "\"on\"" else "\"off\""}}"
    }

    companion object {
        const val PORT = 8790

        /** Tailscale peers (100.64.0.0/10, fd7a:115c:a1e0::/48) and the phone itself. Nobody else on the Wi-Fi. */
        fun allowed(a: InetAddress?): Boolean {
            if (a == null) return false
            if (a.isLoopbackAddress) return true
            val b = a.address
            if (a is Inet4Address) return (b[0].toInt() and 0xFF) == 100 && (b[1].toInt() and 0xC0) == 64
            if (a is Inet6Address) {
                if (a.isIPv4CompatibleAddress || (b.take(10).all { it.toInt() == 0 } && b[10].toInt() == -1 && b[11].toInt() == -1))
                    return (b[12].toInt() and 0xFF) == 100 && (b[13].toInt() and 0xC0) == 64
                val p = byteArrayOf(0xfd.toByte(), 0x7a, 0x11, 0x5c, 0xa1.toByte(), 0xe0.toByte())
                return (0 until 6).all { b[it] == p[it] }
            }
            return false
        }

        private val PAGE = """<!DOCTYPE html>
<html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Wake PC</title><meta name="theme-color" content="#000">
<style>
body{margin:0;min-height:100vh;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:28px;
background:#000;color:#eee;font:18px system-ui,sans-serif}
#st{font-size:20px}#st b.on{color:#4ade80}#st b.off{color:#f87171}
button{width:220px;height:220px;border-radius:50%;border:0;background:#2563eb;color:#fff;font-size:30px;font-weight:600}
button:active{background:#1d4ed8}button:disabled{opacity:.5}
#msg{min-height:1.4em;color:#aaa;text-align:center;padding:0 20px}
</style></head><body>
<div id="st">PC: <b>…</b></div>
<button id="go">Wake PC</button>
<div id="msg"></div>
<script>
const st=document.querySelector('#st b'),msg=document.getElementById('msg'),go=document.getElementById('go');
async function check(){try{const j=await (await fetch('/status',{cache:'no-store'})).json();
st.textContent=j.pc;st.className=j.pc;}catch(e){st.textContent='phone unreachable';st.className='off';}}
go.onclick=async()=>{go.disabled=true;msg.textContent='Sending…';
try{const r=await fetch('/wake',{method:'POST'});const j=await r.json();
msg.textContent=r.ok?'Magic packet sent ('+j.sent+' packets). The PC takes about 30-60 s to come up.':
(j.error==='no-target'?'The panel phone has not learned the PC address yet.':'Failed: '+j.error);}
catch(e){msg.textContent='Could not reach the panel phone.';}
go.disabled=false;};
check();setInterval(check,5000);
</script></body></html>"""
    }
}

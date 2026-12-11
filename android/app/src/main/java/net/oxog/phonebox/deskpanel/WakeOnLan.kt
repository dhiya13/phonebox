package net.oxog.phonebox.deskpanel

import android.content.Context
import android.net.ConnectivityManager
import android.net.Network
import android.net.NetworkCapabilities
import android.os.Build
import org.json.JSONObject
import java.io.ByteArrayInputStream
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.Inet4Address
import java.net.InetAddress
import java.util.concurrent.Executors

/**
 * "Wake this PC" (Big button): the computer is off when it is needed, so the phone sends the Wake-on-LAN magic packet
 * itself. While the agent answers, the phone fetches its target (GET /api/wol: the wired adapter's MAC and broadcast
 * address) about every ten minutes and keeps it; POST /api/wol/wake from the panel never reaches the agent and is
 * answered here. The packet goes out as UDP broadcast on ports 9 and 7, on the Wi-Fi network itself (not through a
 * VPN such as Tailscale, when the VPN lets apps bypass it), to the PC's network broadcast, the Wi-Fi network's own
 * broadcast and 255.255.255.255, and straight to the relay address when one is set (the router in front of a PC that
 * isn't on the phone's Wi-Fi network, forwarding UDP port 9 to it).
 */
class WakeOnLan(private val context: Context) {

    private val prefs = context.getSharedPreferences("wol", Context.MODE_PRIVATE)
    private val background = Executors.newSingleThreadExecutor()
    @Volatile private var lastRefresh = 0L

    fun maybeRefresh(link: AgentLink) {
        val now = System.currentTimeMillis()
        // every ten minutes once it has an address; every minute until then, so a failed first try is soon repeated
        if (now - lastRefresh < (if (prefs.contains("mac")) 600_000 else 60_000)) return
        lastRefresh = now
        try {
            background.execute {
                try {
                    val r = link.tryRequest("GET", "/api/wol") ?: return@execute
                    val body = r.body.bufferedReader().use { it.readText() }
                    // an older agent without this endpoint (404) changes nothing
                    if (r.code == 200) apply(JSONObject(body))
                } catch (_: Exception) {
                }
            }
        } catch (_: java.util.concurrent.RejectedExecutionException) {
        }
    }

    /** Keeps the agent's answer; one without a usable MAC (no wired adapter found) leaves the last one in place. */
    fun apply(j: JSONObject) {
        val mac = j.optString("mac")
        if (parseMac(mac) == null) return
        val e = prefs.edit().putString("mac", mac).putString("broadcast", j.optString("broadcast"))
            .putString("name", j.optString("name"))
        // the router in front of the PC (Settings › Wake this PC); an agent that sends none clears it
        val relay = if (j.isNull("relay")) "" else j.optString("relay").trim()
        if (parseIpv4(relay) != null) e.putString("relay", relay) else e.remove("relay")
        e.apply()
    }

    fun close() = background.shutdownNow()

    /** Answers POST /api/wol/wake. Blocks briefly (UDP sends only). */
    fun wake(): AgentLink.Reply {
        val mac = parseMac(prefs.getString("mac", null))
            ?: return json(409, JSONObject().put("error", "no-target"))
        val packet = magicPacket(mac)
        val wifi = wifiNetwork()
        val targets = LinkedHashSet<InetAddress>()
        prefs.getString("broadcast", null)?.takeIf { it.isNotBlank() }?.let { runCatching { targets.add(InetAddress.getByName(it)) } }
        wifi?.let { wifiBroadcast(it) }?.let { targets.add(it) }
        targets.add(InetAddress.getByName("255.255.255.255"))
        // a PC behind a router: broadcasts stop at the router, so the packet also goes straight to it, and it forwards
        // UDP port 9 to the PC
        parseIpv4(prefs.getString("relay", null))?.let { targets.add(InetAddress.getByAddress(it)) }
        var sent = 0
        try {
            DatagramSocket().use { socket ->
                socket.broadcast = true
                // straight onto the Wi-Fi: a VPN (Tailscale) would otherwise carry the broadcast away from the room
                if (wifi != null && Build.VERSION.SDK_INT >= 22) runCatching { wifi.bindSocket(socket) }
                repeat(2) {
                    for (address in targets) for (port in intArrayOf(9, 7)) {
                        try { socket.send(DatagramPacket(packet, packet.size, address, port)); sent++ } catch (_: Exception) {}
                    }
                }
            }
        } catch (e: Exception) {
            return json(500, JSONObject().put("error", e.message ?: "send failed"))
        }
        if (sent == 0) return json(500, JSONObject().put("error", "send failed"))
        return json(200, JSONObject().put("ok", true).put("sent", sent).put("name", prefs.getString("name", "") ?: ""))
    }

    @Suppress("DEPRECATION")
    private fun wifiNetwork(): Network? {
        val cm = (context.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager) ?: return null
        return try {
            cm.allNetworks.firstOrNull { cm.getNetworkCapabilities(it)?.hasTransport(NetworkCapabilities.TRANSPORT_WIFI) == true }
        } catch (_: Exception) { null }
    }

    private fun wifiBroadcast(network: Network): InetAddress? {
        val cm = (context.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager) ?: return null
        val link = try { cm.getLinkProperties(network) } catch (_: Exception) { null } ?: return null
        val la = link.linkAddresses.firstOrNull { it.address is Inet4Address } ?: return null
        val a = la.address.address
        val prefix = la.prefixLength
        val b = ByteArray(4) { i ->
            val bits = (prefix - i * 8).coerceIn(0, 8)
            val mask = (0xFF shl (8 - bits)) and 0xFF
            ((a[i].toInt() and mask) or (mask.inv() and 0xFF)).toByte()
        }
        return InetAddress.getByAddress(b)
    }

    private fun json(code: Int, body: JSONObject) =
        AgentLink.Reply(code, "application/json", ByteArrayInputStream(body.toString().toByteArray()))

    companion object {
        fun parseMac(s: String?): ByteArray? {
            val hex = s?.replace(":", "")?.replace("-", "")?.trim() ?: return null
            if (hex.length != 12 || !hex.all { it.isDigit() || it.lowercaseChar() in 'a'..'f' }) return null
            return ByteArray(6) { hex.substring(it * 2, it * 2 + 2).toInt(16).toByte() }
        }

        /** A dotted IPv4 address as 4 bytes, without a DNS lookup; anything else is null. */
        fun parseIpv4(s: String?): ByteArray? {
            val parts = s?.trim()?.split('.') ?: return null
            if (parts.size != 4) return null
            val b = ByteArray(4)
            for (i in 0 until 4) {
                val n = parts[i].toIntOrNull() ?: return null
                if (parts[i].length !in 1..3 || n !in 0..255) return null
                b[i] = n.toByte()
            }
            return b
        }

        fun magicPacket(mac: ByteArray): ByteArray {
            require(mac.size == 6)
            val p = ByteArray(102)
            for (i in 0 until 6) p[i] = 0xFF.toByte()
            for (i in 0 until 16) System.arraycopy(mac, 0, p, 6 + i * 6, 6)
            return p
        }
    }
}

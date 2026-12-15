using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// Kiosk › pin: a PhoneBox that is no longer running on a phone on USB (it crashed) is opened again, against a fake adb
/// that logs its calls; never the real adb or a phone. Seen live: a WebView fault took the app down and Android showed
/// the launcher underneath for five hours.
/// </summary>
[Collection("adb session")] // SessionEndingTests flips the static session-ending window and clock
public sealed class AdbReopenPanelTests : IDisposable
{
    private const string Open = "-s FAKE1 shell am start -n net.oxog.phonebox.deskpanel/.MainActivity";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "phonebox-adb-reopen-" + Guid.NewGuid().ToString("N"));
    private readonly Func<long> _clock = AdbReverse.Clock;
    private long _now = 1_000_000;

    public AdbReopenPanelTests()
    {
        Directory.CreateDirectory(_dir);
        AdbReverse.Clock = () => _now;
    }

    public void Dispose()
    {
        AdbReverse.Clock = _clock;
        try { Directory.Delete(_dir, true); } catch { }
    }

    private string CallLog => Path.Combine(_dir, "calls.log");
    private string Running => Path.Combine(_dir, "running");

    /// <summary>FAKE1 attached with this agent's reverse rule and the app installed; the app runs while the file
    /// "running" exists ("pidof ... ; echo rc=$?" answers like the phone's shell).</summary>
    private string FakeAdb()
    {
        if (OperatingSystem.IsWindows())
        {
            var cmd = Path.Combine(_dir, "adb.cmd");
            File.WriteAllText(cmd, string.Join("\r\n",
                "@echo off",
                ">>\"%~dp0calls.log\" echo %*",
                "if \"%1\"==\"devices\" (echo List of devices attached& echo FAKE1\tdevice& exit /b 0)",
                "if \"%3\"==\"reverse\" if \"%4\"==\"--list\" (echo UsbFfs tcp:8765 tcp:8765& exit /b 0)",
                "if \"%4\"==\"pm\" (echo package:/data/app/base.apk& exit /b 0)",
                "if \"%4\"==\"pidof\" if exist \"%~dp0running\" (echo 4242& echo rc=0& exit /b 0)",
                "if \"%4\"==\"pidof\" (echo rc=1& exit /b 0)",
                "exit /b 0", ""));
            return cmd;
        }
        var sh = Path.Combine(_dir, "adb");
        File.WriteAllText(sh, string.Join("\n",
            "#!/bin/sh",
            "d=\"$(dirname \"$0\")\"",
            "echo \"$*\" >> \"$d/calls.log\"",
            "if [ \"$1\" = devices ]; then printf 'List of devices attached\\nFAKE1\\tdevice\\n'; exit 0; fi",
            "if [ \"$3\" = reverse ] && [ \"$4\" = --list ]; then echo 'UsbFfs tcp:8765 tcp:8765'; exit 0; fi",
            "if [ \"$4\" = pm ]; then echo package:/data/app/base.apk; exit 0; fi",
            "if [ \"$4\" = pidof ]; then if [ -e \"$d/running\" ]; then printf '4242\\nrc=0\\n'; else echo rc=1; fi; exit 0; fi",
            "exit 0", ""));
        File.SetUnixFileMode(sh, (UnixFileMode)0b111_101_101);
        return sh;
    }

    private string[] Calls()
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                if (!File.Exists(CallLog)) return [];
                using var stream = new FileStream(CallLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd().Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
            }
            catch (IOException) when (attempt < 50) { Thread.Sleep(20); }
        }
    }

    private Func<Task> Round(bool pin)
    {
        var path = Path.Combine(_dir, "config.json");
        var fake = FakeAdb();
        File.WriteAllText(path, JsonSerializer.Serialize(new { adbPath = fake, display = new { pin, homeScreen = false, keepAwake = false, followComputerLock = false } }));
        var store = new ConfigStore(path);
        Assert.Equal(fake, AdbReverse.FindAdb(store.Get().AdbPath)); // never reach the real adb
        var adb = new AdbReverse(store, NullLogger<AdbReverse>.Instance);
        var ensure = typeof(AdbReverse).GetMethod("Ensure", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        return () => (Task)ensure.Invoke(adb, [CancellationToken.None])!;
    }

    private string[] Fresh() { var c = Calls(); File.Delete(CallLog); return c; }

    [Fact]
    public async Task APinnedPanelThatCrashedIsOpenedAgainOncePerHalfMinute()
    {
        var pass = Round(pin: true);
        await pass();
        Assert.Contains(Open, Fresh());

        // still gone a moment later (it crashes again at once): no second start within the gap
        _now += 4_000;
        await pass();
        Assert.DoesNotContain(Open, Fresh());

        _now += AdbReverse.ReopenGapMs;
        await pass();
        Assert.Contains(Open, Fresh());
    }

    [Fact]
    public async Task ARunningPanelIsLeftAlone()
    {
        File.WriteAllText(Running, "");
        var pass = Round(pin: true);
        await pass();
        var calls = Fresh();
        Assert.Contains(calls, c => c.Contains("pidof net.oxog.phonebox.deskpanel"));
        Assert.DoesNotContain(Open, calls);
    }

    [Fact]
    public async Task WithoutThePinTheAppIsNotWatched()
    {
        var pass = Round(pin: false);
        await pass();
        var calls = Fresh();
        Assert.DoesNotContain(calls, c => c.Contains("pidof"));
        Assert.DoesNotContain(Open, calls);
    }
}

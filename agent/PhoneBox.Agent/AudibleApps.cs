namespace PhoneBox.Agent;

/// <summary>
/// Which apps made sound lately, from Windows' per-app audio levels (MediaMonitor samples them every second). A media
/// session can say "paused" while its app still plays: a browser gives Windows one session for all its tabs, and when a
/// second video stops, the session follows that tab, while the first one keeps playing. The app's sound tells the truth,
/// so a media player whose app is audible counts as playing for rules and the idle night screen.
/// </summary>
public sealed class AudibleApps(TimeSpan? window = null)
{
    // gaps between tracks or a quiet passage shorter than this do not make a player "stop"
    private readonly TimeSpan _window = window ?? TimeSpan.FromSeconds(5);
    private readonly Dictionary<string, DateTime> _heard = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    /// <summary>Peaks at or below this are silence (Windows reports tiny values for a muted or idle stream).</summary>
    public const float SilenceBelow = 0.001f;

    /// <summary>Records that <paramref name="process"/> (a process name, with or without .exe) played sound at <paramref name="at"/>.</summary>
    public void Heard(string process, DateTime at)
    {
        var name = Normalize(process);
        if (name.Length == 0) return;
        lock (_gate) _heard[name] = at;
    }

    /// <summary>Whether the app behind media session <paramref name="appId"/> (its AppUserModelId) made sound within the window.</summary>
    public bool IsAudible(string? appId, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(appId)) return false;
        var names = ProcessNamesFor(appId);
        lock (_gate)
            return names.Any(n => _heard.TryGetValue(n, out var at) && now - at <= _window);
    }

    /// <summary>When the app behind media session <paramref name="appId"/> last made sound, or null when it never has.</summary>
    public DateTime? LastHeard(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return null;
        DateTime? last = null;
        lock (_gate)
            foreach (var n in ProcessNamesFor(appId))
                if (_heard.TryGetValue(n, out var at) && (last is null || at > last)) last = at;
        return last;
    }

    /// <summary>The process names a media session's AppUserModelId can play its sound from.</summary>
    public static string[] ProcessNamesFor(string appId)
    {
        var l = appId.ToLowerInvariant();
        if (l.Contains("chrome")) return ["chrome"];
        if (l.Contains("msedge")) return ["msedge"];
        if (l.Contains("firefox") || l.Contains("308046b0af4a39cb")) return ["firefox"];
        if (l.Contains("spotify")) return ["spotify"];
        if (l.Contains("zunemusic") || l.Contains("zunevideo") || l.Contains("media.player")) return ["microsoft.media.player", "video.ui", "music.ui"];
        if (l.Contains("vlc")) return ["vlc"];
        // a packaged app ("Publisher.App_hash!App") or a plain exe path / name
        var name = Normalize(Path.GetFileName(appId.Split('!')[0]));
        return name.Length == 0 ? [] : [name];
    }

    private static string Normalize(string process)
    {
        var n = process.Trim();
        if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n[..^4];
        return n.ToLowerInvariant();
    }
}

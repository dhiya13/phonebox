namespace PhoneBox.Agent;

/// <summary>
/// What the now-playing widget shows when a browser's one media session follows a tab that stopped. Chrome gives Windows
/// one session for all its tabs: start a second video while the first plays, let the second one end, and the session
/// stays on the second, paused, while the first tab keeps playing. This remembers what the same app was playing when the
/// current media started and, while the session says paused but the app still makes sound after that, shows the
/// earlier media as playing (no position: the session can't tell it).
/// </summary>
public sealed class MediaFallback
{
    /// <summary>Sound this long after the pause can't be the paused media's own tail: another tab is playing.</summary>
    public static readonly TimeSpan PauseTail = TimeSpan.FromSeconds(1.5);

    private Entry? _playing;   // the media playing last
    private Entry? _under;     // what the same app played when that one started
    private string? _pausedKey;
    private DateTime _pausedAt;

    /// <summary>A snapshot with the cover art it was shown with, so an earlier media keeps its own picture.</summary>
    public sealed record Entry(MediaSnapshot Media, AlbumArt? Art);

    /// <summary>Whether the last <see cref="Pick"/> returned the earlier media instead of the session's own.</summary>
    public bool Active { get; private set; }

    /// <summary>
    /// The media to show for session snapshot <paramref name="m"/> (with its art <paramref name="art"/>), given when the
    /// session's app last made sound (<paramref name="lastHeard"/>), at <paramref name="now"/>.
    /// </summary>
    public Entry? Pick(MediaSnapshot? m, AlbumArt? art, DateTime? lastHeard, DateTime now)
    {
        Active = false;
        // Chrome drops its session for a moment when tabs change: keep what played, the app going quiet clears it
        if (m is null) { _pausedKey = null; return null; }
        var key = Key(m);
        if (m.Playing)
        {
            _pausedKey = null;
            if (_playing is { } p && Key(p.Media) != key)
                _under = p.Media.App == m.App ? p : null;
            if (_under is { } u && Key(u.Media) == key) _under = null; // back to the earlier one itself
            _playing = new Entry(m, art);
            return _playing;
        }
        if (_pausedKey != key) { _pausedKey = key; _pausedAt = now; }
        // the app went quiet: whatever played underneath has stopped too
        if (!m.Audible) { _playing = _under = null; return new Entry(m, art); }
        // the last media seen playing, unless that is the paused one itself (then what played under it): Chrome can
        // also jump to a tab that had already stopped, never seen playing
        var earlier = _playing is { } last && Key(last.Media) != key ? last : _under;
        if (earlier is { } e && e.Media.App == m.App && Key(e.Media) != key && lastHeard > _pausedAt + PauseTail)
        {
            Active = true;
            return e with { Media = e.Media with { Playing = true, PosMs = 0, DurMs = 0, CanSeek = false, SampledAt = 0, Audible = true } };
        }
        return new Entry(m, art);
    }

    private static string Key(MediaSnapshot m) => $"{m.App}|{m.Title}|{m.Artist}";
}

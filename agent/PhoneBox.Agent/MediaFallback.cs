namespace PhoneBox.Agent;

/// <summary>
/// What the now-playing widget shows when a browser's one media session follows a tab that stopped. Chrome gives Windows
/// one session for all its tabs: start a second video while a stream plays, let the second one end, and the session
/// stays on the second, paused, while the stream keeps playing. This keeps the media of the app that are still playing,
/// newest first; while the session says paused but the app still makes sound after that, the widget shows the newest
/// of them as playing (no position: the session can't tell it).
/// </summary>
public sealed class MediaFallback
{
    /// <summary>Sound this long after the pause can't be the paused media's own tail: another tab is playing.</summary>
    public static readonly TimeSpan PauseTail = TimeSpan.FromSeconds(1.5);

    private const int Keep = 6;
    private readonly List<Entry> _playing = []; // still playing as far as is known, newest first
    private string? _pausedKey;
    private DateTime _pausedAt;

    /// <summary>A snapshot with the cover art it was shown with, so an earlier media keeps its own picture.</summary>
    public sealed record Entry(MediaSnapshot Media, AlbumArt? Art);

    /// <summary>Whether the last <see cref="Pick"/> returned an earlier media instead of the session's own.</summary>
    public bool Active { get; private set; }

    /// <summary>
    /// The media to show for session snapshot <paramref name="m"/> (with its art <paramref name="art"/>), given when the
    /// session's app last made sound (<paramref name="lastHeard"/>), at <paramref name="now"/>.
    /// </summary>
    public Entry? Pick(MediaSnapshot? m, AlbumArt? art, DateTime? lastHeard, DateTime now)
    {
        Active = false;
        // Chrome drops its session for a moment when tabs change: keep what plays, the app going quiet clears it
        if (m is null) { _pausedKey = null; return null; }
        var key = Key(m);
        var i = _playing.FindIndex(e => Key(e.Media) == key);
        if (m.Playing)
        {
            _pausedKey = null;
            // the session came back to an earlier media: the ones started after it have ended, that's why
            if (i >= 0) _playing.RemoveRange(0, i + 1);
            _playing.Insert(0, new Entry(m, art));
            if (_playing.Count > Keep) _playing.RemoveRange(Keep, _playing.Count - Keep);
            return _playing[0];
        }
        // this one is known to have stopped
        if (i >= 0) _playing.RemoveAt(i);
        if (_pausedKey != key) { _pausedKey = key; _pausedAt = now; }
        // the app went quiet: whatever played underneath has stopped too
        if (!m.Audible) { _playing.Clear(); return new Entry(m, art); }
        if (_playing.FirstOrDefault(e => e.Media.App == m.App) is { } earlier && lastHeard > _pausedAt + PauseTail)
        {
            Active = true;
            return earlier with { Media = earlier.Media with { Playing = true, PosMs = 0, DurMs = 0, CanSeek = false, SampledAt = 0, Audible = true } };
        }
        return new Entry(m, art);
    }

    private static string Key(MediaSnapshot m) => $"{m.App}|{m.Title}|{m.Artist}";
}

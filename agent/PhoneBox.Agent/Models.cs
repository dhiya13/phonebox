namespace PhoneBox.Agent;

// Data shared by the Windows and the Linux / macOS implementations.

public sealed record MediaSnapshot(string App, string Title, string Artist, string Album, bool Playing,
    long PosMs, long DurMs, int ArtId, bool CanSeek)
{
    /// <summary>When the position was read (<see cref="System.Diagnostics.Stopwatch.GetTimestamp"/>); 0 = not dated.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public long SampledAt { get; init; }

    /// <summary>
    /// The player's app made sound in the last few seconds (<see cref="AudibleApps"/>), even if its session says paused:
    /// a browser's one session can follow a stopped tab while another tab plays. Rules and the idle night screen treat
    /// it as playing; the now-playing widget keeps showing <see cref="Playing"/>.
    /// </summary>
    public bool Audible { get; init; }

    /// <summary>Playing, or its app still audible: what "music or video plays" means for rules and idle.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool PlayingOrAudible => Playing || Audible;

    /// <summary>
    /// How old PosMs is at the moment this is serialized. The phone adds it to what it counts from the arrival, so a
    /// sample that waited for the next 1 s tick (and one a second old when the monitor read it) is not shown late.
    /// </summary>
    public long AgeMs => SampledAt == 0 ? 0 : Math.Max(0, (long)(System.Diagnostics.Stopwatch.GetElapsedTime(SampledAt).TotalMilliseconds));
}

public sealed record AlbumArt(byte[] Bytes, string Mime);

public sealed record AudioSnapshot(int Volume, bool Muted, bool CanControl = true);

using NAudio.CoreAudioApi;
using Windows.Media.Control;

namespace PhoneBox.Agent;

/// <summary>Watches and controls the current Windows media session (Spotify, browsers, ...).</summary>
public sealed class MediaMonitor(ILogger<MediaMonitor> log) : BackgroundService
{
    private GlobalSystemMediaTransportControlsSessionManager? _mgr;
    private volatile MediaSnapshot? _snap;
    private readonly MediaArtworkCache _art = new();
    private readonly SemaphoreSlim _pollGate = new(1, 1);
    private GlobalSystemMediaTransportControlsSession? _observed;
    private long _revision;
    private string? _shownApp; // the session shown last, kept while it plays
    private readonly AudibleApps _audible = new();
    private readonly Dictionary<int, string> _processNames = new();
    private readonly MediaFallback _fallback = new();
    private volatile AlbumArt? _shownArt; // the earlier media's own cover while MediaFallback shows it

    /// <summary>Notes which apps are making sound now, from every active output device's per-app peak meters.</summary>
    private void SampleAudio()
    {
        var now = DateTime.UtcNow;
        try
        {
            using var en = new MMDeviceEnumerator();
            using var devices = en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            foreach (var d in devices)
            using (d)
            {
                try
                {
                    var list = d.AudioSessionManager.Sessions;
                    for (var i = 0; i < list.Count; i++)
                    using (var s = list[i])
                    {
                        try
                        {
                            if (s.State != NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive) continue;
                            if (s.AudioMeterInformation.MasterPeakValue <= AudibleApps.SilenceBelow) continue;
                            var pid = (int)s.GetProcessID;
                            if (pid != 0) _audible.Heard(ProcessName(pid), now);
                        }
                        catch (System.Runtime.InteropServices.COMException) { } // a session can end while it is read
                    }
                }
                catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException) { }
            }
        }
        catch (Exception ex) { log.LogDebug("media: audio levels: {Msg}", ex.Message); }
    }

    private string ProcessName(int pid)
    {
        if (_processNames.TryGetValue(pid, out var n)) return n;
        try { n = System.Diagnostics.Process.GetProcessById(pid).ProcessName; } catch { n = ""; }
        if (_processNames.Count > 256) _processNames.Clear();
        return _processNames[pid] = n;
    }

    /// <summary>
    /// The session to show and control. Windows' "current" session is the one that started last, and it stays current
    /// when it pauses or ends: a video started over music and then stopped would make the music look stopped (and end
    /// a "media playing" rule) while it still plays. So a playing session wins over a current one that is not playing,
    /// the one already shown first.
    /// </summary>
    private GlobalSystemMediaTransportControlsSession? PickSession()
    {
        var current = _mgr!.GetCurrentSession();
        IReadOnlyList<GlobalSystemMediaTransportControlsSession> all;
        try { all = _mgr.GetSessions(); } catch { return current; }
        var pick = MediaSessionPick.Pick(all.Select(s => (s.SourceAppUserModelId, IsPlaying(s))).ToList(), current?.SourceAppUserModelId, _shownApp);
        return pick is { } i ? all[i] : current;
    }

    private static bool IsPlaying(GlobalSystemMediaTransportControlsSession s)
    {
        try { return s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; }
        catch { return false; }
    }

    public AlbumArt? Art => _shownArt ?? _art.Current;
    public MediaSnapshot? Snapshot() => _snap;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    if (_mgr is null)
                    {
                        _mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                        _mgr.CurrentSessionChanged += SessionChanged;
                    }
                    await Poll(ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    log.LogDebug("media: {Msg}", ex.Message);
                    _snap = null;
                }
                await Task.Delay(1000, ct);
            }
        }
        finally
        {
            if (_mgr is not null) _mgr.CurrentSessionChanged -= SessionChanged;
            Observe(null);
            _art.Clear();
        }
    }

    private void SessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args) => Interlocked.Increment(ref _revision);
    private void PropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args) => Interlocked.Increment(ref _revision);
    private void Observe(GlobalSystemMediaTransportControlsSession? session)
    {
        if (ReferenceEquals(session, _observed)) return;
        if (_observed is not null) _observed.MediaPropertiesChanged -= PropertiesChanged;
        _observed = session;
        if (_observed is not null) _observed.MediaPropertiesChanged += PropertiesChanged;
    }

    private async Task Poll(CancellationToken ct = default)
    {
        await _pollGate.WaitAsync(ct);
        var before = _snap;
        try { await PollCore(ct); }
        finally
        {
            _pollGate.Release();
            // a new track, a pause or a seek reaches the phone now, not at its next whole-second state
            if (StateSignal.MediaChanged(before, _snap)) StateSignal.Poke();
        }
    }

    private async Task PollCore(CancellationToken ct)
    {
        SampleAudio();
        var s = PickSession();
        Observe(s);
        _shownApp = s?.SourceAppUserModelId;
        if (s is null) { _snap = null; _art.Clear(); _fallback.Pick(null, null, null, DateTime.UtcNow); _shownArt = null; return; }
        var revision = Interlocked.Read(ref _revision);

        var props = await s.TryGetMediaPropertiesAsync();
        var pb = s.GetPlaybackInfo();
        var tl = s.GetTimelineProperties();
        var playing = pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

        var key = $"{s.SourceAppUserModelId}|{props.Title}|{props.Artist}";
        // Refresh after metadata events and while a new track's thumbnail is still settling.
        try
        {
            await _art.UpdateAsync(key, revision, props.Thumbnail is { } thumb ? async token =>
            {
                using var stream = await thumb.OpenReadAsync();
                if (stream.Size > 8 * 1024 * 1024) return null;
                using var ms = new MemoryStream();
                await stream.AsStreamForRead().CopyToAsync(ms, token);
                return ms.Length > 0 ? new AlbumArt(ms.ToArray(), string.IsNullOrEmpty(stream.ContentType) ? "image/png" : stream.ContentType) : null;
            } : null, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { log.LogDebug("cover art: {Msg}", ex.Message); }

        var sampledAt = System.Diagnostics.Stopwatch.GetTimestamp();
        var pos = tl.Position;
        if (playing && tl.LastUpdatedTime.Year > 2000)
            pos += DateTimeOffset.Now - tl.LastUpdatedTime;
        var dur = tl.EndTime - tl.StartTime;
        if (dur > TimeSpan.Zero && pos > dur) pos = dur;
        if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;

        var raw = new MediaSnapshot(
            App: FriendlyApp(s.SourceAppUserModelId),
            Title: props.Title ?? "",
            Artist: props.Artist ?? "",
            Album: props.AlbumTitle ?? "",
            Playing: playing,
            PosMs: (long)pos.TotalMilliseconds,
            DurMs: (long)Math.Max(0, dur.TotalMilliseconds),
            ArtId: Art is null ? 0 : _art.Id,
            CanSeek: pb.Controls.IsPlaybackPositionEnabled) { SampledAt = sampledAt, Audible = playing || _audible.IsAudible(s.SourceAppUserModelId, DateTime.UtcNow) };
        // a browser's session stuck on a tab that stopped while an earlier tab plays on: show the earlier one
        var shown = _fallback.Pick(raw, _art.Current, _audible.LastHeard(s.SourceAppUserModelId), DateTime.UtcNow);
        _shownArt = _fallback.Active ? shown?.Art : null;
        _snap = shown?.Media;
    }

    public async Task<bool> Control(string action, long? ms)
    {
        // the session the phone shows, so play / pause acts on what is on screen
        var s = _mgr is null ? null : PickSession();
        if (s is null)
        {
            // No session: send the media key instead (wakes up Spotify, for example).
            if (action == "playpause") { Keys.Tap(Keys.VK_MEDIA_PLAY_PAUSE); return true; }
            return false;
        }
        // the screen shows an earlier tab the session can't reach: play / pause would start the stopped one instead
        if (_fallback.Active) return false;
        var ok = action switch
        {
            "playpause" => await s.TryTogglePlayPauseAsync(),
            "next" => await s.TrySkipNextAsync(),
            "prev" => await s.TrySkipPreviousAsync(),
            "seek" when ms is { } m => await s.TryChangePlaybackPositionAsync(TimeSpan.FromMilliseconds(m).Ticks),
            _ => false,
        };
        try { await Poll(); } catch { }
        return ok;
    }

    public async Task<bool> PauseAsync()
    {
        var s = _mgr is null ? null : PickSession();
        if (s is null || s.GetPlaybackInfo().PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            return false;
        var ok = await s.TryPauseAsync();
        try { await Poll(); } catch { }
        return ok;
    }

    private static string FriendlyApp(string id)
    {
        var l = id.ToLowerInvariant();
        if (l.Contains("spotify")) return "Spotify";
        if (l.Contains("chrome")) return "Chrome";
        if (l.Contains("firefox") || l.Contains("308046b0af4a39cb")) return "Firefox";
        if (l.Contains("msedge")) return "Edge";
        if (l.Contains("zune") || l.Contains("media")) return "Media Player";
        if (l.Contains("vlc")) return "VLC";
        return Path.GetFileNameWithoutExtension(id.Split('!')[0]);
    }
}

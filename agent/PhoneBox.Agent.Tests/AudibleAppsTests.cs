using PhoneBox.Agent;
using Xunit;

/// <summary>
/// A browser gives Windows one media session for all its tabs; when a second video stops, that session says paused
/// while the first tab still plays. The app's sound decides instead (AudibleApps), so rules and the idle night screen
/// don't take "paused" for "nothing plays".
/// </summary>
public sealed class AudibleAppsTests
{
    private static readonly DateTime T0 = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("Chrome", "chrome")]
    [InlineData("chrome.exe", "chrome")]
    [InlineData("MSEdge", "msedge")]
    [InlineData("308046B0AF4A39CB", "firefox")]
    [InlineData("Spotify.exe", "spotify")]
    [InlineData(@"C:\Program Files\VideoLAN\VLC\vlc.exe", "vlc")]
    [InlineData("SomePlayer.exe", "someplayer")]
    public void MapsAMediaSessionToItsProcess(string appId, string process) =>
        Assert.Contains(process, AudibleApps.ProcessNamesFor(appId));

    [Fact]
    public void ThePausedSessionsAppStillMakingSoundCountsAsAudible()
    {
        var a = new AudibleApps();
        a.Heard("chrome.exe", T0); // the first tab still plays
        Assert.True(a.IsAudible("Chrome", T0.AddSeconds(1)));
        Assert.False(a.IsAudible("Spotify.exe", T0.AddSeconds(1))); // another app's sound does not count
    }

    [Fact]
    public void AShortGapStaysAudible_ALongSilenceDoesNot()
    {
        var a = new AudibleApps(TimeSpan.FromSeconds(5));
        a.Heard("chrome", T0);
        Assert.True(a.IsAudible("Chrome", T0.AddSeconds(4))); // between two tracks
        Assert.False(a.IsAudible("Chrome", T0.AddSeconds(6))); // really stopped
    }

    [Fact]
    public void NothingHeardIsNotAudible()
    {
        var a = new AudibleApps();
        Assert.False(a.IsAudible("Chrome", T0));
        Assert.False(a.IsAudible(null, T0));
        Assert.False(a.IsAudible("", T0));
    }

    [Fact]
    public void ASnapshotThatIsAudibleCountsAsPlayingForRules()
    {
        var paused = new MediaSnapshot("Chrome", "Second video", "", "", false, 0, 60_000, 0, true);
        Assert.False(paused.PlayingOrAudible);
        Assert.True((paused with { Audible = true }).PlayingOrAudible);
    }

    [Fact]
    public void BecomingSilentReachesThePhoneAtOnce()
    {
        var audible = new MediaSnapshot("Chrome", "Second video", "", "", false, 0, 60_000, 0, true) { Audible = true };
        Assert.True(StateSignal.MediaChanged(audible, audible with { Audible = false }));
        Assert.False(StateSignal.MediaChanged(audible, audible with { }));
    }
}

using PhoneBox.Agent;
using Xunit;

/// <summary>The now-playing widget when a browser's one session follows a tab that stopped while another plays on.</summary>
public class MediaFallbackTests
{
    private static readonly DateTime T0 = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
    private static readonly AlbumArt ArtA = new([1, 2, 3], "image/jpeg");
    private static readonly AlbumArt ArtB = new([4, 5, 6], "image/jpeg");

    private static MediaSnapshot M(string title, bool playing, bool audible, int artId = 0, string app = "Chrome") =>
        new(app, title, "Channel", "", playing, 61_000, 120_000, artId, true) { Audible = playing || audible };

    private static DateTime At(double s) => T0.AddSeconds(s);

    [Fact]
    public void ASecondVideoThatEndsGivesTheScreenBackToTheFirstOneStillPlaying()
    {
        var f = new MediaFallback();
        f.Pick(M("Stream A", true, true, 1), ArtA, At(0), At(0));
        f.Pick(M("Short B", true, true, 2), ArtB, At(1), At(1));
        // B ends: the session stays on it, paused, while A's tab keeps making sound
        var first = f.Pick(M("Short B", false, true, 2), ArtB, At(2), At(2));
        Assert.Equal("Short B", first!.Media.Title); // not before the pause's own tail is over
        Assert.False(first.Media.Playing);
        var shown = f.Pick(M("Short B", false, true, 2), ArtB, At(4), At(4));
        Assert.True(f.Active);
        Assert.Equal("Stream A", shown!.Media.Title);
        Assert.True(shown.Media.Playing);
        Assert.Equal(1, shown.Media.ArtId);
        Assert.Same(ArtA, shown.Art);
        Assert.False(shown.Media.CanSeek);
        Assert.Equal(0, shown.Media.DurMs); // no position the session can tell
    }

    [Fact]
    public void PausingTheOnlyVideoShowsItPaused()
    {
        var f = new MediaFallback();
        f.Pick(M("Stream A", true, true), null, At(0), At(0));
        f.Pick(M("Short B", true, true), null, At(1), At(1));
        // B paused and A had stopped before: the sound ends with the pause (its tail stays inside the window)
        for (var s = 2; s <= 6; s++)
        {
            var shown = f.Pick(M("Short B", false, true), null, At(2.5), At(s));
            Assert.False(f.Active);
            Assert.Equal("Short B", shown!.Media.Title);
            Assert.False(shown.Media.Playing);
        }
        // the app goes quiet: what played underneath is forgotten
        f.Pick(M("Short B", false, false), null, At(2.5), At(8));
        Assert.Equal("Short B", f.Pick(M("Short B", false, true), null, At(20), At(20))!.Media.Title);
    }

    [Fact]
    public void WhenTheSessionComesBackToTheFirstVideoItIsShownAsItIs()
    {
        var f = new MediaFallback();
        f.Pick(M("Stream A", true, true), null, At(0), At(0));
        f.Pick(M("Short B", true, true), null, At(1), At(1));
        f.Pick(M("Short B", false, true), null, At(5), At(2));
        Assert.True(f.Pick(M("Short B", false, true), null, At(5), At(5))!.Media.Playing);
        var back = f.Pick(M("Stream A", true, true), null, At(6), At(6));
        Assert.False(f.Active);
        Assert.Equal(61_000, back!.Media.PosMs); // the session's own position again
        // A pauses later with nothing underneath: paused
        Assert.False(f.Pick(M("Stream A", false, true), null, At(9), At(9))!.Media.Playing);
    }

    [Fact]
    public void AnotherAppIsNeverShownInPlaceOfTheSession()
    {
        var f = new MediaFallback();
        f.Pick(M("Song", true, true, app: "Spotify"), null, At(0), At(0));
        f.Pick(M("Video", true, true), null, At(1), At(1));
        var shown = f.Pick(M("Video", false, true), null, At(9), At(9));
        Assert.False(f.Active);
        Assert.Equal("Video", shown!.Media.Title);
        Assert.Null(f.Pick(null, null, null, At(10)));
    }

    [Fact]
    public void AVideoThatEndedIsNotShownAgainWhenTheNextOneEnds()
    {
        // seen live: stream, X video ends (back to the stream), a third video ends: the stream again, not the X video
        var f = new MediaFallback();
        f.Pick(M("Stream", true, true, 2), ArtA, At(0), At(0));
        f.Pick(M("X video", true, true, 5), ArtB, At(1), At(1));
        f.Pick(M("X video", false, true, 5), ArtB, At(2), At(2));
        Assert.Equal("Stream", f.Pick(M("X video", false, true, 5), ArtB, At(4), At(4))!.Media.Title);
        f.Pick(M("Third", true, true, 6), null, At(5), At(5));
        f.Pick(M("Third", false, true, 6), null, At(6), At(6));
        var shown = f.Pick(M("Third", false, true, 6), null, At(8), At(8));
        Assert.True(f.Active);
        Assert.Equal("Stream", shown!.Media.Title);
        Assert.Equal(2, shown.Media.ArtId);
    }

    [Fact]
    public void WhenTheSessionReturnsToTheStreamTheVideosStartedAfterItAreDropped()
    {
        var f = new MediaFallback();
        f.Pick(M("Stream", true, true), null, At(0), At(0));
        f.Pick(M("Short", true, true), null, At(1), At(1));
        f.Pick(M("Stream", true, true), null, At(2), At(2)); // the short ended, Chrome went back to the stream
        f.Pick(M("Clip", true, true), null, At(3), At(3));
        f.Pick(M("Clip", false, true), null, At(4), At(4));
        Assert.Equal("Stream", f.Pick(M("Clip", false, true), null, At(6), At(6))!.Media.Title);
        // the stream is paused by hand too: nothing left that plays, and the sound stops with it
        Assert.False(f.Pick(M("Stream", false, true), null, At(6.5), At(7))!.Media.Playing);
        Assert.False(f.Active);
    }

    [Fact]
    public void ATabThatHadAlreadyStoppedDoesNotHideTheStreamStillPlaying()
    {
        var f = new MediaFallback();
        f.Pick(M("Stream A", true, true, 1), ArtA, At(0), At(0));
        // Chrome's session jumps straight to a short that had stopped: never seen playing
        f.Pick(M("Short B", false, true, 2), ArtB, At(1), At(1));
        var shown = f.Pick(M("Short B", false, true, 2), ArtB, At(3), At(3));
        Assert.True(f.Active);
        Assert.Equal("Stream A", shown!.Media.Title);
        Assert.Same(ArtA, shown.Art);
    }

    [Fact]
    public void PausingTheStreamItselfShowsItPaused()
    {
        var f = new MediaFallback();
        f.Pick(M("Stream A", true, true), null, At(0), At(0));
        for (var s = 1; s <= 4; s++)
        {
            var shown = f.Pick(M("Stream A", false, true), null, At(1.2), At(s)); // only the pause's own tail
            Assert.False(f.Active);
            Assert.False(shown!.Media.Playing);
        }
    }

    [Fact]
    public void ASessionThatDropsForAMomentDoesNotForgetWhatPlays()
    {
        var f = new MediaFallback();
        f.Pick(M("Stream A", true, true, 1), ArtA, At(0), At(0));
        f.Pick(M("Short B", true, true, 2), ArtB, At(1), At(1));
        Assert.Null(f.Pick(null, null, At(2), At(2))); // Chrome recreates its session as the tab changes
        f.Pick(M("Short B", false, true, 2), ArtB, At(3), At(3));
        var shown = f.Pick(M("Short B", false, true, 2), ArtB, At(5), At(5));
        Assert.True(f.Active);
        Assert.Equal("Stream A", shown!.Media.Title);
    }

    [Fact]
    public void AudibleAppsTellsWhenAnAppWasLastHeard()
    {
        var a = new AudibleApps();
        Assert.Null(a.LastHeard("Chrome"));
        a.Heard("chrome.exe", At(3));
        a.Heard("spotify", At(9));
        Assert.Equal(At(3), a.LastHeard("Chrome"));
        Assert.Null(a.LastHeard(null));
    }
}

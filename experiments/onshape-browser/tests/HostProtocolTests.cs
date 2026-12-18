using System.Text;
using OpenSPMouse.OnshapeBrowserHost;

namespace OpenSPMouse.OnshapeBrowserHost.Tests;

public sealed class HostProtocolTests
{
    private const string Extension = "chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/";

    [Fact]
    public void AcceptsOnlyTheCanonicalOnshapeOrigin()
    {
        var json = Encoding.UTF8.GetBytes(
            """{"version":2,"active":true,"origin":"https://cad.onshape.com","browserWindowId":23}""");
        Assert.True(HostProtocol.TryParseSnapshot(json, out var snapshot));
        Assert.True(snapshot.Active);
        Assert.Equal(HostProtocol.OnshapeOrigin, snapshot.Origin);
        Assert.Equal(23, snapshot.BrowserWindowId);
    }

    [Theory]
    [InlineData("part-studio")]
    [InlineData("assembly")]
    [InlineData("drawing")]
    public void AcceptsOnlyNamedSavedPages(string page)
    {
        var json = Encoding.UTF8.GetBytes(
            $$"""{"version":2,"active":true,"origin":"https://cad.onshape.com","browserWindowId":23,"page":"{{page}}"}""");
        Assert.True(HostProtocol.TryParseSnapshot(json, out var snapshot));
        Assert.Equal(page, snapshot.Page);
    }

    [Fact]
    public void KeyboardReadyIsOnlyAcceptedForSaved3dPageAndClearsWithoutChangingPage()
    {
        var json = Encoding.UTF8.GetBytes(
            """{"version":2,"active":true,"origin":"https://cad.onshape.com","browserWindowId":23,"page":"assembly","keyboardReady":true}""");
        Assert.True(HostProtocol.TryParseSnapshot(json, out var snapshot));
        Assert.True(snapshot.KeyboardReady);
        var tracker = new BrowserReportTracker();
        var active = Assert.Single(tracker.Apply(snapshot, 1001, "chrome.exe"));
        Assert.True(active.KeyboardReady);
        var suspended = Assert.Single(tracker.Apply(snapshot with { KeyboardReady = false },
            1001, "chrome.exe"));
        Assert.True(suspended.Active);
        Assert.Equal("assembly", suspended.Page);
        Assert.False(suspended.KeyboardReady);

        Assert.False(HostProtocol.TryParseSnapshot(Encoding.UTF8.GetBytes(
            """{"version":2,"active":true,"origin":"https://cad.onshape.com","browserWindowId":23,"page":"drawing","keyboardReady":true}"""), out _));
        Assert.False(HostProtocol.TryParseSnapshot(Encoding.UTF8.GetBytes(
            """{"version":2,"active":true,"origin":"https://cad.onshape.com","browserWindowId":23,"keyboardReady":true}"""), out _));
        Assert.False(HostProtocol.TryParseSnapshot(Encoding.UTF8.GetBytes(
            """{"version":2,"active":false,"browserWindowId":23,"keyboardReady":true}"""), out _));
    }

    [Theory]
    [InlineData("sketch")]
    [InlineData("assembly;cmd")]
    [InlineData("")]
    public void RejectsUnknownSavedPages(string page)
    {
        var json = Encoding.UTF8.GetBytes(
            $$"""{"version":2,"active":true,"origin":"https://cad.onshape.com","browserWindowId":23,"page":"{{page}}"}""");
        Assert.False(HostProtocol.TryParseSnapshot(json, out _));
    }

    [Theory]
    [InlineData("http://cad.onshape.com")]
    [InlineData("https://cad.onshape.com.evil.example")]
    [InlineData("https://cad.onshape.com:444")]
    [InlineData("https://user@cad.onshape.com")]
    [InlineData("https://onshape.com")]
    [InlineData("https://cad.onshape.com/")]
    [InlineData("https://cad.onshape.com/documents/123")]
    [InlineData("https://CAD.ONSHAPE.COM")]
    public void RejectsAnythingBesidesTheCanonicalOrigin(string origin)
    {
        var json = Encoding.UTF8.GetBytes(
            $$"""{"version":2,"active":true,"origin":"{{origin}}","browserWindowId":23}""");
        Assert.False(HostProtocol.TryParseSnapshot(json, out _));
    }

    [Fact]
    public void InactiveSnapshotRequiresNoPageUrl()
    {
        var json = Encoding.UTF8.GetBytes(
            """{"version":2,"active":false,"browserWindowId":0}""");
        Assert.True(HostProtocol.TryParseSnapshot(json, out var snapshot));
        Assert.False(snapshot.Active);
        Assert.Null(snapshot.Origin);
        Assert.False(HostProtocol.TryParseSnapshot(Encoding.UTF8.GetBytes(
            """{"version":2,"active":false,"browserWindowId":12,"url":"https://another.example/secret"}"""), out _));
    }

    [Fact]
    public void InvalidVersionsTypesAndOversizeMessagesAreRejected()
    {
        Assert.False(HostProtocol.TryParseSnapshot(
            Encoding.UTF8.GetBytes("""{"version":1,"active":true,"origin":"https://cad.onshape.com","browserWindowId":23}"""),
            out _));
        Assert.False(HostProtocol.TryParseSnapshot(
            Encoding.UTF8.GetBytes("""{"version":2,"active":"true","origin":"https://cad.onshape.com","browserWindowId":23}"""),
            out _));
        Assert.False(HostProtocol.TryParseSnapshot(
            Encoding.UTF8.GetBytes("""{"version":2,"active":true,"browserWindowId":23,"url":"https://cad.onshape.com/documents/secret"}"""),
            out _));
        Assert.False(HostProtocol.TryParseSnapshot(
            Encoding.UTF8.GetBytes("""{"version":2,"active":true,"origin":"https://cad.onshape.com","browserWindowId":23,"documentId":"secret"}"""),
            out _));
        Assert.False(HostProtocol.TryParseSnapshot(
            Encoding.UTF8.GetBytes("""{"version":2,"active":true,"origin":"https://cad.onshape.com","browserWindowId":0}"""),
            out _));
        Assert.False(HostProtocol.TryParseSnapshot(
            Encoding.UTF8.GetBytes("""{"version":2,"active":true,"origin":"https://cad.onshape.com"}"""),
            out _));
        Assert.False(HostProtocol.TryParseSnapshot(
            new byte[HostProtocol.MaxMessageBytes + 1], out _));
    }

    [Fact]
    public void ClearsPreviousWindowBeforeChangingActiveBrowserWindow()
    {
        var tracker = new BrowserReportTracker();
        var first = new BrowserSnapshot(true, HostProtocol.OnshapeOrigin, 101);
        var second = new BrowserSnapshot(true, HostProtocol.OnshapeOrigin, 202);
        var reports = tracker.Apply(first, 1001, "chrome.exe");
        Assert.Single(reports);
        Assert.True(reports[0].Active);
        Assert.Equal(1001, reports[0].ForegroundWindow);
        Assert.Equal(101, reports[0].BrowserWindowId);

        reports = tracker.Apply(second, 2002, "chrome.exe");
        Assert.Equal(2, reports.Count);
        Assert.False(reports[0].Active);
        Assert.Null(reports[0].Origin);
        Assert.Equal(1001, reports[0].ForegroundWindow);
        Assert.Equal(101, reports[0].BrowserWindowId);
        Assert.True(reports[1].Active);
        Assert.Equal(2002, reports[1].ForegroundWindow);
        Assert.Equal(202, reports[1].BrowserWindowId);
    }

    [Fact]
    public void PageSwitchClearsPriorReportBeforeNewSavedPage()
    {
        var tracker = new BrowserReportTracker();
        var first = new BrowserSnapshot(true, HostProtocol.OnshapeOrigin, 42, "assembly");
        var second = first with { Page = "drawing" };
        tracker.Apply(first, 1001, "chrome.exe");
        var reports = tracker.Apply(second, 1001, "chrome.exe");
        Assert.Equal(2, reports.Count);
        Assert.False(reports[0].Active);
        Assert.Null(reports[0].Page);
        Assert.True(reports[1].Active);
        Assert.Equal("drawing", reports[1].Page);
    }

    [Fact]
    public void InactiveAndMissingForegroundClearLastKnownWindow()
    {
        var tracker = new BrowserReportTracker();
        tracker.Apply(new BrowserSnapshot(true, HostProtocol.OnshapeOrigin, 9),
            1001, "msedge.exe");
        var inactive = tracker.Apply(new BrowserSnapshot(false, null, 0),
            0, string.Empty);
        Assert.Single(inactive);
        Assert.False(inactive[0].Active);
        Assert.Equal(1001, inactive[0].ForegroundWindow);
        Assert.Equal(9, inactive[0].BrowserWindowId);
        Assert.Empty(tracker.Apply(new BrowserSnapshot(false, null, 0),
            0, string.Empty));

        tracker.Apply(new BrowserSnapshot(true, HostProtocol.OnshapeOrigin, 10),
            2002, "chrome.exe");
        var lost = tracker.Apply(new BrowserSnapshot(true, HostProtocol.OnshapeOrigin, 10),
            0, string.Empty);
        Assert.Single(lost);
        Assert.False(lost[0].Active);
        Assert.Equal(2002, lost[0].ForegroundWindow);
    }

    [Fact]
    public void CallerMustMatchOneConfiguredExtensionExactly()
    {
        Assert.True(HostProtocol.IsAllowedCaller(Extension.TrimEnd('/'), [Extension]));
        Assert.False(HostProtocol.IsAllowedCaller(
            "chrome-extension://bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb/", [Extension]));
        Assert.False(HostProtocol.IsAllowedCaller(
            "https://cad.onshape.com", [Extension]));
        Assert.False(HostProtocol.IsAllowedCaller(
            "chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.evil/", [Extension]));
        Assert.False(HostProtocol.IsAllowedCaller(Extension,
            ["chrome-extension://*/*"]));
    }
}

using OpenSPMouse.App.Integrations;

namespace OpenSPMouse.Tests.Integrations;

public sealed class BrowserTabSignalTests
{
    [Fact]
    public void ActiveOnshapeSignalRequiresMatchingWindowBrowserAndFreshHeartbeat()
    {
        Assert.True(BrowserTabSignal.TryParse(
            """{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":12345,"browserWindowId":7,"browser":"chrome.exe"}""",
            out var signal));
        var state = new BrowserTabSignalState();
        state.Apply(signal, TimeSpan.FromSeconds(10));
        Assert.Null(state.VerifiedOrigin(12345, "chrome.exe", TimeSpan.FromSeconds(10)));
        state.Apply(signal, TimeSpan.FromSeconds(11));

        Assert.Equal("https://cad.onshape.com",
            state.VerifiedOrigin(12345, @"C:\Program Files\Google\Chrome\chrome.exe",
                TimeSpan.FromSeconds(14)));
        Assert.Null(state.VerifiedOrigin(12345, "chrome.exe",
            TimeSpan.FromSeconds(14), TimeSpan.FromSeconds(2.2)));
        Assert.Equal("https://cad.onshape.com",
            state.VerifiedOrigin(12345, "chrome.exe",
                TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(2.2)));
        Assert.Null(state.VerifiedOrigin(54321, "chrome.exe", TimeSpan.FromSeconds(14)));
        Assert.Null(state.VerifiedOrigin(12345, "msedge.exe", TimeSpan.FromSeconds(14)));
        Assert.Null(state.VerifiedOrigin(12345, "chrome.exe", TimeSpan.FromSeconds(17)));

        state.Apply(signal, TimeSpan.FromSeconds(20));
        state.Apply(signal, TimeSpan.FromSeconds(21));
        Assert.Equal("https://cad.onshape.com",
            state.VerifiedOrigin(12345, "chrome.exe", TimeSpan.FromSeconds(21)));
        state.Apply(signal with { Active = false, Origin = null }, TimeSpan.FromSeconds(22));
        Assert.Null(state.VerifiedOrigin(12345, "chrome.exe", TimeSpan.FromSeconds(22)));
    }

    [Fact]
    public void FocusRaceCannotConfirmAnotherChromeWindowsOnshapeTab()
    {
        const string json =
            """{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":12345,"browserWindowId":7,"browser":"chrome.exe"}""";
        Assert.True(BrowserTabSignal.TryParse(json, out var signal));
        var state = new BrowserTabSignalState();
        state.Apply(signal, TimeSpan.FromSeconds(1));
        state.Apply(signal with { BrowserWindowId = 8 }, TimeSpan.FromSeconds(2));
        Assert.Null(state.VerifiedOrigin(12345, "chrome.exe", TimeSpan.FromSeconds(2)));
        state.Apply(signal with { BrowserWindowId = 8 }, TimeSpan.FromSeconds(3));
        Assert.Equal("https://cad.onshape.com",
            state.VerifiedOrigin(12345, "chrome.exe", TimeSpan.FromSeconds(3)));
    }

    [Fact]
    public void SavedPageRequiresSameConfirmedWindowAndExpiresWithItsSignal()
    {
        const string json =
            """{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":12345,"browserWindowId":7,"browser":"chrome.exe","page":"assembly"}""";
        Assert.True(BrowserTabSignal.TryParse(json, out var signal));
        var state = new BrowserTabSignalState();
        state.Apply(signal, TimeSpan.FromSeconds(1));
        Assert.Null(state.VerifiedPage(12345, "chrome.exe", TimeSpan.FromSeconds(1)));
        state.Apply(signal, TimeSpan.FromSeconds(2));
        Assert.Equal(("https://cad.onshape.com", "assembly"),
            state.VerifiedTarget(12345, "chrome.exe", TimeSpan.FromSeconds(2)));
        Assert.Equal("assembly", state.VerifiedPage(12345, "chrome.exe",
            TimeSpan.FromSeconds(2)));
        Assert.Null(state.VerifiedPage(12345, "msedge.exe", TimeSpan.FromSeconds(2)));

        state.Apply(signal with { Page = "drawing" }, TimeSpan.FromSeconds(3));
        Assert.Null(state.VerifiedTarget(12345, "chrome.exe", TimeSpan.FromSeconds(3)));
        Assert.Null(state.VerifiedPage(12345, "chrome.exe", TimeSpan.FromSeconds(3)));
        state.Apply(signal with { Page = "drawing" }, TimeSpan.FromSeconds(4));
        Assert.Equal(("https://cad.onshape.com", "drawing"),
            state.VerifiedTarget(12345, "chrome.exe", TimeSpan.FromSeconds(4)));
        Assert.Equal("drawing", state.VerifiedPage(12345, "chrome.exe",
            TimeSpan.FromSeconds(4)));
        Assert.Null(state.VerifiedPage(12345, "chrome.exe", TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void KeyboardMotionRequiresConfirmedSaved3dPageAndFreshFocusBoolean()
    {
        const string json =
            """{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":12345,"browserWindowId":7,"browser":"chrome.exe","page":"part-studio","keyboardReady":true}""";
        Assert.True(BrowserTabSignal.TryParse(json, out var signal));
        var state = new BrowserTabSignalState();
        state.Apply(signal, TimeSpan.FromSeconds(1));
        Assert.Null(state.VerifiedKeyboardTarget(12345, "chrome.exe", TimeSpan.FromSeconds(1)));
        state.Apply(signal, TimeSpan.FromSeconds(2));
        Assert.Equal(("https://cad.onshape.com", "part-studio"),
            state.VerifiedKeyboardTarget(12345, "chrome.exe", TimeSpan.FromSeconds(2),
                TimeSpan.FromSeconds(2)));
        Assert.Null(state.VerifiedKeyboardTarget(12345, "msedge.exe", TimeSpan.FromSeconds(2)));
        Assert.Null(state.VerifiedKeyboardTarget(12345, "chrome.exe", TimeSpan.FromSeconds(4.1),
            TimeSpan.FromSeconds(2)));

        state.Apply(signal with { KeyboardReady = false }, TimeSpan.FromSeconds(3));
        Assert.Equal(("https://cad.onshape.com", "part-studio"),
            state.VerifiedTarget(12345, "chrome.exe", TimeSpan.FromSeconds(3)));
        Assert.Null(state.VerifiedKeyboardTarget(12345, "chrome.exe", TimeSpan.FromSeconds(3)));
        state.Apply(signal with { Active = false, Origin = null, Page = null,
            KeyboardReady = false }, TimeSpan.FromSeconds(4));
        Assert.Null(state.VerifiedKeyboardTarget(12345, "chrome.exe", TimeSpan.FromSeconds(4)));
    }

    [Theory]
    [InlineData("""{"version":1,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":123,"browserWindowId":7,"browser":"chrome.exe"}""")]
    [InlineData("""{"version":2,"active":true,"origin":"http://cad.onshape.com","foregroundWindow":123,"browserWindowId":7,"browser":"chrome.exe"}""")]
    [InlineData("""{"version":2,"active":true,"origin":"https://cad.onshape.com.evil.test","foregroundWindow":123,"browserWindowId":7,"browser":"chrome.exe"}""")]
    [InlineData("""{"version":2,"active":true,"origin":"https://cad.onshape.com/path","foregroundWindow":123,"browserWindowId":7,"browser":"chrome.exe"}""")]
    [InlineData("""{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":0,"browserWindowId":7,"browser":"chrome.exe"}""")]
    [InlineData("""{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":123,"browserWindowId":0,"browser":"chrome.exe"}""")]
    [InlineData("""{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":123,"browserWindowId":7,"browser":"notepad.exe"}""")]
    [InlineData("""{"version":2,"active":true,"foregroundWindow":123,"browserWindowId":7,"browser":"chrome.exe"}""")]
    [InlineData("not json")]
    [InlineData("""{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":123,"browserWindowId":7,"browser":"chrome.exe","page":"injected"}""")]
    [InlineData("""{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":123,"browserWindowId":7,"browser":"chrome.exe","documentId":"secret"}""")]
    [InlineData("""{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":123,"browserWindowId":7,"browser":"chrome.exe","keyboardReady":true}""")]
    [InlineData("""{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":123,"browserWindowId":7,"browser":"chrome.exe","page":"drawing","keyboardReady":true}""")]
    [InlineData("""{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":123,"browserWindowId":7,"browser":"chrome.exe","page":"assembly","keyboardReady":"true"}""")]
    public void RejectsInvalidOrSpoofedSiteSignals(string message)
    {
        Assert.False(BrowserTabSignal.TryParse(message, out _));
    }
}

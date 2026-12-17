using OpenSPMouse.App;

namespace OpenSPMouse.Tests.Launch;

public sealed class WindowsStartupRegistrationTests
{
    [Fact]
    public void RegistersQuotedPerUserCommandAndRemovesItWhenDisabled()
    {
        var store = new FakeRunStore();
        var registration = new WindowsStartupRegistration(store);
        const string executable = @"C:\Program Files\OpenSPMouse\OpenSPMouse.App.exe";

        registration.SetEnabled(true, executable);
        Assert.Equal("\"" + executable + "\"", store.Value);
        Assert.True(registration.IsEnabledFor(executable));
        Assert.Equal(1, store.WriteCount);

        registration.SetEnabled(true, executable);
        Assert.Equal(1, store.WriteCount);

        registration.SetEnabled(false, executable);
        Assert.Null(store.Value);
        Assert.False(registration.IsEnabledFor(executable));
        Assert.Equal(1, store.DeleteCount);
    }

    [Fact]
    public void UpdatesStalePathAfterAppMoves()
    {
        var store = new FakeRunStore { Value = @"""C:\Old\OpenSPMouse.App.exe""" };
        var registration = new WindowsStartupRegistration(store);

        registration.SetEnabled(true, @"C:\New Folder\OpenSPMouse.App.exe");

        Assert.Equal(@"""C:\New Folder\OpenSPMouse.App.exe""", store.Value);
    }

    [Theory]
    [InlineData("OpenSPMouse.App.exe")]
    [InlineData("C:\\app\\bad\"name.exe")]
    [InlineData(@"C:\Tools\other.exe")]
    [InlineData("")]
    public void RejectsUnsafeStartupCommandPaths(string path)
    {
        Assert.Throws<ArgumentException>(() => WindowsStartupRegistration.CommandFor(path));
    }

    [Fact]
    public void RejectsStartupCommandThatExceedsWindowsLimit()
    {
        var path = @"C:\" + new string('a', 245) + @"\OpenSPMouse.App.exe";
        Assert.Throws<ArgumentException>(() => WindowsStartupRegistration.CommandFor(path));
    }

    private sealed class FakeRunStore : IStartupRunValueStore
    {
        public string? Value { get; set; }
        public int WriteCount { get; private set; }
        public int DeleteCount { get; private set; }
        public string? Read() => Value;
        public void Write(string command) { Value = command; WriteCount++; }
        public void Delete() { Value = null; DeleteCount++; }
    }
}

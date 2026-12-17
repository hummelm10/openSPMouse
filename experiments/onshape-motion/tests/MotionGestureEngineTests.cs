using OpenSPMouse.Core;
using OpenSPMouse.OnshapeMotion;

namespace OpenSPMouse.OnshapeMotion.Tests;

public sealed class MotionGestureEngineTests
{
    [Fact]
    public void UnverifiedTabCannotStartDragEvenAfterFocusReturnsUntilCapRest()
    {
        var sink = new FakeSink();
        var engine = NewEngine(sink);
        engine.UpdateMotion(new MotionFrame(0, 0, 0, 0, 0, 0.8), Ms(0));
        engine.Tick(Ms(0), false, true);
        Assert.Equal(MotionGateState.TargetUnverified, engine.GateState);
        engine.Tick(Ms(16), true, true);
        Assert.Equal(MotionGateState.WaitingForRest, engine.GateState);
        Assert.Empty(sink.Events);
        Assert.True(engine.RequiresRest);

        engine.UpdateMotion(MotionFrame.Zero, Ms(20));
        engine.Tick(Ms(20), true, true);
        engine.UpdateMotion(new MotionFrame(0, 0, 0, 0, 0, 0.8), Ms(25));
        engine.Tick(Ms(25), true, true);
        engine.Tick(Ms(41), true, true);
        Assert.Contains(sink.Events, item => item.StartsWith("begin Rotate"));
        Assert.Contains(sink.Events, item => item.StartsWith("move "));
    }

    [Fact]
    public void PointerInterruptionReleasesDragAndBlocksUntilRest()
    {
        var sink = new FakeSink();
        var engine = NewEngine(sink);
        engine.UpdateMotion(new MotionFrame(0.8, 0, 0, 0, 0, 0), Ms(0));
        engine.Tick(Ms(0), true, true);
        engine.Tick(Ms(16), true, true);
        Assert.Equal(DragKind.Pan, engine.Drag);
        Assert.Contains("begin Pan Middle", sink.Events);

        engine.Tick(Ms(32), true, false);
        Assert.Equal(MotionGateState.PointerBlocked, engine.GateState);
        Assert.Contains("release", sink.Events);
        var count = sink.Events.Count;
        engine.Tick(Ms(48), true, true);
        Assert.Equal(count, sink.Events.Count);
        Assert.True(engine.RequiresRest);

        engine.UpdateMotion(MotionFrame.Zero, Ms(50));
        engine.Tick(Ms(50), true, true);
        Assert.False(engine.RequiresRest);
    }

    [Fact]
    public void StaleInputReleasesHeldButton()
    {
        var sink = new FakeSink();
        var engine = NewEngine(sink);
        engine.UpdateMotion(new MotionFrame(0, 0, 0, 0.8, 0, 0), Ms(0));
        engine.Tick(Ms(0), true, true);
        engine.Tick(Ms(16), true, true);
        engine.Tick(Ms(200), true, true);
        Assert.Equal(MotionGateState.StaleFrame, engine.GateState);
        Assert.Equal(DragKind.None, engine.Drag);
        Assert.Equal("release", sink.Events.Last());
    }

    [Fact]
    public void DeviceDisconnectRequiresCapRestBeforeNewDrag()
    {
        var sink = new FakeSink();
        var engine = NewEngine(sink);
        engine.UpdateMotion(new MotionFrame(0.8, 0, 0, 0, 0, 0), Ms(0));
        engine.Tick(Ms(0), true, true);
        engine.Tick(Ms(16), true, true);
        engine.SuspendUntilRest();
        Assert.True(engine.RequiresRest);
        Assert.Equal("release", sink.Events.Last());

        var count = sink.Events.Count;
        engine.UpdateMotion(new MotionFrame(0.8, 0, 0, 0, 0, 0), Ms(20));
        engine.Tick(Ms(36), true, true);
        Assert.Equal(count, sink.Events.Count);
        engine.UpdateMotion(MotionFrame.Zero, Ms(40));
        engine.Tick(Ms(40), true, true);
        Assert.False(engine.RequiresRest);
    }

    [Fact]
    public void MixedPanAndRotationUsesOnlyOneDragButStillAllowsZoom()
    {
        var sink = new FakeSink();
        var engine = NewEngine(sink);
        engine.UpdateMotion(new MotionFrame(0.8, 0.5, 0.6, 0.2, 0, 0.2), Ms(0));
        engine.Tick(Ms(0), true, true);
        engine.Tick(Ms(16), true, true);
        Assert.Equal(DragKind.Pan, engine.Drag);
        Assert.Contains("begin Pan Middle", sink.Events);
        Assert.DoesNotContain(sink.Events, item => item.StartsWith("begin Rotate"));
        Assert.Contains(sink.Events, item => item.StartsWith("wheel "));
    }

    [Fact]
    public void UnsupportedPhysicalRollDoesNotInjectInput()
    {
        var sink = new FakeSink();
        var engine = NewEngine(sink);
        engine.UpdateMotion(new MotionFrame(0, 0, 0, 0, 0.9, 0), Ms(0));
        engine.Tick(Ms(0), true, true);
        engine.Tick(Ms(16), true, true);
        Assert.Empty(sink.Events);
    }

    [Fact]
    public void InvalidFrameDoesNotInjectInput()
    {
        var sink = new FakeSink();
        var engine = NewEngine(sink);
        engine.UpdateMotion(new MotionFrame(double.NaN, 0, 0, 0, 0, 0), Ms(0));
        engine.Tick(Ms(0), true, true);
        engine.Tick(Ms(16), true, true);
        Assert.Empty(sink.Events);
    }

    [Fact]
    public void FailedReleaseRetainsOwnershipForRetry()
    {
        var sink = new FakeSink { FailOneRelease = true };
        var engine = NewEngine(sink);
        engine.UpdateMotion(new MotionFrame(0.8, 0, 0, 0, 0, 0), Ms(0));
        engine.Tick(Ms(0), true, true);
        engine.Tick(Ms(16), true, true);
        Assert.Throws<InvalidOperationException>(() => engine.Stop());
        engine.Stop();
        Assert.Equal("release", sink.Events.Last());
    }

    [Fact]
    public void NativeInputLayoutMatchesWindowsX64Abi()
    {
        Assert.Equal(40, Win32MouseGestureSink.InputLayout.Size);
        Assert.Equal(8, Win32MouseGestureSink.InputLayout.MouseOffset);
    }

    [Fact]
    public void UnsafeConfigurationIsRejected()
    {
        Assert.Throws<InvalidDataException>(() =>
            new MotionOptions { PanButton = MouseDragButton.Right }.Validate());
        Assert.Throws<InvalidDataException>(() =>
            new MotionOptions { WheelDetentsPerSecond = 100 }.Validate());
    }

    private static MotionGestureEngine NewEngine(FakeSink sink) =>
        new(sink, new MotionOptions());
    private static TimeSpan Ms(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private sealed class FakeSink : IMouseGestureSink
    {
        public List<string> Events { get; } = [];
        public bool FailOneRelease { get; set; }
        public void BeginDrag(DragKind kind, MouseDragButton button) =>
            Events.Add($"begin {kind} {button}");
        public void Move(int dx, int dy) => Events.Add($"move {dx}, {dy}");
        public void Wheel(int delta) => Events.Add($"wheel {delta}");
        public void ReleaseAll()
        {
            if (FailOneRelease)
            {
                FailOneRelease = false;
                throw new InvalidOperationException("transient failure");
            }
            Events.Add("release");
        }
    }
}

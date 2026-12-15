using OpenSPMouse.Core;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Input;

public sealed class ButtonGestureTrackerTests
{
    private static readonly ButtonBinding DualView = new()
    {
        Key = 3,
        ShortAction = new ButtonAction { Kind = ButtonActionKind.AppCommand, Value = "top" },
        LongAction = new ButtonAction { Kind = ButtonActionKind.AppCommand, Value = "bottom" }
    };

    [Fact]
    public void QuickPressRunsOnlyShortAction()
    {
        var tracker = new ButtonGestureTracker();
        Assert.True(tracker.PressKey(3, DualView, TimeSpan.Zero));
        Assert.True(tracker.HasPendingLong);
        Assert.Empty(tracker.Due(TimeSpan.FromMilliseconds(499)));

        Assert.True(tracker.TryRelease(3, TimeSpan.FromMilliseconds(499), out var decision));
        Assert.False(decision.WasHeld);
        Assert.False(decision.RunLongOnRelease);
        Assert.False(decision.LongAlreadySent);
        Assert.Equal("top", decision.Binding?.ShortAction.Value);
        Assert.False(tracker.HasPendingLong);
    }

    [Fact]
    public void TimerDispatchesHoldAtThresholdOnlyOnce()
    {
        var tracker = new ButtonGestureTracker();
        tracker.PressKey(3, DualView, TimeSpan.Zero);

        var due = Assert.Single(tracker.Due(TimeSpan.FromMilliseconds(500)));
        Assert.Equal(3, due.Key);
        Assert.Equal("bottom", due.Action.Value);
        Assert.Empty(tracker.Due(TimeSpan.FromMilliseconds(750)));
        Assert.False(tracker.HasPendingLong);

        Assert.True(tracker.TryRelease(3, TimeSpan.FromMilliseconds(800), out var decision));
        Assert.True(decision.WasHeld);
        Assert.True(decision.LongAlreadySent);
        Assert.False(decision.RunLongOnRelease);
    }

    [Fact]
    public void LateTimerStillDispatchesLongOnRelease()
    {
        var tracker = new ButtonGestureTracker();
        tracker.PressKey(3, DualView, TimeSpan.FromSeconds(3));

        Assert.True(tracker.TryRelease(3, TimeSpan.FromMilliseconds(3501), out var decision));
        Assert.True(decision.WasHeld);
        Assert.True(decision.RunLongOnRelease);
        Assert.False(decision.LongAlreadySent);
        Assert.Equal("bottom", decision.Binding?.LongAction.Value);
    }

    [Fact]
    public void CancelClearsHeldActionsAndIgnoresLateRelease()
    {
        var tracker = new ButtonGestureTracker();
        tracker.PressKey(3, DualView, TimeSpan.Zero);
        tracker.CancelAll();

        Assert.False(tracker.HasPendingLong);
        Assert.Empty(tracker.Due(TimeSpan.FromSeconds(1)));
        Assert.False(tracker.TryRelease(3, TimeSpan.FromSeconds(1), out _));
    }

    [Fact]
    public void DuplicateDownDoesNotRestartClockAndIndependentKeysDoNotInterfere()
    {
        var tracker = new ButtonGestureTracker();
        tracker.PressKey(3, DualView, TimeSpan.Zero);
        Assert.False(tracker.PressKey(3, DualView, TimeSpan.FromMilliseconds(400)));
        tracker.PressKey(5, DualView, TimeSpan.FromMilliseconds(300));

        Assert.Equal(3, Assert.Single(tracker.Due(TimeSpan.FromMilliseconds(500))).Key);
        Assert.True(tracker.HasPendingLong);
        Assert.Equal(5, Assert.Single(tracker.Due(TimeSpan.FromMilliseconds(800))).Key);
    }

    [Fact]
    public void UnassignedAndShortOnlyButtonsDoNotScheduleHolds()
    {
        var tracker = new ButtonGestureTracker();
        var shortOnly = new ButtonBinding
        {
            ShortAction = new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = "Esc" }
        };
        tracker.PressKey(1, null, TimeSpan.Zero);
        tracker.PressKey(2, shortOnly, TimeSpan.Zero);
        Assert.False(tracker.HasPendingLong);
        Assert.Empty(tracker.Due(TimeSpan.FromSeconds(1)));

        Assert.True(tracker.TryRelease(2, TimeSpan.FromSeconds(1), out var decision));
        Assert.True(decision.WasHeld);
        Assert.False(decision.RunLongOnRelease);
        Assert.Equal("Esc", decision.Binding?.ShortAction.Value);
    }
}

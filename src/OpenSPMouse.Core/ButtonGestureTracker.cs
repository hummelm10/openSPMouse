using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Core;

/// <summary>Tracks press/hold decisions using a caller supplied monotonic clock.</summary>
public sealed class ButtonGestureTracker
{
    public static readonly TimeSpan HoldThreshold = TimeSpan.FromMilliseconds(500);

    private readonly Dictionary<int, Press> _presses = [];

    public bool HasPendingLong => _presses.Values.Any(press =>
        press.Binding is not null && press.Binding.LongAction.Kind != ButtonActionKind.None && !press.LongFired);

    public bool PressKey(int key, ButtonBinding? binding, TimeSpan now)
    {
        if (_presses.ContainsKey(key)) return false;
        _presses.Add(key, new Press(now, binding));
        return true;
    }

    /// <summary>Returns newly due long actions and marks them sent before callers dispatch.</summary>
    public IReadOnlyList<ButtonHoldDue> Due(TimeSpan now)
    {
        var due = new List<ButtonHoldDue>();
        foreach (var key in _presses.Keys.ToArray())
        {
            var press = _presses[key];
            if (press.LongFired || press.Binding?.LongAction.Kind is null or ButtonActionKind.None ||
                now - press.Started < HoldThreshold)
                continue;
            press.LongFired = true;
            due.Add(new ButtonHoldDue(key, press.Binding!.LongAction));
        }
        return due;
    }

    public bool TryRelease(int key, TimeSpan now, out ButtonReleaseDecision decision)
    {
        if (!_presses.Remove(key, out var press))
        {
            decision = default;
            return false;
        }
        var held = now - press.Started >= HoldThreshold;
        var hasLong = press.Binding is not null && press.Binding.LongAction.Kind != ButtonActionKind.None;
        decision = new ButtonReleaseDecision(press.Binding, held, press.LongFired,
            hasLong && held && !press.LongFired);
        return true;
    }

    public void CancelAll() => _presses.Clear();

    private sealed class Press(TimeSpan started, ButtonBinding? binding)
    {
        public TimeSpan Started { get; } = started;
        public ButtonBinding? Binding { get; } = binding;
        public bool LongFired { get; set; }
    }
}

public readonly record struct ButtonHoldDue(int Key, ButtonAction Action);

public readonly record struct ButtonReleaseDecision(
    ButtonBinding? Binding, bool WasHeld, bool LongAlreadySent, bool RunLongOnRelease);

using OpenSPMouse.Core;

namespace OpenSPMouse.App.Integrations;

/// <summary>
/// Chooses bounded, pointer-free Onshape keyboard steps from one cap axis at a
/// time. Every step is a complete key chord; no key is held between updates.
/// This cannot supply roll or simultaneous six-axis motion.
/// </summary>
internal sealed class OnshapeKeyboardMotion
{
    private const double Activation = 0.18;
    private TimeSpan _nextPulse;

    internal string? NextChord(MotionFrame frame, bool allowed, TimeSpan now)
    {
        if (!allowed)
        {
            _nextPulse = now;
            return null;
        }

        var axis = PickAxis(frame);
        if (axis is null)
        {
            _nextPulse = now;
            return null;
        }
        if (now < _nextPulse) return null;
        var (value, negative, positive) = axis.Value;
        var strength = Math.Clamp(Math.Abs(value), Activation, 1);
        _nextPulse = now + TimeSpan.FromMilliseconds(220 - 140 * strength);
        return value < 0 ? negative : positive;
    }

    /// <summary>Raw device basis: X right, Y toward user, Z down.</summary>
    private static (double Value, string Negative, string Positive)? PickAxis(MotionFrame frame)
    {
        var best = (Value: frame.Tx, Negative: "Ctrl+Shift+Left",
            Positive: "Ctrl+Shift+Right");
        if (Math.Abs(frame.Tz) > Math.Abs(best.Value))
            best = (-frame.Tz, "Ctrl+Shift+Down", "Ctrl+Shift+Up");
        if (Math.Abs(frame.Ty) > Math.Abs(best.Value))
            best = (frame.Ty, "Z", "Shift+Z");
        if (Math.Abs(frame.Rx) > Math.Abs(best.Value))
            best = (frame.Rx, "Ctrl+Down", "Ctrl+Up");
        if (Math.Abs(frame.Rz) > Math.Abs(best.Value))
            best = (-frame.Rz, "Ctrl+Left", "Ctrl+Right");
        return Math.Abs(best.Value) < Activation ? null : best;
    }
}

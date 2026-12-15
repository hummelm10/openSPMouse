using System.Buffers.Binary;
using OpenSPMouse.Core;

namespace OpenSPMouse.App.Hardware;

/// <summary>Decodes the SpacePilot Pro's HID input reports without owning a device handle.</summary>
public sealed class SpacePilotProReportParser
{
    // The SpacePilot Pro reports signed displacements around zero. This scale is
    // deliberately isolated so real-device calibration can refine it.
    public const double DefaultFullScale = 350.0;

    private readonly double _fullScale;
    private MotionFrame _motion;
    private ulong _buttons;

    public SpacePilotProReportParser(double fullScale = DefaultFullScale)
    {
        if (!double.IsFinite(fullScale) || fullScale <= 0)
            throw new ArgumentOutOfRangeException(nameof(fullScale));
        _fullScale = fullScale;
    }

    public MotionFrame CurrentMotion => _motion;
    public ulong CurrentButtons => _buttons;

    /// <returns>True when the report changed motion; button changes are returned separately.</returns>
    public bool Apply(ReadOnlySpan<byte> report, List<ButtonEvent> buttonChanges)
    {
        ArgumentNullException.ThrowIfNull(buttonChanges);
        buttonChanges.Clear();
        if (report.IsEmpty)
            return false;

        if (report[0] is 1 or 2)
        {
            if (report.Length < 7)
                return false;
            double a = Normalize(BinaryPrimitives.ReadInt16LittleEndian(report.Slice(1, 2)));
            double b = Normalize(BinaryPrimitives.ReadInt16LittleEndian(report.Slice(3, 2)));
            double c = Normalize(BinaryPrimitives.ReadInt16LittleEndian(report.Slice(5, 2)));
            MotionFrame next = report[0] == 1
                ? _motion with { Tx = a, Ty = b, Tz = c }
                : _motion with { Rx = a, Ry = b, Rz = c };
            if (next == _motion)
                return false;
            _motion = next;
            return true;
        }

        if (report[0] == 3 && report.Length > 1)
        {
            ulong next = 0;
            int bytes = Math.Min(report.Length - 1, sizeof(ulong));
            for (int i = 0; i < bytes; i++)
                next |= (ulong)report[i + 1] << (i * 8);
            ulong changed = next ^ _buttons;
            for (int key = 1; key <= sizeof(ulong) * 8; key++)
            {
                ulong bit = 1UL << (key - 1);
                if ((changed & bit) != 0)
                    buttonChanges.Add(new ButtonEvent(key, (next & bit) != 0));
            }
            _buttons = next;
        }

        return false;
    }

    public IReadOnlyList<ButtonEvent> Reset()
    {
        var releases = new List<ButtonEvent>();
        for (int key = 1; key <= sizeof(ulong) * 8; key++)
        {
            if ((_buttons & (1UL << (key - 1))) != 0)
                releases.Add(new ButtonEvent(key, false));
        }
        _buttons = 0;
        _motion = MotionFrame.Zero;
        return releases;
    }

    public void ClearMotion() => _motion = MotionFrame.Zero;

    private double Normalize(short raw) => Math.Clamp(raw / _fullScale, -1.0, 1.0);
}

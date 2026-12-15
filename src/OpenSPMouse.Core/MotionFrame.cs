namespace OpenSPMouse.Core;

/// <summary>Six normalized translation and rotation axes in the range -1 to 1.</summary>
public readonly record struct MotionFrame(
    double Tx, double Ty, double Tz,
    double Rx, double Ry, double Rz)
{
    public static readonly MotionFrame Zero = new(0, 0, 0, 0, 0, 0);

    public bool IsZero => Tx == 0 && Ty == 0 && Tz == 0 && Rx == 0 && Ry == 0 && Rz == 0;
}


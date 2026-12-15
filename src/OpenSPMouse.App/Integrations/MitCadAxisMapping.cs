using OpenSPMouse.Core;

namespace OpenSPMouse.App.Integrations;

/// <summary>Maps the raw 3Dconnexion cap basis into MitCad's viewport basis.</summary>
internal static class MitCadAxisMapping
{
    // Raw: X right, Y toward the user, Z down. MitCad: X right, Y up, Z toward.
    // This is a proper quarter-turn around X, so rotations use the same basis.
    public static double[] ToViewAxes(MotionFrame frame) =>
        [frame.Tx, -frame.Tz, frame.Ty, frame.Rx, -frame.Rz, frame.Ry];
}

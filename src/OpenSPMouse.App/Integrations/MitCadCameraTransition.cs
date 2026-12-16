using System.Numerics;

namespace OpenSPMouse.App.Integrations;

/// <summary>The four camera values accepted by MitCad's streamed ui_camera poses.</summary>
internal sealed record MitCadCameraPose(double[] Eye, double[] Target, double[] Up,
    double Height);

/// <summary>
/// Interpolate a view change without moving the model or altering its selection.
/// Directions use a shortest-path quaternion turn; zoom uses a ratio so a large
/// fit change does not spend most of its time at one end of the transition.
/// </summary>
internal static class MitCadCameraTransition
{
    internal static MitCadCameraPose Sample(MitCadCameraPose from,
        MitCadCameraPose to, double progress)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (!double.IsFinite(progress)) throw new ArgumentOutOfRangeException(nameof(progress));

        var start = Frame.From(from);
        var end = Frame.From(to);
        if (progress <= 0) return Copy(from);
        if (progress >= 1) return Copy(to);

        var eased = progress * progress * (3 - 2 * progress);
        var rotation = Quaternion.Normalize(Quaternion.Slerp(start.Rotation,
            end.Rotation, (float)eased));
        var outward = Unit(Vector3.Transform(Vector3.UnitZ, rotation));
        var up = Unit(Vector3.Transform(Vector3.UnitY, rotation));
        var target = Mix(start.Target, end.Target, eased);
        var distance = RatioMix(start.Distance, end.Distance, eased);
        return new MitCadCameraPose((target + outward * distance).ToArray(),
            target.ToArray(), up.ToArray(), RatioMix(from.Height, to.Height, eased));
    }

    private static MitCadCameraPose Copy(MitCadCameraPose pose) =>
        new((double[])pose.Eye.Clone(), (double[])pose.Target.Clone(),
            (double[])pose.Up.Clone(), pose.Height);

    private static double RatioMix(double from, double to, double fraction) =>
        Math.Exp(Math.Log(from) + (Math.Log(to) - Math.Log(from)) * fraction);

    private static Vec3 Mix(Vec3 from, Vec3 to, double fraction) =>
        from * (1 - fraction) + to * fraction;

    private static Vec3 Unit(Vector3 vector)
    {
        var result = new Vec3(vector.X, vector.Y, vector.Z);
        return result.Normalized();
    }

    private readonly record struct Frame(Vec3 Target, double Distance,
        Quaternion Rotation)
    {
        internal static Frame From(MitCadCameraPose pose)
        {
            var eye = Vec3.Read(pose.Eye);
            var target = Vec3.Read(pose.Target);
            var up = Vec3.Read(pose.Up);
            if (!double.IsFinite(pose.Height) || pose.Height <= 0)
                throw new ArgumentException("Camera height must be finite and positive.");
            var away = eye - target;
            var distance = away.Length;
            if (distance < 1e-9)
                throw new ArgumentException("Camera eye and target must be distinct.");
            var outward = away / distance;
            var projectedUp = up - outward * Vec3.Dot(up, outward);
            if (projectedUp.Length < 1e-9)
                throw new ArgumentException("Camera up vector cannot be parallel to the view.");
            var upright = projectedUp.Normalized();
            var right = Vec3.Cross(upright, outward).Normalized();

            // System.Numerics uses row vectors: the three basis rows map the
            // canonical camera axes to the world-space right, up, and outward.
            var matrix = new Matrix4x4(
                (float)right.X, (float)right.Y, (float)right.Z, 0,
                (float)upright.X, (float)upright.Y, (float)upright.Z, 0,
                (float)outward.X, (float)outward.Y, (float)outward.Z, 0,
                0, 0, 0, 1);
            return new Frame(target, distance,
                Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(matrix)));
        }
    }

    private readonly record struct Vec3(double X, double Y, double Z)
    {
        internal static Vec3 Read(double[]? values)
        {
            if (values is null || values.Length != 3 || values.Any(value => !double.IsFinite(value)))
                throw new ArgumentException("Camera vectors need three finite values.");
            return new Vec3(values[0], values[1], values[2]);
        }

        internal double[] ToArray() => [X, Y, Z];
        internal double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        internal Vec3 Normalized()
        {
            var length = Length;
            if (!double.IsFinite(length) || length < 1e-9)
                throw new ArgumentException("Camera vector is degenerate.");
            return this / length;
        }

        internal static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        internal static Vec3 Cross(Vec3 a, Vec3 b) =>
            new(a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
        public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator *(Vec3 a, double factor) =>
            new(a.X * factor, a.Y * factor, a.Z * factor);
        public static Vec3 operator /(Vec3 a, double divisor) =>
            new(a.X / divisor, a.Y / divisor, a.Z / divisor);
    }
}

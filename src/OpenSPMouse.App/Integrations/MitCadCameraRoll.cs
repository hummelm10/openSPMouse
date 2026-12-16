namespace OpenSPMouse.App.Integrations;

/// <summary>Quarter-turn the camera about its view direction without moving its eye or target.</summary>
internal static class MitCadCameraRoll
{
    public static double[] RotateUp(double[] eye, double[] target, double[] up,
        bool clockwise)
    {
        Validate(eye);
        Validate(target);
        Validate(up);
        var outward = Normalize(Subtract(eye, target));
        var upright = Subtract(up, Scale(outward, Dot(up, outward)));
        if (Length(upright) < 1e-9)
        {
            var reference = Math.Abs(outward[2]) < 0.9
                ? new[] { 0d, 0d, 1d } : new[] { 0d, 1d, 0d };
            upright = Subtract(reference, Scale(outward, Dot(reference, outward)));
        }
        upright = Normalize(upright);
        return clockwise ? Normalize(Cross(outward, upright))
            : Normalize(Cross(upright, outward));
    }

    private static void Validate(double[] values)
    {
        if (values.Length != 3 || values.Any(value => !double.IsFinite(value)))
            throw new ArgumentException("Camera vectors must contain three finite values.");
    }

    private static double[] Subtract(double[] left, double[] right) =>
        [left[0] - right[0], left[1] - right[1], left[2] - right[2]];

    private static double[] Scale(double[] vector, double factor) =>
        [vector[0] * factor, vector[1] * factor, vector[2] * factor];

    private static double Dot(double[] left, double[] right) =>
        left[0] * right[0] + left[1] * right[1] + left[2] * right[2];

    private static double[] Cross(double[] left, double[] right) =>
        [left[1] * right[2] - left[2] * right[1],
         left[2] * right[0] - left[0] * right[2],
         left[0] * right[1] - left[1] * right[0]];

    private static double Length(double[] vector) => Math.Sqrt(Dot(vector, vector));

    private static double[] Normalize(double[] vector)
    {
        var length = Length(vector);
        if (length < 1e-9) throw new InvalidOperationException("The camera view is degenerate.");
        return Scale(vector, 1 / length);
    }
}

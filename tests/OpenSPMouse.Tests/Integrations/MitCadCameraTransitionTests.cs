using OpenSPMouse.App.Integrations;

namespace OpenSPMouse.Tests.Integrations;

public sealed class MitCadCameraTransitionTests
{
    private static readonly MitCadCameraPose Start =
        new([0, 0, 10], [0, 0, 0], [0, 1, 0], 10);
    private static readonly MitCadCameraPose End =
        new([12, 4, 6], [2, 4, 6], [0, 1, 0], 40);

    [Fact]
    public void EndpointsAreExactAndDoNotShareMutableVectors()
    {
        var first = MitCadCameraTransition.Sample(Start, End, 0);
        var last = MitCadCameraTransition.Sample(Start, End, 1);
        Assert.Equal(Start.Eye, first.Eye);
        Assert.Equal(Start.Target, first.Target);
        Assert.Equal(Start.Up, first.Up);
        Assert.Equal(Start.Height, first.Height);
        Assert.Equal(End.Eye, last.Eye);
        Assert.Equal(End.Target, last.Target);
        Assert.Equal(End.Up, last.Up);
        Assert.Equal(End.Height, last.Height);
        Assert.NotSame(Start.Eye, first.Eye);
        Assert.NotSame(End.Up, last.Up);
    }

    [Fact]
    public void MidpointTurnsAndFitsSmoothlyWhileKeepingTargetAndUpValid()
    {
        var middle = MitCadCameraTransition.Sample(Start, End, 0.5);
        AssertVector([1, 2, 3], middle.Target);
        Assert.Equal(20, middle.Height, 8);
        Assert.Equal(10, Length(Subtract(middle.Eye, middle.Target)), 5);
        var outward = Unit(Subtract(middle.Eye, middle.Target));
        Assert.InRange(outward[0], 0.6, 0.8);
        Assert.InRange(outward[2], 0.6, 0.8);
        Assert.Equal(1, Length(middle.Up), 5);
        Assert.Equal(0, Dot(outward, middle.Up), 5);
    }

    [Fact]
    public void OpposingViewsTakeAContinuousHalfTurn()
    {
        var opposite = new MitCadCameraPose([0, 0, -10], [0, 0, 0], [0, 1, 0], 10);
        var quarter = MitCadCameraTransition.Sample(Start, opposite, 0.25);
        var half = MitCadCameraTransition.Sample(Start, opposite, 0.5);
        var threeQuarters = MitCadCameraTransition.Sample(Start, opposite, 0.75);
        foreach (var sample in new[] { quarter, half, threeQuarters })
        {
            Assert.Equal(10, Length(sample.Eye), 5);
            Assert.Equal(1, Length(sample.Up), 5);
            Assert.Equal(0, Dot(Unit(sample.Eye), sample.Up), 5);
            Assert.All(sample.Eye, value => Assert.True(double.IsFinite(value)));
        }
        Assert.InRange(Math.Abs(half.Eye[0]), 9.9, 10.1);
        Assert.InRange(Math.Abs(half.Eye[2]), 0, 0.1);
        Assert.True(Dot(Unit(quarter.Eye), Unit(half.Eye)) > 0);
        Assert.True(Dot(Unit(half.Eye), Unit(threeQuarters.Eye)) > 0);
    }

    [Fact]
    public void InvalidPoseAndProgressAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MitCadCameraTransition.Sample(Start, End, double.NaN));
        Assert.Throws<ArgumentException>(() => MitCadCameraTransition.Sample(Start,
            new MitCadCameraPose([0, 0, 0], [0, 0, 0], [0, 1, 0], 10), 0.5));
        Assert.Throws<ArgumentException>(() => MitCadCameraTransition.Sample(Start,
            new MitCadCameraPose([0, 0, 10], [0, 0, 0], [0, 0, 1], 10), 0.5));
        Assert.Throws<ArgumentException>(() => MitCadCameraTransition.Sample(Start,
            new MitCadCameraPose([0, 0, 10], [0, 0, 0], [0, 1, 0], 0), 0.5));
    }

    private static void AssertVector(double[] expected, double[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var index = 0; index < expected.Length; index++)
            Assert.Equal(expected[index], actual[index], 5);
    }

    private static double[] Subtract(double[] left, double[] right) =>
        [left[0] - right[0], left[1] - right[1], left[2] - right[2]];

    private static double Dot(double[] left, double[] right) =>
        left[0] * right[0] + left[1] * right[1] + left[2] * right[2];

    private static double Length(double[] values) => Math.Sqrt(Dot(values, values));

    private static double[] Unit(double[] values)
    {
        var length = Length(values);
        return values.Select(value => value / length).ToArray();
    }
}

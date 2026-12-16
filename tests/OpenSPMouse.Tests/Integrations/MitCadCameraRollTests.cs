using OpenSPMouse.App.Integrations;

namespace OpenSPMouse.Tests.Integrations;

public sealed class MitCadCameraRollTests
{
    [Fact]
    public void ClockwiseAndCounterclockwiseAreOppositeQuarterTurns()
    {
        double[] eye = [0, 0, 10];
        double[] target = [0, 0, 0];
        double[] up = [0, 1, 0];

        var clockwise = MitCadCameraRoll.RotateUp(eye, target, up, true);
        var counterclockwise = MitCadCameraRoll.RotateUp(eye, target, up, false);
        AssertVector([-1, 0, 0], clockwise);
        AssertVector([1, 0, 0], counterclockwise);
        AssertVector(up, MitCadCameraRoll.RotateUp(eye, target, clockwise, false));
        AssertVector(up, MitCadCameraRoll.RotateUp(eye, target, counterclockwise, true));
    }

    [Fact]
    public void ObliqueViewKeepsUpPerpendicularAndUnitLength()
    {
        double[] eye = [6, 8, 13];
        double[] target = [2, 3, 1];
        double[] up = [0.2, 0.9, 0.4];

        var next = MitCadCameraRoll.RotateUp(eye, target, up, true);
        var outward = new[] { eye[0] - target[0], eye[1] - target[1], eye[2] - target[2] };
        Assert.Equal(1, Math.Sqrt(next.Sum(component => component * component)), 8);
        Assert.Equal(0, next.Zip(outward).Sum(pair => pair.First * pair.Second), 8);
    }

    [Fact]
    public void DegenerateCameraIsRejected()
    {
        Assert.Throws<InvalidOperationException>(() => MitCadCameraRoll.RotateUp(
            [1, 2, 3], [1, 2, 3], [0, 1, 0], true));
    }

    private static void AssertVector(double[] expected, double[] actual)
    {
        for (var index = 0; index < 3; index++)
            Assert.Equal(expected[index], actual[index], 8);
    }
}

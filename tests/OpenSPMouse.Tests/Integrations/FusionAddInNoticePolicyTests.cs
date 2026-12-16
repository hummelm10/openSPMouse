using OpenSPMouse.App.Integrations;

namespace OpenSPMouse.Tests.Integrations;

public sealed class FusionAddInNoticePolicyTests
{
    [Fact]
    public void ReportsFileProblemsEvenWhenFusionIsClosedButConnectionRequiresRunningFusion()
    {
        var cases = new (FusionAddInPresence Presence, bool Running, FusionAddInNoticeState Expected)[]
        {
            (FusionAddInPresence.NotFoundInDefaultLocations, false, FusionAddInNoticeState.Missing),
            (FusionAddInPresence.NotFoundInDefaultLocations, true, FusionAddInNoticeState.Missing),
            (FusionAddInPresence.IncompleteInDefaultLocation, false, FusionAddInNoticeState.Incomplete),
            (FusionAddInPresence.IncompleteInDefaultLocation, true, FusionAddInNoticeState.Incomplete),
            (FusionAddInPresence.CompleteInDefaultLocation, false, FusionAddInNoticeState.None),
            (FusionAddInPresence.CompleteInDefaultLocation, true, FusionAddInNoticeState.Disconnected)
        };

        foreach (var (presence, fusionRunning, expected) in cases)
            Assert.Equal(expected, FusionAddInNoticePolicy.Evaluate(true, presence, fusionRunning,
                addInConnected: false));
    }

    [Fact]
    public void ConnectedAddInSuppressesWarningEvenWhenLoadedFromCustomLocation()
    {
        Assert.Equal(FusionAddInNoticeState.None,
            FusionAddInNoticePolicy.Evaluate(true, FusionAddInPresence.NotFoundInDefaultLocations,
                fusionRunning: true, addInConnected: true));
    }

    [Fact]
    public void OtherProfilesDoNotShowFusionWarning()
    {
        Assert.Equal(FusionAddInNoticeState.None,
            FusionAddInNoticePolicy.Evaluate(false, FusionAddInPresence.NotFoundInDefaultLocations,
                fusionRunning: true, addInConnected: false));
    }
}

namespace OpenSPMouse.App.Integrations;

internal enum FusionAddInNoticeState
{
    None,
    Missing,
    Incomplete,
    Disconnected
}

internal static class FusionAddInNoticePolicy
{
    internal static FusionAddInNoticeState Evaluate(bool fusionProfileRelevant,
        FusionAddInPresence presence, bool fusionRunning, bool addInConnected)
    {
        if (!fusionProfileRelevant || addInConnected) return FusionAddInNoticeState.None;

        return presence switch
        {
            FusionAddInPresence.NotFoundInDefaultLocations => FusionAddInNoticeState.Missing,
            FusionAddInPresence.IncompleteInDefaultLocation => FusionAddInNoticeState.Incomplete,
            FusionAddInPresence.CompleteInDefaultLocation when fusionRunning =>
                FusionAddInNoticeState.Disconnected,
            _ => FusionAddInNoticeState.None
        };
    }
}

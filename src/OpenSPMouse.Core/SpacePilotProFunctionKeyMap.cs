using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Core;

/// <summary>
/// The five numbered keys report 13–17 for their first action and 18–22 for
/// their second action. The latter reports are dedicated HID keys, not a held
/// 13–17 bit. A physical capture confirmed key 2 as 14/19.
/// </summary>
public static class SpacePilotProFunctionKeyMap
{
    public static bool TryGetPhysicalKeyForHold(int reportedKey, out int physicalKey)
    {
        if (reportedKey is >= 18 and <= 22)
        {
            physicalKey = reportedKey - 5;
            return true;
        }
        physicalKey = 0;
        return false;
    }

    /// <summary>Resolve a second-action report against the physical key's held mapping.</summary>
    public static ButtonAction? ResolveHoldAction(ProfileDocument document,
        ProfileDefinition profile, int reportedKey, string? contextId)
    {
        if (!TryGetPhysicalKeyForHold(reportedKey, out var physicalKey)) return null;
        var held = document.ResolveButton(profile, physicalKey, contextId)?.LongAction;
        if (held is { Kind: not ButtonActionKind.None }) return held;

        // Profiles created before this mapping was documented may have an
        // independent binding for the raw 18–22 ID. Keep that user action.
        var legacy = document.ResolveButton(profile, reportedKey, contextId)?.ShortAction;
        return legacy is { Kind: not ButtonActionKind.None } ? legacy : null;
    }
}

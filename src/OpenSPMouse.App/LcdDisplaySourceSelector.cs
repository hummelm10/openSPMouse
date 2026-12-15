using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.App;

internal readonly record struct LcdDisplaySource(ProfileDefinition Profile, string ContextId, bool IsEditorPreview);

/// <summary>Chooses one page for both the preview image and the physical LCD.</summary>
internal static class LcdDisplaySourceSelector
{
    internal static LcdDisplaySource Select(bool editorForeground, ProfileDefinition? selectedProfile,
        string? selectedContext, ProfileDefinition activeProfile, string? activeContext) =>
        editorForeground && selectedProfile is not null
            ? new LcdDisplaySource(selectedProfile, selectedContext ?? string.Empty, true)
            : new LcdDisplaySource(activeProfile, activeContext ?? string.Empty, false);
}

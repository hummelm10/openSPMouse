using System.IO;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.App;

/// <summary>
/// Human-readable choices for the mapping editor. The Kind/Value fields remain the
/// source of truth, so custom integrations can use commands not listed here.
/// </summary>
internal static class ActionPresetCatalog
{
    internal sealed record Preset(string Label, ButtonActionKind Kind, string Value = "",
        string? SuggestedLabel = null, string? SuggestedIcon = null, bool IsCustom = false);

    internal static readonly Preset Custom = new("Custom / current mapping (edit below)", ButtonActionKind.None, IsCustom: true);

    // Keep these names and slugs aligned with Assets/ButtonIcons/fusion-tools.tsv.
    // The private Fusion add-in maps tool:<slug> to a verified toolbar command.
    private const string FusionToolEntries = """
        create-sketch|Create Sketch
        extrude|Extrude
        revolve|Revolve
        fillet|Fillet
        hole|Hole
        surface-extrude|Surface Extrude
        surface-revolve|Surface Revolve
        surface-sweep|Surface Sweep
        surface-loft|Surface Loft
        surface-patch|Patch
        insert-mesh|Insert Mesh
        mesh-repair|Repair Mesh
        mesh-remesh|Remesh
        mesh-reduce|Reduce Mesh
        mesh-plane-cut|Plane Cut
        form-box|Form Box
        form-plane|Form Plane
        form-cylinder|Form Cylinder
        edit-form|Edit Form
        form-insert-edge|Insert Edge
        sheet-flange|Flange
        sheet-hem|Hem
        sheet-loft|Lofted Flange
        sheet-fold|Fold
        rib|Rib
        web|Web
        shell|Shell
        draft|Draft
        insert-component|Insert Component
        joint|Joint
        as-built-joint|As-Built Joint
        rigid-group|Rigid Group
        motion-study|Motion Study
        move|Move/Copy
        measure|Measure
        bill-of-materials|Bill of Materials
        print-3d|3D Print
        manage-materials|Manage Materials
        compute-all|Compute All
        interference|Interference
        create-pcb|Create PCB
        pcb-profile|PCB Profile
        edit-eagle-profile|Edit EAGLE Profile
        move-pcb-components|Move Components
        pcb-status|PCB Status
        pcb3d-edit-outline|Edit Board Outline
        pcb3d-define-board|Define Board
        pcb3d-create-sketch|Create PCB Sketch
        pcb3d-hole|PCB Hole
        pcb3d-move-component|Move Component
        pcb3d-flip-component|Flip Component
        pcb3d-link-2d|Link to 2D PCB
        pcb3d-settings|3D PCB Settings
        package-generator|Package Generator
        press-pull|Press Pull
        """;

    private static readonly Preset[] FusionToolPresets = FusionToolEntries
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(entry => entry.Split('|', 2))
        .Select(parts => new Preset("Fusion · Other tool · " + parts[1], ButtonActionKind.AppCommand,
            "tool:" + parts[0], parts[1], "builtin:fusion-tool-" + parts[0]))
        .ToArray();

    internal static IReadOnlyList<Preset> ForProfile(ProfileDefinition profile, string? contextId)
    {
        var presets = new List<Preset>
        {
            Custom,
            new("No action", ButtonActionKind.None, SuggestedLabel: ""),
            new("Settings · Open OpenSPMouse", ButtonActionKind.OpenSettings),
            new("Device · Toggle pan and zoom", ButtonActionKind.ToggleTranslation),
            new("Device · Toggle rotation", ButtonActionKind.ToggleRotation),
            new("Device · Toggle dominant axis", ButtonActionKind.ToggleDominant),
            new("Device · Increase sensitivity", ButtonActionKind.IncreaseSensitivity),
            new("Device · Decrease sensitivity", ButtonActionKind.DecreaseSensitivity),
            new("Mouse · Left click", ButtonActionKind.MouseLeftClick,
                SuggestedLabel: "Left click", SuggestedIcon: "builtin:generic-mouse-left"),
            new("Mouse · Right click", ButtonActionKind.MouseRightClick,
                SuggestedLabel: "Right click", SuggestedIcon: "builtin:generic-mouse-right"),
            new("Mouse · Middle click", ButtonActionKind.MouseMiddleClick,
                SuggestedLabel: "Middle click", SuggestedIcon: "builtin:generic-mouse-middle"),
            new("Mouse · Wheel up", ButtonActionKind.WheelUp,
                SuggestedLabel: "Wheel up", SuggestedIcon: "builtin:generic-wheel-up"),
            new("Mouse · Wheel down", ButtonActionKind.WheelDown,
                SuggestedLabel: "Wheel down", SuggestedIcon: "builtin:generic-wheel-down"),
            new("Shortcut · Escape", ButtonActionKind.Shortcut, "Esc"),
            new("Shortcut · Undo", ButtonActionKind.Shortcut, "Ctrl+Z",
                "Undo", "builtin:generic-undo"),
            new("Shortcut · Redo", ButtonActionKind.Shortcut, "Ctrl+Y",
                "Redo", "builtin:generic-redo"),
            new("Shortcut · Save", ButtonActionKind.Shortcut, "Ctrl+S",
                "Save", "builtin:generic-save"),
            new("Shortcut · Copy", ButtonActionKind.Shortcut, "Ctrl+C",
                "Copy", "builtin:generic-copy"),
            new("Shortcut · Paste", ButtonActionKind.Shortcut, "Ctrl+V",
                "Paste", "builtin:generic-paste"),
            new("Shortcut · Cut", ButtonActionKind.Shortcut, "Ctrl+X",
                "Cut", "builtin:generic-cut"),
            new("Shortcut · Alt (hold)", ButtonActionKind.Shortcut, "Alt"),
            new("Shortcut · Shift (hold)", ButtonActionKind.Shortcut, "Shift"),
            new("Shortcut · Ctrl (hold)", ButtonActionKind.Shortcut, "Ctrl")
        };

        var executable = Path.GetFileNameWithoutExtension(profile.Executable ?? string.Empty);
        var isFusion = executable.Contains("fusion", StringComparison.OrdinalIgnoreCase);
        var isMitCad = executable.Contains("mitcad", StringComparison.OrdinalIgnoreCase);
        var isSolidCraft = executable.Contains("solidcraft", StringComparison.OrdinalIgnoreCase);
        var supportsViews = profile.IsGlobal || isFusion ||
            isSolidCraft || isMitCad;
        if (supportsViews)
        {
            presets.AddRange(
            [
                new("View · Fit model", ButtonActionKind.AppCommand, "fit", "Fit", "builtin:fusion-design-fit"),
                new("View · Isometric view", ButtonActionKind.AppCommand, "iso", "Isometric", "builtin:fusion-design-iso"),
                new("View · Top", ButtonActionKind.AppCommand, "top", "Top", "builtin:fusion-design-top"),
                new("View · Bottom", ButtonActionKind.AppCommand, "bottom", "Bottom", "builtin:fusion-design-bottom"),
                new("View · Front", ButtonActionKind.AppCommand, "front", "Front", "builtin:fusion-design-front"),
                new("View · Back", ButtonActionKind.AppCommand, "back", "Back", "builtin:fusion-design-back"),
                new("View · Left", ButtonActionKind.AppCommand, "left", "Left", "builtin:fusion-design-left"),
                new("View · Right", ButtonActionKind.AppCommand, "right", "Right", "builtin:fusion-design-right")
            ]);
            if (isFusion || isMitCad)
                presets.Add(new("View · Home", ButtonActionKind.AppCommand, "home"));
            presets.Add(new("View · Rotate 90° clockwise", ButtonActionKind.AppCommand,
                "view:roll90", "Rotate 90° clockwise", "builtin:fusion-design-roll90"));
            presets.Add(new("View · Rotate 90° counterclockwise", ButtonActionKind.AppCommand,
                "view:roll90-ccw", "Rotate 90° counterclockwise", "builtin:fusion-design-roll90-ccw"));
        }

        if (isFusion)
        {
            if (string.Equals(contextId, "fusion.sketch", StringComparison.OrdinalIgnoreCase))
            {
                presets.AddRange(
                [
                    new("Sketch · Line", ButtonActionKind.Shortcut, "L", "Line", "builtin:fusion-sketch-line"),
                    new("Sketch · Rectangle", ButtonActionKind.Shortcut, "R", "Rectangle", "builtin:fusion-sketch-rectangle"),
                    new("Sketch · Circle", ButtonActionKind.Shortcut, "C", "Circle", "builtin:fusion-sketch-circle"),
                    new("Sketch · Dimension", ButtonActionKind.Shortcut, "D", "Dimension", "builtin:fusion-sketch-dimension"),
                    new("Sketch · Project", ButtonActionKind.Shortcut, "P", "Project", "builtin:fusion-sketch-project")
                ]);
            }

            // Starter profile tool IDs come from our own integration catalog. This
            // puts the selected page's names first when a command appears in
            // more than one context.
            var starter = new ProfileDocument().Profiles.FirstOrDefault(candidate => !candidate.IsGlobal &&
                string.Equals(Path.GetFileName(candidate.Executable), Path.GetFileName(profile.Executable),
                    StringComparison.OrdinalIgnoreCase));
            if (starter is not null) AddFusionToolPresets(presets, starter, contextId);
            presets.AddRange(FusionToolPresets.Where(candidate =>
                !presets.Any(existing => existing.Kind == candidate.Kind &&
                    string.Equals(existing.Value, candidate.Value, StringComparison.OrdinalIgnoreCase))));
        }

        if (isMitCad)
        {
            var starter = new ProfileDocument().Profiles.First(candidate => !candidate.IsGlobal &&
                string.Equals(Path.GetFileName(candidate.Executable), "mitcad.exe",
                    StringComparison.OrdinalIgnoreCase));
            AddStarterCommandPresets(presets, starter, contextId, "MitCad", "Solid");
        }

        if (isSolidCraft)
        {
            var starter = new ProfileDocument().Profiles.First(candidate => !candidate.IsGlobal &&
                string.Equals(Path.GetFileName(candidate.Executable), "solidcraft.exe",
                    StringComparison.OrdinalIgnoreCase));
            AddStarterCommandPresets(presets, starter, contextId, "SolidCraft", "Model");
        }

        if (profile.WebOrigin is { } origin)
        {
            var starter = new ProfileDocument().Profiles.FirstOrDefault(candidate =>
                !candidate.IsGlobal &&
                string.Equals(candidate.WebOrigin, origin, StringComparison.OrdinalIgnoreCase));
            if (starter is not null)
                AddWebsiteShortcutPresets(presets, starter, contextId);
        }

        return presets;
    }

    private static void AddWebsiteShortcutPresets(List<Preset> presets,
        ProfileDefinition starter, string? contextId)
    {
        var selected = starter.Contexts.FirstOrDefault(context =>
            string.Equals(context.Id, contextId, StringComparison.OrdinalIgnoreCase));
        if (selected is not null) AddPage(selected.Buttons, selected.Name);
        AddPage(starter.Buttons, string.Equals(starter.WebOrigin, OnshapeDefaults.Origin,
            StringComparison.OrdinalIgnoreCase) ? "Part Studio" : "Default");
        foreach (var context in starter.Contexts)
            if (!ReferenceEquals(context, selected)) AddPage(context.Buttons, context.Name);

        void AddPage(IEnumerable<ButtonBinding> bindings, string page)
        {
            foreach (var binding in bindings)
            {
                Add(binding.ShortAction, binding.ShortLabel, binding.ShortIconPath, page);
                Add(binding.LongAction, binding.LongLabel, binding.LongIconPath, page);
            }
        }

        void Add(ButtonAction action, string label, string? icon, string page)
        {
            if (action.Kind != ButtonActionKind.Shortcut ||
                string.IsNullOrWhiteSpace(action.Value) ||
                string.IsNullOrWhiteSpace(label) ||
                presets.Any(existing => existing.Kind == action.Kind &&
                    string.Equals(existing.Value, action.Value, StringComparison.OrdinalIgnoreCase)))
                return;
            presets.Add(new Preset($"{starter.Name} · {page} · {label}", action.Kind,
                action.Value, label, icon));
        }
    }

    /// <summary>Adds any supported starter tool commands, prioritizing the edited context.</summary>
    internal static void AddFusionToolPresets(List<Preset> presets, ProfileDefinition starter, string? contextId)
    {
        AddStarterCommandPresets(presets, starter, contextId, "Fusion", "Solid", "tool:");
    }

    /// <summary>
    /// Names a command by the page that supplied it. The edited context comes
    /// first; otherwise the app's main page comes first. The action value and
    /// compact LCD label remain independent of this explanatory picker text.
    /// </summary>
    private static void AddStarterCommandPresets(List<Preset> presets,
        ProfileDefinition starter, string? contextId, string appName,
        string mainPage, string? requiredPrefix = null)
    {
        var selected = starter.Contexts.FirstOrDefault(context =>
            string.Equals(context.Id, contextId, StringComparison.OrdinalIgnoreCase));
        if (selected is not null) AddPage(selected.Buttons, selected.Name);
        AddPage(starter.Buttons, mainPage);
        foreach (var context in starter.Contexts)
        {
            if (!ReferenceEquals(context, selected)) AddPage(context.Buttons, context.Name);
        }

        void AddPage(IEnumerable<ButtonBinding> bindings, string page)
        {
            foreach (var binding in bindings.Where(item => item.Key is >= 13 and <= 17))
            {
                Add(binding.ShortAction, binding.ShortLabel, binding.ShortIconPath, page);
                Add(binding.LongAction, binding.LongLabel, binding.LongIconPath, page);
            }
        }

        void Add(ButtonAction action, string label, string? icon, string page)
        {
            if (action.Kind != ButtonActionKind.AppCommand ||
                (requiredPrefix is not null &&
                 !action.Value.StartsWith(requiredPrefix, StringComparison.OrdinalIgnoreCase)) ||
                string.IsNullOrWhiteSpace(action.Value) ||
                string.IsNullOrWhiteSpace(label) ||
                presets.Any(existing => existing.Kind == action.Kind &&
                    string.Equals(existing.Value, action.Value, StringComparison.OrdinalIgnoreCase))) return;
            presets.Add(new Preset($"{appName} · {page} · {label}",
                action.Kind, action.Value, label, icon));
        }
    }

    internal static Preset Match(IReadOnlyList<Preset> presets, ButtonActionKind kind, string? value)
    {
        var entered = value?.Trim() ?? string.Empty;
        return presets.FirstOrDefault(preset => !preset.IsCustom && preset.Kind == kind &&
            (string.Equals(preset.Value, entered, StringComparison.OrdinalIgnoreCase) ||
             (preset.Value.StartsWith("view:", StringComparison.OrdinalIgnoreCase) &&
              string.Equals(preset.Value[5..], entered, StringComparison.OrdinalIgnoreCase)))) ?? Custom;
    }
}

/// <summary>The bundled icon for a stock app/context/key, independent of user edits.</summary>
internal static class StarterIconCatalog
{
    internal static ButtonBinding? BindingFor(ProfileDefinition editedProfile, string? contextId, int key)
    {
        var starterDocument = new ProfileDocument();
        var starterProfile = editedProfile.IsGlobal ? starterDocument.GlobalProfile :
            editedProfile.WebOrigin is { } origin
                ? starterDocument.Profiles.FirstOrDefault(candidate => !candidate.IsGlobal &&
                    string.Equals(candidate.WebOrigin, origin, StringComparison.OrdinalIgnoreCase))
                : starterDocument.Profiles.FirstOrDefault(candidate => !candidate.IsGlobal &&
                    candidate.WebOrigin is null &&
                    string.Equals(Path.GetFileName(candidate.Executable),
                        Path.GetFileName(editedProfile.Executable),
                        StringComparison.OrdinalIgnoreCase));
        return starterProfile is null ? null : starterDocument.ResolveButton(starterProfile, key, contextId);
    }

    internal static string? ForButton(ProfileDefinition editedProfile, string? contextId, int key, bool held)
    {
        var binding = BindingFor(editedProfile, contextId, key);
        return held ? binding?.LongIconPath : binding?.ShortIconPath;
    }
}

using System.Text.Json.Serialization;

namespace OpenSPMouse.Core.Profiles;

public sealed class ProfileDocument
{
    public const int CurrentSchemaVersion = 19;
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public int LcdBrightnessPercent { get; set; } = 100;
    public LcdAppletPreferences LcdApplets { get; set; } = new();
    public bool StartWithWindows { get; set; }
    public bool StartMinimizedToTray { get; set; }
    public List<ProfileDefinition> Profiles { get; set; } = CreateDefaultProfiles();
    [JsonIgnore]
    public bool HasUnsavedProfileMigration { get; private set; }

    public ProfileDefinition GlobalProfile => Profiles.First(p => p.IsGlobal);

    /// <summary>Restore the required Global profile in older or edited files that omit it.</summary>
    public bool EnsureGlobalProfile()
    {
        Profiles ??= [];
        if (Profiles.Any(profile => profile.IsGlobal)) return false;
        // Early migrations seed Fusion tools before schema 6 adds generic
        // numbered keys. Recreate that sequence for a file missing Global.
        Profiles.Insert(0, SchemaVersion < 6
            ? ProfileDefinition.CreateGlobalWithoutGenericFunctions()
            : ProfileDefinition.CreateGlobal());
        HasUnsavedProfileMigration = true;
        return true;
    }

    public ProfileDefinition ForExecutable(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath)) return GlobalProfile;
        var fileName = Path.GetFileName(executablePath);
        // An exact-path profile must win over a catch-all profile with the same
        // executable name, regardless of list order.
        if (!string.Equals(executablePath, fileName, StringComparison.OrdinalIgnoreCase))
        {
            var exact = Profiles.FirstOrDefault(p => !p.IsGlobal &&
                p.WebOrigin is null &&
                string.Equals(p.Executable, executablePath, StringComparison.OrdinalIgnoreCase));
            if (exact is not null) return exact;
        }
        return Profiles.FirstOrDefault(p => !p.IsGlobal && p.WebOrigin is null &&
            string.Equals(p.Executable, fileName, StringComparison.OrdinalIgnoreCase)) ?? GlobalProfile;
    }

    /// <summary>
    /// Select a website profile only when a trusted browser bridge supplied the
    /// active tab's exact origin. A window title or address-bar guess is not a
    /// verified origin. Without that signal, ordinary executable matching wins.
    /// </summary>
    public ProfileDefinition ForForegroundTarget(string? executablePath, string? verifiedWebOrigin)
    {
        if (string.IsNullOrWhiteSpace(executablePath) ||
            !WebProfileOrigin.IsSupportedBrowser(executablePath) ||
            !WebProfileOrigin.TryCanonicalHttps(verifiedWebOrigin, out var origin))
            return ForExecutable(executablePath);

        var browserName = Path.GetFileName(executablePath);
        var matches = Profiles.Where(profile => !profile.IsGlobal &&
            string.Equals(profile.WebOrigin, origin, StringComparison.OrdinalIgnoreCase)).ToList();
        return matches.FirstOrDefault(profile =>
                   !string.IsNullOrWhiteSpace(profile.Executable) &&
                   !string.Equals(profile.Executable, Path.GetFileName(profile.Executable),
                       StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(profile.Executable, executablePath,
                       StringComparison.OrdinalIgnoreCase)) ??
               matches.FirstOrDefault(profile =>
                   string.Equals(profile.Executable, browserName,
                       StringComparison.OrdinalIgnoreCase)) ??
               matches.FirstOrDefault(profile => string.IsNullOrWhiteSpace(profile.Executable)) ??
               ForExecutable(executablePath);
    }

    /// <summary>An application can override individual physical keys while inheriting the rest.</summary>
    public ButtonBinding? ResolveButton(ProfileDefinition profile, int key) =>
        profile.Buttons.FirstOrDefault(b => b.Key == key) ??
        (profile.IsGlobal ? null : GlobalProfile.Buttons.FirstOrDefault(b => b.Key == key));

    /// <summary>
    /// Onshape can use a page type explicitly saved for a browser document
    /// element. An unlabeled element falls back to the manually selected page.
    /// Desktop CAD apps keep their integration-provided context.
    /// </summary>
    public string ActiveContextFor(ProfileDefinition profile, string? detectedContext) =>
        ActiveContextFor(profile, detectedContext, null);

    public string ActiveContextFor(ProfileDefinition profile, string? detectedContext,
        string? browserPage) =>
        string.Equals(profile.WebOrigin, OnshapeDefaults.Origin,
            StringComparison.OrdinalIgnoreCase)
            ? browserPage switch
            {
                "part-studio" => string.Empty,
                "assembly" => OnshapeDefaults.AssemblyContextId,
                "drawing" => OnshapeDefaults.DrawingContextId,
                _ => profile.ManualContextId ?? string.Empty
            }
            : detectedContext ?? string.Empty;

    public bool SelectOnshapeContext(ProfileDefinition profile, string? contextId)
    {
        if (!string.Equals(profile.WebOrigin, OnshapeDefaults.Origin,
                StringComparison.OrdinalIgnoreCase)) return false;
        var selected = string.IsNullOrWhiteSpace(contextId) ? null : contextId;
        if (selected is not null && profile.Contexts.All(context =>
                !string.Equals(context.Id, selected, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("The Onshape page is not in this profile.", nameof(contextId));
        if (string.Equals(profile.ManualContextId, selected,
                StringComparison.OrdinalIgnoreCase)) return false;
        profile.ManualContextId = selected;
        return true;
    }

    private static List<ProfileDefinition> CreateDefaultProfiles()
    {
        // Seed Fusion while Global F1-F5 are still absent. This lets its tool
        // and Sketch pages override the generic mouse defaults added below.
        var global = ProfileDefinition.CreateGlobalWithoutGenericFunctions();
        var profiles = new List<ProfileDefinition> { global };
        AddMissingStarterProfiles(profiles, global, allowStockGenericFunctions: false);
        AddMitCadStarterProfileAndButtons(profiles, global);
        AddSolidCraftStarterProfileAndButtons(profiles, global);
        AddOnshapeStarterProfile(profiles, global);
        global.Buttons.AddRange(ProfileDefinition.GenericFunctionButtons());
        global.Buttons.Sort((left, right) => left.Key.CompareTo(right.Key));
        return profiles;
    }

    /// <summary>
    /// Add the experimental Onshape Part Studio shortcut starter once. A user-created
    /// profile for the same origin takes precedence and is never rewritten.
    /// </summary>
    public bool EnsureOnshapeStarterProfile()
    {
        if (!AddOnshapeStarterProfile(Profiles, GlobalProfile)) return false;
        HasUnsavedProfileMigration = true;
        return true;
    }

    /// <summary>Add only the new Assembly/Drawing pages to existing Onshape profiles.</summary>
    public bool EnsureOnshapeContextPages()
    {
        var changed = false;
        foreach (var profile in Profiles.Where(profile => !profile.IsGlobal &&
                     string.Equals(profile.WebOrigin, OnshapeDefaults.Origin,
                         StringComparison.OrdinalIgnoreCase)))
        {
            foreach (var context in OnshapeDefaults.Contexts())
            {
                if (profile.Contexts.Any(existing => string.Equals(existing.Id,
                        context.Id, StringComparison.OrdinalIgnoreCase))) continue;
                profile.Contexts.Add(context);
                changed = true;
            }
        }
        if (changed) HasUnsavedProfileMigration = true;
        return changed;
    }

    private static bool AddOnshapeStarterProfile(List<ProfileDefinition> profiles,
        ProfileDefinition global)
    {
        if (profiles.Any(profile => !profile.IsGlobal &&
            string.Equals(profile.WebOrigin, OnshapeDefaults.Origin,
                StringComparison.OrdinalIgnoreCase))) return false;
        profiles.Add(new ProfileDefinition
        {
            Name = "Onshape",
            WebOrigin = OnshapeDefaults.Origin,
            Axes = CopyAxes(global.Axes),
            Buttons = OnshapeDefaults.Buttons().ToList(),
            Contexts = OnshapeDefaults.Contexts().ToList()
        });
        return true;
    }

    /// <summary>Adds a missing Fusion starter profile during schema migration.</summary>
    public bool AddMissingStarterProfiles()
    {
        if (!AddMissingStarterProfiles(Profiles, GlobalProfile,
                allowStockGenericFunctions: SchemaVersion >= 6)) return false;
        HasUnsavedProfileMigration = true;
        return true;
    }

    /// <summary>
    /// Add a MitCad starter or fill only missing numbered keys and the new
    /// Sketch context in a saved profile. Existing actions, icons, contexts,
    /// axis controls and the Native/MCP choice stay untouched.
    /// </summary>
    public bool EnsureMitCadStarterProfileAndButtons()
    {
        if (!AddMitCadStarterProfileAndButtons(Profiles, GlobalProfile)) return false;
        HasUnsavedProfileMigration = true;
        return true;
    }

    private static bool AddMitCadStarterProfileAndButtons(
        List<ProfileDefinition> profiles, ProfileDefinition global)
    {
        var matches = profiles.Where(profile => !profile.IsGlobal &&
            string.Equals(Path.GetFileName(profile.Executable), "mitcad.exe",
                StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 0)
        {
            profiles.Add(new ProfileDefinition
            {
                Name = "MitCad",
                Executable = "mitcad.exe",
                Axes = CopyAxes(global.Axes),
                MitCadNavigationMode = MitCadNavigationMode.OpenSPMouseBridge,
                Buttons = MitCadDefaults.Buttons().ToList(),
                Contexts = [.. MitCadTabDefaults.Tabs.Select(CreateMitCadTabContext),
                    CreateMitCadSketchContext()]
            });
            return true;
        }

        var changed = false;
        foreach (var profile in matches)
        {
            var profileChanged = false;
            foreach (var stock in MitCadDefaults.Buttons())
            {
                if (profile.Buttons.Any(binding => binding.Key == stock.Key)) continue;
                profile.Buttons.Add(stock);
                profileChanged = true;
                changed = true;
            }
            if (profileChanged) profile.Buttons.Sort((left, right) => left.Key.CompareTo(right.Key));
            if (profile.Contexts.All(context => !string.Equals(context.Id,
                    "mitcad.sketch", StringComparison.OrdinalIgnoreCase)))
            {
                profile.Contexts.Add(CreateMitCadSketchContext());
                changed = true;
            }
        }
        return changed;
    }

    private static ProfileContextDefinition CreateMitCadSketchContext() => new()
    {
        Id = "mitcad.sketch",
        Name = "Sketch",
        Buttons = MitCadDefaults.SketchButtons().ToList()
    };

    /// <summary>
    /// Schema 12/13 adds selected-ribbon-tab pages. A key customized or removed on
    /// MitCad's main page remains inherited instead of being hidden by a new
    /// stock context override. Existing contexts are never replaced.
    /// </summary>
    public bool EnsureMitCadTabContexts()
    {
        var changed = false;
        foreach (var profile in Profiles.Where(candidate => !candidate.IsGlobal &&
            string.Equals(Path.GetFileName(candidate.Executable), "mitcad.exe",
                StringComparison.OrdinalIgnoreCase)))
            changed |= AddMitCadTabContexts(profile, preserveMainEdits: true);
        if (changed) HasUnsavedProfileMigration = true;
        return changed;
    }

    private static bool AddMitCadTabContexts(ProfileDefinition profile, bool preserveMainEdits)
    {
        var changed = false;
        var stockMainButtons = MitCadDefaults.Buttons();
        foreach (var tab in MitCadTabDefaults.Tabs)
        {
            if (profile.Contexts.Any(context => string.Equals(context.Id, tab.Id,
                    StringComparison.OrdinalIgnoreCase))) continue;
            var buttons = MitCadTabDefaults.ButtonsFor(tab);
            if (preserveMainEdits)
                buttons = buttons.Where(button =>
                {
                    var main = profile.Buttons.FirstOrDefault(candidate => candidate.Key == button.Key);
                    var stock = stockMainButtons.Single(candidate => candidate.Key == button.Key);
                    return main is not null && SameBinding(main, stock);
                }).ToArray();
            profile.Contexts.Add(new ProfileContextDefinition
            {
                Id = tab.Id,
                Name = tab.Name,
                Buttons = buttons.ToList()
            });
            changed = true;
        }
        return changed;
    }

    private static ProfileContextDefinition CreateMitCadTabContext(MitCadTabDefaults.Tab tab) => new()
    {
        Id = tab.Id,
        Name = tab.Name,
        Buttons = MitCadTabDefaults.ButtonsFor(tab).ToList()
    };

    /// <summary>
    /// Schema 14 adds SolidCraft's editable tool pages. Local and Global
    /// customized keys keep precedence; explicit None bindings are retained.
    /// Existing contexts are never replaced.
    /// </summary>
    public bool EnsureSolidCraftStarterProfileAndButtons()
    {
        if (!AddSolidCraftStarterProfileAndButtons(Profiles, GlobalProfile)) return false;
        HasUnsavedProfileMigration = true;
        return true;
    }

    /// <summary>Rename only the old stock context label, leaving user names intact.</summary>
    public bool EnsureSolidCraftModelContextName()
    {
        var changed = false;
        foreach (var profile in Profiles.Where(candidate => !candidate.IsGlobal &&
            string.Equals(Path.GetFileName(candidate.Executable), "solidcraft.exe",
                StringComparison.OrdinalIgnoreCase)))
        foreach (var context in profile.Contexts.Where(item =>
            string.Equals(item.Id, "solidcraft.tab.solid", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(item.Name, "Solid", StringComparison.Ordinal)))
        {
            context.Name = "Model";
            changed = true;
        }
        if (changed) HasUnsavedProfileMigration = true;
        return changed;
    }

    /// <summary>
    /// Update exact schema-14 stock Surface bindings and the known key-1 state
    /// produced by choosing Create Sketch in the old picker. That picker kept
    /// Extrude's icon and Ruled's hold; any other edit remains the user's own.
    /// </summary>
    public bool MigrateSolidCraftSurfaceDefaultsFromSchemaFourteen()
    {
        var changed = false;
        var previous = SolidCraftDefaults.PreviousSurfaceButtons();
        var replacement = SolidCraftDefaults.SurfaceButtons();
        var pickerSketchKeyOne = new ButtonBinding
        {
            Key = previous[0].Key,
            ShortLabel = "Create Sketch",
            ShortIconPath = previous[0].ShortIconPath,
            ShortAction = new ButtonAction
            {
                Kind = ButtonActionKind.AppCommand,
                Value = "sketch.create"
            },
            LongLabel = previous[0].LongLabel,
            LongIconPath = previous[0].LongIconPath,
            LongAction = previous[0].LongAction
        };
        foreach (var profile in Profiles.Where(candidate => !candidate.IsGlobal &&
            string.Equals(Path.GetFileName(candidate.Executable), "solidcraft.exe",
                StringComparison.OrdinalIgnoreCase)))
        foreach (var context in profile.Contexts.Where(item =>
            string.Equals(item.Id, "solidcraft.tab.surface", StringComparison.OrdinalIgnoreCase)))
        {
            for (var index = 0; index < context.Buttons.Count; index++)
            {
                var current = context.Buttons[index];
                var stockIndex = current.Key - 13;
                if (stockIndex is < 0 or >= 5 ||
                    !(SameBinding(current, previous[stockIndex]) ||
                      (stockIndex == 0 && SameBinding(current, pickerSketchKeyOne)))) continue;
                context.Buttons[index] = replacement[stockIndex];
                changed = true;
            }
        }
        if (changed) HasUnsavedProfileMigration = true;
        return changed;
    }

    /// <summary>
    /// Schema 15 adds the other visible Design tab pages. A customized main
    /// numbered key remains inherited on a newly added page.
    /// </summary>
    public bool EnsureSolidCraftAdditionalTabContexts()
    {
        var changed = false;
        foreach (var profile in Profiles.Where(candidate => !candidate.IsGlobal &&
            string.Equals(Path.GetFileName(candidate.Executable), "solidcraft.exe",
                StringComparison.OrdinalIgnoreCase)))
            changed |= AddSolidCraftContexts(profile);
        if (changed) HasUnsavedProfileMigration = true;
        return changed;
    }

    private static bool AddSolidCraftStarterProfileAndButtons(
        List<ProfileDefinition> profiles, ProfileDefinition global)
    {
        var matches = profiles.Where(profile => !profile.IsGlobal &&
            string.Equals(Path.GetFileName(profile.Executable), "solidcraft.exe",
                StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 0)
        {
            var profile = new ProfileDefinition
            {
                Name = "SolidCraft",
                Executable = "solidcraft.exe",
                Axes = CopyAxes(global.Axes),
                Buttons = EligibleSolidCraftButtons(global, null).ToList(),
                Contexts =
                [
                    new ProfileContextDefinition
                    {
                        Id = "solidcraft.tab.solid", Name = "Model"
                    }
                ]
            };
            AddStockFusionBaseViewButtons(profile, global);
            AddSolidCraftContexts(profile);
            profiles.Add(profile);
            return true;
        }

        var changed = false;
        foreach (var profile in matches)
        {
            var mainChanged = false;
            foreach (var stock in EligibleSolidCraftButtons(global, profile))
            {
                profile.Buttons.Add(stock);
                mainChanged = true;
            }
            if (mainChanged)
            {
                profile.Buttons.Sort((left, right) => left.Key.CompareTo(right.Key));
                changed = true;
            }
            changed |= AddStockFusionBaseViewButtons(profile, global);
            changed |= AddSolidCraftContexts(profile);
        }
        return changed;
    }

    private static IEnumerable<ButtonBinding> EligibleSolidCraftButtons(
        ProfileDefinition global, ProfileDefinition? profile) =>
        SolidCraftDefaults.SolidButtons().Where(stock =>
            (profile is null || profile.Buttons.All(binding => binding.Key != stock.Key)) &&
            GlobalAllowsSolidCraftDefault(global, stock.Key));

    private static bool GlobalAllowsSolidCraftDefault(ProfileDefinition global, int key)
    {
        var binding = global.Buttons.FirstOrDefault(candidate => candidate.Key == key);
        return binding is null || SameBinding(binding,
            ProfileDefinition.GenericFunctionButtons().Single(stock => stock.Key == key));
    }

    private static bool AddSolidCraftContexts(ProfileDefinition profile)
    {
        var changed = false;
        var pages = new[]
        {
            ("solidcraft.tab.solid", "Model", Array.Empty<ButtonBinding>()),
            ("solidcraft.tab.surface", "Surface", SolidCraftDefaults.SurfaceButtons()),
            ("solidcraft.sketch", "Sketch", SolidCraftDefaults.SketchButtons())
        }.Concat(SolidCraftTabDefaults.Tabs.Select(tab =>
            (tab.Id, tab.Name, SolidCraftTabDefaults.ButtonsFor(tab))));
        foreach (var (id, name, defaults) in pages)
        {
            if (profile.Contexts.Any(context => string.Equals(context.Id, id,
                    StringComparison.OrdinalIgnoreCase))) continue;
            var eligible = defaults.Where(button =>
            {
                var main = profile.Buttons.FirstOrDefault(candidate => candidate.Key == button.Key);
                var stock = SolidCraftDefaults.SolidButtons()
                    .Single(candidate => candidate.Key == button.Key);
                return main is not null && SameBinding(main, stock);
            });
            profile.Contexts.Add(new ProfileContextDefinition
            {
                Id = id, Name = name, Buttons = eligible.ToList()
            });
            changed = true;
        }
        return changed;
    }

    private static bool AddMissingStarterProfiles(List<ProfileDefinition> profiles, ProfileDefinition global,
        bool allowStockGenericFunctions)
    {
        const string executable = "Fusion360.exe";
        if (profiles.Any(p => !p.IsGlobal &&
            string.Equals(Path.GetFileName(p.Executable ?? string.Empty), executable,
                StringComparison.OrdinalIgnoreCase)))
            return false;
        var profile = new ProfileDefinition
        {
            Name = "Autodesk Fusion",
            Executable = executable,
            Axes = CopyAxes(global.Axes),
            Buttons = CreateFusionToolButtons(global, allowStockGenericFunctions)
        };
        AddStockFusionBaseViewButtons(profile, global);
        profile.Contexts.Add(CreateFusionSketchContext(global, profile, allowStockGenericFunctions));
        AddFusionTabContexts(profile, global, allowStockGenericFunctions);
        profiles.Add(profile);
        return true;
    }

    internal void MarkUnsavedProfileMigration() => HasUnsavedProfileMigration = true;

    /// <summary>
    /// Adds generic mouse actions and the two physical 90-degree roll keys to
    /// an older Global profile, leaving existing edits or explicit None bindings.
    /// Only schema migration calls this, so saved removals persist afterward.
    /// </summary>
    public bool EnsureGlobalStarterButtons()
    {
        var global = GlobalProfile;
        var stock = ProfileDefinition.CreateGlobal();
        var changed = false;
        foreach (var key in new[] { 9, 10, 13, 14, 15, 16, 17 })
        {
            if (global.Buttons.Any(binding => binding.Key == key)) continue;
            global.Buttons.Add(stock.Buttons.Single(binding => binding.Key == key));
            changed = true;
        }
        if (!changed) return false;
        global.Buttons.Sort((left, right) => left.Key.CompareTo(right.Key));
        HasUnsavedProfileMigration = true;
        return true;
    }

    /// <summary>
    /// Adds held actions only to exact schema 6 stock numbered-key bindings.
    /// Existing user actions, artwork, and removed keys stay as saved.
    /// </summary>
    public bool MigrateStockNumberedHoldsFromSchemaSix()
    {
        var changed = UpgradeExactStockBindings(GlobalProfile.Buttons,
            ProfileDefinition.SchemaSixGenericFunctionButtons(),
            ProfileDefinition.GenericFunctionButtons());
        var fusion = FindFusionProfile();
        if (fusion is not null)
        {
            changed |= UpgradeExactStockBindings(fusion.Buttons,
                FusionTabDefaults.SchemaSixSolidButtons(), FusionTabDefaults.SolidButtons());
            changed |= UpgradeExactStockContext(fusion, "fusion.sketch",
                SchemaSixFusionSketchButtons(), FusionSketchButtons());
            foreach (var tab in FusionTabDefaults.Tabs)
            {
                if (tab.ToolbarId == "solidtab") continue;
                changed |= tab.ToolbarId == "sketchtab"
                    ? UpgradeExactStockContext(fusion, tab.ContextId,
                        SchemaSixFusionSketchButtons(), FusionSketchButtons())
                    : UpgradeExactStockContext(fusion, tab.ContextId,
                        FusionTabDefaults.SchemaSixButtonsFor(tab), FusionTabDefaults.ButtonsFor(tab));
            }
        }
        if (changed) HasUnsavedProfileMigration = true;
        return changed;
    }

    /// <summary>
    /// The schema 7 Direct Mesh page held Tessellate on F1, which is unavailable
    /// in that toolbar. Change only its exact stock binding to Measure.
    /// </summary>
    public bool MigrateDirectMeshStockHoldFromSchemaSeven()
    {
        var fusion = FindFusionProfile();
        var context = fusion?.Contexts.FirstOrDefault(item =>
            string.Equals(item.Id, "fusion.tab.parameshbasefeaturetab",
                StringComparison.OrdinalIgnoreCase));
        if (context is null) return false;
        var index = context.Buttons.FindIndex(binding => binding.Key == 13);
        if (index < 0 || !SameBinding(context.Buttons[index],
                FusionTabDefaults.SchemaSevenDirectMeshFirstButton())) return false;
        var tab = FusionTabDefaults.Tabs.Single(item => item.ToolbarId == "parameshbasefeaturetab");
        context.Buttons[index] = FusionTabDefaults.ButtonsFor(tab)[0];
        HasUnsavedProfileMigration = true;
        return true;
    }

    private static bool UpgradeExactStockContext(ProfileDefinition profile, string contextId,
        ButtonBinding[] oldStock, ButtonBinding[] newStock)
    {
        var context = profile.Contexts.FirstOrDefault(item =>
            string.Equals(item.Id, contextId, StringComparison.OrdinalIgnoreCase));
        return context is not null && UpgradeExactStockBindings(context.Buttons, oldStock, newStock);
    }

    private static bool UpgradeExactStockBindings(List<ButtonBinding> bindings,
        ButtonBinding[] oldStock, ButtonBinding[] newStock)
    {
        var previous = oldStock.ToDictionary(binding => binding.Key);
        var replacement = newStock.ToDictionary(binding => binding.Key);
        var changed = false;
        for (var index = 0; index < bindings.Count; index++)
        {
            var current = bindings[index];
            if (!previous.TryGetValue(current.Key, out var oldBinding) ||
                !SameBinding(current, oldBinding)) continue;
            bindings[index] = replacement[current.Key];
            changed = true;
        }
        return changed;
    }

    /// <summary>
    /// Adds held opposite views to the three dual-function base keys. It leaves
    /// customized Global or Fusion bindings alone. Only legacy migration calls it.
    /// </summary>
    public bool EnsureFusionBaseViewButtons()
    {
        var fusion = FindFusionProfile();
        if (fusion is null || !AddStockFusionBaseViewButtons(fusion, GlobalProfile)) return false;
        HasUnsavedProfileMigration = true;
        return true;
    }

    /// <summary>Adds a missing sketch page; existing keys, including removed keys, are preserved.</summary>
    public bool EnsureFusionSketchContext()
    {
        var fusion = FindFusionProfile();
        if (fusion is null) return false;
        var eligible = EligibleFusionSketchButtons(GlobalProfile, fusion,
            allowStockGenericFunctions: SchemaVersion >= 6);
        var context = fusion.Contexts.FirstOrDefault(item =>
            string.Equals(item.Id, "fusion.sketch", StringComparison.OrdinalIgnoreCase));
        if (context is null)
        {
            fusion.Contexts.Add(new ProfileContextDefinition
            {
                Id = "fusion.sketch", Name = "Sketch", Buttons = eligible
            });
            HasUnsavedProfileMigration = true;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Replaces only the exact generated v4 function-key views with Solid tools.
    /// User-modified bindings and deliberate empty slots remain untouched.
    /// </summary>
    public bool MigrateFusionFunctionKeysToTools()
    {
        var fusion = FindFusionProfile();
        if (fusion is null) return false;
        var legacy = LegacyFusionDesignButtons().ToDictionary(button => button.Key);
        var tools = FusionTabDefaults.SolidButtons().ToDictionary(button => button.Key);
        var changed = false;
        for (var index = 0; index < fusion.Buttons.Count; index++)
        {
            var current = fusion.Buttons[index];
            if (!legacy.TryGetValue(current.Key, out var previous) || !SameBinding(current, previous))
                continue;
            fusion.Buttons[index] = tools[current.Key];
            changed = true;
        }
        if (changed) HasUnsavedProfileMigration = true;
        return changed;
    }

    /// <summary>Adds missing Design toolbar pages without changing existing pages or keys.</summary>
    public bool EnsureFusionTabContexts()
    {
        var fusion = FindFusionProfile();
        if (fusion is null) return false;
        var changed = AddFusionTabContexts(fusion, GlobalProfile,
            allowStockGenericFunctions: SchemaVersion >= 6);
        if (changed) HasUnsavedProfileMigration = true;
        return changed;
    }

    /// <summary>
    /// Schema 9 adds the independently discovered 3D PCB workspace page. Only
    /// the new context is added; existing Design PCB pages and edited mappings
    /// are left as saved.
    /// </summary>
    public bool EnsureFusion3DPcbContext()
    {
        var fusion = FindFusionProfile();
        if (fusion is null) return false;
        var tab = FusionTabDefaults.Tabs.Single(item => item.ToolbarId == "pcb3dtab");
        if (fusion.Contexts.Any(item => string.Equals(item.Id, tab.ContextId,
                StringComparison.OrdinalIgnoreCase))) return false;
        fusion.Contexts.Add(new ProfileContextDefinition
        {
            Id = tab.ContextId,
            Name = tab.Name,
            Buttons = EligibleFusionToolButtons(GlobalProfile, fusion,
                FusionTabDefaults.ButtonsFor(tab), allowStockGenericFunctions: true)
        });
        HasUnsavedProfileMigration = true;
        return true;
    }

    private static bool AddFusionTabContexts(ProfileDefinition fusion, ProfileDefinition global,
        bool allowStockGenericFunctions)
    {
        var changed = false;
        foreach (var tab in FusionTabDefaults.Tabs)
        {
            if (fusion.Contexts.Any(item => string.Equals(item.Id, tab.ContextId,
                    StringComparison.OrdinalIgnoreCase)))
                continue;
            // Solid inherits the app's fallback page, so editing that page also
            // edits the normal Solid page. Sketch uses the existing shortcuts.
            var eligible = tab.ToolbarId switch
            {
                "solidtab" => [],
                "sketchtab" => EligibleFusionSketchButtons(global, fusion, allowStockGenericFunctions),
                _ => EligibleFusionToolButtons(global, fusion, FusionTabDefaults.ButtonsFor(tab),
                    allowStockGenericFunctions)
            };
            fusion.Contexts.Add(new ProfileContextDefinition
            {
                Id = tab.ContextId, Name = tab.Name, Buttons = eligible
            });
            changed = true;
        }
        return changed;
    }

    private static List<ButtonBinding> EligibleFusionToolButtons(ProfileDefinition global,
        ProfileDefinition fusion, ButtonBinding[] defaults, bool allowStockGenericFunctions) => defaults.Where(button =>
        !BlocksFusionDefault(global, button.Key, allowStockGenericFunctions) &&
        IsUnmodifiedFusionFunctionKey(fusion.Buttons.FirstOrDefault(binding => binding.Key == button.Key),
            button.Key)).ToList();

    private static bool BlocksFusionDefault(ProfileDefinition global, int key,
        bool allowStockGenericFunctions)
    {
        var existing = global.Buttons.FirstOrDefault(binding => binding.Key == key);
        if (existing is null) return false;
        if (!allowStockGenericFunctions) return true;
        var stock = ProfileDefinition.GenericFunctionButtons().Single(button => button.Key == key);
        var previous = ProfileDefinition.SchemaSixGenericFunctionButtons()
            .Single(button => button.Key == key);
        return !SameBinding(existing, stock) && !SameBinding(existing, previous);
    }

    private static bool IsUnmodifiedFusionFunctionKey(ButtonBinding? candidate, int key)
    {
        if (candidate is null) return true;
        var old = LegacyFusionDesignButtons().Single(button => button.Key == key);
        var current = FusionTabDefaults.SolidButtons().Single(button => button.Key == key);
        var previous = FusionTabDefaults.SchemaSixSolidButtons()
            .Single(button => button.Key == key);
        return SameBinding(candidate, old) || SameBinding(candidate, current) ||
            SameBinding(candidate, previous);
    }

    private ProfileDefinition? FindFusionProfile() => Profiles.FirstOrDefault(profile => !profile.IsGlobal &&
        string.Equals(Path.GetFileName(profile.Executable), "Fusion360.exe", StringComparison.OrdinalIgnoreCase));

    private static bool AddStockFusionBaseViewButtons(ProfileDefinition fusion, ProfileDefinition global)
    {
        var stock = ProfileDefinition.CreateGlobal();
        var changed = false;
        foreach (var (key, shortLabel, shortCommand, longLabel, longCommand) in
            new (int, string, string, string, string)[]
            {
                (3, "Top", "top", "Bottom", "bottom"),
                (5, "Right", "right", "Left", "left"),
                (6, "Front", "front", "Back", "back")
            })
        {
            var stockBinding = stock.Buttons.Single(binding => binding.Key == key);
            var globalBinding = global.Buttons.FirstOrDefault(binding => binding.Key == key);
            if (!IsStockBinding(globalBinding, stockBinding)) continue;

            var local = fusion.Buttons.FirstOrDefault(binding => binding.Key == key);
            if (local is null)
            {
                fusion.Buttons.Add(ViewButton(key, shortLabel, shortCommand,
                    "fusion-design-" + shortCommand, longLabel, longCommand));
                changed = true;
                continue;
            }
            // A prior local copy of the stock short action may gain its missing
            // hold action. Labels or icons that were customized are left alone.
            if (!IsStockBinding(local, stockBinding) &&
                !(local.ShortLabel == stockBinding.ShortLabel &&
                  string.IsNullOrEmpty(local.LongLabel) &&
                  local.ShortIconPath == "builtin:fusion-design-" + shortCommand &&
                  string.IsNullOrEmpty(local.LongIconPath) &&
                  SameAction(local.ShortAction, stockBinding.ShortAction) &&
                  IsEmptyAction(local.LongAction)))
                continue;
            local.LongLabel = longLabel;
            local.LongIconPath = "builtin:fusion-design-" + longCommand;
            local.LongAction = new ButtonAction { Kind = ButtonActionKind.AppCommand, Value = longCommand };
            changed = true;
        }
        if (changed) fusion.Buttons.Sort((left, right) => left.Key.CompareTo(right.Key));
        return changed;
    }

    private static bool IsStockBinding(ButtonBinding? candidate, ButtonBinding stock) =>
        candidate is not null && candidate.ShortLabel == stock.ShortLabel &&
        candidate.LongLabel == stock.LongLabel &&
        string.IsNullOrEmpty(candidate.ShortIconPath) &&
        string.IsNullOrEmpty(candidate.LongIconPath) &&
        SameAction(candidate.ShortAction, stock.ShortAction) &&
        IsEmptyAction(candidate.LongAction);

    private static bool SameAction(ButtonAction? left, ButtonAction? right) =>
        left is not null && right is not null && left.Kind == right.Kind && left.Value == right.Value;

    private static bool IsEmptyAction(ButtonAction? action) =>
        action is not null && action.Kind == ButtonActionKind.None && string.IsNullOrEmpty(action.Value);

    private static ProfileContextDefinition CreateFusionSketchContext(ProfileDefinition global,
        ProfileDefinition fusion, bool allowStockGenericFunctions) => new()
    {
        Id = "fusion.sketch", Name = "Sketch",
        Buttons = EligibleFusionSketchButtons(global, fusion, allowStockGenericFunctions)
    };

    private static List<ButtonBinding> EligibleFusionSketchButtons(ProfileDefinition global,
        ProfileDefinition fusion, bool allowStockGenericFunctions)
    {
        return FusionSketchButtons().Where(button =>
        {
            if (BlocksFusionDefault(global, button.Key, allowStockGenericFunctions)) return false;
            var local = fusion.Buttons.FirstOrDefault(binding => binding.Key == button.Key);
            return IsUnmodifiedFusionFunctionKey(local, button.Key);
        }).ToList();
    }

    private static bool SameBinding(ButtonBinding candidate, ButtonBinding stock) =>
        candidate.Key == stock.Key && candidate.ShortLabel == stock.ShortLabel &&
        candidate.LongLabel == stock.LongLabel &&
        candidate.ShortIconPath == stock.ShortIconPath &&
        candidate.LongIconPath == stock.LongIconPath &&
        SameAction(candidate.ShortAction, stock.ShortAction) &&
        SameAction(candidate.LongAction, stock.LongAction);

    private static ButtonBinding[] FusionSketchButtons() => CreateFusionSketchButtons(includeHolds: true);

    private static ButtonBinding[] SchemaSixFusionSketchButtons() =>
        CreateFusionSketchButtons(includeHolds: false);

    private static ButtonBinding[] CreateFusionSketchButtons(bool includeHolds)
    {
        ButtonBinding[] buttons =
        [
            ShortcutButton(13, "Line", "L", "fusion-sketch-line"),
            ShortcutButton(14, "Rectangle", "R", "fusion-sketch-rectangle"),
            ShortcutButton(15, "Circle", "C", "fusion-sketch-circle"),
            ShortcutButton(16, "Dimension", "D", "fusion-sketch-dimension"),
            ShortcutButton(17, "Project", "P", "fusion-sketch-project")
        ];
        if (includeHolds)
        {
            var holds = FusionTabDefaults.SketchHolds();
            for (var index = 0; index < buttons.Length; index++)
                FusionTabDefaults.SetHold(buttons[index], holds[index]);
        }
        return buttons;
    }

    private static ButtonBinding ShortcutButton(int key, string label, string shortcut, string icon) => new()
    {
        Key = key,
        ShortLabel = label,
        ShortIconPath = "builtin:" + icon,
        ShortAction = new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = shortcut }
    };

    private static List<ButtonBinding> CreateFusionToolButtons(ProfileDefinition global,
        bool allowStockGenericFunctions)
    {
        // A user's Global function-key assignment takes precedence during migration.
        return FusionTabDefaults.SolidButtons()
            .Where(button => !BlocksFusionDefault(global, button.Key, allowStockGenericFunctions)).ToList();
    }

    private static ButtonBinding[] LegacyFusionDesignButtons() =>
    [
            ViewButton(13, "Fit", "fit", "fusion-design-fit"),
            ViewButton(14, "Top", "top", "fusion-design-top", "Bottom", "bottom"),
            ViewButton(15, "Front", "front", "fusion-design-front", "Back", "back"),
            ViewButton(16, "Right", "right", "fusion-design-right", "Left", "left"),
            ViewButton(17, "Isometric", "iso", "fusion-design-iso")
    ];

    private static ButtonBinding ViewButton(int key, string shortLabel, string shortCommand,
        string icon, string longLabel = "", string longCommand = "") => new()
    {
        Key = key,
        ShortLabel = shortLabel,
        ShortIconPath = "builtin:" + icon,
        LongLabel = longLabel,
        LongIconPath = string.IsNullOrEmpty(longCommand) ? null : "builtin:fusion-design-" + longCommand,
        ShortAction = new ButtonAction { Kind = ButtonActionKind.AppCommand, Value = shortCommand },
        LongAction = string.IsNullOrEmpty(longCommand) ? new ButtonAction() :
            new ButtonAction { Kind = ButtonActionKind.AppCommand, Value = longCommand }
    };

    private static AxisConfiguration CopyAxes(AxisConfiguration source) => new()
    {
        DeadZone = source.DeadZone,
        TranslationEnabled = source.TranslationEnabled,
        RotationEnabled = source.RotationEnabled,
        DominantAxisOnly = source.DominantAxisOnly,
        Tx = CopyAxis(source.Tx), Ty = CopyAxis(source.Ty), Tz = CopyAxis(source.Tz),
        Rx = CopyAxis(source.Rx), Ry = CopyAxis(source.Ry), Rz = CopyAxis(source.Rz)
    };

    private static AxisControl CopyAxis(AxisControl source) => new()
    {
        Sensitivity = source.Sensitivity,
        Inverted = source.Inverted,
        Enabled = source.Enabled
    };

    /// <summary>A context overrides one key and otherwise inherits the application and global mappings.</summary>
    public ButtonBinding? ResolveButton(ProfileDefinition profile, int key, string? contextId) =>
        profile.Contexts.FirstOrDefault(context =>
            string.Equals(context.Id, contextId, StringComparison.OrdinalIgnoreCase))?
            .Buttons.FirstOrDefault(binding => binding.Key == key) ?? ResolveButton(profile, key);

    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported profile schema version {SchemaVersion}.");
        if (LcdBrightnessPercent is < 0 or > 100)
            throw new InvalidDataException("LCD brightness must be between 0 and 100 percent.");
        if (LcdApplets is null)
            throw new InvalidDataException("LCD applet settings are missing.");
        LcdApplets.Validate();
        if (Profiles is null)
            throw new InvalidDataException("The profile list is missing.");
        if (Profiles.Count(p => p.IsGlobal) != 1)
            throw new InvalidDataException("Exactly one global profile is required.");
        foreach (var profile in Profiles)
            profile.Validate();
    }
}

public sealed class ProfileDefinition
{
    public string Name { get; set; } = "New application";
    /// <summary>Executable name/path, or empty for a global or website profile.</summary>
    public string Executable { get; set; } = string.Empty;
    /// <summary>Exact canonical HTTPS origin; requires a verified active browser tab.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WebOrigin { get; set; }
    public bool IsGlobal { get; set; }
    public AxisConfiguration Axes { get; set; } = new();
    public List<ButtonBinding> Buttons { get; set; } = [];
    public List<ProfileContextDefinition> Contexts { get; set; } = [];
    /// <summary>Selected website page when the site cannot report its active element type.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ManualContextId { get; set; }
    public MitCadNavigationMode MitCadNavigationMode { get; set; } =
        global::OpenSPMouse.Core.Profiles.MitCadNavigationMode.NativeDevice;
    /// <summary>Opt-in, limited keyboard navigation for a verified Onshape document.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OnshapeKeyboardMotionEnabled { get; set; }

    public static ProfileDefinition CreateGlobal()
    {
        var profile = CreateGlobalWithoutGenericFunctions();
        profile.Buttons.AddRange(GenericFunctionButtons());
        profile.Buttons.Sort((left, right) => left.Key.CompareTo(right.Key));
        return profile;
    }

    internal static ProfileDefinition CreateGlobalWithoutGenericFunctions() => new()
    {
        Name = "Global",
        IsGlobal = true,
        // The key values are one-based HID button bit positions. HID 9 and 10
        // are the separate clockwise and counterclockwise 90-degree roll keys.
        Buttons =
        [
            Default(1, "Open settings", ButtonActionKind.OpenSettings),
            Default(2, "Fit", ButtonActionKind.AppCommand, "fit"),
            Default(3, "Top", ButtonActionKind.AppCommand, "top"),
            Default(4, "Left", ButtonActionKind.AppCommand, "left"),
            Default(5, "Right", ButtonActionKind.AppCommand, "right"),
            Default(6, "Front", ButtonActionKind.AppCommand, "front"),
            Default(7, "Bottom", ButtonActionKind.AppCommand, "bottom"),
            Default(8, "Back", ButtonActionKind.AppCommand, "back"),
            Default(9, "Rotate 90° clockwise", ButtonActionKind.AppCommand,
                "view:roll90", "builtin:fusion-design-roll90"),
            Default(10, "Rotate 90° counterclockwise", ButtonActionKind.AppCommand,
                "view:roll90-ccw", "builtin:fusion-design-roll90-ccw"),
            Default(11, "Isometric", ButtonActionKind.AppCommand, "iso"),
            Default(12, "Isometric", ButtonActionKind.AppCommand, "iso"),
            Default(23, "Escape", ButtonActionKind.Shortcut, "Esc"),
            Default(24, "Alt", ButtonActionKind.Shortcut, "Alt"),
            Default(25, "Shift", ButtonActionKind.Shortcut, "Shift"),
            Default(26, "Ctrl", ButtonActionKind.Shortcut, "Ctrl"),
            Default(27, "Rotation on/off", ButtonActionKind.ToggleRotation),
            Default(28, "Pan/zoom on/off", ButtonActionKind.ToggleTranslation),
            Default(29, "Dominant axis on/off", ButtonActionKind.ToggleDominant),
            Default(30, "Increase sensitivity", ButtonActionKind.IncreaseSensitivity),
            Default(31, "Decrease sensitivity", ButtonActionKind.DecreaseSensitivity)
        ]
    };

    internal static ButtonBinding[] GenericFunctionButtons() =>
        CreateGenericFunctionButtons(includeHolds: true);

    internal static ButtonBinding[] SchemaSixGenericFunctionButtons() =>
        CreateGenericFunctionButtons(includeHolds: false);

    private static ButtonBinding[] CreateGenericFunctionButtons(bool includeHolds)
    {
        ButtonBinding[] buttons =
        [
            Default(13, "Left Click", ButtonActionKind.MouseLeftClick, icon: "builtin:generic-mouse-left"),
            Default(14, "Right Click", ButtonActionKind.MouseRightClick, icon: "builtin:generic-mouse-right"),
            Default(15, "Middle Click", ButtonActionKind.MouseMiddleClick, icon: "builtin:generic-mouse-middle"),
            Default(16, "Wheel Up", ButtonActionKind.WheelUp, icon: "builtin:generic-wheel-up"),
            Default(17, "Wheel Down", ButtonActionKind.WheelDown, icon: "builtin:generic-wheel-down")
        ];
        if (includeHolds)
        {
            var holds = FusionTabDefaults.GenericShortcutHolds();
            for (var index = 0; index < buttons.Length; index++)
                FusionTabDefaults.SetHold(buttons[index], holds[index]);
        }
        return buttons;
    }

    private static ButtonBinding Default(int key, string label, ButtonActionKind kind,
        string value = "", string? icon = null) => new()
    {
        Key = key, ShortLabel = label, ShortIconPath = icon,
        ShortAction = new ButtonAction { Kind = kind, Value = value }
    };

    public ButtonBinding GetOrCreateButton(int key)
    {
        var existing = Buttons.FirstOrDefault(b => b.Key == key);
        if (existing is not null) return existing;
        var binding = new ButtonBinding { Key = key };
        Buttons.Add(binding);
        Buttons.Sort((a, b) => a.Key.CompareTo(b.Key));
        return binding;
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name)) throw new InvalidDataException("A profile needs a name.");
        if (IsGlobal && WebOrigin is not null)
            throw new InvalidDataException("The Global profile cannot target a website.");
        if (WebOrigin is not null &&
            (!WebProfileOrigin.TryCanonicalHttps(WebOrigin, out _) ||
             !string.IsNullOrWhiteSpace(Executable) &&
             !WebProfileOrigin.IsSupportedBrowser(Executable)))
            throw new InvalidDataException($"Profile '{Name}' needs a canonical HTTPS origin and an optional Chrome or Edge executable.");
        if (!IsGlobal && string.IsNullOrWhiteSpace(Executable) && WebOrigin is null)
            throw new InvalidDataException($"Profile '{Name}' needs an executable name, path, or HTTPS origin.");
        if (Buttons.Any(b => b.Key < 1 || b.Key > 128) || Buttons.Select(b => b.Key).Distinct().Count() != Buttons.Count)
            throw new InvalidDataException($"Profile '{Name}' has invalid or duplicate button numbers.");
        if (Contexts is null || Contexts.GroupBy(c => c.Id, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() != 1))
            throw new InvalidDataException($"Profile '{Name}' has missing or duplicate contexts.");
        foreach (var context in Contexts) context.Validate();
        if (ManualContextId is not null &&
            (WebOrigin is null || Contexts.All(context =>
                !string.Equals(context.Id, ManualContextId,
                    StringComparison.OrdinalIgnoreCase))))
            throw new InvalidDataException($"Profile '{Name}' has an unknown manual page.");
        if (!Enum.IsDefined<MitCadNavigationMode>(MitCadNavigationMode))
            throw new InvalidDataException($"Profile '{Name}' has an unsupported MitCad navigation mode.");
        if (OnshapeKeyboardMotionEnabled && !string.Equals(WebOrigin,
                OnshapeDefaults.Origin, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Profile '{Name}' can enable Onshape keyboard motion only for the Onshape website.");
        Axes.Validate();
    }
}

internal static class WebProfileOrigin
{
    internal static bool IsSupportedBrowser(string executablePath)
    {
        var fileName = Path.GetFileName(executablePath);
        return fileName.Equals("chrome.exe", StringComparison.OrdinalIgnoreCase) ||
               fileName.Equals("msedge.exe", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool TryCanonicalHttps(string? value, out string origin)
    {
        origin = string.Empty;
        if (string.IsNullOrWhiteSpace(value) || value != value.Trim() ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            uri.HostNameType != UriHostNameType.Dns || uri.UserInfo.Length != 0)
            return false;
        var authority = uri.GetLeftPart(UriPartial.Authority);
        if (!value.Equals(authority, StringComparison.OrdinalIgnoreCase)) return false;
        origin = authority;
        return true;
    }
}

[JsonConverter(typeof(JsonStringEnumConverter<MitCadNavigationMode>))]
public enum MitCadNavigationMode
{
    NativeDevice,
    OpenSPMouseBridge
}

public sealed class AxisConfiguration
{
    public AxisControl Tx { get; set; } = new();
    public AxisControl Ty { get; set; } = new();
    public AxisControl Tz { get; set; } = new();
    public AxisControl Rx { get; set; } = new();
    public AxisControl Ry { get; set; } = new();
    public AxisControl Rz { get; set; } = new();
    public double DeadZone { get; set; } = 0.04;
    public bool TranslationEnabled { get; set; } = true;
    public bool RotationEnabled { get; set; } = true;
    public bool DominantAxisOnly { get; set; }

    public MotionFrame Apply(MotionFrame input)
    {
        var values = new[] {
            TranslationEnabled ? Tx.Apply(input.Tx, DeadZone) : 0,
            TranslationEnabled ? Ty.Apply(input.Ty, DeadZone) : 0,
            TranslationEnabled ? Tz.Apply(input.Tz, DeadZone) : 0,
            RotationEnabled ? Rx.Apply(input.Rx, DeadZone) : 0,
            RotationEnabled ? Ry.Apply(input.Ry, DeadZone) : 0,
            RotationEnabled ? Rz.Apply(input.Rz, DeadZone) : 0
        };
        if (DominantAxisOnly)
        {
            var max = values.Max(v => Math.Abs(v));
            var index = Array.FindIndex(values, v => Math.Abs(v) == max);
            for (var i = 0; i < values.Length; i++)
                if (i != index) values[i] = 0;
        }
        return new MotionFrame(values[0], values[1], values[2], values[3], values[4], values[5]);
    }

    public void Validate()
    {
        if (!double.IsFinite(DeadZone) || DeadZone < 0 || DeadZone >= 1)
            throw new InvalidDataException("Dead zone must be between 0 and 1.");
        foreach (var axis in new[] { Tx, Ty, Tz, Rx, Ry, Rz }) axis.Validate();
    }

    public void ScaleSensitivity(double factor)
    {
        if (!double.IsFinite(factor) || factor <= 0)
            throw new ArgumentOutOfRangeException(nameof(factor));
        foreach (var axis in new[] { Tx, Ty, Tz, Rx, Ry, Rz })
            axis.Sensitivity = Math.Clamp(axis.Sensitivity * factor, 0, 10);
    }
}

public sealed class AxisControl
{
    public double Sensitivity { get; set; } = 1;
    public bool Inverted { get; set; }
    public bool Enabled { get; set; } = true;

    public double Apply(double value, double deadZone)
    {
        if (!Enabled || !double.IsFinite(value) || Math.Abs(value) <= deadZone) return 0;
        var adjusted = (Math.Abs(value) - deadZone) / (1 - deadZone) * Sensitivity;
        return Math.Clamp(Math.CopySign(adjusted, Inverted ? -value : value), -1, 1);
    }

    public void Validate()
    {
        if (!double.IsFinite(Sensitivity) || Sensitivity < 0 || Sensitivity > 10)
            throw new InvalidDataException("Axis sensitivity must be between 0 and 10.");
    }
}

public sealed class ButtonBinding
{
    public int Key { get; set; }
    public string ShortLabel { get; set; } = string.Empty;
    public string LongLabel { get; set; } = string.Empty;
    public string? ShortIconPath { get; set; }
    public string? LongIconPath { get; set; }
    public ButtonAction ShortAction { get; set; } = new();
    public ButtonAction LongAction { get; set; } = new();
}

[JsonConverter(typeof(JsonStringEnumConverter<ButtonActionKind>))]
public enum ButtonActionKind
{
    None, Shortcut, AppCommand, MouseLeftClick, MouseRightClick, MouseMiddleClick,
    WheelUp, WheelDown, ToggleTranslation, ToggleRotation, ToggleDominant,
    OpenSettings, IncreaseSensitivity, DecreaseSensitivity
}

public sealed class ButtonAction
{
    public ButtonActionKind Kind { get; set; }
    /// <summary>Shortcut chord or application command ID, depending on Kind.</summary>
    public string Value { get; set; } = string.Empty;
}

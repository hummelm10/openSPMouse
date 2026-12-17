using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSPMouse.Core.Profiles;

public sealed class ProfileStore
{
    public string FilePath { get; }
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public ProfileStore(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "OpenSPMouse", "profiles.json");
    }

    public ProfileDocument Load()
    {
        if (!File.Exists(FilePath)) return new ProfileDocument();
        var document = JsonSerializer.Deserialize<ProfileDocument>(File.ReadAllText(FilePath), Options)
            ?? throw new InvalidDataException("The profile file is empty.");
        document.EnsureGlobalProfile();
        // Schema 6 adds generic Global keys. Earlier schemas also need Fusion
        // tool pages. Schema 7 adds stock numbered-key holds. Schema 8 corrects
        // one Direct Mesh hold. Schema 9 adds the separate 3D PCB page.
        // Schema 10 adds independent LCD applet preferences with defaults.
        // Schema 11 adds MitCad's editable tap/hold tool page. Schema 12 adds
        // selected-ribbon-tab pages while preserving existing main-page edits.
        // Schema 13 fills the Manage page in early schema 12 profile files.
        // Schema 14 seeds SolidCraft's first three tool pages. Schema 15 adds
        // the other supported Design tabs and updates exact early stock labels.
        // Schema 16 adds opt-in desktop launch preferences, both off by default.
        // Schema 17 adds optional HTTPS website profiles. Existing executable
        // profiles need no field migration; site profiles require a trusted
        // active-tab signal and never match by browser process name alone.
        // Schema 18 adds an experimental Onshape Part Studio shortcut starter.
        // Schema 19 adds manual Onshape Assembly and Drawing pages without
        // replacing edited Part Studio mappings or other saved profile fields.
        // Seed Fusion first so its app/context tools
        // override the Global mouse keys; leave edited mappings and brightness intact.
        // Migration stays in memory until Save.
        if (document.SchemaVersion is >= 1 and < ProfileDocument.CurrentSchemaVersion)
        {
            if (document.Profiles.Count(p => p.IsGlobal) != 1)
                throw new InvalidDataException("Exactly one global profile is required.");
            var previousSchema = document.SchemaVersion;
            if (previousSchema < 5)
            {
                document.AddMissingStarterProfiles();
                if (previousSchema < 4) document.EnsureFusionBaseViewButtons();
                document.MigrateFusionFunctionKeysToTools();
                document.EnsureFusionSketchContext();
                document.EnsureFusionTabContexts();
            }
            if (previousSchema < 6) document.EnsureGlobalStarterButtons();
            if (previousSchema < 7) document.MigrateStockNumberedHoldsFromSchemaSix();
            if (previousSchema == 7) document.MigrateDirectMeshStockHoldFromSchemaSeven();
            if (previousSchema < 9) document.EnsureFusion3DPcbContext();
            if (previousSchema < 11) document.EnsureMitCadStarterProfileAndButtons();
            if (previousSchema < 13) document.EnsureMitCadTabContexts();
            if (previousSchema < 14) document.EnsureSolidCraftStarterProfileAndButtons();
            if (previousSchema < 15)
            {
                document.EnsureSolidCraftModelContextName();
                document.MigrateSolidCraftSurfaceDefaultsFromSchemaFourteen();
                document.EnsureSolidCraftAdditionalTabContexts();
            }
            if (previousSchema < 18) document.EnsureOnshapeStarterProfile();
            if (previousSchema < 19) document.EnsureOnshapeContextPages();
            document.SchemaVersion = ProfileDocument.CurrentSchemaVersion;
            document.MarkUnsavedProfileMigration();
        }
        document.Validate();
        return document;
    }

    public void Save(ProfileDocument document)
    {
        document.Validate();
        var directory = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(directory);
        var temp = FilePath + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(document, Options));
            File.Move(temp, FilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}

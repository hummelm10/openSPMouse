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
        // Older schemas had no starter profiles or Fusion tool pages. Add only
        // missing app profiles and replace exact stock v4 view bindings; leave
        // edited app/global mappings and brightness intact.
        // Migration stays in memory until Save.
        if (document.SchemaVersion is >= 1 and < ProfileDocument.CurrentSchemaVersion)
        {
            if (document.Profiles is null || document.Profiles.Count(p => p.IsGlobal) != 1)
                throw new InvalidDataException("Exactly one global profile is required.");
            var previousSchema = document.SchemaVersion;
            document.AddMissingStarterProfiles();
            if (previousSchema < 4) document.EnsureFusionBaseViewButtons();
            document.MigrateFusionFunctionKeysToTools();
            document.EnsureFusionSketchContext();
            document.EnsureFusionTabContexts();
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

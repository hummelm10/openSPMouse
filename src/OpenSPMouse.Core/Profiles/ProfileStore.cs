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
        // Schema 1 had no LCD brightness field; schemas 1 and 2 had no MitCad mode.
        // Property initializers supply safe defaults. Migration stays in memory until Save.
        if (document.SchemaVersion is 1 or 2)
            document.SchemaVersion = ProfileDocument.CurrentSchemaVersion;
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

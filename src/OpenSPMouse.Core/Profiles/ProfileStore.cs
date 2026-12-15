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
        // Schema 1 had no LCD brightness setting. The property initializer supplies
        // 100 percent when that field is absent; upgrading stays in memory until Save.
        if (document.SchemaVersion == 1) document.SchemaVersion = ProfileDocument.CurrentSchemaVersion;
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

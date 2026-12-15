using System.Xml;
using System.Xml.Linq;
using System.Text.RegularExpressions;

namespace OpenSPMouse.Core.Profiles;

public sealed record ProfileImportPreview(ProfileDefinition Profile, IReadOnlyList<string> Warnings, int ImportedActions);

/// <summary>Reads user-owned 3DxWare XML as data. It never edits or copies the source file or its embedded artwork.</summary>
public static class ProfileImportService
{
    private static readonly Regex HidButtonId = new(@"^HIDButton_(\d+)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static ProfileImportPreview Preview(string xmlPath)
    {
        var info = new FileInfo(xmlPath);
        if (!info.Exists) throw new FileNotFoundException("Profile XML was not found.", xmlPath);
        if (info.Length > 8 * 1024 * 1024) throw new InvalidDataException("Profile XML is too large to import.");

        using var reader = XmlReader.Create(xmlPath, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 8 * 1024 * 1024
        });
        var document = XDocument.Load(reader);
        var appInfo = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "AppInfo");
        var executable = FindChild(FindChild(appInfo, "Signature"), "ExecutableName")?.Value.Trim()
            ?? FindChild(appInfo, "ExecutableName")?.Value.Trim() ?? string.Empty;
        var name = FindChild(FindChild(appInfo, "Signature"), "Name")?.Value.Trim();
        if (string.IsNullOrWhiteSpace(executable))
            throw new InvalidDataException("This XML file does not contain an application executable name.");

        var profile = new ProfileDefinition
        {
            Name = string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(xmlPath) : name,
            Executable = executable
        };
        var warnings = new List<string>();
        var imported = 0;
        var actionCatalog = document.Descendants()
            .Where(e => e.Name.LocalName == "ButtonAction")
            .Select(e => (Id: FindChild(e, "ID")?.Value.Trim(), Element: e))
            .Where(a => !string.IsNullOrEmpty(a.Id))
            .GroupBy(a => a.Id!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Element, StringComparer.OrdinalIgnoreCase);
        if (actionCatalog.Values.Any(action => action.Descendants().Any(element =>
            element.Name.LocalName is "Image" or "Icon")))
            warnings.Add("Icons referenced by this XML were not imported; choose original or user-supplied images.");
        var seen = new HashSet<(int Key, bool IsLong)>();

        foreach (var button in document.Descendants().Where(e => e.Name.LocalName == "Button"))
        {
            var source = FindChild(FindChild(button, "Input"), "ActionID")?.Value.Trim() ?? string.Empty;
            var match = HidButtonId.Match(source);
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out var logicalKey)) continue;
            var isLong = logicalKey is >= 18 and <= 22;
            var key = isLong ? logicalKey - 5 : logicalKey;
            if (key < 1 || key > 128) continue;
            var slot = isLong ? $"Button {key} hold (HID {logicalKey})" : $"Button {key}";
            if (!seen.Add((key, isLong)))
            {
                warnings.Add($"{slot} occurs in multiple application contexts; only the first mapping was imported.");
                continue;
            }
            var outputId = FindChild(FindChild(button, "Output"), "ActionID")?.Value.Trim() ?? string.Empty;
            var binding = profile.GetOrCreateButton(key);
            var description = actionCatalog.TryGetValue(outputId, out var actionElement)
                ? FindChild(actionElement, "Name")?.Value.Trim() : null;
            var label = string.IsNullOrWhiteSpace(description) ? outputId : description;
            if (isLong) binding.LongLabel = label;
            else binding.ShortLabel = label;

            var action = ConvertAction(outputId, actionElement, executable, slot, warnings);
            if (isLong) binding.LongAction = action;
            else binding.ShortAction = action;
            if (action.Kind != ButtonActionKind.None) imported++;
        }

        foreach (var axis in document.Descendants().Where(e => e.Name.LocalName == "Axis"))
        {
            var inputId = FindChild(FindChild(axis, "Input"), "ActionID")?.Value.Trim();
            var control = inputId switch
            {
                "HIDMultiAxis_Tx" => profile.Axes.Tx,
                "HIDMultiAxis_Ty" => profile.Axes.Ty,
                "HIDMultiAxis_Tz" => profile.Axes.Tz,
                "HIDMultiAxis_Rx" => profile.Axes.Rx,
                "HIDMultiAxis_Ry" => profile.Axes.Ry,
                "HIDMultiAxis_Rz" => profile.Axes.Rz,
                _ => null
            };
            if (control is null) continue;
            if (bool.TryParse(FindChild(axis, "Enabled")?.Value, out var enabled)) control.Enabled = enabled;
            if (bool.TryParse(FindChild(FindChild(axis, "Output"), "Reversed")?.Value, out var reversed))
                control.Inverted = reversed;
        }
        if (profile.Buttons.Count == 0) warnings.Add("No button mappings were found in this XML file.");
        profile.Validate();
        return new ProfileImportPreview(profile, warnings, imported);
    }

    private static ButtonAction ConvertAction(string outputId, XElement? catalogEntry, string executable,
        string slot, List<string> warnings)
    {
        if (catalogEntry is not null && string.Equals(catalogEntry.Attribute("Type")?.Value, "AppCommand", StringComparison.OrdinalIgnoreCase))
        {
            var command = FindChild(catalogEntry, "AppCmdID")?.Value.Trim();
            var normalized = command?.Trim().ToLowerInvariant();
            var supportedView = normalized is "front" or "back" or "left" or "right" or "top" or "bottom" or "iso" or "fit" or "home"
                ? normalized : null;
            var hasViewAdapter = executable.Contains("fusion", StringComparison.OrdinalIgnoreCase)
                || executable.Contains("solidcraft", StringComparison.OrdinalIgnoreCase);
            if (hasViewAdapter && supportedView is not null)
                return new ButtonAction { Kind = ButtonActionKind.AppCommand, Value = supportedView };
        }
        if (!string.IsNullOrWhiteSpace(outputId))
            warnings.Add($"{slot}: '{outputId}' needs manual remapping; its label was imported.");
        return new ButtonAction();
    }

    private static XElement? FindChild(XElement? parent, string name) =>
        parent?.Elements().FirstOrDefault(e => e.Name.LocalName == name);
}

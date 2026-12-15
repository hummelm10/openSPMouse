using System.Text.Json.Serialization;

namespace OpenSPMouse.Core.Profiles;

public sealed class ProfileDocument
{
    public const int CurrentSchemaVersion = 3;
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public int LcdBrightnessPercent { get; set; } = 100;
    public List<ProfileDefinition> Profiles { get; set; } = [ProfileDefinition.CreateGlobal()];

    public ProfileDefinition GlobalProfile => Profiles.First(p => p.IsGlobal);

    public ProfileDefinition ForExecutable(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath)) return GlobalProfile;
        var fileName = Path.GetFileName(executablePath);
        return Profiles.FirstOrDefault(p => !p.IsGlobal &&
            (string.Equals(p.Executable, executablePath, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(p.Executable, fileName, StringComparison.OrdinalIgnoreCase))) ?? GlobalProfile;
    }

    /// <summary>An application can override individual physical keys while inheriting the rest.</summary>
    public ButtonBinding? ResolveButton(ProfileDefinition profile, int key) =>
        profile.Buttons.FirstOrDefault(b => b.Key == key) ??
        (profile.IsGlobal ? null : GlobalProfile.Buttons.FirstOrDefault(b => b.Key == key));

    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported profile schema version {SchemaVersion}.");
        if (LcdBrightnessPercent is < 0 or > 100)
            throw new InvalidDataException("LCD brightness must be between 0 and 100 percent.");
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
    /// <summary>Executable file name or absolute path. Empty for the global profile.</summary>
    public string Executable { get; set; } = string.Empty;
    public bool IsGlobal { get; set; }
    public AxisConfiguration Axes { get; set; } = new();
    public List<ButtonBinding> Buttons { get; set; } = [];
    public MitCadNavigationMode MitCadNavigationMode { get; set; } =
        global::OpenSPMouse.Core.Profiles.MitCadNavigationMode.NativeDevice;

    public static ProfileDefinition CreateGlobal() => new()
    {
        Name = "Global",
        IsGlobal = true,
        // The key values are one-based HID button bit positions. The five LCD keys
        // (13-17) intentionally start unassigned so users can name their own pages.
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

    private static ButtonBinding Default(int key, string label, ButtonActionKind kind, string value = "") =>
        new() { Key = key, ShortLabel = label, ShortAction = new ButtonAction { Kind = kind, Value = value } };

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
        if (!IsGlobal && string.IsNullOrWhiteSpace(Executable))
            throw new InvalidDataException($"Profile '{Name}' needs an executable name or path.");
        if (Buttons.Any(b => b.Key < 1 || b.Key > 128) || Buttons.Select(b => b.Key).Distinct().Count() != Buttons.Count)
            throw new InvalidDataException($"Profile '{Name}' has invalid or duplicate button numbers.");
        if (!Enum.IsDefined<MitCadNavigationMode>(MitCadNavigationMode))
            throw new InvalidDataException($"Profile '{Name}' has an unsupported MitCad navigation mode.");
        Axes.Validate();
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

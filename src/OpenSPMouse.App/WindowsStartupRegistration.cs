using System.IO;
using Microsoft.Win32;

namespace OpenSPMouse.App;

/// <summary>Owns only OpenSPMouse's per-user Windows sign-in entry.</summary>
public sealed class WindowsStartupRegistration
{
    public const string ValueName = "OpenSPMouse.SpacePilotPro";
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private readonly IStartupRunValueStore _store;

    public WindowsStartupRegistration() : this(new RegistryStartupRunValueStore()) { }

    public WindowsStartupRegistration(IStartupRunValueStore store) =>
        _store = store ?? throw new ArgumentNullException(nameof(store));

    public bool IsEnabledFor(string executablePath) =>
        string.Equals(_store.Read(), CommandFor(executablePath),
            StringComparison.OrdinalIgnoreCase);

    public void SetEnabled(bool enabled, string executablePath)
    {
        if (enabled)
        {
            var command = CommandFor(executablePath);
            if (!string.Equals(_store.Read(), command, StringComparison.OrdinalIgnoreCase))
                _store.Write(command);
        }
        else if (_store.Read() is not null)
            _store.Delete();
    }

    public static string CommandFor(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath) ||
            !Path.IsPathFullyQualified(executablePath) ||
            !string.Equals(Path.GetFileName(executablePath), "OpenSPMouse.App.exe",
                StringComparison.OrdinalIgnoreCase) ||
            executablePath.IndexOfAny(['"', '\r', '\n']) >= 0)
            throw new ArgumentException("The startup executable path must be the full OpenSPMouse.App.exe path.",
                nameof(executablePath));
        var command = '"' + Path.GetFullPath(executablePath) + '"';
        if (command.Length > 260)
            throw new ArgumentException("The startup command exceeds Windows' 260-character limit.",
                nameof(executablePath));
        return command;
    }
}

public interface IStartupRunValueStore
{
    string? Read();
    void Write(string command);
    void Delete();
}

public sealed class RegistryStartupRunValueStore : IStartupRunValueStore
{
    public string? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(WindowsStartupRegistration.RunKeyPath);
        return key?.GetValue(WindowsStartupRegistration.ValueName) as string;
    }

    public void Write(string command)
    {
        using var key = Registry.CurrentUser.CreateSubKey(
            WindowsStartupRegistration.RunKeyPath, writable: true)
            ?? throw new InvalidOperationException("The Windows startup registry key is unavailable.");
        key.SetValue(WindowsStartupRegistration.ValueName, command, RegistryValueKind.String);
    }

    public void Delete()
    {
        using var key = Registry.CurrentUser.OpenSubKey(
            WindowsStartupRegistration.RunKeyPath, writable: true);
        key?.DeleteValue(WindowsStartupRegistration.ValueName, throwOnMissingValue: false);
    }
}

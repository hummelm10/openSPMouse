using System.Runtime.InteropServices;

namespace OpenSPMouse.App.Integrations;

/// <summary>Sends a simple key chord to the current foreground application.</summary>
public static class ShortcutSender
{
    private const uint InputKeyboard = 1;
    private const uint KeyboardExtendedKey = 0x0001;
    private const uint KeyboardKeyUp = 0x0002;
    private static readonly int[] ModifierKeys =
        [0x10, 0x11, 0x12, 0x5B, 0x5C, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5];

    public static bool Send(string chord)
    {
        if (string.IsNullOrWhiteSpace(chord)) return false;
        var keys = chord.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(ParseVirtualKey).ToArray();
        if (keys.Length == 0 || keys.Any(key => key == 0)) return false;
        var events = new Input[keys.Length * 2];
        for (var i = 0; i < keys.Length; i++) events[i] = Create(keys[i], false);
        for (var i = 0; i < keys.Length; i++) events[keys.Length + i] = Create(keys[keys.Length - i - 1], true);
        var sent = SendInput((uint)events.Length, events, Marshal.SizeOf<Input>());
        if (sent == events.Length) return true;
        // A partial insertion could leave a synthetic modifier or arrow down.
        // Release every member of the chord, including the part that failed.
        var releases = new Input[keys.Length];
        for (var i = 0; i < keys.Length; i++)
            releases[i] = Create(keys[keys.Length - i - 1], true);
        _ = SendInput((uint)releases.Length, releases, Marshal.SizeOf<Input>());
        return false;
    }

    public static bool KeyDown(string keyName) => SendSingle(keyName, false);
    public static bool KeyUp(string keyName) => SendSingle(keyName, true);

    public static bool AnyModifierDown() =>
        ModifierKeys.Any(key => (GetAsyncKeyState(key) & 0x8000) != 0);

    private static bool SendSingle(string keyName, bool up)
    {
        var key = ParseVirtualKey(keyName);
        if (key == 0) return false;
        return SendInput(1, [Create(key, up)], Marshal.SizeOf<Input>()) == 1;
    }

    private static Input Create(ushort key, bool up) => new()
    {
        Type = InputKeyboard,
        Data = new InputData { Keyboard = new KeyboardInput
        {
            VirtualKey = key,
            Flags = (up ? KeyboardKeyUp : 0) | (IsExtended(key) ? KeyboardExtendedKey : 0)
        } }
    };

    private static bool IsExtended(ushort key) => key is >= 0x21 and <= 0x28 or 0x2D or 0x2E;

    private static ushort ParseVirtualKey(string name)
    {
        var key = name.Trim().ToUpperInvariant();
        if (key.Length == 1)
        {
            var c = key[0];
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') return c;
        }
        if (key.StartsWith('F') && int.TryParse(key[1..], out var f) && f is >= 1 and <= 24)
            return (ushort)(0x70 + f - 1);
        return key switch
        {
            "CTRL" or "CONTROL" => 0x11, "SHIFT" => 0x10, "ALT" => 0x12, "WIN" or "WINDOWS" => 0x5B,
            "ENTER" or "RETURN" => 0x0D, "ESC" or "ESCAPE" => 0x1B, "SPACE" => 0x20,
            "TAB" => 0x09, "BACKSPACE" => 0x08, "DELETE" or "DEL" => 0x2E,
            "HOME" => 0x24, "END" => 0x23, "PAGEUP" => 0x21, "PAGEDOWN" => 0x22,
            "LEFT" => 0x25, "UP" => 0x26, "RIGHT" => 0x27, "DOWN" => 0x28,
            "PLUS" => 0xBB, "MINUS" => 0xBD, "COMMA" => 0xBC, "PERIOD" => 0xBE,
            _ => 0
        };
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [StructLayout(LayoutKind.Sequential)]
    private struct Input { public uint Type; public InputData Data; }

    [StructLayout(LayoutKind.Explicit, Size = 32)]
    private struct InputData { [FieldOffset(0)] public KeyboardInput Keyboard; }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }
}

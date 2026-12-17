using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OpenSPMouse.OnshapeMotion;

/// <summary>
/// Yields immediately to a real mouse or a browser-switching key. Low-level
/// hooks run on the experiment's dispatcher thread. Injected mouse events are
/// ignored so our own drag does not trip the guard.
/// </summary>
internal sealed class HumanInputGuard : IDisposable
{
    private const int WhKeyboardLl = 13, WhMouseLl = 14;
    private const int WmKeyDown = 0x0100, WmSysKeyDown = 0x0104;
    private const int WmMouseMove = 0x0200, WmMouseWheel = 0x020A,
        WmMouseHWheel = 0x020E;
    private const int VkTab = 0x09, VkEscape = 0x1B;
    private const int VkControl = 0x11, VkLControl = 0xA2, VkRControl = 0xA3;
    private const int VkMenu = 0x12, VkLMenu = 0xA4, VkRMenu = 0xA5;
    private readonly HookCallback _mouseCallback;
    private readonly HookCallback _keyboardCallback;
    private nint _mouseHook, _keyboardHook;
    private int _interrupted;
    private long _blockedUntil;
    private int _humanMoves, _humanClicks, _humanWheels;
    private int _humanSwitchKeys, _injectedMouse, _injectedKeyboard;

    public HumanInputGuard()
    {
        _mouseCallback = OnMouse;
        _keyboardCallback = OnKeyboard;
        var module = GetModuleHandle(null);
        _mouseHook = SetWindowsHookEx(WhMouseLl, _mouseCallback, module, 0);
        if (_mouseHook == 0)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Mouse guard unavailable.");
        _keyboardHook = SetWindowsHookEx(WhKeyboardLl, _keyboardCallback, module, 0);
        if (_keyboardHook == 0)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = 0;
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Keyboard guard unavailable.");
        }
    }

    public bool IsClear => Volatile.Read(ref _interrupted) == 0 &&
                           Stopwatch.GetTimestamp() >= Volatile.Read(ref _blockedUntil);
    public bool IsInterrupted => Volatile.Read(ref _interrupted) != 0;
    public bool IsSettling => Stopwatch.GetTimestamp() < Volatile.Read(ref _blockedUntil);
    public HookCounters Counters => new(
        Volatile.Read(ref _humanMoves), Volatile.Read(ref _humanClicks),
        Volatile.Read(ref _humanWheels), Volatile.Read(ref _humanSwitchKeys),
        Volatile.Read(ref _injectedMouse), Volatile.Read(ref _injectedKeyboard));

    public void Interrupt() => Interlocked.Exchange(ref _interrupted, 1);

    public void AllowAfterCapRest()
    {
        // Longer than the extension's post-switch confirmation interval. A
        // tab signal must settle before cap movement may resume.
        Volatile.Write(ref _blockedUntil,
            Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * 1.75));
        Interlocked.Exchange(ref _interrupted, 0);
    }

    private nint OnMouse(int code, nint message, nint data)
    {
        if (code >= 0)
        {
            var hook = Marshal.PtrToStructure<MouseHookData>(data);
            if ((hook.Flags & 1) != 0)
                Interlocked.Increment(ref _injectedMouse);
            else
            {
                if (message == WmMouseMove) Interlocked.Increment(ref _humanMoves);
                else if (message is WmMouseWheel or WmMouseHWheel)
                    Interlocked.Increment(ref _humanWheels);
                else Interlocked.Increment(ref _humanClicks);
                Interrupt();
            }
        }
        return CallNextHookEx(_mouseHook, code, message, data);
    }

    private nint OnKeyboard(int code, nint message, nint data)
    {
        if (code >= 0 && message is WmKeyDown or WmSysKeyDown)
        {
            var hook = Marshal.PtrToStructure<KeyboardHookData>(data);
            if ((hook.Flags & 0x10) != 0)
                Interlocked.Increment(ref _injectedKeyboard);
            else if (hook.VkCode is VkTab or VkEscape or VkControl or VkLControl or
                     VkRControl or VkMenu or VkLMenu or VkRMenu)
            {
                Interlocked.Increment(ref _humanSwitchKeys);
                Interrupt();
            }
        }
        return CallNextHookEx(_keyboardHook, code, message, data);
    }

    public void Dispose()
    {
        if (_keyboardHook != 0) UnhookWindowsHookEx(_keyboardHook);
        if (_mouseHook != 0) UnhookWindowsHookEx(_mouseHook);
        _keyboardHook = _mouseHook = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseHookData
    {
        public MousePoint Point;
        public uint MouseData, Flags, Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MousePoint
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardHookData
    {
        public uint VkCode, ScanCode, Flags, Time;
        public nuint ExtraInfo;
    }

    private delegate nint HookCallback(int code, nint message, nint data);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookEx(int idHook, HookCallback callback,
        nint module, uint threadId);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hook, int code, nint message,
        nint data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? moduleName);
}

internal readonly record struct HookCounters(int HumanMoves, int HumanClicks,
    int HumanWheels, int HumanSwitchKeys, int InjectedMouse,
    int InjectedKeyboard);

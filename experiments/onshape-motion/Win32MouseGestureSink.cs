using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OpenSPMouse.OnshapeMotion;

public enum PointerBlockReason
{
    None,
    HumanInput,
    SettlingAfterRest,
    OutsideBrowserInterior,
    BrowserWindowUnavailable,
    CursorUnavailable,
    MouseButtonHeld,
    ModifierHeld
}

/// <summary>
/// Sends only documented right/middle drag and wheel input. The caller must
/// gate every frame on the exact foreground Onshape tab. No keyboard modifiers
/// are injected, and release is attempted on all exit paths.
/// </summary>
public sealed class Win32MouseGestureSink : IMouseGestureSink, IDisposable
{
    private const uint InputMouse = 0;
    private const uint MouseMove = 0x0001;
    private const uint RightDown = 0x0008;
    private const uint RightUp = 0x0010;
    private const uint MiddleDown = 0x0020;
    private const uint MiddleUp = 0x0040;
    private const uint MouseWheel = 0x0800;
    private const int VkEscape = 0x1B;
    private const int VkLeft = 0x01;
    private const int VkRight = 0x02;
    private const int VkMiddle = 0x04;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkTab = 0x09;
    private readonly HumanInputGuard _human = new();
    private MouseDragButton? _held;
    private bool _pointerInterrupted;
    public PointerBlockReason BlockReason { get; private set; }
    public int DragStarts { get; private set; }
    public int Moves { get; private set; }
    public int Wheels { get; private set; }
    internal HookCounters HookCounters => _human.Counters;

    public bool PointerAvailable(nint browserWindow)
    {
        if (_human.IsInterrupted)
            return Block(PointerBlockReason.HumanInput);
        if (_pointerInterrupted)
            return Block(PointerBlockReason.OutsideBrowserInterior);
        if (_human.IsSettling)
            return Block(PointerBlockReason.SettlingAfterRest);
        if (browserWindow == 0)
            return Block(PointerBlockReason.BrowserWindowUnavailable);
        if (!GetCursorPos(out var cursor) || !GetWindowRect(browserWindow, out var bounds))
            return Block(PointerBlockReason.CursorUnavailable);
        if ((GetAsyncKeyState(VkControl) & 0x8000) != 0 ||
            (GetAsyncKeyState(VkMenu) & 0x8000) != 0 ||
            (GetAsyncKeyState(VkTab) & 0x8000) != 0)
        {
            _human.Interrupt();
            return Block(PointerBlockReason.ModifierHeld);
        }
        if ((GetAsyncKeyState(VkLeft) & 0x8000) != 0 ||
            (_held != MouseDragButton.Right &&
             (GetAsyncKeyState(VkRight) & 0x8000) != 0) ||
            (_held != MouseDragButton.Middle &&
             (GetAsyncKeyState(VkMiddle) & 0x8000) != 0))
        {
            _human.Interrupt();
            return Block(PointerBlockReason.MouseButtonHeld);
        }

        // A conservative browser-interior gate, not an assertion about the
        // location of Onshape's canvas. The tester parks the pointer on a model.
        var inside = cursor.X >= bounds.Left + 90 && cursor.X <= bounds.Right - 90 &&
                     cursor.Y >= bounds.Top + 160 && cursor.Y <= bounds.Bottom - 90;
        if (!inside)
        {
            _pointerInterrupted = true;
            return Block(PointerBlockReason.OutsideBrowserInterior);
        }
        BlockReason = PointerBlockReason.None;
        return true;
    }

    private bool Block(PointerBlockReason reason)
    {
        BlockReason = reason;
        return false;
    }

    public void AllowPointerAfterCapRest()
    {
        // An ordinary cap stop must not restart the 1.75-second wait. Only a
        // physical takeover or cursor-boundary interruption needs settling.
        if (!_pointerInterrupted && !_human.IsInterrupted) return;
        _pointerInterrupted = false;
        _human.AllowAfterCapRest();
    }

    public static bool EscapePressed => (GetAsyncKeyState(VkEscape) & 0x8000) != 0;

    public static bool TryForegroundBrowser(out nint window, out string? executable)
    {
        window = GetForegroundWindow();
        executable = null;
        if (window == 0) return false;
        GetWindowThreadProcessId(window, out var pid);
        if (pid == 0) return false;
        try
        {
            using var process = Process.GetProcessById((int)pid);
            var name = process.ProcessName + ".exe";
            if (!string.Equals(name, "chrome.exe", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(name, "msedge.exe", StringComparison.OrdinalIgnoreCase))
                return false;
            executable = name;
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (Win32Exception) { return false; }
    }

    public void BeginDrag(DragKind kind, MouseDragButton button)
    {
        if (kind is not (DragKind.Rotate or DragKind.Pan))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (_held == button) return;
        ReleaseAll();
        var vk = button == MouseDragButton.Right ? VkRight : VkMiddle;
        if ((GetAsyncKeyState(vk) & 0x8000) != 0)
            throw new InvalidOperationException("The mouse button is already held by the user.");
        Send(button == MouseDragButton.Right ? RightDown : MiddleDown);
        _held = button;
        DragStarts++;
    }

    public void Move(int dx, int dy)
    {
        if (_held is null) throw new InvalidOperationException("No drag is active.");
        if (dx == 0 && dy == 0) return;
        Send(MouseMove, dx, dy);
        Moves++;
    }

    public void Wheel(int delta)
    {
        if (delta != 0)
        {
            Send(MouseWheel, data: unchecked((uint)delta));
            Wheels++;
        }
    }

    public void ReleaseAll()
    {
        var held = _held;
        if (held is null) return;
        // Never release a button that this experiment did not press.
        Send(held == MouseDragButton.Right ? RightUp : MiddleUp);
        _held = null;
    }

    public void Dispose()
    {
        // A transient SendInput failure must not discard ownership before a
        // retry. The next normal exit path also retries ReleaseAll.
        for (var attempt = 0; attempt < 3 && _held is not null; attempt++)
        {
            try { ReleaseAll(); }
            catch (Win32Exception) { Thread.Sleep(10); }
        }
        _human.Dispose();
    }

    public static (int Size, int MouseOffset) InputLayout =>
        (Marshal.SizeOf<Input>(), (int)Marshal.OffsetOf<Input>(nameof(Input.Mouse)));

    private static void Send(uint flags, int dx = 0, int dy = 0, uint data = 0)
    {
        Input[] input = [new()
        {
            Type = InputMouse,
            Mouse = new MouseInput
            {
                Dx = dx, Dy = dy, Data = data, Flags = flags
            }
        }];
        if (SendInput(1, input, Marshal.SizeOf<Input>()) != 1)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Mouse input injection failed.");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int Dx, Dy;
        public uint Data, Flags, Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
}

using System.Runtime.InteropServices;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.App.Integrations;

/// <summary>Sends a mapped mouse click or one wheel detent to the foreground app.</summary>
public static class MouseSender
{
    private const uint InputMouse = 0;
    private const uint LeftDown = 0x0002;
    private const uint LeftUp = 0x0004;
    private const uint RightDown = 0x0008;
    private const uint RightUp = 0x0010;
    private const uint MiddleDown = 0x0020;
    private const uint MiddleUp = 0x0040;
    private const uint Wheel = 0x0800;
    private const int WheelDetent = 120;

    public static bool Send(ButtonActionKind kind)
    {
        Input[] events = kind switch
        {
            ButtonActionKind.MouseLeftClick => [Create(LeftDown), Create(LeftUp)],
            ButtonActionKind.MouseRightClick => [Create(RightDown), Create(RightUp)],
            ButtonActionKind.MouseMiddleClick => [Create(MiddleDown), Create(MiddleUp)],
            ButtonActionKind.WheelUp => [Create(Wheel, WheelDetent)],
            ButtonActionKind.WheelDown => [Create(Wheel, -WheelDetent)],
            _ => []
        };
        return events.Length > 0
            && SendInput((uint)events.Length, events, Marshal.SizeOf<Input>()) == events.Length;
    }

    private static Input Create(uint flags, int wheelData = 0) => new()
    {
        Type = InputMouse,
        Data = new InputData
        {
            Mouse = new MouseInput { MouseData = unchecked((uint)wheelData), Flags = flags }
        }
    };

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputData Data;
    }

    [StructLayout(LayoutKind.Explicit, Size = 32)]
    private struct InputData
    {
        [FieldOffset(0)] public MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }
}

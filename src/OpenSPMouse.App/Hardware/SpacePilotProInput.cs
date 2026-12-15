using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using OpenSPMouse.Core;

namespace OpenSPMouse.App.Hardware;

/// <summary>Receives SpacePilot Pro input through the Windows Raw Input HID stack.</summary>
public sealed class SpacePilotProInput : IDisposable
{
    private const int WmInput = 0x00FF;
    private const int WmInputDeviceChange = 0x00FE;
    private const uint RidInput = 0x10000003;
    private const uint RidiDeviceName = 0x20000007;
    private const uint RimTypeHid = 2;
    private const uint RidevInputSink = 0x00000100;
    private const uint RidevDevNotify = 0x00002000;
    private const uint RidevRemove = 0x00000001;

    private readonly SpacePilotProReportParser _parser = new();
    private readonly List<ButtonEvent> _buttonChanges = [];
    private HwndSource? _source;
    private DispatcherTimer? _motionTimer;
    private IntPtr _deviceHandle;
    private DateTime _lastMotionUtc;
    private bool _motionDirty;
    private bool _sentRest = true;
    private bool _disposed;

    public event Action<MotionFrame>? MotionReceived;
    public event Action<ButtonEvent>? ButtonChanged;
    public event Action<bool>? ConnectionChanged;

    public bool IsConnected => _deviceHandle != IntPtr.Zero;

    /// <summary>Start on the WPF UI thread; events are raised on that thread.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_source is not null)
            return;

        var parameters = new HwndSourceParameters("OpenSPMouse Raw Input")
        {
            Width = 1,
            Height = 1,
            WindowStyle = 0,
            PositionX = -32000,
            PositionY = -32000
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
        RawInputDevice registration = new()
        {
            UsagePage = 0x01,
            Usage = 0x08,
            Flags = RidevInputSink | RidevDevNotify,
            Target = _source.Handle
        };
        if (!RegisterRawInputDevices([registration], 1, (uint)Marshal.SizeOf<RawInputDevice>()))
        {
            int error = Marshal.GetLastWin32Error();
            _source.RemoveHook(WndProc);
            _source.Dispose();
            _source = null;
            throw new System.ComponentModel.Win32Exception(error, "RegisterRawInputDevices failed");
        }

        _motionTimer = new DispatcherTimer(DispatcherPriority.Input, _source.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _motionTimer.Tick += OnMotionTimer;
        _motionTimer.Start();
        RefreshDevice();
    }

    public void Stop()
    {
        _motionTimer?.Stop();
        if (_motionTimer is not null)
            _motionTimer.Tick -= OnMotionTimer;
        _motionTimer = null;
        if (_source is not null)
        {
            RawInputDevice removal = new() { UsagePage = 0x01, Usage = 0x08, Flags = RidevRemove };
            RegisterRawInputDevices([removal], 1, (uint)Marshal.SizeOf<RawInputDevice>());
            _source.RemoveHook(WndProc);
            _source.Dispose();
            _source = null;
        }
        SetDevice(IntPtr.Zero);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        Stop();
        _disposed = true;
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmInput)
        {
            ReadInput(lParam);
        }
        else if (message == WmInputDeviceChange)
        {
            if (wParam == new IntPtr(1) && IsOurDevice(lParam))
                SetDevice(lParam);
            else if (wParam == new IntPtr(2) && lParam == _deviceHandle)
                SetDevice(IntPtr.Zero);
        }
        return IntPtr.Zero;
    }

    private void ReadInput(IntPtr rawInput)
    {
        uint size = 0;
        uint headerSize = (uint)Marshal.SizeOf<RawInputHeader>();
        if (GetRawInputData(rawInput, RidInput, IntPtr.Zero, ref size, headerSize) == uint.MaxValue ||
            size < headerSize + 8 || size > 65536)
            return;

        IntPtr memory = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(rawInput, RidInput, memory, ref size, headerSize) == uint.MaxValue)
                return;
            RawInputHeader header = Marshal.PtrToStructure<RawInputHeader>(memory);
            if (header.Type != RimTypeHid)
                return;
            if (header.Device != _deviceHandle)
            {
                if (!IsOurDevice(header.Device))
                    return;
                SetDevice(header.Device);
            }

            int offset = (int)headerSize;
            uint reportSize = (uint)Marshal.ReadInt32(memory, offset);
            uint count = (uint)Marshal.ReadInt32(memory, offset + 4);
            if (reportSize == 0 || reportSize > 1024 || count > 32 ||
                (ulong)offset + 8UL + (ulong)reportSize * count > size)
                return;

            for (int i = 0; i < count; i++)
            {
                byte[] report = new byte[reportSize];
                Marshal.Copy(IntPtr.Add(memory, offset + 8 + i * (int)reportSize), report, 0, report.Length);
                bool motionChanged = _parser.Apply(report, _buttonChanges);
                if (report.Length >= 7 && report[0] is 1 or 2)
                    _lastMotionUtc = DateTime.UtcNow;
                if (motionChanged)
                {
                    _motionDirty = true;
                }
                foreach (ButtonEvent change in _buttonChanges)
                    ButtonChanged?.Invoke(change);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }

    private void OnMotionTimer(object? sender, EventArgs args)
    {
        if (!IsConnected)
            return;
        if (DateTime.UtcNow - _lastMotionUtc > TimeSpan.FromMilliseconds(120) &&
            !_parser.CurrentMotion.IsZero)
        {
            _parser.ClearMotion();
            _motionDirty = true;
        }

        MotionFrame frame = _parser.CurrentMotion;
        if (_motionDirty || (!frame.IsZero && !_sentRest))
        {
            MotionReceived?.Invoke(frame);
            _sentRest = frame.IsZero;
            _motionDirty = false;
        }
    }

    private void RefreshDevice()
    {
        uint count = 0;
        uint entrySize = (uint)Marshal.SizeOf<RawInputDeviceList>();
        if (GetRawInputDeviceList(IntPtr.Zero, ref count, entrySize) == uint.MaxValue || count == 0 || count > 1024)
        {
            SetDevice(IntPtr.Zero);
            return;
        }
        IntPtr memory = Marshal.AllocHGlobal((int)(count * entrySize));
        try
        {
            if (GetRawInputDeviceList(memory, ref count, entrySize) == uint.MaxValue)
                return;
            for (int i = 0; i < count; i++)
            {
                RawInputDeviceList item = Marshal.PtrToStructure<RawInputDeviceList>(IntPtr.Add(memory, i * (int)entrySize));
                if (item.Type == RimTypeHid && IsOurDevice(item.Device))
                {
                    SetDevice(item.Device);
                    return;
                }
            }
            SetDevice(IntPtr.Zero);
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }

    private static bool IsOurDevice(IntPtr device)
    {
        if (device == IntPtr.Zero)
            return false;
        uint chars = 0;
        if (GetRawInputDeviceInfo(device, RidiDeviceName, IntPtr.Zero, ref chars) == uint.MaxValue ||
            chars == 0 || chars > 4096)
            return false;
        IntPtr memory = Marshal.AllocHGlobal(checked((int)(chars + 1) * 2));
        try
        {
            if (GetRawInputDeviceInfo(device, RidiDeviceName, memory, ref chars) == uint.MaxValue)
                return false;
            string path = Marshal.PtrToStringUni(memory) ?? "";
            return path.Contains("VID_046D&PID_C629", StringComparison.OrdinalIgnoreCase) &&
                   path.Contains("MI_01", StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }

    private void SetDevice(IntPtr device)
    {
        if (_deviceHandle == device)
            return;
        bool hadMotion = !_parser.CurrentMotion.IsZero || !_sentRest;
        IReadOnlyList<ButtonEvent> releases = _parser.Reset();
        bool wasConnected = IsConnected;
        if (wasConnected)
        {
            // Consumers must clear pending press actions before synthetic key-up
            // events arrive; otherwise unplugging can execute a mapped shortcut.
            _deviceHandle = IntPtr.Zero;
            ConnectionChanged?.Invoke(false);
        }
        _motionDirty = false;
        _sentRest = true;
        _lastMotionUtc = DateTime.UtcNow;
        if (hadMotion)
            MotionReceived?.Invoke(MotionFrame.Zero);
        foreach (ButtonEvent release in releases)
            ButtonChanged?.Invoke(release);
        _deviceHandle = device;
        if (device != IntPtr.Zero)
            ConnectionChanged?.Invoke(true);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDeviceList
    {
        public IntPtr Device;
        public uint Type;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader
    {
        public uint Type;
        public uint Size;
        public IntPtr Device;
        public IntPtr WParam;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterRawInputDevices([In] RawInputDevice[] devices, uint number, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(IntPtr rawInput, uint command, IntPtr data, ref uint size, uint headerSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceList(IntPtr devices, ref uint count, uint size);

    [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", SetLastError = true)]
    private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, IntPtr data, ref uint size);
}

using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace OpenSPMouse.App.Hardware;

/// <summary>WinUSB transport for the SpacePilot Pro's vendor-specific LCD interface (MI_00).</summary>
public sealed class SpacePilotProDisplay : IDisposable
{
    public const int Width = 320;
    public const int Height = 240;
    public const int Rgb565Bytes = Width * Height * 2;
    public const int TransferBytes = 512 + Rgb565Bytes;

    private const byte FramePipe = 0x02;
    private const byte BezelPipe = 0x81;
    private const uint PipeTransferTimeout = 0x03;
    private const uint DigcfPresent = 0x00000002;
    private const uint DigcfDeviceInterface = 0x00000010;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint OpenExisting = 3;
    private const uint FileAttributeNormal = 0x00000080;
    private const uint FileFlagOverlapped = 0x40000000;

    private static readonly byte[] HeaderPrefix =
        [0x10, 0x0F, 0x00, 0x58, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x3F, 0x01, 0xEF, 0x00];

    private readonly object _connectionGate = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private SafeFileHandle? _device;
    private IntPtr _interface;
    private CancellationTokenSource? _bezelCancellation;
    private Task? _bezelTask;
    private volatile bool _connectionLost;
    private bool _disposed;

    public event Action<ushort>? BezelMaskChanged;
    public bool IsConnected => !_connectionLost && _interface != IntPtr.Zero &&
                               _device is { IsInvalid: false, IsClosed: false };
    public string? LastError { get; private set; }

    /// <summary>Discover the WinUSB interface installed for USB\VID_046D&PID_C629&MI_00.</summary>
    public bool TryOpen()
    {
        lock (_connectionGate)
            return TryOpenCore();
    }

    private bool TryOpenCore()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsConnected)
            return true;

        if (_interface != IntPtr.Zero)
            CloseConnectionCore();

        LastError = null;
        foreach (Guid guid in FindInterfaceGuids())
        {
            foreach (string path in EnumeratePaths(guid))
            {
                if (!path.Contains("vid_046d&pid_c629&mi_00", StringComparison.OrdinalIgnoreCase))
                    continue;

                SafeFileHandle file = CreateFile(path, GenericRead | GenericWrite,
                    FileShare.ReadWrite, IntPtr.Zero, OpenExisting,
                    FileAttributeNormal | FileFlagOverlapped, IntPtr.Zero);
                if (file.IsInvalid)
                {
                    LastError = "Open LCD interface failed: " + new Win32Exception(Marshal.GetLastWin32Error()).Message;
                    file.Dispose();
                    continue;
                }
                if (!WinUsb_Initialize(file, out IntPtr usb))
                {
                    LastError = "WinUSB initialization failed: " + new Win32Exception(Marshal.GetLastWin32Error()).Message;
                    file.Dispose();
                    continue;
                }

                _device = file;
                _interface = usb;
                _connectionLost = false;
                uint frameTimeout = 1500;
                if (!WinUsb_SetPipePolicy(usb, FramePipe, PipeTransferTimeout, sizeof(uint), ref frameTimeout))
                {
                    LastError = $"Could not set LCD frame timeout: {new Win32Exception(Marshal.GetLastWin32Error()).Message}";
                    CloseConnectionCore();
                    continue;
                }
                uint bezelTimeout = 250;
                if (!WinUsb_SetPipePolicy(usb, BezelPipe, PipeTransferTimeout, sizeof(uint), ref bezelTimeout))
                {
                    LastError = $"Could not set LCD bezel timeout: {new Win32Exception(Marshal.GetLastWin32Error()).Message}";
                    CloseConnectionCore();
                    continue;
                }
                _bezelCancellation = new CancellationTokenSource();
                _bezelTask = Task.Run(() => ReadBezelLoop(_bezelCancellation.Token));
                return true;
            }
        }

        LastError ??= "SpacePilot Pro LCD unavailable. Connect the device, then choose Set up LCD if this is the first setup or you moved it to another USB port. Setup changes only display interface MI_00; input stays on MI_01.";
        return false;
    }

    /// <summary>Write a landscape 320x240 RGB565 little-endian frame.</summary>
    public async Task WriteFrameAsync(ReadOnlyMemory<byte> rgb565, CancellationToken cancellationToken = default)
    {
        if (rgb565.Length != Rgb565Bytes)
            throw new ArgumentException($"Expected {Rgb565Bytes} RGB565 bytes.", nameof(rgb565));
        EnsureConnected();
        byte[] transfer = BuildTransfer(rgb565.Span);
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureConnected();
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Run(() =>
            {
                if (!WinUsb_WritePipe(_interface, FramePipe, transfer, (uint)transfer.Length,
                        out uint written, IntPtr.Zero) || written != transfer.Length)
                {
                    int error = Marshal.GetLastWin32Error();
                    MarkLost(error);
                    throw new Win32Exception(error, "LCD frame transfer failed");
                }
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task SetBrightnessAsync(byte level, CancellationToken cancellationToken = default)
    {
        byte[] payload = BuildBrightnessPayload(level);
        EnsureConnected();
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureConnected();
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Run(() =>
            {
                WinUsbSetupPacket setup = new()
                {
                    RequestType = 0x41,
                    Request = 0x0A,
                    Value = 0,
                    Index = 0,
                    Length = (ushort)payload.Length
                };
                if (!WinUsb_ControlTransfer(_interface, setup, payload, (uint)payload.Length,
                        out uint transferred, IntPtr.Zero) || transferred != payload.Length)
                {
                    int error = Marshal.GetLastWin32Error();
                    MarkLost(error);
                    throw new Win32Exception(error, "LCD brightness transfer failed");
                }
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>The first data byte is the backlight level; the remaining bytes are device protocol constants.</summary>
    public static byte[] BuildBrightnessPayload(byte level)
    {
        if (level > 100)
            throw new ArgumentOutOfRangeException(nameof(level), "Brightness must be 0-100.");
        return [level, 0xE2, 0x12, 0x00, 0x8C, 0x11, 0x00, 0x10, 0x00];
    }

    /// <summary>The controller expects a 512-byte header followed by portrait, mirrored scan order.</summary>
    public static byte[] BuildTransfer(ReadOnlySpan<byte> landscapeRgb565)
    {
        if (landscapeRgb565.Length != Rgb565Bytes)
            throw new ArgumentException($"Expected {Rgb565Bytes} RGB565 bytes.", nameof(landscapeRgb565));

        byte[] transfer = new byte[TransferBytes];
        HeaderPrefix.CopyTo(transfer, 0);
        for (int i = HeaderPrefix.Length; i < 512; i++)
            transfer[i] = (byte)i;

        // Horizontal mirror followed by a 90-degree counterclockwise turn is a transpose.
        // The device scans 240 columns by 320 rows; the caller draws 320 by 240.
        for (int deviceY = 0; deviceY < Width; deviceY++)
        {
            for (int deviceX = 0; deviceX < Height; deviceX++)
            {
                int source = (deviceX * Width + deviceY) * 2;
                int destination = 512 + (deviceY * Height + deviceX) * 2;
                transfer[destination] = landscapeRgb565[source];
                transfer[destination + 1] = landscapeRgb565[source + 1];
            }
        }
        return transfer;
    }

    private void ReadBezelLoop(CancellationToken cancellationToken)
    {
        // This endpoint reports exactly one little-endian 16-bit key mask.
        byte[] buffer = new byte[2];
        while (!cancellationToken.IsCancellationRequested && IsConnected)
        {
            if (WinUsb_ReadPipe(_interface, BezelPipe, buffer, (uint)buffer.Length,
                    out uint read, IntPtr.Zero))
            {
                if (read >= 2)
                {
                    try { BezelMaskChanged?.Invoke((ushort)(buffer[0] | (buffer[1] << 8))); }
                    catch { /* A UI subscriber must not terminate USB polling. */ }
                }
                continue;
            }
            int error = Marshal.GetLastWin32Error();
            if (cancellationToken.IsCancellationRequested)
                break;
            if (error is 121 or 1460 or 997) // short transfer timeout / pending I/O
                continue;
            MarkLost(error);
            break;
        }
    }

    private void MarkLost(int error)
    {
        LastError = new Win32Exception(error).Message;
        _connectionLost = true;
        IntPtr failedInterface = _interface;
        _ = Task.Run(() =>
        {
            lock (_connectionGate)
            {
                if (!_disposed && _connectionLost && _interface == failedInterface)
                    CloseConnectionCore();
            }
        });
    }

    private static IEnumerable<Guid> FindInterfaceGuids()
    {
        const string rootPath = @"SYSTEM\CurrentControlSet\Enum\USB\VID_046D&PID_C629&MI_00";
        using RegistryKey? root = Registry.LocalMachine.OpenSubKey(rootPath);
        if (root is null)
            yield break;

        var seen = new HashSet<Guid>();
        foreach (string instance in root.GetSubKeyNames())
        {
            using RegistryKey? device = root.OpenSubKey(instance);
            using RegistryKey? parameters = device?.OpenSubKey("Device Parameters");
            if (device is null)
                continue;
            foreach (RegistryKey? key in new[] { parameters, device })
            {
                if (key is null)
                    continue;
                foreach (string valueName in new[] { "DeviceInterfaceGUIDs", "DeviceInterfaceGUID" })
                {
                    object? value = key.GetValue(valueName);
                    IEnumerable<string> candidates = value switch
                    {
                        string single => [single],
                        string[] multiple => multiple,
                        _ => []
                    };
                    foreach (string candidate in candidates)
                    {
                        if (Guid.TryParse(candidate, out Guid guid) && seen.Add(guid))
                            yield return guid;
                    }
                }
            }
        }
    }

    private static IEnumerable<string> EnumeratePaths(Guid guid)
    {
        IntPtr info = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero,
            DigcfPresent | DigcfDeviceInterface);
        if (info == new IntPtr(-1))
            yield break;
        try
        {
            for (uint index = 0; ; index++)
            {
                SpDeviceInterfaceData data = new() { Size = (uint)Marshal.SizeOf<SpDeviceInterfaceData>() };
                if (!SetupDiEnumDeviceInterfaces(info, IntPtr.Zero, ref guid, index, ref data))
                    break;
                SetupDiGetDeviceInterfaceDetail(info, ref data, IntPtr.Zero, 0, out uint required, IntPtr.Zero);
                if (required < 8 || required > 16384)
                    continue;
                IntPtr detail = Marshal.AllocHGlobal((int)required);
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetail(info, ref data, detail, required, out _, IntPtr.Zero))
                    {
                        string? path = Marshal.PtrToStringUni(IntPtr.Add(detail, 4));
                        if (!string.IsNullOrWhiteSpace(path))
                            yield return path;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(detail);
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(info);
        }
    }

    private void EnsureConnected()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!IsConnected)
            throw new InvalidOperationException(LastError ?? "The LCD is not connected through WinUSB.");
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        CloseConnection();
        _writeLock.Dispose();
    }

    private void CloseConnection()
    {
        lock (_connectionGate)
            CloseConnectionCore();
    }

    private void CloseConnectionCore()
    {
        _bezelCancellation?.Cancel();
        if (_interface != IntPtr.Zero)
            WinUsb_AbortPipe(_interface, BezelPipe);
        try { _bezelTask?.Wait(TimeSpan.FromMilliseconds(500)); }
        catch (AggregateException) { }
        _bezelCancellation?.Dispose();
        _bezelCancellation = null;
        _bezelTask = null;
        _writeLock.Wait();
        try
        {
            if (_interface != IntPtr.Zero)
                WinUsb_Free(_interface);
            _interface = IntPtr.Zero;
            _device?.Dispose();
            _device = null;
            _connectionLost = false;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData
    {
        public uint Size;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct WinUsbSetupPacket
    {
        public byte RequestType;
        public byte Request;
        public ushort Value;
        public ushort Index;
        public ushort Length;
    }

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr info, IntPtr deviceInfo,
        ref Guid classGuid, uint index, ref SpDeviceInterfaceData data);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr info, ref SpDeviceInterfaceData data,
        IntPtr detail, uint detailSize, out uint requiredSize, IntPtr deviceInfo);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr info);

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string fileName, uint access, FileShare share,
        IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsb_Initialize(SafeFileHandle file, out IntPtr handle);

    [DllImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsb_Free(IntPtr handle);

    [DllImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsb_WritePipe(IntPtr handle, byte pipeId, byte[] buffer,
        uint length, out uint transferred, IntPtr overlapped);

    [DllImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsb_ReadPipe(IntPtr handle, byte pipeId, byte[] buffer,
        uint length, out uint transferred, IntPtr overlapped);

    [DllImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsb_ControlTransfer(IntPtr handle, WinUsbSetupPacket setup,
        byte[] buffer, uint length, out uint transferred, IntPtr overlapped);

    [DllImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsb_SetPipePolicy(IntPtr handle, byte pipeId, uint policyType,
        uint length, ref uint value);

    [DllImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsb_AbortPipe(IntPtr handle, byte pipeId);
}

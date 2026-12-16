// Exact-device installer for the inbox Windows WinUSB class driver.
// This file is compiled by Windows PowerShell's Add-Type on the destination PC.
// It never installs a driver package or changes the composite parent / MI_01.
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

public static class OpenSPMouseWinUsbInboxBinding
{
    private const string LcdHardwareId = @"USB\VID_046D&PID_C629&MI_00";
    private const string GenericWinUsbId = @"USB\MS_COMP_WINUSB";
    private const uint DiEnumSingleInf = 0x00010000;
    private const uint DiFlagsExAllowExcludedDrivers = 0x00000800;
    private const uint DiodInheritClassDrivers = 0x00000002;
    private const uint SpditClassDriver = 0x00000001;
    private const uint SpdrpHardwareId = 0x00000001;
    private const int ErrorNoMoreItems = 259;

    public static string Audit(string instanceId)
    {
        using (DeviceSet set = OpenExactDevice(instanceId))
        {
            SpDrvInfoData driver = FindInboxWinUsb(set);
            return "Exact present device " + instanceId + "; inbox candidate " +
                driver.Description + " by " + driver.ProviderName + ". No driver was changed.";
        }
    }

    public static bool Install(string instanceId)
    {
        using (DeviceSet set = OpenExactDevice(instanceId))
        {
            SpDrvInfoData driver = FindInboxWinUsb(set);
            // The global class list is built after opening MI_00, so inherit
            // it now on that same exact child before selecting the model.
            SpDevInfoData device = new SpDevInfoData();
            device.cbSize = (uint)Marshal.SizeOf(typeof(SpDevInfoData));
            if (!SetupDiOpenDeviceInfo(set.Handle, instanceId, IntPtr.Zero,
                DiodInheritClassDrivers, ref device))
                ThrowLastError("Inheriting the inbox class-driver list on MI_00");
            set.Device = device;
            if (!SetupDiSetSelectedDriver(set.Handle, ref set.Device, ref driver))
                ThrowLastError("Selecting the inbox WinUSB driver on MI_00");
            IntPtr pointer = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(SpDrvInfoData)));
            try
            {
                Marshal.StructureToPtr(driver, pointer, false);
                int needReboot;
                if (!DiInstallDevice(IntPtr.Zero, set.Handle, ref set.Device, pointer, 0, out needReboot))
                    ThrowLastError("DiInstallDevice on exact MI_00");
                return needReboot != 0;
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }
    }

    // The inbox winusb.inf cannot be removed from Driver Store. Removing only
    // the exact LCD child devnode clears the app-owned device settings; the
    // vendor driver can be selected on the next USB enumeration. The caller
    // must first check our ownership marker and current winusb.inf binding.
    public static bool UninstallExactLcdChild(string instanceId)
    {
        using (DeviceSet set = OpenExactDevice(instanceId))
        {
            int needReboot;
            if (!DiUninstallDevice(IntPtr.Zero, set.Handle, ref set.Device, 0, out needReboot))
                ThrowLastError("DiUninstallDevice on exact MI_00");
            return needReboot != 0;
        }
    }

    private static DeviceSet OpenExactDevice(string instanceId)
    {
        if (string.IsNullOrEmpty(instanceId) ||
            !instanceId.StartsWith(LcdHardwareId + @"\", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Refusing a device outside the exact SpacePilot Pro LCD MI_00 child.");

        // A classless set can hold MI_00 regardless of its current class. A
        // USBDevice-class set would reject a child currently using Logitech's
        // class driver with ERROR_CLASS_MISMATCH.
        IntPtr handle = SetupDiCreateDeviceInfoList(IntPtr.Zero, IntPtr.Zero);
        if (handle == new IntPtr(-1))
            ThrowLastError("SetupDiCreateDeviceInfoList");
        DeviceSet set = new DeviceSet(handle);
        try
        {
            SpDevInfoData device = new SpDevInfoData();
            device.cbSize = (uint)Marshal.SizeOf(typeof(SpDevInfoData));
            if (!SetupDiOpenDeviceInfo(handle, instanceId, IntPtr.Zero,
                DiodInheritClassDrivers, ref device))
                ThrowLastError("SetupDiOpenDeviceInfo for exact MI_00");

            uint status, problem;
            if (CM_Get_DevNode_Status(out status, out problem, device.DevInst, 0) != 0)
                throw new InvalidOperationException("The selected MI_00 device is not present.");

            byte[] hardwareIds = new byte[4096];
            uint propertyType, required;
            if (!SetupDiGetDeviceRegistryProperty(handle, ref device, SpdrpHardwareId,
                out propertyType, hardwareIds, (uint)hardwareIds.Length, out required))
                ThrowLastError("Reading MI_00 hardware IDs");
            if (propertyType != 7 || required > hardwareIds.Length) // REG_MULTI_SZ
                throw new InvalidOperationException("The MI_00 hardware IDs have an unexpected registry type.");
            string[] ids = Encoding.Unicode.GetString(hardwareIds, 0, (int)required)
                .Split(new char[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
            bool exactId = false;
            foreach (string id in ids)
                if (string.Equals(id, LcdHardwareId, StringComparison.OrdinalIgnoreCase))
                    exactId = true;
            if (!exactId)
                throw new InvalidOperationException("The present child does not report the exact MI_00 hardware ID.");

            set.Device = device;
            return set;
        }
        catch
        {
            set.Dispose();
            throw;
        }
    }

    private static SpDrvInfoData FindInboxWinUsb(DeviceSet set)
    {
        SpDevInstallParams installParams = new SpDevInstallParams();
        installParams.cbSize = (uint)Marshal.SizeOf(typeof(SpDevInstallParams));
        if (!SetupDiGetDeviceInstallParams(set.Handle, IntPtr.Zero, ref installParams))
            ThrowLastError("SetupDiGetDeviceInstallParams");
        installParams.Flags |= DiEnumSingleInf;
        installParams.FlagsEx |= DiFlagsExAllowExcludedDrivers;
        installParams.DriverPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            @"INF\winusb.inf");
        if (!File.Exists(installParams.DriverPath))
            throw new FileNotFoundException("The Microsoft inbox winusb.inf is unavailable.", installParams.DriverPath);
        if (!SetupDiSetDeviceInstallParams(set.Handle, IntPtr.Zero, ref installParams))
            ThrowLastError("SetupDiSetDeviceInstallParams");
        if (!SetupDiBuildDriverInfoList(set.Handle, IntPtr.Zero, SpditClassDriver))
            ThrowLastError("SetupDiBuildDriverInfoList for inbox winusb.inf");

        SpDrvInfoData found = new SpDrvInfoData();
        int count = 0;
        for (uint index = 0; ; index++)
        {
            SpDrvInfoData info = new SpDrvInfoData();
            info.cbSize = (uint)Marshal.SizeOf(typeof(SpDrvInfoData));
            if (!SetupDiEnumDriverInfo(set.Handle, IntPtr.Zero, SpditClassDriver, index, ref info))
            {
                int error = Marshal.GetLastWin32Error();
                if (error == ErrorNoMoreItems) break;
                throw new Win32Exception(error, "SetupDiEnumDriverInfo failed.");
            }
            DriverIdentity detail = ReadDriverDetail(set.Handle, info);
            string inf = Path.GetFileName(detail.InfFileName);
            string hardwareId = detail.HardwareID;
            if (string.Equals(inf, "winusb.inf", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(detail.SectionName, "WINUSB", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(hardwareId, GenericWinUsbId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(info.ProviderName, "Microsoft", StringComparison.OrdinalIgnoreCase))
            {
                found = info;
                count++;
            }
        }
        if (count != 1)
            throw new InvalidOperationException("Expected exactly one Microsoft inbox WinUsb Device model; found " +
                count + ". The automatic driver step will not change MI_00 on this Windows installation.");
        return found;
    }

    private static DriverIdentity ReadDriverDetail(IntPtr handle, SpDrvInfoData info)
    {
        int size = 4096;
        IntPtr buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.WriteInt32(buffer, Marshal.SizeOf(typeof(SpDrvInfoDetailData)));
            uint required;
            if (!SetupDiGetDriverInfoDetail(handle, IntPtr.Zero, ref info,
                buffer, (uint)size, out required))
                ThrowLastError("SetupDiGetDriverInfoDetail");
            SpDrvInfoDetailData fixedPart = (SpDrvInfoDetailData)Marshal.PtrToStructure(
                buffer, typeof(SpDrvInfoDetailData));
            int offset = Marshal.OffsetOf(typeof(SpDrvInfoDetailData), "HardwareID").ToInt32();
            return new DriverIdentity(fixedPart.InfFileName, fixedPart.SectionName,
                Marshal.PtrToStringUni(IntPtr.Add(buffer, offset)));
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static void ThrowLastError(string operation)
    {
        throw new Win32Exception(Marshal.GetLastWin32Error(), operation + " failed.");
    }

    private sealed class DeviceSet : IDisposable
    {
        public readonly IntPtr Handle;
        public SpDevInfoData Device;
        public DeviceSet(IntPtr handle) { Handle = handle; }
        public void Dispose() { SetupDiDestroyDeviceInfoList(Handle); }
    }

    private sealed class DriverIdentity
    {
        public readonly string InfFileName;
        public readonly string SectionName;
        public readonly string HardwareID;
        public DriverIdentity(string inf, string section, string hardwareId)
        {
            InfFileName = inf;
            SectionName = section;
            HardwareID = hardwareId;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevInfoData
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SpDevInstallParams
    {
        public uint cbSize;
        public uint Flags;
        public uint FlagsEx;
        public IntPtr hwndParent;
        public IntPtr InstallMsgHandler;
        public IntPtr InstallMsgHandlerContext;
        public IntPtr FileQueue;
        public IntPtr ClassInstallReserved;
        public uint Reserved;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string DriverPath;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SpDrvInfoData
    {
        public uint cbSize;
        public uint DriverType;
        public IntPtr Reserved;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Description;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string MfgName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string ProviderName;
        public long DriverDate;
        public ulong DriverVersion;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SpDrvInfoDetailData
    {
        public uint cbSize;
        public long InfDate;
        public uint CompatIDsOffset;
        public uint CompatIDsLength;
        public IntPtr Reserved;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string SectionName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string InfFileName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string DrvDescription;
        public char HardwareID;
    }

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiCreateDeviceInfoList(IntPtr classGuid, IntPtr owner);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiOpenDeviceInfo(IntPtr set, string instanceId, IntPtr owner,
        uint flags, ref SpDevInfoData device);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceRegistryProperty(IntPtr set, ref SpDevInfoData device,
        uint property, out uint propertyType, byte[] buffer, uint bufferSize, out uint required);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInstallParams(IntPtr set, IntPtr device,
        ref SpDevInstallParams installParams);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiSetDeviceInstallParams(IntPtr set, IntPtr device,
        ref SpDevInstallParams installParams);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiBuildDriverInfoList(IntPtr set, IntPtr device, uint driverType);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiEnumDriverInfo(IntPtr set, IntPtr device, uint driverType,
        uint memberIndex, ref SpDrvInfoData info);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiSetSelectedDriver(IntPtr set, ref SpDevInfoData device,
        ref SpDrvInfoData info);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDriverInfoDetail(IntPtr set, IntPtr device,
        ref SpDrvInfoData info, IntPtr detail, uint detailSize, out uint required);
    [DllImport("newdev.dll", SetLastError = true)]
    private static extern bool DiInstallDevice(IntPtr parent, IntPtr set, ref SpDevInfoData device,
        IntPtr driverInfo, uint flags, out int needReboot);
    [DllImport("newdev.dll", SetLastError = true)]
    private static extern bool DiUninstallDevice(IntPtr parent, IntPtr set, ref SpDevInfoData device,
        uint flags, out int needReboot);
    [DllImport("cfgmgr32.dll")]
    private static extern uint CM_Get_DevNode_Status(out uint status, out uint problem,
        uint devInst, uint flags);
}

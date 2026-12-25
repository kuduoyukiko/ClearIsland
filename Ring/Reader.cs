using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

public class Device
{
    public string Name;
    public string Link;
    public int Level; public string Kind;
    public string HardwareId; public string ContainerId;
    internal string SourceKey;
}

public static class Reader
{
    private const uint DIGCF_PRESENT = 0x2;
    private const uint DIGCF_ALLCLASSES = 0x4;
    private const uint DIGCF_DEVICEINTERFACE = 0x10;
    private const uint SPDRP_DEVICEDESC = 0x0;
    private const uint SPDRP_HARDWAREID = 0x1;
    private const uint SPDRP_FRIENDLYNAME = 0xC;
    private const uint SPDRP_MFG = 0xB;
    private const uint SPDRP_ENUMERATOR_NAME = 0x16;
    private const uint SPDRP_CLASS = 0x7;
    private const uint DICS_FLAG_GLOBAL = 1;
    private const uint GENERIC_READ = 0x80000000;
    private const uint FILE_SHARE_READ = 1;
    private const uint FILE_SHARE_WRITE = 2;
    private const uint OPEN_EXISTING = 3;
    private const int HIDP_FEATURE = 2;
    private const int HIDP_STATUS_SUCCESS = 0x00110000;
    private const ushort BATTERY_SYSTEM_PAGE = 0x85;
    private const ushort BATTERY_SYSTEM_STRENGTH = 0x65;
    private const ushort GENERIC_DEVICE_CONTROLS_PAGE = 0x06;
    private const ushort GENERIC_BATTERY_STRENGTH = 0x20;
    private static readonly Guid BLUETOOTH_BATTERY_KEY = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5");
    private static readonly Guid BUS_REPORTED_DESCRIPTION_KEY = new Guid("540B947E-8B40-45BC-A8A2-6A0B894CBDA2");

    private static readonly Guid GUID_DEVINTERFACE_HID = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");

    public static List<string> UsbProductNames()
    {
        var products = new List<string>();
        IntPtr set = SetupDiGetClassDevs(IntPtr.Zero, "USB", IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
        if (set == INVALID_HANDLE_VALUE) return products;
        try
        {
            var data = new SP_DEVINFO_DATA();
            data.cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA));
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref data); i++)
            {
                string id = GetInstanceId(set, ref data);
                if (!id.StartsWith(@"USB\VID_", StringComparison.OrdinalIgnoreCase) ||
                    id.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                string name = GetStringProperty(set, ref data, BUS_REPORTED_DESCRIPTION_KEY, 4);
                if (String.IsNullOrWhiteSpace(name)) name = GetProperty(set, ref data, SPDRP_DEVICEDESC);
                products.Add(name + "  " + GetVendorProduct(id));
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return products;
    }
    // Keep only discovery metadata. A battery value is never reused between scans.
    static Dictionary<string,Device> nodeCache;
    static int generation, cachedGeneration=-1;
    static DateTime rediscover;
    public static void Invalidate(){System.Threading.Interlocked.Increment(ref generation);}
    static void Discover(List<Device> found,Dictionary<string,Device> seen){
        int version=System.Threading.Volatile.Read(ref generation);
        if(nodeCache==null||version!=cachedGeneration||DateTime.UtcNow>=rediscover){
            var map=new Dictionary<string,Device>(StringComparer.OrdinalIgnoreCase);
            EnumeratePresentNodes(new List<Device>(),map);
            nodeCache=map;cachedGeneration=version;rediscover=DateTime.UtcNow.AddMinutes(10);
        }
        foreach(var kv in nodeCache){
            var d=kv.Value;
            AddOnce(found,seen,kv.Key,d.Name,d.Link,-1,d.HardwareId);
        }
    }
    public static List<Device> Scan()
    {
        List<Device> found = new List<Device>();
        Dictionary<string, Device> seen = new Dictionary<string, Device>(StringComparer.OrdinalIgnoreCase);
        Discover(found, seen);
        EnumerateHidBatteries(found, seen);
        return found;
    }

    private static void EnumeratePresentNodes(List<Device> result, Dictionary<string, Device> seen)
    {
        IntPtr set = SetupDiGetClassDevs(IntPtr.Zero, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
        if (set == INVALID_HANDLE_VALUE) return;
        try
        {
            SP_DEVINFO_DATA data = new SP_DEVINFO_DATA();
            data.cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA));
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref data); i++)
            {
                string className = GetProperty(set, ref data, SPDRP_CLASS);
                string enumerator = GetProperty(set, ref data, SPDRP_ENUMERATOR_NAME);
                string friendly = GetProperty(set, ref data, SPDRP_FRIENDLYNAME);
                string description = GetProperty(set, ref data, SPDRP_DEVICEDESC);
                string hardware = GetProperty(set, ref data, SPDRP_HARDWAREID);
                string manufacturer = GetProperty(set, ref data, SPDRP_MFG);
                string busName = GetStringProperty(set, ref data, BUS_REPORTED_DESCRIPTION_KEY, 4);
                string name = !String.IsNullOrEmpty(friendly) ? friendly : !String.IsNullOrEmpty(busName) ? busName : description;
                string searchable = (name + " " + busName + " " + className + " " + enumerator + " " + hardware + " " + manufacturer).ToLowerInvariant();
                string instanceId = GetInstanceId(set, ref data);
                byte batteryLevel;
                bool hasBattery = GetByteProperty(set, ref data, BLUETOOTH_BATTERY_KEY, 2, out batteryLevel) && batteryLevel <= 100;
                string instanceUpper = instanceId.ToUpperInvariant();
                bool bluetoothNode = instanceUpper.StartsWith("BTHENUM\\DEV_", StringComparison.Ordinal) || instanceUpper.StartsWith("BTHLE\\DEV_", StringComparison.Ordinal) || hasBattery;
                bool barracudaX = searchable.Contains("vid_1532&pid_0552");
                bool receiver = barracudaX || IsWirelessReceiver(searchable);
                bool razerWireless = IsRazerWireless(searchable);
                bool razerHeadset = searchable.Contains("vid_1532&pid_0528");
                bool razerPa = RazerPa.IsSupportedPath(searchable);
                if (!bluetoothNode && !receiver && !razerWireless && !razerHeadset && !razerPa) continue;

                string container = GetContainerId(set, ref data);
                string key = !String.IsNullOrEmpty(container) ? "container:" + container : "node:" + GetInstanceId(set, ref data);
                if (String.IsNullOrEmpty(name)) name = bluetoothNode ? "Bluetooth device" : "Wireless receiver";
                if (razerWireless && (String.IsNullOrEmpty(name) || name == description))
                    name = searchable.Contains("valkyrie") ? "Valkyrie \u65E0\u7EBF\u5916\u8BBE" : "Razer \u65E0\u7EBF\u5916\u8BBE";
                if (razerHeadset) name = "Razer BlackShark V2 Pro";
                if (barracudaX) name = "Razer Barracuda X (2022)";
                if (razerPa) name = RazerPa.ModelName(searchable);
                AddOnce(result, seen, key, name, bluetoothNode ? "\u84DD\u7259" : receiver || razerWireless ? "USB \u63A5\u6536\u5668" : "USB", -1, GetVendorProduct(hardware));
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    private static void EnumerateHidBatteries(List<Device> result, Dictionary<string, Device> seen)
    {
        Guid hidGuid = GUID_DEVINTERFACE_HID;
        IntPtr set = SetupDiGetClassDevs(ref hidGuid, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (set == INVALID_HANDLE_VALUE) return;
        try
        {
            for (uint i = 0; ; i++)
            {
                SP_DEVICE_INTERFACE_DATA iface = new SP_DEVICE_INTERFACE_DATA();
                iface.cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, i, ref iface)) break;
                uint required = 0;
                SetupDiGetDeviceInterfaceDetail(set, ref iface, IntPtr.Zero, 0, ref required, IntPtr.Zero);
                if (required == 0) continue;
                IntPtr detailPtr = Marshal.AllocHGlobal((int)required);
                IntPtr devInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(SP_DEVINFO_DATA)));
                try
                {
                    for (int b = 0; b < (int)required; b++) Marshal.WriteByte(detailPtr, b, 0);
                    Marshal.WriteInt32(detailPtr, IntPtr.Size == 8 ? 8 : 6);
                    SP_DEVINFO_DATA dev = new SP_DEVINFO_DATA();
                    dev.cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA));
                    Marshal.StructureToPtr(dev, devInfoPtr, false);
                    if (!SetupDiGetDeviceInterfaceDetail(set, ref iface, detailPtr, required, ref required, devInfoPtr)) continue;
                    string path = Marshal.PtrToStringAuto(IntPtr.Add(detailPtr, 4));
                    if (String.IsNullOrEmpty(path)) continue;
                    dev = (SP_DEVINFO_DATA)Marshal.PtrToStructure(devInfoPtr, typeof(SP_DEVINFO_DATA));
                    string nodeName = GetProperty(set, ref dev, SPDRP_FRIENDLYNAME);
                    if (String.IsNullOrEmpty(nodeName)) nodeName = GetStringProperty(set, ref dev, BUS_REPORTED_DESCRIPTION_KEY, 4);
                    if (String.IsNullOrEmpty(nodeName)) nodeName = GetProperty(set, ref dev, SPDRP_DEVICEDESC);
                    string enumerator = GetProperty(set, ref dev, SPDRP_ENUMERATOR_NAME);
                    string hardware = GetProperty(set, ref dev, SPDRP_HARDWAREID);
                    string instanceId = GetInstanceId(set, ref dev);
                    string searchable = (nodeName + " " + hardware + " " + instanceId).ToLowerInvariant();
                    string transport = instanceId.StartsWith("BTH", StringComparison.OrdinalIgnoreCase) || searchable.Contains("bthle") || searchable.Contains("bthenum") ? "\u84DD\u7259" :
                        IsWirelessReceiver(searchable) ? "USB \u63A5\u6536\u5668" :
                        (enumerator.Equals("USB", StringComparison.OrdinalIgnoreCase) || instanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) || searchable.Contains("vid_")) ? "USB" : "HID";
                    string container = GetContainerId(set, ref dev);
                    string key = !String.IsNullOrEmpty(container) ? "container:" + container : "hid:" + path;
                    int level = TryReadBattery(path);
                    bool razer = path.IndexOf("VID_1532&PID_00B7", StringComparison.OrdinalIgnoreCase) >= 0 || hardware.IndexOf("VID_1532&PID_00B7", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool razerHeadset = path.IndexOf("VID_1532&PID_0528", StringComparison.OrdinalIgnoreCase) >= 0 || hardware.IndexOf("VID_1532&PID_0528", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool razerPa = RazerPa.IsSupportedPath(path);
                    bool razerWireless = IsRazerWireless(searchable);
                    bool logitechReceiver = Logitech.IsReceiver(path);
                    if (razer)
                    {
                        int razerLevel = Razer.Read(path);
                        if (razerLevel >= 0 && razerLevel <= 100) level = razerLevel;
                        nodeName = "Razer DeathAdder V3 Pro";
                    }
                    else if (razerHeadset)
                    {
                        int headsetLevel = Headset.Read(path);
                        if (headsetLevel >= 0 && headsetLevel <= 100) level = headsetLevel;
                        nodeName = "Razer BlackShark V2 Pro";
                    }
                    else if (razerPa)
                    {
                        int paLevel = RazerPa.Read(path);
                        if (paLevel >= 0 && paLevel <= 100) level = paLevel;
                        nodeName = RazerPa.ModelName(path);
                    }
                    else if (logitechReceiver)
                    {
                        int logitechLevel = Logitech.Read(path);
                        if (logitechLevel >= 0 && logitechLevel <= 100) level = logitechLevel;
                        if (String.IsNullOrEmpty(nodeName)) nodeName = "Logitech wireless receiver";
                    }
                    else if (razerWireless && String.IsNullOrEmpty(nodeName))
                        nodeName = searchable.Contains("valkyrie") ? "Valkyrie \u65E0\u7EBF\u5916\u8BBE" : "Razer \u65E0\u7EBF\u5916\u8BBE";
                    if (level >= 0 || razer || razerHeadset || razerPa || razerWireless || logitechReceiver)
                    {
                        if (String.IsNullOrEmpty(nodeName)) nodeName = "HID battery device";
                        AddOnce(result, seen, key, nodeName, (logitechReceiver || razer || razerHeadset || razerPa) ? "2.4G 接收器" : transport, level, GetVendorProduct(hardware));
                    }
                }
                finally { Marshal.FreeHGlobal(detailPtr); Marshal.FreeHGlobal(devInfoPtr); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    private static int TryReadBattery(string path)
    {
        using (SafeFileHandle handle = CreateFile(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero))
        {
            if (handle.IsInvalid) return -1;
            IntPtr preparsed;
            if (!HidD_GetPreparsedData(handle, out preparsed)) return -1;
            try
            {
                HIDP_CAPS caps;
                if (HidP_GetCaps(preparsed, out caps) != HIDP_STATUS_SUCCESS) return -1;
                int level = ReadHidReport(handle, preparsed, HIDP_FEATURE, caps.NumberFeatureValueCaps, caps.FeatureReportByteLength);
                if (level >= 0) return level;
                return ReadHidReport(handle, preparsed, 0, caps.NumberInputValueCaps, caps.InputReportByteLength);
            }
            finally { HidD_FreePreparsedData(preparsed); }
        }
    }

    private static int ReadHidReport(SafeFileHandle handle, IntPtr preparsed, int reportType, ushort count, ushort length)
    {
        if (count == 0 || count > 256 || length < 2) return -1;
        HIDP_VALUE_CAPS[] values = new HIDP_VALUE_CAPS[count];
        if (HidP_GetValueCaps(reportType, values, ref count, preparsed) != HIDP_STATUS_SUCCESS) return -1;
        for (int i = 0; i < count; i++)
        {
            bool systemBattery = values[i].UsagePage == BATTERY_SYSTEM_PAGE && ContainsUsage(values[i], BATTERY_SYSTEM_STRENGTH);
            bool genericBattery = values[i].UsagePage == GENERIC_DEVICE_CONTROLS_PAGE && ContainsUsage(values[i], GENERIC_BATTERY_STRENGTH);
            if (!systemBattery && !genericBattery) continue;
            byte[] report = new byte[length];
            report[0] = (byte)values[i].ReportID;
            bool ok = reportType == HIDP_FEATURE ? HidD_GetFeature(handle, report, length) : HidD_GetInputReport(handle, report, length);
            if (!ok) continue;
            uint raw;
            ushort usagePage = systemBattery ? BATTERY_SYSTEM_PAGE : GENERIC_DEVICE_CONTROLS_PAGE;
            ushort usage = systemBattery ? BATTERY_SYSTEM_STRENGTH : GENERIC_BATTERY_STRENGTH;
            int status = HidP_GetUsageValue(reportType, usagePage, values[i].LinkCollection, usage, out raw, preparsed, report, (uint)report.Length);
            if (status != HIDP_STATUS_SUCCESS) continue;
            uint min = values[i].LogicalMin < 0 ? 0 : (uint)values[i].LogicalMin;
            uint max = values[i].LogicalMax < 0 ? 0 : (uint)values[i].LogicalMax;
            if (max <= min || raw < min || raw > max) continue;
            int level = (int)(((raw - min) * 100UL) / (max - min));
            if (level >= 0 && level <= 100) return level;
        }
        return -1;
    }

    private static bool ContainsUsage(HIDP_VALUE_CAPS cap, ushort usage)
    {
        return cap.IsRange != 0 ? usage >= cap.UsageMin && usage <= cap.UsageMax : cap.Usage == usage;
    }

    private static bool IsWirelessReceiver(string text)
    {
        return text.Contains("wireless receiver") || text.Contains("unifying receiver") || text.Contains("bolt receiver") ||
               text.Contains("2.4g receiver") || text.Contains("2.4 ghz receiver") || text.Contains("nano receiver") ||
               text.Contains("wireless dongle") || text.Contains("usb receiver") || text.Contains("\u65E0\u7EBF\u63A5\u6536\u5668") ||
               text.Contains("\u7121\u7DDA\u63A5\u6536\u5668") || text.Contains("\u63A5\u6536\u5668") || text.Contains("\u63A5\u6536\u7AEF");
    }

    private static bool IsRazerWireless(string text)
    {
        bool razer = text.Contains("vid_1532") || text.Contains("razer") || text.Contains("\u96F7\u86C7");
        bool headset = text.Contains("headset") || text.Contains("headphone") || text.Contains("\u8033\u673A") || text.Contains("\u8033\u6A5F");
        bool wireless = text.Contains("wireless") || text.Contains("\u65E0\u7EBF") || text.Contains("\u7121\u7DDA") || text.Contains("receiver") || text.Contains("\u63A5\u6536\u5668");
        return text.Contains("valkyrie") || text.Contains("\u74E6\u5C14\u57FA\u91CC") || (razer && headset && wireless) ||
            (razer && text.Contains("vid_1532") && text.Contains("receiver"));
    }

    private static void AddOnce(List<Device> result, Dictionary<string, Device> seen, string key, string name, string link, int level, string hardwareId)
    {
        if (String.IsNullOrEmpty(key)) key = link;
        if (String.IsNullOrEmpty(key)) return;
        Device existing;
        if (seen.TryGetValue(key, out existing))
        {
            if (level >= 0) existing.Level = level;
            if (!String.IsNullOrWhiteSpace(name) && (String.IsNullOrWhiteSpace(existing.Name) ||
                (!name.StartsWith("HID", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("符合 HID", StringComparison.OrdinalIgnoreCase)))) existing.Name = name;
            if (!String.IsNullOrEmpty(link) && existing.Link != "蓝牙") existing.Link = link;
            if (String.IsNullOrEmpty(existing.HardwareId)) existing.HardwareId = hardwareId;
            return;
        }
        Device d = new Device();
        d.Name = name;
        d.Link = link;
        d.Level = level;
        d.HardwareId = hardwareId; if(key.StartsWith("container:")) d.ContainerId = key.Substring(10);
        result.Add(d);
        seen.Add(key, d);
    }

    private static string GetVendorProduct(string hardwareIds)
    {
        if (String.IsNullOrEmpty(hardwareIds)) return String.Empty;
        string text = hardwareIds.ToUpperInvariant();
        int vid = text.IndexOf("VID_", StringComparison.Ordinal);
        while (vid >= 0)
        {
            int pid = text.IndexOf("&PID_", vid + 4, StringComparison.Ordinal);
            if (pid >= 0 && pid - vid <= 12 && pid + 9 <= text.Length)
            {
                string product = text.Substring(vid, 17);
                bool hex = true;
                for (int i = 4; i < 8; i++) hex &= Uri.IsHexDigit(product[i]);
                for (int i = 13; i < 17; i++) hex &= Uri.IsHexDigit(product[i]);
                if (hex && (pid + 9 == text.Length || text[pid + 9] == '&' || text[pid + 9] == '\\' || text[pid + 9] == ' ')) return product;
            }
            vid = text.IndexOf("VID_", vid + 4, StringComparison.Ordinal);
        }
        return String.Empty;
    }

    private static string GetProperty(IntPtr set, ref SP_DEVINFO_DATA data, uint property)
    {
        uint type, needed;
        SetupDiGetDeviceRegistryProperty(set, ref data, property, out type, null, 0, out needed);
        if (needed == 0 || needed > 65536) return String.Empty;
        byte[] buffer = new byte[needed];
        if (!SetupDiGetDeviceRegistryProperty(set, ref data, property, out type, buffer, (uint)buffer.Length, out needed)) return String.Empty;
        if (type == 7 || type == _multiString) return Encoding.Unicode.GetString(buffer).TrimEnd('\0').Replace('\0', ' ');
        return Encoding.Unicode.GetString(buffer).TrimEnd('\0');
    }

    private const uint _multiString = 7;

    private static string GetContainerId(IntPtr set, ref SP_DEVINFO_DATA data)
    {
        DEVPROPKEY key = new DEVPROPKEY();
        key.fmtid = new Guid("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFc6C");
        key.pid = 2;
        Guid value;
        uint type, needed;
        if (SetupDiGetDeviceProperty(set, ref data, ref key, out type, out value, (uint)Marshal.SizeOf(typeof(Guid)), out needed, 0)) return value.ToString("D");
        return String.Empty;
    }

    private static bool GetByteProperty(IntPtr set, ref SP_DEVINFO_DATA data, Guid fmtid, uint pid, out byte value)
    {
        value = 0;
        DEVPROPKEY key = new DEVPROPKEY();
        key.fmtid = fmtid;
        key.pid = pid;
        uint type, needed;
        byte[] buffer = new byte[1];
        if (!SetupDiGetDevicePropertyBytes(set, ref data, ref key, out type, buffer, 1, out needed, 0)) return false;
        if (type != 3 || needed != 1) return false; // DEVPROP_TYPE_BYTE
        value = buffer[0];
        return true;
    }

    private static string GetStringProperty(IntPtr set, ref SP_DEVINFO_DATA data, Guid fmtid, uint pid)
    {
        DEVPROPKEY key = new DEVPROPKEY();
        key.fmtid = fmtid;
        key.pid = pid;
        uint type, needed;
        SetupDiGetDevicePropertyBytes(set, ref data, ref key, out type, null, 0, out needed, 0);
        if (type != 18 || needed < 2 || needed > 4096) return String.Empty; // DEVPROP_TYPE_STRING
        byte[] buffer = new byte[needed];
        if (!SetupDiGetDevicePropertyBytes(set, ref data, ref key, out type, buffer, (uint)buffer.Length, out needed, 0)) return String.Empty;
        return Encoding.Unicode.GetString(buffer).TrimEnd('\0');
    }

    private static string GetInstanceId(IntPtr set, ref SP_DEVINFO_DATA data)
    {
        StringBuilder b = new StringBuilder(512);
        if (SetupDiGetDeviceInstanceId(set, ref data, b, b.Capacity, IntPtr.Zero)) return b.ToString();
        return Guid.NewGuid().ToString("N");
    }

    [StructLayout(LayoutKind.Sequential)] private struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential)] private struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public uint Flags; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential)] private struct DEVPROPKEY { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Sequential)] private struct HIDP_CAPS
    {
        public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices;
        public ushort NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
    }
    [StructLayout(LayoutKind.Explicit, Size = 72)] private struct HIDP_VALUE_CAPS
    {
        [FieldOffset(0)] public ushort UsagePage;
        [FieldOffset(2)] public byte ReportID;
        [FieldOffset(3)] public byte IsAlias;
        [FieldOffset(4)] public ushort BitField;
        [FieldOffset(6)] public ushort LinkCollection;
        [FieldOffset(8)] public ushort LinkUsage;
        [FieldOffset(10)] public ushort LinkUsagePage;
        [FieldOffset(12)] public byte IsRange;
        [FieldOffset(13)] public byte IsStringRange;
        [FieldOffset(14)] public byte IsDesignatorRange;
        [FieldOffset(15)] public byte IsAbsolute;
        [FieldOffset(56)] public ushort Usage;
        [FieldOffset(56)] public ushort UsageMin;
        [FieldOffset(58)] public ushort UsageMax;
        [FieldOffset(32)] public uint UnitsExp;
        [FieldOffset(36)] public uint Units;
        [FieldOffset(40)] public int LogicalMin;
        [FieldOffset(44)] public int LogicalMax;
        [FieldOffset(48)] public int PhysicalMin;
        [FieldOffset(52)] public int PhysicalMax;
    }

    private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);
    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern IntPtr SetupDiGetClassDevs(IntPtr ClassGuid, string Enumerator, IntPtr hwndParent, uint Flags);
    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern IntPtr SetupDiGetClassDevs(ref Guid ClassGuid, string Enumerator, IntPtr hwndParent, uint Flags);
    [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);
    [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiEnumDeviceInfo(IntPtr DeviceInfoSet, uint MemberIndex, ref SP_DEVINFO_DATA DeviceInfoData);
    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern bool SetupDiGetDeviceRegistryProperty(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData, uint Property, out uint PropertyRegDataType, byte[] PropertyBuffer, uint PropertyBufferSize, out uint RequiredSize);
    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern bool SetupDiGetDeviceInstanceId(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData, StringBuilder DeviceInstanceId, int DeviceInstanceIdSize, IntPtr RequiredSize);
    [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiEnumDeviceInterfaces(IntPtr DeviceInfoSet, IntPtr DeviceInfoData, ref Guid InterfaceClassGuid, uint MemberIndex, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);
    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr DeviceInfoSet, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData, IntPtr DeviceInterfaceDetailData, uint DeviceInterfaceDetailDataSize, ref uint RequiredSize, IntPtr DeviceInfoData);
    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDevicePropertyW", SetLastError = true)] private static extern bool SetupDiGetDeviceProperty(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData, ref DEVPROPKEY PropertyKey, out uint PropertyType, out Guid PropertyBuffer, uint PropertyBufferSize, out uint RequiredSize, uint Flags);
    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDevicePropertyW", SetLastError = true)] private static extern bool SetupDiGetDevicePropertyBytes(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData, ref DEVPROPKEY PropertyKey, out uint PropertyType, byte[] PropertyBuffer, uint PropertyBufferSize, out uint RequiredSize, uint Flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_GetPreparsedData(SafeFileHandle HidDeviceObject, out IntPtr PreparsedData);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_FreePreparsedData(IntPtr PreparsedData);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_GetInputReport(SafeFileHandle handle, [In, Out] byte[] report, int length);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_GetFeature(SafeFileHandle HidDeviceObject, byte[] ReportBuffer, int ReportBufferLength);
    [DllImport("hid.dll")] private static extern int HidP_GetCaps(IntPtr PreparsedData, out HIDP_CAPS Capabilities);
    [DllImport("hid.dll")] private static extern int HidP_GetValueCaps(int ReportType, [Out] HIDP_VALUE_CAPS[] ValueCaps, ref ushort ValueCapsLength, IntPtr PreparsedData);
    [DllImport("hid.dll")] private static extern int HidP_GetUsageValue(int ReportType, ushort UsagePage, ushort LinkCollection, ushort Usage, out uint UsageValue, IntPtr PreparsedData, byte[] Report, uint ReportLength);
}









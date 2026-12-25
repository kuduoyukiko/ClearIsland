using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// G PRO X SUPERLIGHT 2 LIGHTSPEED receiver battery reader.  Only HID++ GetFeature
// and GetBatteryStatus requests are sent; no persistent configuration is changed.
// Sources: https://support.logi.com/hc/en-us/articles/15235304069783-Specification-G-PRO-X-Superlight-2-Lightspeed-Gaming-Mouse
// https://github.com/Logitech/cpg-docs/blob/master/hidpp20/README.rst
// https://github.com/pwr-Solaar/Solaar/issues/2207 (receiver C54D, slot 1, 0x1004 trace)
public static class Logitech
{
    private const uint ReadWrite = 0xC0000000;
    private const uint ShareReadWrite = 3;
    private const uint OpenExisting = 3;
    private const uint Overlapped = 0x40000000;
    private const uint IoPending = 997;
    private const uint WaitObject0 = 0;
    private const int ReportLength = 20; // HID++ long report (0x11), including report ID.
    private const int IoTimeoutMs = 450;
    private const int ExchangeTimeoutMs = 900;
    private const byte Slot = 1;
    private const byte SoftwareId = 0x0D;

    public static bool IsReceiver(string path)
    {
        // C548 is a Logi Bolt receiver, not this mouse's LIGHTSPEED receiver.
        return !String.IsNullOrEmpty(path) &&
            path.IndexOf("vid_046d&pid_c54d", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static int Read(string path)
    {
        if (!IsReceiver(path)) return -1;
        try
        {
            using (SafeFileHandle handle = CreateFile(path, ReadWrite, ShareReadWrite,
                IntPtr.Zero, OpenExisting, Overlapped, IntPtr.Zero))
            {
                if (handle.IsInvalid || !SupportsLongReports(handle)) return -1;

                // IRoot.GetFeature(0x1004): index is device-specific, never fixed at 6.
                byte[] feature = Exchange(handle, 0, 0, 0x10, 0x04);
                if (feature == null || feature[4] == 0) return -1;
                byte index = feature[4];
                // Unified Battery 0x1004, function 1 (GetStatus): current charge
                // is the first response parameter. Solaar's PRO X 2 trace shows
                // request 11 01 06 1A and reply 11 01 06 1A 61 ... (97%).
                byte[] battery = Exchange(handle, index, 1, 0, 0);
                if (battery == null || battery[4] > 100) return -1;
                return battery[4];
            }
        }
        catch (Exception) { return -1; } // Device removed, busy, or unsupported.
    }

    private static bool SupportsLongReports(SafeFileHandle handle)
    {
        IntPtr data;
        if (!HidD_GetPreparsedData(handle, out data)) return false;
        try
        {
            HIDP_CAPS caps;
            return HidP_GetCaps(data, out caps) == 0x00110000 &&
                caps.UsagePage == 0xFF00 && caps.Usage == 0x0002 &&
                caps.InputReportByteLength >= ReportLength &&
                caps.OutputReportByteLength >= ReportLength;
        }
        finally { HidD_FreePreparsedData(data); }
    }

    private static byte[] Exchange(SafeFileHandle handle, byte feature, byte function,
        byte arg0, byte arg1)
    {
        byte[] request = new byte[ReportLength];
        request[0] = 0x11;
        request[1] = Slot;
        request[2] = feature;
        request[3] = (byte)((function << 4) | SoftwareId);
        request[4] = arg0;
        request[5] = arg1;
        Stopwatch elapsed = Stopwatch.StartNew();
        if (!Transfer(handle, request, true, IoTimeoutMs)) return null;

        // Responses from other software or unsolicited notifications can share
        // this collection. Match the device, feature, function, and software ID.
        for (int i = 0; i < 4; i++)
        {
            byte[] response = new byte[ReportLength];
            int left = ExchangeTimeoutMs - (int)elapsed.ElapsedMilliseconds;
            if (left <= 0 || !Transfer(handle, response, false, left)) return null;
            int match = MatchResponse(request, response);
            if (match > 0) return response;
            if (match < 0) return null;
        }
        return null;
    }

    // 1 = reply, -1 = device error, 0 = unrelated frame or busy acknowledgement.
    private static int MatchResponse(byte[] request, byte[] response)
    {
        if (response[1] != Slot) return 0;
        if (response[0] == 0x11 && response[2] == request[2] &&
            response[3] == request[3]) return 1;
        // HID++ 2.0 error carries the original feature/function at bytes 4/5.
        if (response[0] == 0x11 && response[2] == 0xFF &&
            response[4] == request[2] && response[5] == request[3]) return -1;
        // HID++ 1.0 receiver error; 0x08 is a transient busy acknowledgement.
        if (response[0] == 0x10 && response[2] == 0x8F &&
            response[3] == request[2] && response[4] == request[3])
            return response[6] == 0x08 ? 0 : -1;
        return 0;
    }

    private static bool Transfer(SafeFileHandle handle, byte[] report, bool write, int timeoutMs)
    {
        IntPtr buffer = Marshal.AllocHGlobal(ReportLength);
        IntPtr ov = Marshal.AllocHGlobal(IntPtr.Size == 8 ? 32 : 20);
        EventWaitHandle ev = new EventWaitHandle(false, EventResetMode.ManualReset);
        bool finished = true;
        try
        {
            for (int n = 0; n < ReportLength; n++) Marshal.WriteByte(buffer, n, write ? report[n] : (byte)0);
            for (int n = 0; n < (IntPtr.Size == 8 ? 32 : 20); n++) Marshal.WriteByte(ov, n, 0);
            Marshal.WriteIntPtr(ov, IntPtr.Size == 8 ? 24 : 16, ev.SafeWaitHandle.DangerousGetHandle());
            uint count;
            bool ok = write ? WriteFile(handle, buffer, ReportLength, out count, ov) :
                ReadFile(handle, buffer, ReportLength, out count, ov);
            if (!ok)
            {
                if (Marshal.GetLastWin32Error() != IoPending) return false;
                finished = false;
                if (WaitForSingleObject(ev.SafeWaitHandle.DangerousGetHandle(), (uint)timeoutMs) != WaitObject0)
                {
                    CancelIoEx(handle, ov);
                    // The kernel may still reference both buffers. Keep them if
                    // cancellation does not complete within this bounded wait.
                    if (WaitForSingleObject(ev.SafeWaitHandle.DangerousGetHandle(), 100) != WaitObject0)
                        return false;
                }
                finished = true;
                if (!GetOverlappedResult(handle, ov, out count, false)) return false;
            }
            if (count != ReportLength) return false;
            if (!write) Marshal.Copy(buffer, report, 0, ReportLength);
            return true;
        }
        finally
        {
            if (finished)
            {
                ev.Dispose();
                Marshal.FreeHGlobal(ov);
                Marshal.FreeHGlobal(buffer);
            }
            else
            {
                // Cancellation is asynchronous. Release native memory only
                // after the OVERLAPPED completion event is signaled.
                ThreadPool.RegisterWaitForSingleObject(ev, delegate(object state, bool timedOut)
                {
                    ev.Dispose();
                    Marshal.FreeHGlobal(ov);
                    Marshal.FreeHGlobal(buffer);
                }, null, Timeout.Infinite, true);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HIDP_CAPS
    {
        public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices;
        public ushort NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string path, uint access, uint share,
        IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadFile(SafeFileHandle handle, IntPtr buffer, uint length, out uint read, IntPtr overlapped);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteFile(SafeFileHandle handle, IntPtr buffer, uint length, out uint written, IntPtr overlapped);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetOverlappedResult(SafeFileHandle handle, IntPtr overlapped, out uint bytes, bool wait);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CancelIoEx(SafeFileHandle handle, IntPtr overlapped);
    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr data);
    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr data, out HIDP_CAPS caps);
}

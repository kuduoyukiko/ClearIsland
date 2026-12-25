using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// DeathAdder V3 Pro wireless receiver (1532:00B7). The 90-byte command layout
// and battery command are from OpenRazer's razercommon and razermouse drivers.
public static class Razer
{
    private const uint GenericReadWrite = 0xC0000000;
    private const uint ShareReadWrite = 3;
    private const uint OpenExisting = 3;
    private const int ReportSize = 91; // Windows HID report ID, then 90 Razer bytes.

    public static int Read(string path)
    {
        if (String.IsNullOrEmpty(path) ||
            path.IndexOf("vid_1532&pid_00b7", StringComparison.OrdinalIgnoreCase) < 0)
            return -1;

        try
        {
            // Windows can reserve the mouse collection. HID feature IOCTLs still
            // work on a zero-access handle when read/write opening is denied.
            uint[] accesses = { 0, GenericReadWrite };
            foreach (uint access in accesses)
            {
                using (SafeFileHandle handle = CreateFile(path, access, ShareReadWrite,
                    IntPtr.Zero, OpenExisting, 0, IntPtr.Zero))
                {
                    if (handle.IsInvalid) continue;
                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        byte[] request = new byte[ReportSize];
                        request[0] = 0;    // Feature report ID 0.
                        request[2] = 0x1f; // Transaction ID, Razer byte 1.
                        request[6] = 0x02; // Argument count, Razer byte 5.
                        request[7] = 0x07; // Power command class.
                        request[8] = 0x80; // Get battery level.
                        byte checksum = 0;
                        for (int i = 3; i < 89; i++) checksum ^= request[i];
                        request[89] = checksum; // Razer byte 88.

                        if (!HidD_SetFeature(handle, request, request.Length)) break;
                        Thread.Sleep(50);

                        byte[] response = new byte[ReportSize];
                        response[0] = 0;
                        if (!HidD_GetFeature(handle, response, response.Length)) break;
                        if (response[0] == 0 && response[1] == 0x02 && response[2] == 0x1f &&
                            response[3] == 0 && response[4] == 0 && response[5] == 0 &&
                            response[6] >= 2 && response[6] <= 80 &&
                            response[7] == 0x07 && response[8] == 0x80)
                        {
                            int raw = response[10]; // arguments[1], Razer byte 9.
                            return (raw * 100 + 127) / 255;
                        }
                        Thread.Sleep(10);
                    }
                }
            }
        }
        catch (Exception) { /* An unavailable or disconnected receiver is unknown. */ }
        return -1;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string path, uint access, uint share,
        IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool HidD_SetFeature(SafeFileHandle handle, byte[] report, int length);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool HidD_GetFeature(SafeFileHandle handle, byte[] report, int length);
}

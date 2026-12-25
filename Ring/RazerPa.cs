using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// PA headsets confirmed by HaloBattery: BlackShark V2 Pro 2023 (0555) and
// Barracuda Pro (053A). These are 64-byte interrupt reports, not mouse features.
public static class RazerPa
{
    private const uint Access = 0xC0000000;
    private const uint Share = 3;
    private const uint OpenExisting = 3;
    private const uint Overlapped = 0x40000000;
    private const int ReportLength = 64;
    private const int IoTimeoutMs = 200;

    public static bool IsSupportedPath(string path)
    {
        return !String.IsNullOrEmpty(path) &&
            (path.IndexOf("vid_1532&pid_0536", StringComparison.OrdinalIgnoreCase) >= 0 ||
             path.IndexOf("vid_1532&pid_0555", StringComparison.OrdinalIgnoreCase) >= 0 ||
             path.IndexOf("vid_1532&pid_053a", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    public static string ModelName(string path)
    {
        if (path.IndexOf("pid_0536", StringComparison.OrdinalIgnoreCase) >= 0) return "Razer Barracuda X (2022)";
        return path.IndexOf("pid_053a", StringComparison.OrdinalIgnoreCase) >= 0
            ? "Razer Barracuda Pro" : "Razer BlackShark V2 Pro (2023)";
    }

    public static int Read(string path)
    {
        if (!IsSupportedPath(path)) return -1;
        bool barracuda = path.IndexOf("pid_053a", StringComparison.OrdinalIgnoreCase) >= 0;
        SafeFileHandle handle = CreateFile(path, Access, Share, IntPtr.Zero,
            OpenExisting, Overlapped, IntPtr.Zero);
        if (handle.IsInvalid) { handle.Dispose(); return -1; }
        try
        {
            IntPtr preparsed;
            if (!HidD_GetPreparsedData(handle, out preparsed)) return -1;
            try
            {
                short[] caps = new short[32];
                if (HidP_GetCaps(preparsed, caps) != 0x110000) return -1;
                ushort page = (ushort)caps[1];
                if ((barracuda ? page != 0xff00 : page != 0xff00 && page != 0xff14) ||
                    (ushort)caps[2] != ReportLength ||
                    (ushort)caps[3] != ReportLength) return -1;
            }
            finally { HidD_FreePreparsedData(preparsed); }

            using (FileStream stream = new FileStream(handle, FileAccess.ReadWrite, ReportLength, true))
            {
                byte[] remoteOn = RemoteFrame(barracuda, true);
                if (!Write(stream, remoteOn)) return -1;
                Thread.Sleep(barracuda ? 50 : 35);
                // BlackShark's first remote frame often only wakes the radio.
                if (!barracuda && !Write(stream, remoteOn)) return -1;
                if (!barracuda) Thread.Sleep(35);

                try
                {
                    int level = -1;
                    for (int attempt = 0; attempt < 3 && level < 0; attempt++)
                    {
                        if (!Write(stream, QueryFrame(barracuda))) return -1;
                        for (int reply = 0; reply < 3; reply++)
                        {
                            byte[] data = ReadFrame(stream);
                            // A timed-out overlapped read remains pending until
                            // the handle closes; never start a second one.
                            if (data == null) return -1;
                            level = Parse(data, barracuda);
                            if (level >= 0) break;
                        }
                    }
                    return level;
                }
                finally { Write(stream, RemoteFrame(barracuda, false)); }
            }
        }
        catch (IOException) { return -1; }
        catch (UnauthorizedAccessException) { return -1; }
        catch (ArgumentException) { return -1; }
        finally { handle.Dispose(); }
    }

    internal static byte[] QueryFrame(bool barracuda)
    {
        byte[] b = new byte[ReportLength];
        b[0] = barracuda ? (byte)1 : (byte)2;
        b[1] = 0x80; b[2] = 8;
        if (barracuda)
        {
            b[3] = 0x50; b[4] = 0x41; b[5] = 8; b[6] = 8;
            b[7] = 3; b[8] = 0x21;
        }
        else
        {
            b[5] = 0x50; b[6] = 0x41; b[7] = 8;
            b[9] = 3; b[10] = 0x21;
        }
        return b;
    }

    internal static byte[] RemoteFrame(bool barracuda, bool on)
    {
        byte[] b = QueryFrame(barracuda);
        b[2] = 7;
        if (barracuda)
        {
            b[5] = 0x0e; b[7] = 2; b[8] = 0xe1; b[9] = on ? (byte)1 : (byte)0;
        }
        else
        {
            b[7] = 0x0e; b[9] = 2; b[10] = 0xe1; b[11] = on ? (byte)1 : (byte)0;
        }
        return b;
    }

    internal static int Parse(byte[] data, bool barracuda)
    {
        if (data == null || data.Length != ReportLength) return -1;
        if (barracuda)
        {
            if (data[0] != 1 || data[3] != 0x50 || data[4] != 0x49 ||
                data[13] != 0x21 || (data[14] != 1 && data[14] != 2) ||
                data[15] < 1 || data[15] > 32) return -1;
            return data[16] <= 100 ? data[16] : -1;
        }
        if (data[0] != 2 || data[12] != 0x21 || data[13] != 1 ||
            data[14] < 1 || data[14] > 32) return -1;
        return data[15] <= 100 ? data[15] : -1;
    }

    private static bool Write(FileStream stream, byte[] data)
    {
        IAsyncResult pending = stream.BeginWrite(data, 0, data.Length, null, null);
        if (!pending.AsyncWaitHandle.WaitOne(IoTimeoutMs)) return false;
        stream.EndWrite(pending);
        return true;
    }

    private static byte[] ReadFrame(FileStream stream)
    {
        byte[] data = new byte[ReportLength];
        IAsyncResult pending = stream.BeginRead(data, 0, data.Length, null, null);
        if (!pending.AsyncWaitHandle.WaitOne(IoTimeoutMs)) return null;
        return stream.EndRead(pending) == ReportLength ? data : null;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string path, uint access, uint share,
        IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr data);
    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr data, [Out] short[] caps);
}

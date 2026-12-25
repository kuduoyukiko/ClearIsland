using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// HeadsetControl 4.3.0 JSON API: https://github.com/Sapd/HeadsetControl/blob/4.3.0/docs/LIBRARY_USAGE.md
// The bundled executable is queried only for battery status (-b -o json).
public static class Extended
{
    private const int TimeoutMs = 3000;
    private const int MaxOutputChars = 262144;
    private static readonly Regex WindowsId = new Regex(@"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex HexId = new Regex(@"^0x([0-9a-fA-F]{4})$", RegexOptions.CultureInvariant);

    public static void Merge(List<Device> devices)
    {
        if (devices == null) return;
        string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            @"backends\headsetcontrol\headsetcontrol.exe");
        if (!File.Exists(exe)) return;

        string output = Run(exe);
        if (String.IsNullOrEmpty(output)) return;
        try { MergeJson(devices, output); }
        catch (ArgumentException) { /* Unsupported or malformed JSON is ignored. */ }
        catch (InvalidOperationException) { /* Unsupported or malformed JSON is ignored. */ }
    }

    private static string Run(string exe)
    {
        try
        {
            ProcessStartInfo info = new ProcessStartInfo(exe, "-b -o json");
            info.WorkingDirectory = Path.GetDirectoryName(exe);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            using (Process process = new Process())
            {
                process.StartInfo = info;
                StringBuilder output = new StringBuilder();
                TaskCompletionSource<bool> outputDone = new TaskCompletionSource<bool>();
                object gate = new object();
                process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data == null) { outputDone.TrySetResult(true); return; }
                    lock (gate)
                    {
                        if (output.Length + e.Data.Length + 1 <= MaxOutputChars)
                            output.AppendLine(e.Data);
                    }
                };
                process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { };
                if (!process.Start()) return null;
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                if (!process.WaitForExit(TimeoutMs))
                {
                    try { process.Kill(); }
                    catch (InvalidOperationException) { }
                    process.WaitForExit(250);
                    return null;
                }
                // Exit code 1 also means no supported devices. JSON is the authority.
                if (!outputDone.Task.Wait(250)) return null;
                lock (gate) return output.ToString();
            }
        }
        catch (Exception) { return null; }
    }

    private static void MergeJson(List<Device> devices, string json)
    {
        JavaScriptSerializer parser = new JavaScriptSerializer();
        parser.MaxJsonLength = MaxOutputChars;
        Dictionary<string, object> root = parser.DeserializeObject(json) as Dictionary<string, object>;
        if (root == null || GetString(root, "name") != "HeadsetControl") return;
        object raw;
        if (!root.TryGetValue("devices", out raw)) return;
        object[] rows = raw as object[];
        if (rows == null) return;

        Dictionary<string, int> backendIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (object row in rows)
        {
            Dictionary<string, object> item = row as Dictionary<string, object>;
            if (item == null) continue;
            string vid = Hex4(GetString(item, "id_vendor"));
            string pid = Hex4(GetString(item, "id_product"));
            if (vid == null || pid == null) continue;
            string pair = vid + pid;
            int count;
            backendIds.TryGetValue(pair, out count);
            backendIds[pair] = count + 1;
        }

        foreach (object row in rows)
        {
            Dictionary<string, object> item = row as Dictionary<string, object>;
            if (item == null) continue;
            string vid = Hex4(GetString(item, "id_vendor"));
            string pid = Hex4(GetString(item, "id_product"));
            if (vid == null || pid == null) continue;
            if (backendIds[vid + pid] != 1) continue; // No serial in backend JSON.

            Dictionary<string, object> battery = GetObject(item, "battery");
            if (battery == null) continue; // The device may have no battery capability.
            string state = GetString(battery, "status");
            int level = -1;
            if (state == "BATTERY_AVAILABLE" || state == "BATTERY_CHARGING")
            {
                object value;
                int parsed;
                if (battery.TryGetValue("level", out value) && value != null &&
                    Int32.TryParse(Convert.ToString(value), out parsed) && parsed >= 0 && parsed <= 100)
                    level = parsed;
            }

            Device match = null;
            int matches = 0;
            foreach (Device device in devices)
            {
                string pair = DevicePair(device);
                if (String.Equals(pair, vid + pid, StringComparison.OrdinalIgnoreCase))
                {
                    match = device;
                    matches++;
                }
            }
            // JSON has no serial/path. A shared VID/PID cannot identify one of
            // several identical physical devices, so do not apply it to either.
            if (matches > 1) continue;
            if (match == null)
            {
                match = new Device();
                match.Name = GetString(item, "device");
                if (String.IsNullOrEmpty(match.Name)) match.Name = "Wireless headset";
                match.Link = "USB 接收器 · HeadsetControl";
                match.HardwareId = "VID_" + vid + "&PID_" + pid;
                match.Kind="headset";match.Level = level;
                devices.Add(match);
            }
            else if (level >= 0)
            {
                match.Kind="headset";match.Level = level;
            }
            // BATTERY_UNAVAILABLE, failed reads, and charging without a level
            // remain unknown; an existing valid native reading is preserved.
        }
    }

    private static string DevicePair(Device device)
    {
        if (device == null) return null;
        Match id = WindowsId.Match(device.HardwareId ?? String.Empty);
        if (!id.Success) id = WindowsId.Match(device.Link ?? String.Empty);
        return id.Success ? id.Groups[1].Value + id.Groups[2].Value : null;
    }

    private static string Hex4(string value)
    {
        Match m = HexId.Match(value ?? String.Empty);
        return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
    }

    private static Dictionary<string, object> GetObject(Dictionary<string, object> data, string key)
    {
        object value;
        return data.TryGetValue(key, out value) ? value as Dictionary<string, object> : null;
    }

    private static string GetString(Dictionary<string, object> data, string key)
    {
        object value;
        return data.TryGetValue(key, out value) && value is string ? (string)value : null;
    }
}


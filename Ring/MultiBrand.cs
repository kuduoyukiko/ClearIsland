using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

public static class MultiBrand
{
    private static readonly Regex HardwareIdPattern = new Regex(
        @"^VID_[0-9A-Fa-f]{4}&PID_[0-9A-Fa-f]{4}$", RegexOptions.Compiled);

    [DataContract]
    private sealed class ProbeResult
    {
        [DataMember(Name = "devices")] public List<ProbeDevice> Devices { get; set; }
        [DataMember(Name = "timed_out")] public bool TimedOut { get; set; }
    }

    [DataContract]
    private sealed class ProbeDevice
    {
        [DataMember(Name = "hardware_id")] public string HardwareId { get; set; }
        [DataMember(Name = "source_key")] public string SourceKey { get; set; }
        [DataMember(Name = "name")] public string Name { get; set; }
        [DataMember(Name = "level")] public int? Level { get; set; }
        [DataMember(Name = "kind")] public string Kind { get; set; }
        [DataMember(Name = "source")] public string Source { get; set; }
    }

    public static void Merge(List<Device> list)
    {
        if (list == null) return;
        string executable = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            "backends", "MultiBrandProbe.exe");
        if (!File.Exists(executable)) return;

        string output;
        try
        {
            using (Process process = new Process())
            {
                process.StartInfo = new ProcessStartInfo(executable, "--json");
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.CreateNoWindow = true;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.RedirectStandardError = true;
                StringBuilder stdout = new StringBuilder();
                process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                { if (e.Data != null) stdout.AppendLine(e.Data); };
                process.ErrorDataReceived += delegate { };
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                if (!process.WaitForExit(45000))
                {
                    try { process.Kill(); } catch { }
                    return;
                }
                process.WaitForExit();
                output = stdout.ToString();
            }

            if (String.IsNullOrWhiteSpace(output)) return;
            ProbeResult result;
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(ProbeResult));
            using (MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(output)))
                result = (ProbeResult)serializer.ReadObject(stream);
            if (result == null || result.Devices == null) return;

            HashSet<Device> reusedPlaceholders = new HashSet<Device>();
            foreach (ProbeDevice item in result.Devices)
            {
                if (item == null || !item.Level.HasValue || item.Level.Value < 0 || item.Level.Value > 100)
                    continue;
                string hardwareId = HardwareIdPattern.IsMatch(item.HardwareId ?? String.Empty)
                    ? item.HardwareId.ToUpperInvariant() : String.Empty;
                Device existing = null;
                if (!String.IsNullOrEmpty(item.SourceKey))
                    existing = list.Find(delegate(Device d)
                    { return String.Equals(d.SourceKey, item.SourceKey, StringComparison.Ordinal); });
                if (existing == null && String.IsNullOrEmpty(item.SourceKey) &&
                    !String.IsNullOrEmpty(hardwareId) && !String.IsNullOrEmpty(item.Name))
                    existing = list.Find(delegate(Device d)
                    { return String.Equals(d.HardwareId, hardwareId, StringComparison.OrdinalIgnoreCase) &&
                        String.Equals(d.Name, item.Name, StringComparison.OrdinalIgnoreCase); });
                if (!String.IsNullOrEmpty(hardwareId))
                {
                    Device placeholder = list.Find(delegate(Device d)
                    {
                        return !reusedPlaceholders.Contains(d) &&
                            String.Equals(d.HardwareId, hardwareId, StringComparison.OrdinalIgnoreCase) &&
                            (IsGenericReceiverName(d.Name) || item.Source == "barracuda_x" && d.Name == item.Name);
                    });
                    if (existing == null && placeholder != null)
                    {
                        existing = placeholder;
                        reusedPlaceholders.Add(placeholder);
                    }
                }
                if (existing == null && String.IsNullOrEmpty(hardwareId) && String.IsNullOrEmpty(item.SourceKey) && !String.IsNullOrEmpty(item.Name))
                    existing = list.Find(delegate(Device d)
                    { return String.Equals(d.Name, item.Name, StringComparison.OrdinalIgnoreCase); });

                if (existing == null)
                {
                    existing = new Device();
                    existing.Name = item.Name ?? "Wireless peripheral";
                    existing.Link = "USB";
                    existing.Kind = item.Kind; existing.Level = item.Level.Value;
                    existing.HardwareId = hardwareId;
                    existing.SourceKey = item.SourceKey;
                    list.Add(existing);
                }
                else
                {
                    existing.Kind = item.Kind; existing.Level = item.Level.Value;
                    if ((String.IsNullOrEmpty(existing.Name) || IsGenericReceiverName(existing.Name)) &&
                        !String.IsNullOrEmpty(item.Name))
                        existing.Name = item.Name;
                    if (String.IsNullOrEmpty(existing.Link)) existing.Link = "USB";
                    if (String.IsNullOrEmpty(existing.HardwareId)) existing.HardwareId = hardwareId;
                    if (String.IsNullOrEmpty(existing.SourceKey)) existing.SourceKey = item.SourceKey;
                }
            }
        }
        catch
        {
            // The native reader remains useful if the optional portable provider
            // process is absent, times out, or returns malformed data.
        }
    }

    private static bool IsGenericReceiverName(string name)
    {
        if (String.IsNullOrWhiteSpace(name)) return true;
        string value = name.Trim();
        return value.IndexOf("receiver", StringComparison.OrdinalIgnoreCase) >= 0 ||
            value.IndexOf("dongle", StringComparison.OrdinalIgnoreCase) >= 0 ||
            value.IndexOf("接收器", StringComparison.OrdinalIgnoreCase) >= 0 ||
            String.Equals(value, "HID battery device", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(value, "Wireless peripheral", StringComparison.OrdinalIgnoreCase);
    }
}


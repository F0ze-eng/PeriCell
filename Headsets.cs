using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace PeriCell
{
    internal static class Headsets
    {
        const string FileName = "headsetcontrol-windows-x86_64.exe";
        const string Digest = "7655C4F43206A7E53891E86134D5F5B54009C00EC98FD6D6D7095ED218399C96";
        static readonly Regex DeviceId = new Regex(@"vid_([\da-f]{4})&pid_([\da-f]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Avoid starting a process at every poll if no supported USB headset is attached.
        // The list comes from the same release as the executable. If the list is missing,
        // fall back to the executable's own device discovery.
        static bool NeedsScan(string dir)
        {
            string list = Path.Combine(dir, "Headsets.txt");
            if (!File.Exists(list)) return true;
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadAllLines(list))
                if (line.Length > 9 && line[4] == ':') ids.Add(line.Substring(0, 9));
            if (ids.Count == 0) return true;
            foreach (string path in HidTransport.Paths())
            {
                Match m = DeviceId.Match(path);
                if (m.Success && ids.Contains(m.Groups[1].Value + ":" + m.Groups[2].Value)) return true;
            }
            return false;
        }

        public static void Scan(ScanResult result)
        {
            string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HeadsetControl");
            string exe = Path.Combine(dir, FileName);
            if (!File.Exists(exe)) { result.Note("未安装 USB 耳机组件 HeadsetControl"); return; }
            try
            {
                if (!NeedsScan(dir)) return;
                // Keep a read-only handle while starting the verified, unmodified helper.
                using (var file = File.Open(exe, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var sha = SHA256.Create())
                using (var p = new Process())
                {
                    if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") != Digest)
                    {
                        result.Note("HeadsetControl 文件校验失败，已跳过 USB 耳机检测");
                        return;
                    }
                    p.StartInfo = new ProcessStartInfo {
                        FileName = exe, Arguments = "-b -o json --timeout 1000",
                        WorkingDirectory = dir, CreateNoWindow = true,
                        UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden,
                        RedirectStandardOutput = true, RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8
                    };
                    p.Start();
                    var stream = p.StandardOutput.ReadToEndAsync();
                    var errors = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(5500))
                    {
                        try { p.Kill(); } catch (InvalidOperationException) { }
                        result.Note("USB 耳机检测超时");
                        return;
                    }
                    if (!stream.Wait(300) || !errors.Wait(300) || String.IsNullOrWhiteSpace(stream.Result))
                    {
                        result.Note("USB 耳机组件未返回数据");
                        return;
                    }
                    // The tool also returns valid JSON with exit code 1 when no device matches.
                    Parse(stream.Result, result);
                }
            }
            catch (Exception e) { result.Note("USB 耳机检测失败 (" + e.GetType().Name + ")"); }
        }

        sealed class Reply { public Device[] devices { get; set; } }
        sealed class Device
        {
            public string device { get; set; }
            public string product { get; set; }
            public string id_vendor { get; set; }
            public string id_product { get; set; }
            public Battery battery { get; set; }
        }
        sealed class Battery
        {
            public string status { get; set; }
            public int? level { get; set; }
        }

        static void Parse(string text, ScanResult result)
        {
            var root = new JavaScriptSerializer().Deserialize<Reply>(text);
            if (root == null || root.devices == null || root.devices.Length == 0)
            {
                return;
            }
            var seen = new Dictionary<string, int>();
            foreach (var d in root.devices)
            {
                if (d == null || d.id_vendor == "0xf00b") continue;
                string name = String.IsNullOrWhiteSpace(d.device) ? (d.product ?? "USB 耳机") : d.device;
                string key = "hs:" + d.id_vendor + ":" + d.id_product;
                int count;
                seen.TryGetValue(key, out count);
                seen[key] = count + 1;
                if (count > 0) { key += ":" + (count + 1); name += " #" + (count + 1); }
                Battery b = d.battery;
                if (b == null || (b.status != "BATTERY_AVAILABLE" && b.status != "BATTERY_CHARGING"))
                {
                    result.Note(name + " 未返回电量，请确认耳机已开机");
                    continue;
                }
                bool charging = b.status == "BATTERY_CHARGING";
                int percent = b.level ?? -1;
                if (percent < 0 || percent > 100)
                {
                    result.Note(name + (charging ? " 正在充电，未报告百分比" : " 未报告有效百分比"));
                    continue;
                }
                result.Add(key, name, percent, charging, "HeadsetControl", "headset");
                if(d.id_vendor!=null && d.id_product!=null){
                    var code=(d.id_vendor+":"+d.id_product).ToUpperInvariant().Replace("0X","");
                    if(Regex.IsMatch(code,"^[0-9A-F]{4}:[0-9A-F]{4}$")){
                        result.ReportedUsb.Add(code); ExtendedScan.Track(result,code);
                    }
                }
            }
        }
    }
}

using System;
using System.Diagnostics;
using System.Text;
using System.Collections.Generic;

namespace PeriCell
{
    // HID++ 2.0 uses the vendor-defined long report collection. Separate
    // read-only 1.x fallback only for the matching Unifying short collection.
    internal static class Logitech
    {
        private static bool IsLongReport(string path)
        {
            ushort[] caps = HidTransport.Caps(path);
            return caps != null && caps[1] == 0xff00 && caps[0] == 2 && caps[2] == 20 && caps[3] == 20;
        }
        internal static bool MatchesRealtime(string pair,string path)
        {
            return pair.StartsWith("046DC5",StringComparison.Ordinal) && IsLongReport(path);
        }

        // An idle LIGHTSPEED receiver can take almost a second to reply to
        // the very first root lookup (measured on 046D:C54D). Allow that one
        // request to complete without retransmitting or displaying old data.
        internal static int Deadline(int now,int sequence,bool lightspeed)
        {
            int budget=sequence==0?(lightspeed?1550:510):260;
            return Math.Min(2800,now+budget);
        }

        private sealed class Channel : IDisposable
        {
            readonly HidTransport io;
            public HidTransport Primary {get{return io;}}
            readonly Stopwatch elapsed = Stopwatch.StartNew();
            readonly bool lightspeed;
            int sequence;
            public int Slot;
            public bool IsOpen { get { return io.IsOpen; } }
            public Channel(string path,bool lightspeed) { this.lightspeed=lightspeed;io = new HidTransport(path); }
            public void Dispose() { io.Dispose(); }

            public byte[] Ask(int feature, int fn, int p0 = 0, int p1 = 0)
            {
                int now = (int)elapsed.ElapsedMilliseconds;
                int deadline = Deadline(now,sequence,lightspeed);
                if(deadline<=now)return null;
                int command = (fn << 4) | (9 + (sequence++ % 7));
                byte[] report = new byte[20];
                report[0] = 0x11;
                report[1] = (byte)Slot;
                report[2] = (byte)feature;
                report[3] = (byte)command;
                report[4] = (byte)p0;
                report[5] = (byte)p1;
                if (!io.Write(report, deadline - now)) return null;
                while (io.Read(report, deadline - (int)elapsed.ElapsedMilliseconds))
                {
                    if (report[0] != 0x11 || report[1] != Slot) continue;
                    if (report[2] == feature && report[3] == command)
                    {
                        return report;
                    }
                    if ((report[2] == 0xff || report[2] == 0x8f) &&
                        report[3] == feature && report[4] == command) return null;
                }
                return null;
            }
            public int Feature(int code)
            {
                byte[] response = Ask(0, 0, code >> 8, code & 255);
                if (response == null) return -1;
                return response[4] < 0x80 ? response[4] : 0;
            }
        }

        private sealed class Reading
        {
            public int Percent;
            public bool? Charging;
            public string Source = "罗技 HID++";
        }
        // Cache identification and capabilities only. Re-discover the feature
        // index before each status read; it may change after a wireless handoff.
        internal sealed class Route
        {
            public int Code,Index;
            public byte[] Caps;
            public string Name,Kind;
            public DateTime Identified;
            public bool Current(DateTime time) => !String.IsNullOrWhiteSpace(Name) && Kind!="other"
                && time>=Identified && (time-Identified).TotalSeconds<45;
        }

        // Data starts after the four-byte HID++ packet header.
        // Feature 0x1004 advertises support for exact SOC in capability bit 1.
        private static Reading Unified(byte[] status, byte[] caps)
        {
            if (status == null || status[6] > 4) return null;
            Reading value = new Reading();
            if (status[6] != 4) value.Charging = status[6] == 1 || status[6] == 2;
            bool hasPercent = caps == null ? status[4] > 0 : (caps[5] & 2) != 0;
            if (hasPercent)
            {
                if (status[4] > 100) return null;
                value.Percent = status[4];
                return value;
            }
            // Some replaceable-battery models only return four levels.
            value.Source += " · 档位估算";
            switch (status[5])
            {
                case 1: value.Percent = 5; break;
                case 2: value.Percent = 20; break;
                case 4: value.Percent = 55; break;
                case 8: value.Percent = 90; break;
                default: return null;
            }
            return value;
        }

        private static Reading Classic(byte[] status, byte[] caps)
        {
            // 0x1000 may return zero as a placeholder while charging.
            if (status == null || status[6] > 4) return null;
            if (status[6] == 3) return new Reading { Percent = 100, Charging = false };
            if (status[4] > 100 || (status[4] == 0 && status[6] != 0)) return null;
            Reading value = new Reading { Percent = status[4], Charging = status[6] != 0 };
            if (caps != null && (caps[4] < 10 || (caps[5] & 2) == 0)) value.Source += " · 档位";
            return value;
        }

        private static Reading Voltage(byte[] status, bool adc)
        {
            if (status == null) return null;
            int mv = (status[4] << 8) | status[5];
            int flags = status[6];
            if (mv < 3000 || mv > 4400 || (adc && (flags & 1) == 0)) return null;
            // Approximate single-cell discharge curve. This is not a measurement
            // of capacity, particularly while charging. Always label it as such.
            int[] knots = { 3500, 3670, 3720, 3750, 3780, 3810, 3860, 3920, 3990, 4070, 4190 };
            int percent = 0;
            for (int i = 1; i < knots.Length && mv > knots[i-1]; ++i)
            {
                double fraction = (mv - knots[i-1]) / (double)(knots[i] - knots[i-1]);
                percent = (int)Math.Round(10 * (i - 1 + Math.Min(1.0, fraction)));
            }
            bool charging = adc ? (flags & 2) != 0 : (flags & 0x87) == 0x80;
            if (!adc && (flags & 0x87) == 0x81) percent = 100;
            return new Reading { Percent = percent, Charging = charging, Source = "罗技 HID++ · 电压估算" };
        }

        private static Reading Battery(Channel c,Route route=null)
        {
            int index = c.Feature(0x1004);
            if (index < 0) return null; // empty slot, sleeping device or HID++ 1.x
            if (index > 0)
            {
                byte[] caps = route!=null && route.Code==0x1004 && route.Index==index && route.Current(DateTime.UtcNow)
                    && route.Caps!=null ? route.Caps : c.Ask(index, 0);
                Reading value = Unified(c.Ask(index, 1), caps);
                if (value != null) {
                    if(route!=null){
                        if(route.Code!=0x1004 || route.Index!=index)route.Name=null;
                        route.Code=0x1004;route.Index=index;route.Caps=caps;
                    }
                    return value;
                }
            }
            index = c.Feature(0x1000);
            if (index > 0)
            {
                Reading value = Classic(c.Ask(index, 0), c.Ask(index, 1));
                if (value != null) return value;
            }
            index = c.Feature(0x1001);
            if (index > 0)
            {
                Reading value = Voltage(c.Ask(index, 0), false);
                if (value != null) return value;
            }
            index = c.Feature(0x1f20);
            return index > 0 ? Voltage(c.Ask(index, 0), true) : null;
        }

        private static string Name(Channel c, string pid, out string kind)
        {
            string fallback = "罗技 " + pid + (c.Slot == 255 ? "" : " · " + c.Slot);
            kind = pid.StartsWith("0A", StringComparison.Ordinal) ? "headset" : "other";
            int index = c.Feature(0x0005);
            if (index <= 0) return fallback;
            byte[] type = c.Ask(index, 2);
            if (type != null)
            {
                switch (type[4])
                {
                    case 0: case 2: kind = "keyboard"; break;
                    case 3: case 4: case 5: kind = "mouse"; break;
                }
            }
            byte[] count = c.Ask(index, 0);
            if (count == null || count[4] == 0 || count[4] > 96) return fallback;
            byte[] bytes = new byte[count[4]];
            for (int pos = 0; pos < bytes.Length; pos += 16)
            {
                byte[] part = c.Ask(index, 1, pos);
                if (part == null) return fallback;
                Array.Copy(part, 4, bytes, pos, Math.Min(16, bytes.Length - pos));
            }
            string name = Encoding.UTF8.GetString(bytes).Trim('\0').Trim();
            if (name.Length == 0) return fallback;
            foreach (char ch in name) if (char.IsControl(ch)) return fallback;
            return name.StartsWith("Logi", StringComparison.OrdinalIgnoreCase) ? name : "罗技 " + name;
        }

        private static int[] Slots(string pid)
        {
            switch (pid)
            {
                // LIGHTSPEED receivers can be shared by a mouse and keyboard.
                case "C539": case "C53A": case "C53D": case "C53F": case "C541":
                case "C543": case "C545": case "C547": case "C54D": case "C54F":
                    return new int[] { 1, 2 };
                // Unifying and Bolt
                case "C52B": case "C532": case "C548":
                    return new int[] { 1, 2, 3, 4, 5, 6 };
                default:
                    return pid.StartsWith("C5", StringComparison.Ordinal) ?
                        new int[] { 1, 2, 255 } : new int[] { 255 };
            }
        }

        public static void Scan(ScanResult result) { ScanNow(result,null); }
        internal static void ScanNow(ScanResult result,Dictionary<string,Route> routes)
        {
            foreach (string path in HidTransport.Paths())
            {
                string key = path.ToUpperInvariant();
                const string vendor = "VID_046D&PID_";
                int marker = key.IndexOf(vendor, StringComparison.Ordinal);
                if (marker < 0 || key.Length < marker + vendor.Length + 4 || !IsLongReport(path)) continue;
                string pid = key.Substring(marker + vendor.Length, 4);
                // The persistent ID distinguishes identical receivers without
                // including a raw device interface path in preferences.
                uint token = 2166136261;
                foreach (char ch in key) token = unchecked((token ^ ch) * 16777619);
                int[] slots=Slots(pid);
                using (Channel c = new Channel(path,slots.Length==2))
                {
                    if (!c.IsOpen) { result.Note("罗技 " + pid + " 的 HID++ 接口无法打开"); continue; }
                    bool found = false;
                    var failed=new System.Collections.Generic.List<int>();
                    string prefix="logi-"+token.ToString("X8")+"-";
                    foreach (int slot in slots)
                    {
                        c.Slot = slot;
                        string identity=prefix+slot;
                        Route route=null;
                        if(routes!=null && !routes.TryGetValue(identity,out route))route=new Route();
                        Reading value = Battery(c,route);
                        if (value == null) {routes?.Remove(identity);failed.Add(slot);continue;}
                        string kind,name;
                        if(route!=null && route.Current(DateTime.UtcNow)){
                            name=route.Name;kind=route.Kind;
                        }else {
                            name=Name(c,pid,out kind);
                            if(route!=null){
                                route.Name=name;route.Kind=kind;route.Identified=DateTime.UtcNow;
                                routes[identity]=route;
                            }
                        }
                        result.Add(identity, name,
                            value.Percent, value.Charging, value.Source, kind);
                        found = true;
                    }
                    found|=LogitechLegacy.Fallback(result,path,c.Primary,pid,prefix,failed);
                    if (!found) result.Note(ReceiverStatus.NoReading);
                }
            }
        }
    }
}



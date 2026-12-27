using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace PeriCell
{
    // Product tables and protocol references: qu1ncky/BatteryTray (MIT),
    // src/providers/steelseries.rs and src/providers/devices/corsair.rs.
    // No mode, lighting, pairing, wake, or configuration requests.
    internal static class Extra
    {
        private enum Family { Aerox, Aerox2, Rival, Corsair }

        private sealed class Device
        {
            public readonly string Name;
            public readonly Family Protocol;
            public readonly int Interface;
            public readonly bool Wireless;
            public readonly bool Keyboard;
            public Device(string name, Family protocol, int mi, bool wireless, bool keyboard = false)
            {
                Name = name;
                Protocol = protocol;
                Interface = mi;
                Wireless = wireless;
                Keyboard = keyboard;
            }
        }

        private static readonly Dictionary<int, Device> Steel = new Dictionary<int, Device>();
        private static readonly Dictionary<int, Device> Corsair = new Dictionary<int, Device>();
        private static readonly Dictionary<int, int> Receivers = new Dictionary<int, int> {
            // Receiver PID -> supplied model's PID, or 0 for a multi-device receiver.
            {0x1ba6, 0}, {0x1bdc, 0}, {0x2b00, 0}, {0x1b7f, 0x1b7e}, {0x1b81, 0x1b80},
            {0x1b65, 0x1b5e}, {0x1b66, 0x1b4c}, {0x1b62, 0x1b6e}, {0x2b07, 0x2b10},
            {0x1b94, -1} // Katar Pro Wireless uses replaceable batteries.
        };

        static Extra()
        {
            SteelModel("Aerox 3 Wireless", Family.Aerox, 3, 0x1838, 0x183a, 0x1878, 0x187a);
            SteelModel("Aerox 3 Wireless Gen 2", Family.Aerox2, 3, 0x1890, 0x1892);
            SteelModel("Aerox 5 Wireless", Family.Aerox, 3, 0x1852, 0x1854, 0x185c, 0x185e, 0x1860, 0x1862);
            SteelModel("Aerox 9 Wireless", Family.Aerox, 3, 0x1858, 0x185a, 0x1874, 0x1876);
            SteelModel("Prime Wireless", Family.Aerox, 3, 0x1840, 0x1842);
            SteelModel("Prime Mini Wireless", Family.Aerox, 3, 0x1848, 0x184a);
            SteelModel("Rival 3 Wireless", Family.Rival, 3, 0x1830);
            SteelModel("Rival 3 Wireless Gen 2", Family.Rival, 3, 0x1872);
            SteelModel("Rival 650 Wireless", Family.Rival, 0, 0x1726, 0x172b);

            CorsairModel("Dark Core RGB Pro SE", false, 0x1b7e);
            CorsairModel("Dark Core RGB Pro", false, 0x1b80);
            CorsairModel("Ironclaw RGB Wireless", false, 0x1b4c);
            CorsairModel("Ironclaw Wireless SE", false, 0x2b32);
            CorsairModel("Harpoon RGB Wireless", false, 0x1b5e);
            CorsairModel("Harpoon V2 Wireless", false, 0x2b2e);
            CorsairModel("Sabre RGB Pro Wireless", false, 0x1b98);
            CorsairModel("M65 RGB Ultra Wireless", false, 0x1bb5, 0x1bd6);
            CorsairModel("M75 Wireless", false, 0x1bf1, 0x2b08);
            CorsairModel("M75 Air", false, 0x1bf2);
            CorsairModel("Scimitar RGB Elite Wireless", false, 0x1bdb);
            CorsairModel("Scimitar Elite Wireless SE", false, 0x2b22);
            CorsairModel("Nightsabre Wireless", false, 0x1bb8);
            CorsairModel("Darkstar Wireless", false, 0x1bb2);
            CorsairModel("M55 Wireless", false, 0x1bfb);
            CorsairModel("Katar Pro Wireless", false, -1);
            CorsairModel("K57 RGB Wireless", true, 0x1b6e);
            CorsairModel("K100 Air Wireless", true, 0x1bab);
            CorsairModel("K70 Pro Mini Wireless", true, 0x1bb6, 0x1bd3);
            CorsairModel("K70 Core TKL Wireless", true, 0x2b02);
            CorsairModel("K65 Plus Wireless", true, 0x2b10, 0x2b11, 0x2b23);
            CorsairModel("MAKR 75", true, 0x2b04);
        }

        // The SteelSeries table alternates receiver and cable IDs for each revision.
        private static void SteelModel(string name, Family protocol, int mi, params int[] ids)
        {
            for (int i = 0; i < ids.Length; i++)
                Steel.Add(ids[i], new Device("SteelSeries " + name, protocol, mi, i % 2 == 0));
        }

        private static void CorsairModel(string name, bool keyboard, params int[] ids)
        {
            foreach (int pid in ids)
                Corsair.Add(pid, new Device("Corsair " + name, Family.Corsair, 1, false, keyboard));
        }

        private sealed class Reading
        {
            public Device Model;
            public int Level;
            public bool? Charging;
            public bool Wireless;
        }

        private static Reading SteelBattery(HidTransport hid, ushort[] caps, Device m)
        {
            byte[] request = new byte[caps[3]], response = new byte[caps[2]];
            bool rival = m.Protocol == Family.Rival;
            request[1] = (byte)(rival ? 0xaa : m.Wireless ? 0xd2 : 0x92);
            if (rival) request[2] = 1;
            // Rival has no echo byte. Confirm its level and charge flag twice.
            int last = -1;
            for (int pass = 0; pass < (rival ? 2 : 1); pass++)
            {
                if (!hid.Write(request, 200)) return null;
                Stopwatch timer = Stopwatch.StartNew();
                for (int n = 0; n < 96; n++)
                {
                    int left = 300 - (int)timer.ElapsedMilliseconds;
                    if (left <= 0 || !hid.Read(response, left)) return null;
                    if (response[0] != 0) continue;
                    if (rival)
                    {
                        if (response[1] > 100 || response[3] > 1) continue;
                        if (response[1] == 0 && response[2] == 0 && response[3] == 0) continue;
                        int sample = response[1] | (response[3] << 8);
                        if (pass == 0) { last = sample; break; }
                        if (sample != last) continue;
                        return new Reading { Model = m, Level = response[1], Charging = response[3] == 1, Wireless = m.Wireless };
                    }
                    if (m.Protocol == Family.Aerox2)
                    {
                        if (response[1] != request[1]) continue;
                        if (response[2] > 2 || response[3] > 100) return null;
                        return new Reading { Model = m, Level = response[3], Charging = response[2] == 1, Wireless = m.Wireless };
                    }
                    // Some first-generation firmware clears the high bit of the echo.
                    if (response[1] != request[1] && response[1] != (request[1] & 0x7f)) continue;
                    int level = ((response[2] & 0x7f) - 1) * 5;
                    if (level < 0 || level > 100) return null;
                    return new Reading { Model = m, Level = level, Charging = (response[2] & 0x80) != 0, Wireless = m.Wireless };
                }
                if (last < 0) break;
            }
            return null;
        }

        // Corsair Bragi replies identify a slot but do not echo the requested
        // property. Require two matching reads to reject interleaved iCUE traffic.
        private sealed class Bragi
        {
            private readonly HidTransport hid;
            private readonly byte[] output, input;
            private readonly Stopwatch timer = Stopwatch.StartNew();
            private int Budget { get { return 2400 - (int)timer.ElapsedMilliseconds; } }

            public Bragi(HidTransport port, ushort[] caps)
            {
                hid = port;
                input = new byte[caps[2]];
                output = new byte[caps[3]];
            }

            private int Get(int slot, byte property)
            {
                output[1] = (byte)(8 + slot);
                output[2] = 2; // read a property
                output[3] = property;
                if (Budget <= 0 || !hid.Write(output, Math.Min(200, Budget))) return -1;
                int stop = Math.Max(0, Budget - 350);
                for (int n = 0; n < 32; n++)
                {
                    int left = Budget - stop;
                    if (left <= 0 || !hid.Read(input, left)) break;
                    if (input[0] != 0 || input[2] != 2 || (input[1] != slot && input[1] != 8 + slot)) continue;
                    if (input[3] != 0) return -1;
                    uint value = BitConverter.ToUInt32(input, 4);
                    return value <= 65535 ? (int)value : -1;
                }
                return -1;
            }

            private int Confirm(int slot, byte property, int min, int max, int tolerance)
            {
                int previous = -1;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    int v = Get(slot, property);
                    if (v < 0) break;
                    if (v < min || v > max) { previous = -1; continue; }
                    if (previous >= 0 && Math.Abs(previous - v) <= tolerance) return v;
                    previous = v;
                }
                return -1;
            }

            private void Battery(List<Reading> values, int slot, Device m)
            {
                int tenths = Confirm(slot, 0x0f, 1, 1000, 10);
                if (tenths < 0) return;
                int power = Confirm(slot, 0x10, 1, 3, 0);
                // Some cabled devices report a constant 100% until fully charged.
                if (slot == 0 && tenths == 1000 && power != 3) return;
                values.Add(new Reading { Model = m, Level = Math.Max(1, tenths / 10), Wireless = slot != 0,
                    Charging = power < 0 ? (bool?)null : power == 1 });
            }

            public void Collect(List<Reading> values, int pid)
            {
                int supplied;
                if (!Receivers.TryGetValue(pid, out supplied))
                {
                    Battery(values, 0, Corsair[pid]);
                    return;
                }
                int linked = Confirm(0, 0x36, 0, 255, 0);
                // Older receivers may refuse the bitmap or omit slot one.
                if (linked < 0) linked = supplied != 0 ? 2 : 14;
                if ((linked & 0xfe) == 0) linked = 2;
                for (int slot = 1; slot <= 7 && Budget > 0; slot++)
                {
                    if ((linked & (1 << slot)) == 0) continue;
                    int child = Confirm(slot, 0x12, 1, 65534, 0);
                    if (child < 0)
                    {
                        if (slot != 1 || supplied == 0) continue;
                        child = supplied;
                    }
                    Device model;
                    if (Corsair.TryGetValue(child, out model)) Battery(values, slot, model);
                }
            }
        }

        public static void Scan(ScanResult result)
        {
            List<Reading> values = new List<Reading>();
            foreach (string path in HidTransport.Paths())
            {
                string[] sections = path.ToUpperInvariant().Split('#');
                if (sections.Length < 4) continue;
                string[] tokens = sections[1].Split('&');
                bool steel = tokens[0] == "VID_1038";
                if ((!steel && tokens[0] != "VID_1B1C") || tokens.Length < 2 ||
                    tokens[1].Length != 8 || !tokens[1].StartsWith("PID_", StringComparison.Ordinal)) continue;
                int pid;
                if (!int.TryParse(tokens[1].Substring(4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out pid)) continue;
                Device model = null;
                if (steel && !Steel.TryGetValue(pid, out model)) continue;
                if (!steel && (pid == 0x1bfb || (!Corsair.ContainsKey(pid) && !Receivers.ContainsKey(pid)))) continue;
                int mi = steel ? model.Interface : 1;
                if (Array.IndexOf(tokens, "MI_" + mi.ToString("X2")) < 0 &&
                    (mi != 0 || sections[1].Contains("&MI_"))) continue;
                ushort[] caps = HidTransport.Caps(path);
                if (caps == null || caps[1] < 0xff00 || caps[2] < 4 || caps[3] < 3 ||
                    caps[2] > 1025 || caps[3] > 1025) continue;
                if (!steel && (caps[0] != 1 || caps[1] != 0xff42 || caps[2] < 65 || caps[3] < 65)) continue;
                int before = values.Count;
                using (HidTransport hid = new HidTransport(path))
                {
                    if (hid.IsOpen && steel)
                    {
                        Reading reading = SteelBattery(hid, caps, model);
                        if (reading != null) values.Add(reading);
                    }
                    else if (hid.IsOpen) new Bragi(hid, caps).Collect(values, pid);
                }
                if (before == values.Count)
                    result.Note((steel ? model.Name : "Corsair " + pid.ToString("X4")) + " 未返回有效电量，请检查连接或休眠状态。");
            }

            // Prefer a live cable reading when the receiver is still plugged in.
            HashSet<string> wired = new HashSet<string>();
            foreach (Reading value in values) if (!value.Wireless) wired.Add(value.Model.Name);
            Dictionary<string, int> counts = new Dictionary<string, int>();
            foreach (Reading value in values)
            {
                string name = value.Model.Name;
                if (value.Wireless && wired.Contains(name)) continue;
                int index;
                counts.TryGetValue(name, out index);
                counts[name] = ++index;
                bool corsair = value.Model.Protocol == Family.Corsair;
                string source = (corsair ? "海盗船 " : "赛睿 ") + (value.Wireless ? "2.4 GHz" : "USB");
                if (value.Model.Protocol == Family.Aerox) source += " · 5% 档位";
                string key = name.Replace(' ', '-').ToLowerInvariant() + "-" + index;
                result.Add(key, name + (index == 1 ? "" : " #" + index), value.Level, value.Charging, source,
                    value.Model.Keyboard ? "keyboard" : "mouse");
            }
        }
    }
}

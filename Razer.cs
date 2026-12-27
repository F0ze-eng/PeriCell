using System;
using System.Collections.Generic;
using System.Threading;

namespace PeriCell
{
    // The whitelist specifies the exact interface, transaction ID and minimum
    // settle time. No device configuration commands are issued.
    internal static class Razer
    {
        private sealed class Model
        {
            public readonly string Product, Id, Name, Kind, Interface;
            public readonly bool Wireless, Rechargeable;
            public readonly byte Transaction;
            public readonly int Delay;

            public Model(int pid, string id, string name, string kind, bool wireless,
                int number, byte transaction, int delay, bool rechargeable)
            {
                Product = pid.ToString("X4");
                Id = "razer-" + id;
                Name = "雷蛇 " + name;
                Kind = kind;
                Wireless = wireless;
                Interface = number.ToString("X2");
                Transaction = transaction;
                Delay = delay;
                Rechargeable = rechargeable;
            }
        }

        /*
        USB device table adapted from qu1ncky/BatteryTray,
        src/providers/razer_peripheral.rs.

MIT License

Copyright (c) 2026 qu1ncky

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
        */
        private static readonly Model[] Models = new Model[] {
            new Model(0x001F, "naga-epic", "Naga Epic", "mouse", true, 0, 0xFF, 1, true),
            new Model(0x0024, "mamba-2012", "Mamba 2012", "mouse", false, 0, 0xFF, 1, true),
            new Model(0x0025, "mamba-2012", "Mamba 2012", "mouse", true, 0, 0xFF, 1, true),
            new Model(0x0032, "ouroboros", "Ouroboros", "mouse", true, 0, 0xFF, 1, true),
            new Model(0x003E, "naga-epic-chroma", "Naga Epic Chroma", "mouse", true, 0, 0xFF, 1, true),
            new Model(0x003F, "naga-epic-chroma", "Naga Epic Chroma", "mouse", true, 0, 0xFF, 1, true),
            new Model(0x0044, "mamba", "Mamba", "mouse", false, 0, 0xFF, 1, true),
            new Model(0x0045, "mamba", "Mamba", "mouse", true, 0, 0xFF, 1, true),
            new Model(0x0059, "lancehead", "Lancehead", "mouse", false, 0, 0x3F, 1, true),
            new Model(0x005A, "lancehead", "Lancehead", "mouse", true, 0, 0x3F, 1, true),
            new Model(0x0062, "atheris", "Atheris", "mouse", true, 0, 0x1F, 400, false),
            new Model(0x006F, "lancehead-wireless", "Lancehead Wireless", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x0070, "lancehead-wireless", "Lancehead Wireless", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x0072, "mamba-wireless", "Mamba Wireless", "mouse", true, 0, 0x3F, 31, true),
            new Model(0x0073, "mamba-wireless", "Mamba Wireless", "mouse", false, 0, 0x3F, 31, true),
            new Model(0x0077, "pro-click", "Pro Click", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x0080, "pro-click", "Pro Click", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x007A, "viper-ultimate", "Viper Ultimate", "mouse", false, 0, 0xFF, 60, true),
            new Model(0x007B, "viper-ultimate", "Viper Ultimate", "mouse", true, 0, 0xFF, 60, true),
            new Model(0x007C, "deathadder-v2-pro", "DeathAdder V2 Pro", "mouse", false, 0, 0x3F, 60, true),
            new Model(0x007D, "deathadder-v2-pro", "DeathAdder V2 Pro", "mouse", true, 0, 0x3F, 60, true),
            new Model(0x0083, "basilisk-x-hyperspeed", "Basilisk X HyperSpeed", "mouse", true, 0, 0xFF, 31, false),
            new Model(0x0086, "basilisk-ultimate", "Basilisk Ultimate", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x0088, "basilisk-ultimate", "Basilisk Ultimate", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x008F, "naga-pro", "Naga Pro", "mouse", false, 0, 0x1F, 1, true),
            new Model(0x0090, "naga-pro", "Naga Pro", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x0094, "orochi-v2", "Orochi V2", "mouse", true, 0, 0x1F, 400, false),
            new Model(0x0095, "orochi-v2", "Orochi V2", "mouse", true, 0, 0x1F, 400, false),
            new Model(0x009A, "pro-click-mini", "Pro Click Mini", "mouse", true, 0, 0x1F, 31, false),
            new Model(0x009C, "deathadder-v2-x", "DeathAdder V2 X HyperSpeed", "mouse", true, 0, 0x1F, 31, false),
            new Model(0x009E, "viper-mini-se", "Viper Mini SE", "mouse", false, 0, 0x1F, 60, true),
            new Model(0x009F, "viper-mini-se", "Viper Mini SE", "mouse", true, 0, 0x1F, 60, true),
            new Model(0x00A5, "viper-v2-pro", "Viper V2 Pro", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00A6, "viper-v2-pro", "Viper V2 Pro", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00A7, "naga-v2-pro", "Naga V2 Pro", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00A8, "naga-v2-pro", "Naga V2 Pro", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00AA, "basilisk-v3-pro", "Basilisk V3 Pro", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00AB, "basilisk-v3-pro", "Basilisk V3 Pro", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00AF, "cobra-pro", "Cobra Pro", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00B0, "cobra-pro", "Cobra Pro", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00B3, "hyperpolling", "HyperPolling Mouse", "mouse", true, 0, 0x1F, 60, true),
            new Model(0x00B4, "naga-v2-hyperspeed", "Naga V2 HyperSpeed", "mouse", true, 0, 0x1F, 31, false),
            new Model(0x00B6, "deathadder-v3-pro", "DeathAdder V3 Pro", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00B7, "deathadder-v3-pro", "DeathAdder V3 Pro", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00C2, "deathadder-v3-pro", "DeathAdder V3 Pro", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00C3, "deathadder-v3-pro", "DeathAdder V3 Pro", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00B8, "viper-v3-hyperspeed", "Viper V3 HyperSpeed", "mouse", true, 0, 0x1F, 60, false),
            new Model(0x00B9, "basilisk-v3-x", "Basilisk V3 X HyperSpeed", "mouse", true, 0, 0x1F, 31, false),
            new Model(0x00BE, "deathadder-v4-pro", "DeathAdder V4 Pro", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00BF, "deathadder-v4-pro", "DeathAdder V4 Pro", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00C0, "viper-v3-pro", "Viper V3 Pro", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00C1, "viper-v3-pro", "Viper V3 Pro", "mouse", true, 0, 0x1F, 60, true),
            new Model(0x00C4, "deathadder-v3-hyperspeed", "DeathAdder V3 HyperSpeed", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00C5, "deathadder-v3-hyperspeed", "DeathAdder V3 HyperSpeed", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00C7, "pro-click-v2-vertical", "Pro Click V2 Vertical", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00C8, "pro-click-v2-vertical", "Pro Click V2 Vertical", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00CC, "basilisk-v3-pro-35k", "Basilisk V3 Pro 35K", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00CD, "basilisk-v3-pro-35k", "Basilisk V3 Pro 35K", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00D0, "pro-click-v2", "Pro Click V2", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00D1, "pro-click-v2", "Pro Click V2", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00D3, "basilisk-mobile", "Basilisk Mobile", "mouse", false, 0, 0x1F, 31, false),
            new Model(0x00D4, "basilisk-mobile", "Basilisk Mobile", "mouse", true, 0, 0x1F, 31, false),
            new Model(0x00D6, "basilisk-v3-pro-35k-pg", "Basilisk V3 Pro 35K Phantom Green", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00D7, "basilisk-v3-pro-35k-pg", "Basilisk V3 Pro 35K Phantom Green", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00DA, "cobra-hyperspeed", "Cobra HyperSpeed", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00DB, "cobra-hyperspeed", "Cobra HyperSpeed", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x00DE, "viper-v3-pro-se", "Viper V3 Pro SE", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00DF, "viper-v3-pro-se", "Viper V3 Pro SE", "mouse", true, 0, 0x1F, 60, true),
            new Model(0x00E0, "orochi-v2", "Orochi V2", "mouse", true, 0, 0x1F, 400, false),
            new Model(0x00E2, "basilisk-v4-pro", "Basilisk V4 Pro", "mouse", false, 3, 0x1F, 31, true),
            new Model(0x00E3, "basilisk-v4-pro", "Basilisk V4 Pro", "mouse", true, 3, 0x1F, 31, true),
            new Model(0x00E5, "viper-v4-pro", "Viper V4 Pro", "mouse", false, 3, 0x1F, 60, true),
            new Model(0x00E6, "viper-v4-pro", "Viper V4 Pro", "mouse", true, 3, 0x1F, 60, true),
            new Model(0x00E7, "naga-v3-pro", "Naga V3 Pro", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00E8, "naga-v3-pro", "Naga V3 Pro", "mouse", true, 3, 0x1F, 100, true),
            new Model(0x00EA, "basilisk-v4-hyperspeed", "Basilisk V4 HyperSpeed", "mouse", true, 3, 0x1F, 31, true),
            new Model(0x00EB, "basilisk-v4-hyperspeed", "Basilisk V4 HyperSpeed", "mouse", false, 3, 0x1F, 31, true),
            new Model(0x00EF, "deathadder-v4-pro", "DeathAdder V4 Pro", "mouse", false, 0, 0x1F, 31, true),
            new Model(0x00F0, "deathadder-v4-pro", "DeathAdder V4 Pro", "mouse", true, 0, 0x1F, 31, true),
            new Model(0x0258, "blackwidow-v3-mini", "BlackWidow V3 Mini HyperSpeed", "keyboard", false, 3, 0x1F, 1, true),
            new Model(0x0271, "blackwidow-v3-mini", "BlackWidow V3 Mini HyperSpeed", "keyboard", true, 3, 0x9F, 5, true),
            new Model(0x025A, "blackwidow-v3-pro", "BlackWidow V3 Pro", "keyboard", false, 2, 0x3F, 1, true),
            new Model(0x025C, "blackwidow-v3-pro", "BlackWidow V3 Pro", "keyboard", true, 2, 0x9F, 5, true),
            new Model(0x0292, "deathstalker-v2-pro", "DeathStalker V2 Pro", "keyboard", false, 3, 0x1F, 1, true),
            new Model(0x0290, "deathstalker-v2-pro", "DeathStalker V2 Pro", "keyboard", true, 2, 0x9F, 5, true),
            new Model(0x0298, "deathstalker-v2-pro-tkl", "DeathStalker V2 Pro TKL", "keyboard", false, 3, 0x1F, 1, true),
            new Model(0x0296, "deathstalker-v2-pro-tkl", "DeathStalker V2 Pro TKL", "keyboard", true, 2, 0x9F, 5, true),
            new Model(0x02B9, "blackwidow-v4-mini", "BlackWidow V4 Mini HyperSpeed", "keyboard", false, 3, 0x1F, 1, true),
            new Model(0x02BA, "blackwidow-v4-mini", "BlackWidow V4 Mini HyperSpeed", "keyboard", true, 3, 0x9F, 5, true),
            new Model(0x02D7, "blackwidow-v4-tkl", "BlackWidow V4 TKL HyperSpeed", "keyboard", false, 3, 0x1F, 1, true),
            new Model(0x02D5, "blackwidow-v4-tkl", "BlackWidow V4 TKL HyperSpeed", "keyboard", true, 2, 0x9F, 5, true),
            new Model(0x02CD, "joro", "Joro", "keyboard", true, 3, 0x1F, 1, true),
            new Model(0x02CC, "blackwidow-v4-low-profile", "BlackWidow V4 Low-Profile HyperSpeed", "keyboard", false, 3, 0x1F, 1, true),
            new Model(0x02C9, "blackwidow-v4-low-profile", "BlackWidow V4 Low-Profile HyperSpeed", "keyboard", true, 2, 0x9F, 5, true),
            new Model(0x02D4, "blackwidow-v4-low-profile-tkl", "BlackWidow V4 Low-Profile TKL HyperSpeed", "keyboard", false, 3, 0x1F, 1, true),
            new Model(0x02D2, "blackwidow-v4-low-profile-tkl", "BlackWidow V4 Low-Profile TKL HyperSpeed", "keyboard", true, 2, 0x9F, 5, true),
            new Model(0x0277, "pro-type-ultra", "Pro Type Ultra", "keyboard", false, 2, 0x1F, 1, true),
            new Model(0x027B, "pro-type-ultra", "Pro Type Ultra", "keyboard", true, 2, 0x9F, 5, true),
            new Model(0x02C4, "pro-type-ergo", "Pro Type Ergo", "keyboard", false, 3, 0x1F, 1, true),
            new Model(0x02C2, "pro-type-ergo", "Pro Type Ergo", "keyboard", true, 2, 0x9F, 5, true),
        };

        private const int ReportLength = 91;
        private const byte BatteryLevel = 0x80, Charging = 0x84;

        private static Model Match(string path)
        {
            const string prefix = "VID_1532&PID_";
            int mark = path.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
            if (mark < 0) return null;
            int offset = mark + prefix.Length;
            if (offset + 4 > path.Length) return null;
            string pid = path.Substring(offset, 4).ToUpperInvariant();
            int mi = path.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase);
            if (mi >= 0 && mi + 6 > path.Length) return null;
            string number = mi < 0 ? "00" : path.Substring(mi + 4, 2).ToUpperInvariant();
            foreach (Model model in Models)
                if (model.Product == pid && model.Interface == number) return model;
            return null;
        }

        private static byte[] Request(Model model, byte command)
        {
            if (command != BatteryLevel && command != Charging) throw new ArgumentException("command");
            byte[] request = new byte[ReportLength]; // Windows report ID = 0
            request[2] = model.Transaction;
            request[6] = 2;
            request[7] = 7;
            request[8] = command;
            for (int i = 3; i <= 88; ++i) request[89] ^= request[i];
            return request;
        }

        private static int Decode(byte[] reply, byte command)
        {
            // Match the report ID, status, remaining packet count, class and
            // command. Some receivers don't echo the original transaction ID.
            if (reply == null || reply.Length != ReportLength || reply[0] != 0 ||
                reply[1] != 2 || reply[3] != 0 || reply[4] != 0 ||
                reply[7] != 7 || reply[8] != command) return -1;
            int value = reply[10];
            if (command == Charging) return value <= 1 ? value : -1;
            if (command != BatteryLevel) return -1;
            // A sleeping receiver often responds with an empty battery value.
            int percent = (value * 100 + 127) / 255;
            return percent > 0 ? percent : -1;
        }

        private static int Query(HidTransport hid, Model model, byte command)
        {
            if (!hid.SetFeature(Request(model, command))) return -1;
            Thread.Sleep(model.Delay);
            byte[] reply = new byte[ReportLength];
            if (!hid.GetFeature(reply)) return -1;
            if (reply[1] == 1 && reply[7] == 7 && reply[8] == command)
            {
                // Busy: let this request complete. Do not repeat the command
                // or interfere with a simultaneous Synapse transaction.
                Thread.Sleep(20);
                Array.Clear(reply, 0, reply.Length);
                if (!hid.GetFeature(reply)) return -1;
            }
            return Decode(reply, command);
        }

        public static void Scan(ScanResult result)
        {
            var detected = new Dictionary<string, string>();
            var active = new HashSet<string>();
            string[] paths = HidTransport.Paths();
            // Cable first: a mouse being charged can also have its receiver
            // attached. Avoid polling that receiver if the cable worked.
            for (int pass = 0; pass <= 1; ++pass)
            {
                foreach (string path in paths)
                {
                    Model model = Match(path);
                    if (model == null || model.Wireless != (pass == 1) || active.Contains(model.Id)) continue;
                    detected[model.Id] = model.Name;
                    ushort[] caps = HidTransport.Caps(path);
                    if (caps == null || caps[4] != ReportLength) continue;
                    using (HidTransport hid = new HidTransport(path, 0))
                    {
                        if (!hid.IsOpen) continue;
                        int percent = Query(hid, model, BatteryLevel);
                        if (percent < 0) continue;
                        bool? charging = null;
                        if (model.Rechargeable)
                        {
                            int flag = Query(hid, model, Charging);
                            if (flag >= 0) charging = flag == 1;
                        }
                        result.Add(model.Id, model.Name, percent, charging,
                            model.Wireless ? "雷蛇 2.4 GHz" : "雷蛇 USB", model.Kind);
                        active.Add(model.Id);
                    }
                }
            }
            foreach (var item in detected)
                if (!active.Contains(item.Key)) result.Note(item.Value + " 未返回电量，请确认设备已唤醒且接口可用");
        }
    }
}

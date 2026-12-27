using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace PeriCell
{
    // Protocol and model IDs: qu1ncky/BatteryTray (MIT), src/providers/devices/asus.rs.
    // Only GET battery (12 07 / 12 01) and GET paired devices (01 A0 00) are sent.
    internal static class Asus
    {
        private const int Omni = 0x1ACE, SpeedNova = 0x1AD0;
        private enum Layout { Mouse, Quarters, Carry, Keyboard, Falchion }

        private sealed class Model
        {
            public readonly string Name;
            public readonly Layout Format;
            public readonly int Interface, Wireless, Wired, Paired, Alternate;
            public bool IsKeyboard { get { return Format == Layout.Keyboard || Format == Layout.Falchion; } }
            public bool Estimate { get { return Format == Layout.Quarters || Format == Layout.Carry; } }
            public int LevelIndex { get { return Format == Layout.Carry ? 7 : Format == Layout.Falchion ? 11 : IsKeyboard ? 6 : 5; } }
            public Model(string name, Layout format, int mi, int wireless, int wired, int paired = 0, int alternate = 0)
            {
                Name = name;
                Format = format;
                Interface = mi;
                Wireless = wireless;
                Wired = wired;
                Paired = paired;
                Alternate = alternate;
            }
        }

        // Columns: name, report layout, interface, dedicated receiver, USB cable,
        // and optional Omni paired PIDs. Zero means no supported path of that type.
        private static readonly Model[] Models = {
            new Model("ROG Chakram X", Layout.Mouse, 0, 0x1A1A, 0x1A18),
            new Model("ROG Gladius III Wireless", Layout.Mouse, 0, 0x197F, 0x197D),
            new Model("ROG Gladius III Wireless AimPoint", Layout.Mouse, 0, 0x1A72, 0x1A70, 0x1A72),
            new Model("ROG Gladius III Wireless AimPoint EVA-02", Layout.Mouse, 0, 0x1B0C, 0x1B0A),
            new Model("ROG Harpe Ace Aim Lab Edition", Layout.Mouse, 0, 0x1A94, 0x1A92, 0x1A94),
            new Model("ROG Harpe Ace Extreme", Layout.Mouse, 0, 0, 0x1B67, 0x1B68, 0x1B69),
            new Model("ROG Harpe Ace Mini", Layout.Mouse, 0, 0, 0x1B63, 0x1B65),
            new Model("ROG Harpe II Ace", Layout.Mouse, 0, 0, 0x1C69),
            new Model("ROG Keris Wireless AimPoint", Layout.Mouse, 0, 0x1A68, 0x1A66, 0x1A68, 0x1A6A),
            new Model("ROG Keris II Ace", Layout.Mouse, 0, 0, 0x1B16, 0x1B1A, 0x1B18),
            new Model("ROG Keris II Origin", Layout.Mouse, 0, 0, 0x1C0C, 0x1C0E),
            new Model("ROG Keris II Origin KJP", Layout.Mouse, 0, 0, 0x1D4C, 0x1D4E),
            new Model("ROG Spatha X", Layout.Mouse, 0, 0x1979, 0x1977),
            new Model("ROG Strix Impact III Wireless", Layout.Mouse, 0, 0, 0, 0x1AD7),
            new Model("TUF Gaming M4 Wireless", Layout.Mouse, 0, 0x19F4, 0),
            new Model("ASUS TX Gaming Mouse", Layout.Mouse, 0, 0x1A8D, 0),
            new Model("ASUS TX Gaming Mini", Layout.Mouse, 0, 0x1AF5, 0x1AF3),
            new Model("TUF Gaming Mini Miku Edition", Layout.Mouse, 0, 0x1C57, 0x1C56),
            new Model("ASUS TX Gaming Mini Miku Edition", Layout.Mouse, 0, 0x1C5A, 0),
            new Model("ASUS MD200", Layout.Mouse, 2, 0x1A24, 0),
            new Model("ASUS ProArt Mouse MD301", Layout.Mouse, 3, 0x1CD3, 0x1CD5),
            new Model("ROG Chakram", Layout.Quarters, 0, 0x18E5, 0x18E3),
            new Model("ROG Keris Wireless", Layout.Quarters, 0, 0x1960, 0x195E),
            new Model("ROG Keris Wireless EVA", Layout.Quarters, 0, 0x1A59, 0x1A57),
            new Model("ROG Pugio II", Layout.Quarters, 0, 0x1908, 0x1906),
            new Model("ROG Strix Impact II Wireless", Layout.Quarters, 0, 0x1949, 0x1947),
            new Model("ROG Gladius II Wireless", Layout.Quarters, 2, 0x18A0, 0),
            new Model("ROG Strix Carry", Layout.Carry, 1, 0x18B4, 0),
            new Model("ROG Azoth", Layout.Keyboard, 1, 0x1A85, 0x1A83, 0x1A85),
            new Model("ROG Azoth Extreme", Layout.Keyboard, 1, 0, 0x1B3F, 0x1B42),
            new Model("ROG Azoth Extreme SE", Layout.Keyboard, 1, 0, 0x1CEF, 0x1CF1),
            new Model("ROG Azoth X", Layout.Keyboard, 1, 0x1C25, 0x1C24),
            new Model("ROG Falchion", Layout.Falchion, 1, 0x193E, 0x193C),
            new Model("ROG Falchion RX Low Profile", Layout.Falchion, 1, 0, 0x1B04, 0x1B06),
            new Model("ROG Strix Scope II 96 Wireless", Layout.Keyboard, 1, 0, 0x1AAE, 0x1AB0),
            new Model("ROG Strix Scope II 96 RX Wireless", Layout.Keyboard, 1, 0, 0x1B78, 0x1B7A),
            new Model("ROG Strix Morph 96 Wireless", Layout.Keyboard, 1, 0, 0, 0x1CEA)
        };

        private static Model Find(int pid, bool paired)
        {
            if (pid != 0)
                foreach (Model m in Models)
                    if (paired ? m.Paired == pid || m.Alternate == pid : m.Wired == pid || m.Wireless == pid)
                        return m;
            return null;
        }

        private static byte[] Request(string path, byte reportId, byte command, byte subcommand)
        {
            // Each Windows report includes its ID byte, even the leading zero on
            // a single-device interface that does not use numbered reports.
            byte[] packet = new byte[reportId == 0 ? 65 : 64];
            packet[0] = reportId;
            packet[1] = command;
            packet[2] = subcommand;
            using (HidTransport port = new HidTransport(path))
            {
                if (!port.IsOpen || !port.Write(packet, 250)) return null;
                Stopwatch timer = Stopwatch.StartNew();
                for (int n = 0; n < 8; n++)
                {
                    int remaining = 500 - (int)timer.ElapsedMilliseconds;
                    if (remaining <= 0 || !port.Read(packet, remaining)) break;
                    if (packet[0] != reportId) continue;
                    if (packet[1] == 0xff && packet[2] == 0xaa) break;
                    if (packet[1] == command && packet[2] == subcommand) return packet;
                }
            }
            return null;
        }

        private static void ReadLevel(ScanResult result, string path, Model model, byte reportId, string link)
        {
            byte[] data = Request(path, reportId, 0x12, model.IsKeyboard ? (byte)1 : (byte)7);
            int level = data == null ? 0 : data[model.LevelIndex];
            if (model.Estimate) level *= 25;
            // A sleeping device often returns 0. Do not issue a low-power warning.
            if (level < 1 || level > 100)
            {
                result.Note(model.Name + " 没有返回有效电量，可能已休眠或切换了连接方式。");
                return;
            }
            bool charging = model.IsKeyboard ? data[9] == 1 : model.Format != Layout.Carry && data[10] != 0;
            uint id = 2166136261;
            foreach (char c in path.ToUpperInvariant()) id = unchecked((id ^ c) * 16777619);
            result.Add("asus-" + id.ToString("X8"), model.Name, level, charging,
                "华硕 " + link + (model.Estimate ? " · 档位估算" : ""), model.IsKeyboard ? "keyboard" : "mouse");
        }

        private static void ReadOmni(ScanResult result, string[] paths)
        {
            if (paths[1] == null) return;
            byte[] list = Request(paths[1], 1, 0xA0, 0);
            if (list == null || list[3] > 2 || list[4] != 0)
            {
                result.Note("ROG Omni 接收器未返回有效的配对列表。");
                return;
            }
            bool[] seen = new bool[4];
            for (int i = 0; i < list[3]; i++)
            {
                int pos = 5 + i * 4;
                Model model = Find(list[pos] | (list[pos + 1] << 8), true);
                byte channel = list[pos + 2];
                if (model == null || channel != (model.IsKeyboard ? 2 : 3)) continue;
                if (seen[channel] || paths[channel] == null) continue;
                seen[channel] = true;
                ReadLevel(result, paths[channel], model, channel, "Omni");
            }
        }

        public static void Scan(ScanResult result)
        {
            Dictionary<string, string[]> receivers = new Dictionary<string, string[]>();
            foreach (string path in HidTransport.Paths())
            {
                string[] fields = path.ToUpperInvariant().Split('#');
                const string prefix = "VID_0B05&PID_";
                if (fields.Length < 4 || !fields[1].StartsWith(prefix, StringComparison.Ordinal)) continue;
                string[] parts = fields[1].Substring(prefix.Length).Split('&');
                int pid;
                if (parts.Length < 2 || parts[0].Length != 4 ||
                    !int.TryParse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out pid)) continue;
                bool shared = pid == Omni || pid == SpeedNova;
                Model model = Find(pid, false);
                if (!shared && model == null) continue;
                if (Array.IndexOf(parts, "MI_" + (shared ? 2 : model.Interface).ToString("X2")) < 0) continue;
                ushort[] caps = HidTransport.Caps(path);
                int size = shared ? 64 : 65;
                if (caps == null || caps[2] != size || caps[3] != size) continue;
                int page = caps[1];
                if (!shared)
                {
                    if (page != (model.IsKeyboard ? 0xff00 : 0xff01)) continue;
                    ReadLevel(result, path, model, 0, pid == model.Wired ? "USB" : "2.4 GHz");
                }
                else if (pid == SpeedNova && page == 0xff01)
                {
                    string product = HidTransport.Product(path) ?? "";
                    model = product.IndexOf("EXTREME", StringComparison.OrdinalIgnoreCase) >= 0
                        ? new Model("ROG Harpe II Extreme Edition 20", Layout.Mouse, 2, SpeedNova, 0)
                        : Find(0x1C69, false);
                    ReadLevel(result, path, model, 3, "SpeedNova");
                }
                else if (pid == Omni)
                {
                    int channel = page == 0xff02 ? 1 : page == 0xff00 ? 2 : page == 0xff01 ? 3 : 0;
                    int split = fields[2].LastIndexOf('&');
                    if (channel == 0 || split < 1) continue;
                    string key = fields[2].Substring(0, split);
                    string[] paths;
                    if (!receivers.TryGetValue(key, out paths)) receivers[key] = paths = new string[4];
                    paths[channel] = path;
                }
            }
            foreach (string[] paths in receivers.Values) ReadOmni(result, paths);
        }
    }
}

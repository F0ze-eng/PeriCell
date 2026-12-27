using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace PeriCell
{
    // The Bluetooth stack owns the connection and refreshes these properties. We never
    // request discovery, pairing, or a GATT connection (which could wake a device).
    internal static class Bluetooth
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct DeviceInfo
        {
            internal int Size;
            internal Guid ClassId;
            internal uint DevInst;
            internal IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Key
        {
            internal Guid Format;
            internal uint Id;
            internal Key(string format, uint id) { Format = new Guid(format); Id = id; }
        }

        private static readonly Key Container = new Key("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C", 2);
        private static readonly Key Category = new Key("78C34FC8-104A-4ACA-9EA4-524D52996E57", 90);
        private static readonly Key Name = new Key("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
        private static readonly Key Flags = new Key("2BD67D8B-8BEB-48D5-87E0-6CDA3428040A", 3);
        private static readonly Key Battery = new Key("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);
        private const uint Connected = 0x00000020, LeConnected = 0x01000000; // BDIF_* (bthdef.h)
        private const uint PresentAllClasses = 0x02 | 0x04;

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern IntPtr SetupDiGetClassDevsW(IntPtr cls, string enumerator, IntPtr owner, uint flags);
        [DllImport("setupapi.dll", ExactSpelling = true)]
        private static extern bool SetupDiEnumDeviceInfo(IntPtr set, int index, ref DeviceInfo node);
        [DllImport("setupapi.dll", ExactSpelling = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref DeviceInfo node,
            StringBuilder id, int length, IntPtr needed);
        [DllImport("setupapi.dll", ExactSpelling = true)]
        private static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref DeviceInfo node, ref Key key,
            out uint type, [Out] byte[] data, int size, out int used, uint flags);

        // A root identifies a paired physical device. HFP and other profiles often
        // carry the battery property on a separate node in that same container.
        private sealed class Device
        {
            public string Name = "蓝牙设备", Kind = "other";
            public bool Online;
            public int Level = -1, Rank = -1;
        }

        private static int Read(IntPtr set, ref DeviceInfo node, Key key, byte[] data, uint expectedType)
        {
            int size;
            uint type;
            return SetupDiGetDevicePropertyW(set, ref node, ref key, out type, data, data.Length, out size, 0)
                && type == expectedType && size <= data.Length ? size : 0;
        }

        private static string ReadText(IntPtr set, ref DeviceInfo node, Key key, byte[] data, uint type)
        {
            int len = Read(set, ref node, key, data, type);
            if (len < 2) return "";
            return Encoding.Unicode.GetString(data, 0, len).TrimEnd('\0').Replace('\0', ' ')
                .Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
        }

        private static string Classify(string text)
        {
            string s = text.ToLowerInvariant();
            if (s.Contains("headphone") || s.Contains("headset") || s.Contains("buds") ||
                s.Contains("airpods") || s.Contains("earphone") || s.Contains("耳机") ||
                s.Contains("耳麦") || s.Contains("hands-free")) return "headset";
            if (s.Contains("mouse") || s.Contains("trackball") || s.Contains("鼠标")) return "mouse";
            if (s.Contains("keyboard") || s.Contains("键盘")) return "keyboard";
            if (s.Contains("controller") || s.Contains("gamepad") || s.Contains("joystick") ||
                s.Contains("dualsense") || s.Contains("xbox") || s.Contains("手柄")) return "gamepad";
            if (s.Contains(".phone") || s.Contains("smartphone") || s.Contains("iphone") || s.Contains("手机"))
                return "phone";
            return "other";
        }

        private static void Collect(string bus, Dictionary<Guid, Device> devices)
        {
            IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, bus, IntPtr.Zero, PresentAllClasses);
            if (set == new IntPtr(-1) || set == IntPtr.Zero) return;
            try
            {
                DeviceInfo node = new DeviceInfo();
                node.Size = Marshal.SizeOf(typeof(DeviceInfo));
                StringBuilder id = new StringBuilder(512);
                byte[] bytes = new byte[2048], guid = new byte[16];
                for (int index = 0; SetupDiEnumDeviceInfo(set, index, ref node); ++index)
                {
                    if (Read(set, ref node, Container, guid, 13) != 16) continue; // DEVPROP_TYPE_GUID
                    Guid key = new Guid(guid);
                    if (key == Guid.Empty) continue;
                    id.Length = 0;
                    if (!SetupDiGetDeviceInstanceIdW(set, ref node, id, id.Capacity, IntPtr.Zero)) continue;
                    string path = id.ToString();
                    bool root = path.StartsWith(@"BTHENUM\DEV_", StringComparison.OrdinalIgnoreCase)
                        || path.StartsWith(@"BTHLE\DEV_", StringComparison.OrdinalIgnoreCase);

                    int percent = Read(set, ref node, Battery, bytes, 3) == 1 && bytes[0] <= 100 ? bytes[0] : -1;
                    if (!root && percent < 0) continue;
                    Device device;
                    if (!devices.TryGetValue(key, out device)) devices[key] = device = new Device();
                    if (root)
                    {
                        // DIGCF_PRESENT includes many disconnected but paired devices.
                        if (Read(set, ref node, Flags, bytes, 7) != 4 ||
                            (BitConverter.ToUInt32(bytes, 0) & (Connected | LeConnected)) == 0) continue;
                        device.Online = true;
                        string name = ReadText(set, ref node, Name, bytes, 18);
                        if (name.Length > 0) device.Name = name;
                        string kind = Classify(ReadText(set, ref node, Category, bytes, 0x2012) + " " + name);
                        if (kind != "other") device.Kind = kind;
                    }
                    else if (device.Kind == "other")
                    {
                        device.Kind = Classify(ReadText(set, ref node, Name, bytes, 18));
                    }
                    int rank = !root ? 0 : bus == "BTHLE" ? 2 : 1;
                    if (percent >= 0 && rank > device.Rank)
                    {
                        device.Level = percent;
                        device.Rank = rank;
                    }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }

        public static void Scan(ScanResult result)
        {
            Dictionary<Guid, Device> devices = new Dictionary<Guid, Device>();
            foreach (string bus in new[] { "BTHENUM", "BTHLE", "BTHLEDEVICE", "BTHHFENUM" })
                Collect(bus, devices);
            int online = 0;
            foreach (KeyValuePair<Guid, Device> entry in devices)
            {
                Device d = entry.Value;
                if (!d.Online) continue;
                ++online;
                if (d.Level < 0)
                    result.Note(d.Name + " 已连接，Windows 未提供蓝牙电量。");
                else
                    result.Add("bt-" + entry.Key.ToString("N"), d.Name, d.Level, null, "Windows 蓝牙", d.Kind);
            }
            if (online == 0) result.Note("Windows 未检测到已连接的蓝牙外设。");
        }
    }
}

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;

namespace PeriCell
{
    // VGN HUB's Neon keyboards use a vendor collection; wireless receivers
    // on the same platform expose a separate read-only link status report.
    internal static class Rongyuan
    {
        static readonly Dictionary<string,string> Direct = new Dictionary<string,string> {
            {"3151502F","VGN Neon75"}, {"3151502D","VGN Neon75 HE"}, {"31515054","VGN Neon75 Extreme"},
            {"391D2001","VGN Neon68 Extreme"}, {"391D200D","VGN Neon75 Air"}, {"391D200F","VGN Neon75 Air"},
            {"391D2016","VGN Neon75 Turbo"}, {"391D201F","VGN Neon68 Turbo"}
        };
        // Shared IDs exist across brands. Check usage, report size and
        // pairing/link bits too. Never probe an arbitrary HID collection.
        static readonly HashSet<string> Receivers = new HashSet<string>((
            "31514011 31514014 31514017 31514021 31514027 3151402D 31514038 31515006 31515007 31515008 "+
            "31515020 31515026 3151502B 31515037 31515038 3151503D 3151503F 31515040 31515042 31515045 "+
            "3151504B 3151504E 31515050 31515052 31515055 3151505A 31515072 391D2A05 391D2A07 38A90002 "+
            "391D1A04 391D1A08 391D1A0E 391D1A13 391D1A25 391D1A2B 391D1A41 374AA329 39AB7000 39AB7003 "+
            "39AB7004 39AB7005 39AB7006 39AB7007 39AB7008 39AB7009 39AB9019 0DB0197E 0DB08E9A").Split(' '));

        static byte[] Query(HidTransport h, byte cmd, bool checksum)
        {
            byte[] request = new byte[65], reply = new byte[65];
            request[1] = cmd;
            if(checksum) request[8] = (byte)(255 - cmd);
            if (!h.SetFeature(request)) return null;
            Thread.Sleep(cmd == 0x82 ? 75 : 100);
            return h.GetFeature(reply) && reply[0] == 0 ? reply : null;
        }

        internal static int Level(byte[] r, bool mouse, bool vgnMouse)
        {
            if (r == null || r.Length != 65 || r[0] != 0 || r[1] > 1 || r[9] == 1) return -1;
            if (!vgnMouse && (r[7] < 1 || r[7] > 3 || (r[7] & (mouse ? 2 : 1)) == 0)) return -1;
            int value = r[mouse ? 3 : 2];
            return r[mouse ? 5 : 4] == 0 && value > 0 && value <= 100 ? value : -1;
        }
        internal static bool MatchesRealtime(string key,string path)
        {
            if(!Direct.ContainsKey(key) && !Receivers.Contains(key))return false;
            if(key.StartsWith("391D1A",StringComparison.Ordinal) && key!="391D1A04" &&
                path.IndexOf("mi_01",StringComparison.OrdinalIgnoreCase)<0)return false;
            var c=HidTransport.Caps(path);
            return c!=null && c.Length>=5 && c[0]==2 && c[1]==65535 && c[4]==65 &&
                (!Direct.ContainsKey(key) || Regex.IsMatch(HidTransport.Product(path)??"","Neon|VGN",RegexOptions.IgnoreCase));
        }

        public static void Scan(ScanResult result)
        {
            foreach(string path in HidTransport.Paths())
            {
                Match m = Regex.Match(path.ToUpperInvariant(), @"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})");
                if (!m.Success) continue;
                string key = m.Groups[1].Value + m.Groups[2].Value, model;
                bool cable = Direct.TryGetValue(key, out model);
                if(!cable && !Receivers.Contains(key)) continue;
                bool vgnMouse = key.StartsWith("391D1A",StringComparison.Ordinal);
                if(vgnMouse && key != "391D1A04" && path.IndexOf("mi_01",StringComparison.OrdinalIgnoreCase)<0) continue;
                ushort[] caps = HidTransport.Caps(path);
                if (caps == null || caps[0] != 2 || caps[1] != 65535 || caps[4] != 65) continue;
                string name = Regex.Replace(HidTransport.Product(path), @"\s+", " ").Trim();
                if (cable && !Regex.IsMatch(name, "Neon|VGN", RegexOptions.IgnoreCase)) continue;
                string id = "ry-" + key + "-" + path.ToUpperInvariant().GetHashCode().ToString("x8");
                using(HidTransport h = new HidTransport(path,0))
                {
                    if(!h.IsOpen) { result.Note((model ?? name) + " 接口正忙"); continue; }
                    if(cable)
                    {
                        byte[] b = Query(h,0x82,true);
                        // A zero placeholder or a command echo is not a measurement.
                        if(b != null && b[1] == 0x82 && b[2] > 0 && b[2] <= 100)
                        {
                            result.Add(id, model, b[2], null, "USB 直连", "keyboard");
                            result.Note(model + " 通过 USB 连接。部分固件接线时始终显示 100%，无线使用时请以接收器读数为准。");
                        }
                        else result.Note(model + " 未提供有效电量，请尝试使用 2.4 GHz 接收器。");
                        continue;
                    }
                    bool crc = key.StartsWith("391D",StringComparison.Ordinal) || key=="31515055" || key=="31515038" || key=="31514011" || key=="3151502B";
                    byte[] status = Query(h,0xF7,crc);
                    if (!vgnMouse && (status == null || status[1]>1 || status[7]<1 || status[7]>3))
                        status = Query(h,0xF7,!crc);
                    int keyboard = vgnMouse ? -1 : Level(status,false,false);
                    int mouse = Level(status,true,vgnMouse);
                    if(name.Length == 0 || Regex.IsMatch(name, "^(USB |2[.]4G )?(Dongle|Receiver)$",RegexOptions.IgnoreCase))
                    {
                        switch(key) {
                            case "391D2A05": name = "VGN Neon75 Air"; break;
                            case "391D2A07": name = "VGN Neon75 Turbo"; break;
                            case "31515055": name = "VGN Neon75 Extreme"; break;
                            default: name = vgnMouse ? "VGN 无线鼠标" : "无线设备 " + key.Substring(4); break;
                        }
                    }
                    name = Regex.Replace(name, @"\s+(?:Dongle|Receiver)$", "", RegexOptions.IgnoreCase);
                    if(keyboard>=0) result.Add(id+"-k", name, keyboard, null, "2.4 GHz 接收器", "keyboard");
                    if(mouse>=0) result.Add(id+"-m", name, mouse, null, "2.4 GHz 接收器", "mouse");
                    if(keyboard<0 && mouse<0) result.Note(ReceiverStatus.NoReading);
                }
            }
        }
    }
}

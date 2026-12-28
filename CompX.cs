using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;

namespace PeriCell
{
    // Packet formats and hardware IDs from qu1ncky/BatteryTray (MIT).
    // See providers/oem_mouse.rs, aula_mchose.rs and devices/{mice_platforms,
    // compx_page,keyboards}.rs. Never try one protocol on another collection.
    internal static class CompX
    {
        enum Protocol { Oem, Linked, Page, By, MHub2, MHub3, K87, BitMouse, Evision, Aula }
        sealed class Spec
        {
            public Protocol Type;
            public string Name;
        }
        sealed class Reading
        {
            public int Level;
            public string Model;
            public bool? Charging;
            public DateTime Seen;
            public Reading(int level, bool? charging) { Level = level; Charging = charging; Seen = DateTime.Now; }
        }
        static readonly Dictionary<string,Spec> Models = new Dictionary<string,Spec>();
        static readonly Dictionary<string,Reading> Cache = new Dictionary<string,Reading>(StringComparer.OrdinalIgnoreCase);
        internal static void ForgetConnections(){lock(Cache)Cache.Clear();}
        static readonly Regex Id = new Regex(@"^\\\\\?\\hid#vid_([0-9a-f]{4})&pid_([0-9a-f]{4})(?=[&#])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static int tag;

        static void Register(Protocol type, string name, string vendor, string products)
        {
            foreach (string product in products.Split(' '))
                Models.Add(vendor + ":" + product, new Spec { Type = type, Name = name });
        }

        static CompX()
        {
            Register(Protocol.Oem, "VXE R1 PRO / PRO MAX", "3554", "F58A F58C");
            Register(Protocol.Oem, "VXE R1 PRO / PRO MAX", "373B", "1272");
            Register(Protocol.Oem, "VXE R1 SE / SE+", "373B", "1085");
            Register(Protocol.Oem, "VXE R1 SE / SE+", "3554", "F58E F58F");
            Register(Protocol.Linked, "VGN / VXE Dragonfly R1", "3554", "F505");
            Register(Protocol.Oem, "VGN / VXE Dragonfly R1", "3554", "F506");
            Register(Protocol.Linked, "VGN Dragonfly F2", "3554", "FB56");
            Register(Protocol.Oem, "VGN Dragonfly F2", "3554", "FB57");
            Register(Protocol.Linked, "VGN Dragonfly F2 Ultra+", "3554", "FB49");
            Register(Protocol.Linked, "VGN", "3554", "F503");
            Register(Protocol.Linked, "VXE MAD R", "373B", "104D 1040");
            Register(Protocol.Oem, "VXE MAD R", "373B", "103F");
            Register(Protocol.Linked, "ATK", "373B", "101A 101B 10C9 1278 11D9");
            Register(Protocol.Oem, "ATK A9 Ultimate", "373B", "11B6");
            Register(Protocol.Oem, "ATK A9 Ultra Max 2.0", "373B", "11FE");
            Register(Protocol.Oem, "ATK X1 Pro Max", "373B", "1017");
            Register(Protocol.Oem, "ATK A9 Plus", "373B", "1115");
            Register(Protocol.Oem, "ATK F1 Ultimate 2.0", "373B", "11E4");
            Register(Protocol.Oem, "ATK A9 Mini+", "373B", "128E");
            Register(Protocol.Linked, "Lamzu Atlantis / Thorn", "3554", "F50D F510");
            Register(Protocol.Oem, "Lamzu Atlantis / Thorn", "3554", "F50F");
            Register(Protocol.Linked, "Scyrox V8S", "3554", "F517");
            Register(Protocol.Oem, "Scyrox V8S", "3554", "F515");
            Register(Protocol.Linked, "Scyrox V8 / V6", "3554", "F5F7");
            Register(Protocol.Oem, "Scyrox V8 / V6", "3554", "F5F6");
            Register(Protocol.Linked, "Pulsar X2 V2", "3554", "F508 F509");
            Register(Protocol.Oem, "Pulsar X2 V2", "3554", "F507");
            Register(Protocol.Linked, "Pulsar", "3710", "5406");
            Register(Protocol.Linked, "Kysona M600", "3554", "F57C");
            Register(Protocol.Oem, "Kysona M600", "3554", "F57D");
            Register(Protocol.Linked, "CompX 鼠标", "3554", "F5D5");
            Register(Protocol.Linked, "Redragon", "3554", "F55D");
            Register(Protocol.Oem, "Redragon", "3554", "F55E");
            Register(Protocol.Linked, "Chimera V2", "3554", "F512");
            Register(Protocol.Linked, "CompX 鼠标", "3554", "F527 F524 F52D");
            Register(Protocol.Linked, "Red Square Kiro", "3554", "FB5A");
            Register(Protocol.Oem, "CompX 鼠标", "3554", "F511");
            Register(Protocol.Linked, "Cougar Revenger Pro", "3554", "F5DF F5DC");
            Register(Protocol.Oem, "Cougar Revenger Pro", "3554", "F5DE");
            Register(Protocol.Linked, "GravaStar", "3554", "F54B F575 F548 F577");
            Register(Protocol.Linked, "G-Wolves", "33E4", "3854");
            Register(Protocol.Oem, "G-Wolves HTX Ultra", "33E4", "5618");
            Register(Protocol.Linked, "Dareu", "260D", "1114");
            Register(Protocol.Linked, "Dareu A950 Wing", "260D", "1154");
            Register(Protocol.Oem, "Dareu A950 Wing", "260D", "1196");
            Register(Protocol.Linked, "HECATE G5M PRO", "35BB", "D3FB");
            Register(Protocol.Oem, "HECATE G2M PRO", "35BB", "D011");
            Register(Protocol.Oem, "HECATE G5M Pro", "35BB", "D013");
            Register(Protocol.Oem, "HECATE G5M Ultra", "35BB", "D017");
            Register(Protocol.Linked, "CHERRY XTRFY", "046A", "0330");
            Register(Protocol.Linked, "Hitscan Hyperlight", "3770", "0200 0300");
            Register(Protocol.Oem, "Hitscan Hyperlight", "3770", "0100");
            Register(Protocol.Linked, "Corsair Sabre v2 Pro Ultralight Wireless", "1B1C", "2B2A");
            Register(Protocol.Oem, "Corsair Sabre v2 Pro Ultralight Wireless", "1B1C", "2B28");
            Register(Protocol.Linked, "Corsair Sabre v2 Pro Wireless MG", "1B1C", "2B34");
            Register(Protocol.Oem, "Corsair Sabre v2 Pro Wireless MG", "1B1C", "2B29");
            Register(Protocol.Linked, "Corsair Sabre v2 Pro Wireless CF", "1B1C", "2B35");
            Register(Protocol.Oem, "Corsair Sabre v2 Pro Wireless CF", "1B1C", "2B25");
            Register(Protocol.Page, "Glorious Model O Wireless", "258A", "2022 2011");
            Register(Protocol.Page, "Glorious Model O- Wireless", "258A", "2024 2013");
            Register(Protocol.Page, "Glorious Model D Wireless", "258A", "2023 2012");
            Register(Protocol.Page, "Glorious Model D- Wireless", "258A", "2025 2014");
            Register(Protocol.Page, "Glorious Model O PRO Wireless", "258A", "2027 2015");
            Register(Protocol.Page, "Glorious Series One PRO Wireless", "258A", "2031 2018");
            Register(Protocol.Page, "Glorious Model O 2 PRO", "258A", "2033 2019");
            Register(Protocol.Page, "Glorious Model D 2 PRO", "258A", "2034 201A");
            Register(Protocol.Page, "Glorious Series 2 PRO", "258A", "2039 201D");
            Register(Protocol.Page, "Glorious Model O 2 PRO 4K/8KHz Edition", "258A", "2035 201B");
            Register(Protocol.Page, "Glorious Model D 2 PRO 4K/8KHz Edition", "258A", "2036 201C");
            Register(Protocol.Page, "LAMZU Maya X", "373E", "001D 001E 001C");
            Register(Protocol.Page, "LAMZU Maya X", "37B0", "003B 003A 0044");
            Register(Protocol.Page, "LAMZU Maya X V2", "373E", "0016");
            Register(Protocol.Page, "LAMZU Maya X V2", "37B0", "001F");
            Register(Protocol.Page, "LAMZU Tachi", "37B0", "000B 000C 0005");
            Register(Protocol.Page, "LAMZU Tachi Lite", "37B0", "001E 001C");
            Register(Protocol.Page, "LAMZU Inca", "37B0", "000F 0010 0009");
            Register(Protocol.Page, "LAMZU Inca V2", "37B0", "005A");
            Register(Protocol.Page, "LAMZU Maya", "37B0", "0013 0015 0011 003C 0050");
            Register(Protocol.Page, "LAMZU Maya M", "37B0", "002C 0052");
            Register(Protocol.Page, "LAMZU Paro", "37B0", "000D 000E 0007");
            Register(Protocol.Page, "LAMZU Thorn", "37B0", "0019 001B 0017");
            Register(Protocol.Page, "LAMZU Thorn V2", "37B0", "0023 0032 0021 0030 0040");
            Register(Protocol.Page, "LAMZU Atlantis OG Champion", "37B0", "0027 0025");
            Register(Protocol.Page, "LAMZU Atlantis Mini", "37B0", "002B 002A 0028");
            Register(Protocol.Page, "LAMZU Orcus", "37B0", "0042");
            Register(Protocol.Page, "LAMZU Orcus V2", "37B0", "0056");
            Register(Protocol.Page, "LAMZU Mini", "37B0", "0054 0046");
            Register(Protocol.Page, "LAMZU 鼠标", "37B0", "0001 0003 002E 0036 0048");
            Register(Protocol.Page, "Arbiter Studio Akitsu", "373E", "000A 0009");
            Register(Protocol.Page, "Arbiter Studio Akitsu 3950", "373E", "0039 0038");
            Register(Protocol.Page, "Arbiter Studio Akitsu Medium 3950", "373E", "0067 0066");
            Register(Protocol.Page, "Attack Shark R5 Ultra", "373E", "0047 0046");
            Register(Protocol.Page, "Attack Shark R6", "373E", "0022 0021");
            Register(Protocol.Page, "Attack Shark R8", "373E", "003B 003A");
            Register(Protocol.Page, "CRDRAKO KO-ONE", "373E", "006B");
            Register(Protocol.Page, "LunaFury LUNA33", "373E", "0033");
            Register(Protocol.Page, "LunaFury TYPE33", "373E", "0084");
            Register(Protocol.Page, "WLmouse Beast X", "36A7", "A883 A884");
            Register(Protocol.Page, "WLmouse Beast X Pro", "36A7", "A870 A871");
            Register(Protocol.Page, "WLmouse Beast X Mini", "36A7", "A885 A886");
            Register(Protocol.Page, "WLmouse Beast X Mini Pro", "36A7", "A868 A869");
            Register(Protocol.Page, "WLmouse Beast X Max", "36A7", "A880 A881");
            Register(Protocol.Page, "WLmouse Beast X V2", "36A7", "A856 A857");
            Register(Protocol.Page, "WLmouse Beast G", "36A7", "A860 A861");
            Register(Protocol.Page, "WLmouse Beast Miao", "36A7", "A866 A867");
            Register(Protocol.Page, "WLmouse Huan / Huan M", "36A7", "A863 A864 A859");
            Register(Protocol.Page, "WLmouse Strider", "36A7", "A872 A873");
            Register(Protocol.Page, "WLmouse Ying", "36A7", "A874 A875");
            Register(Protocol.Page, "WLmouse Sword X", "36A7", "A878 A879");
            Register(Protocol.Page, "WLmouse 鼠标", "36A7", "A882");
            Register(Protocol.Page, "MCHOSE A5 Pro / A5 Pro Max", "2023", "F013 F015 F019 F017");
            Register(Protocol.Page, "G-Wolves HTM Plus", "33E4", "3808");
            Register(Protocol.Page, "G-Wolves 鼠标", "33E4", "3817");
            Register(Protocol.Page, "G-Wolves HSK Pro 2.0", "33E4", "6817 6808");
            Register(Protocol.Page, "G-Wolves HTXU", "33E4", "5617 5608");
            Register(Protocol.Page, "G-Wolves Fenrir Pro", "33E4", "3617 3608");
            Register(Protocol.By, "CompX 无线键盘", "3554", "FA09");
            Register(Protocol.By, "AULA F75 Max", "3554", "FB40");
            Register(Protocol.By, "MCHOSE 键盘", "41E4", "2001");
            Register(Protocol.By, "CompX 无线键盘", "05AC", "024F");
            Register(Protocol.By, "VGN V98 Pro V3", "258A", "024F 027F");
            Register(Protocol.By, "VGN V87 V2", "258A", "027B");
            Register(Protocol.By, "VGN N75 V2", "391D", "2A01");
            Register(Protocol.By, "VGN V108", "391D", "2A02");
            Register(Protocol.By, "CompX 无线键盘", "258A", "01BB");
            Register(Protocol.MHub2, "MCHOSE 鼠标", "5253", "1020 0031");
            Register(Protocol.MHub2, "MCHOSE 鼠标", "3837", "100B 100C 1001 4015 4018 4019 4021 4023");
            Register(Protocol.MHub3, "MCHOSE 鼠标", "3837", "1014 1018 1016 102C 102D 4026 4027 4028 4029 402A 4030 4031 4032 4033 4034 4035 4036 4037 4038");
            Register(Protocol.K87, "MCHOSE K87 V3", "3837", "1015");
            Register(Protocol.BitMouse, "ATK / VXE 星闪鼠标", "373B", "1216");
            Register(Protocol.BitMouse, "ATK ZERO", "373B", "1155 124F 1154");
            Register(Protocol.Evision, "ATK Z87", "373B", "1012");
            Register(Protocol.Evision, "VGN / VXE / ATK 键盘", "320F", "5088 5055");
            Register(Protocol.Aula, "AULA X9 Ultra / V9 Max+", "320F", "22A0");
        }

        static bool Fits(Protocol type, ushort[] c)
        {
            if (c == null || c.Length < 5) return false;
            int usage = c[0], page = c[1], input = c[2], output = c[3], feature = c[4];
            switch (type)
            {
                case Protocol.By: return usage == 2 && page == 0xFF02 && input == 20 && output == 20;
                case Protocol.Oem:
                case Protocol.Linked: return usage == 2 && page == 0xFF02 && input == 17 && output == 17;
                case Protocol.Page: return page == 0xFFFF && usage == 0 && feature == 65;
                case Protocol.MHub2: return page == 0xFF01 && usage == 1 && (feature == 21 || feature == 65);
                case Protocol.MHub3: return page == 0xFF01 && usage == 1 && input == 64 && output == 64;
                case Protocol.K87: return page == 0xFF80 && usage == 1 && input == 64 && output == 64;
                case Protocol.BitMouse: return page == 0xFF05 && usage == 1 && input == 64 && output == 64;
                case Protocol.Evision: return page == 0xFF1C && usage == 0x92 && (input == 32 || input == 64) && output == input;
                case Protocol.Aula: return page == 0xFF1C && usage == 0x92 && input == 64 && output == 64;
                default: return false;
            }
        }

        // Some receivers share their IDs with unrelated keyboards.
        static string Board(string id, string product, int size)
        {
            if (id == "373B:1012") return size == 64 && product.Equals("ATK Z87 Dongle", StringComparison.OrdinalIgnoreCase) ? "ATK Z87" : null;
            foreach (string model in new[] { "ATK V75X", "VGN S99", "VGN V98pro V2", "VGN V98 Pro", "VGN V98pro",
                "VGN N75 PRO", "VGN VXE75 V2", "VGN VXE75", "VXE V87", "VXE V87 RGB" })
                if (product.Equals(model, StringComparison.OrdinalIgnoreCase) || product.Equals(model + " 2.4G Dongle", StringComparison.OrdinalIgnoreCase)) return model;
            return null;
        }

        static string Label(Spec spec, string product)
        {
            string p = Regex.Replace(product, @"\s+(?:(?:2\.4G|[148]K)\s+)?(?:Dongle|Receiver)$", "", RegexOptions.IgnoreCase).Trim();
            if (p.Length > 3 && p.Length <= 48 && !Regex.IsMatch(p, @"[\x00-\x1f]|dongle|receiver", RegexOptions.IgnoreCase))
            {
                if (Regex.IsMatch(p, @"^(?:ATK|VXE|VGN|MCHOSE|AULA|迈从|狼蛛|Pulsar|Redragon|Lamzu|Glorious)[ -]+[A-Z0-9]+\d", RegexOptions.IgnoreCase)) return p;
                if ((spec.Type == Protocol.MHub2 || spec.Type == Protocol.MHub3) && Regex.IsMatch(p, @"^[AVKGMLR]\d", RegexOptions.IgnoreCase)) return "MCHOSE " + p;
            }
            return spec.Name.IndexOf(' ') < 0 ? spec.Name + " 鼠标" : spec.Name;
        }

        public static void Scan(ScanResult result) {Scan(result,false);}
        internal static void Scan(ScanResult result,bool live)
        {
            lock (Cache)
            {
                var present = new HashSet<string>(HidTransport.Paths(), StringComparer.OrdinalIgnoreCase);
                foreach (string path in new List<string>(Cache.Keys))
                    if (!present.Contains(path)) Cache.Remove(path);
                var seen = new Dictionary<string,int>();
                foreach (string path in present)
                {
                    Match match = Id.Match(path);
                    if (!match.Success) continue;
                    string id = (match.Groups[1].Value + ":" + match.Groups[2].Value).ToUpperInvariant();
                    Spec spec;
                    if (!Models.TryGetValue(id, out spec)) continue;
                    try
                    {
                        ushort[] c = HidTransport.Caps(path);
                        Protocol type = spec.Type;
                        if (!Fits(type, c)) continue;
                        if(type==Protocol.By && SharedBoards.Supported(id)){
                            var shape=HidTransport.Inspect(path);
                            if(!shape.HasValue || !SharedBoards.CanUse(shape.Value))continue;
                        }
                        string product = HidTransport.Product(path) ?? "";
                        if (type == Protocol.Aula && (product != "AULA-8K Dongle" || path.IndexOf("&mi_01",StringComparison.OrdinalIgnoreCase) < 0)) continue;
                        string name = type == Protocol.Evision ? Board(id, product, c[2]) : Label(spec, product);
                        if (String.IsNullOrEmpty(name)) continue;
                        string source = type == Protocol.Evision ? "Evision HID" : type == Protocol.Aula ? "AULA HID" :
                            type == Protocol.BitMouse ? "ATK HID" : type == Protocol.MHub2 || type == Protocol.MHub3 || type == Protocol.K87 ? "MCHOSE HID" : "CompX HID";
                        int minutes = type == Protocol.By ? 5 : (type == Protocol.Evision || type == Protocol.K87) ? 35 : 0;
                        string kind = minutes > 0 ? "keyboard" : "mouse";
                        ExtendedScan.Track(result,id);
                        HidTransport.Handled(path);
                        int index;
                        seen.TryGetValue(id, out index);
                        seen[id] = index + 1;
                        string key = "cx:" + id;
                        string suffix=index>0?" #"+(index+1):"";
                        if (index > 0) { key += ":" + (index + 1); name += suffix; }
                        Reading battery;
                        // The optional long sleep interval is for timed mode.
                        // A user requesting live updates needs a fresh link check.
                        if (!live && !result.Manual && minutes > 0 && Cache.TryGetValue(path, out battery) &&
                            DateTime.Now >= battery.Seen && DateTime.Now < battery.Seen.AddMinutes(battery.Level < 0 ? 5 : minutes))
                        {
                            if (battery.Level >= 0){
                                result.AddCached(key, battery.Model==null?name:battery.Model+suffix, battery.Level, battery.Charging, source, kind, battery.Seen);
                                result.ReportedUsb.Add(id);
                            }
                            else result.Note(ReceiverStatus.NoReading);
                            continue;
                        }
                        bool feature = type == Protocol.Page || type == Protocol.MHub2;
                        using (var hid = new HidTransport(path, feature ? 0U : 0xC0000000U))
                        {
                            if (!hid.IsOpen) { result.Note(name + " 接口被占用或无法访问"); continue; }
                            battery = Query(hid, type, id, name, c);
                        }
                        if (minutes > 0) Cache[path] = battery ?? new Reading(-1, null);
                        if (battery == null) { result.Note(ReceiverStatus.NoReading); continue; }
                        result.Add(key, battery.Model==null?name:battery.Model+suffix, battery.Level, battery.Charging, source, kind);
                        result.ReportedUsb.Add(id);
                    }
                    catch (Exception e) { result.Note("读取 " + id + " 失败 (" + e.GetType().Name + ")"); }
                }
            }
        }

        static byte[] Receive(HidTransport hid, int size, int timeout, Predicate<byte[]> valid)
        {
            Stopwatch timer = Stopwatch.StartNew();
            for (int n = 0; n < 32; ++n)
            {
                byte[] reply = new byte[size];
                int left = timeout - (int)timer.ElapsedMilliseconds;
                if (left <= 0 || !hid.Read(reply, left)) break;
                if (valid(reply)) return reply;
            }
            return null;
        }

        static byte[] Ask(HidTransport hid, int size, byte[] command, int timeout, Predicate<byte[]> valid)
        {
            var request = new byte[size];
            Array.Copy(command, request, command.Length);
            if (!hid.Write(request, 250)) return null;
            return Receive(hid, size, timeout, valid);
        }

        static Reading ReadLevel(int level, bool? charging)
        {
            return level < 0 || level > 100 || (level == 0 && charging != true) ? null : new Reading(level, charging);
        }

        static Reading Query(HidTransport hid, Protocol type, string id, string name, ushort[] caps)
        {
            switch (type)
            {
                case Protocol.Oem:
                case Protocol.Linked:
                    if (type == Protocol.Linked)
                    {
                        byte[] link = Oem(hid, 3);
                        if (link != null && link[6] == 0) return null;
                    }
                    var power = Oem(hid, 4);
                    return power == null ? null : ReadLevel(power[6], power[5] > 1 ? (bool?)(power[7] != 0) : null);
                case Protocol.By:
                    if(SharedBoards.Supported(id)){
                        hid.FlushInput();
                        var response=SharedBoards.Read(id,(frame,ms,valid)=>Ask(hid,20,frame,ms,valid));
                        if(response is {Percent:int boardLevel} b)return new Reading(boardLevel,b.Charging){Model=b.Model};
                        return null;
                    }
                    var command = new byte[20];
                    command[0] = 0x13; command[1] = 0x4A; command[2] = 1; command[19] = 0x5E;
                    var kb = Ask(hid, 20, command, 2400, r => r[0] == 0x13 && (r[1] & 0x7F) == 0x4A && r[2] == 1 && r[3] == 0 && r[5] > 0 && r[5] <= 100);
                    return kb == null ? null : ReadLevel(kb[5], (kb[6] >> 4) == 1);
                case Protocol.Page: return Page(hid);
                case Protocol.K87:
                case Protocol.MHub3: return MHub(hid, type == Protocol.K87);
                case Protocol.MHub2: return Inverted(hid, caps[4]);
                case Protocol.BitMouse:
                    int level = Bit(hid, id, 7);
                    if (level <= 0 || level > 100) return null;
                    int state = Bit(hid, id, 15);
                    return ReadLevel(level, state < 0 ? null : (bool?)(state == 1));
                case Protocol.Evision:
                case Protocol.Aula: return Evision(hid, type == Protocol.Aula, name.StartsWith("ATK ",StringComparison.Ordinal), caps[2]);
                default: return null;
            }
        }

        static byte[] Oem(HidTransport hid, byte opcode)
        {
            var b = new byte[17];
            b[0] = 8; b[1] = opcode; b[16] = (byte)(0x55 - 8 - opcode);
            return Ask(hid, 17, b, 800, r => {
                if (r[0] != 8 || r[1] != opcode || r[2] != 0 || r[5] < 1 || r[5] > 10) return false;
                int sum = 0;
                foreach (byte value in r) sum += value;
                return (sum & 255) == 0x55;
            });
        }

        static int Bit(HidTransport hid, string id, byte command)
        {
            byte target = (byte)(id == "373B:1154" ? 0 : 1);
            byte sum = (byte)(0x72 + 2 + target + command + 1);
            var reply = Ask(hid, 64, new byte[] {8, sum, 0x72, 2, 0, target, command, 1}, 700, r =>
                r[0] == 8 && r[1] == 0x72 && r[5] == command &&
                (id == "373B:1216" ? r[2] != 0xFF && r[6] >= 1 && r[6] <= 57 : r[2] == 0 && r[6] == 1));
            return reply == null ? -1 : reply[7];
        }

        static Reading MHub(HidTransport hid, bool keyboard)
        {
            var reply = Ask(hid, 64, new byte[] {0x4D,1,1,0,0,9,0,0,8}, 1500, r => {
                if (r[0] != 0x4D || r[1] != 1 || r[4] != 0 || r[5] != 9 || r[3] < (keyboard ? 20 : 14) || r[3] > 55) return false;
                if (r[8] != 0x37 || r[9] != 0x38 || (keyboard && (r[10] != 0x23 || r[11] != 0x20))) return false;
                int xor = 0;
                for (int i = 2; i <= 8 + r[3]; i++) xor ^= r[i];
                return xor == 0;
            });
            return reply == null || reply[18] == 0 || reply[18] > 2 || reply[20] == 0 ? null : ReadLevel(reply[20], reply[19] == 1);
        }

        static Reading Inverted(HidTransport hid, int size)
        {
            foreach (byte report in new byte[]{ 0x11, 0x12 })
            {
                if (report == 0x12 && size < 65) break;
                var command = new byte[size]; command[0] = report; command[1] = 0xF9;
                for (int i = 2; i < (report == 0x11 ? 21 : 65); i++) command[i] = 0xFF;
                Reading last = null;
                for (int i = 0; i < 4; i++)
                {
                    if (!hid.SetFeature(command, 160)) break;
                    Thread.Sleep(100);
                    var r = new byte[size]; r[0] = report;
                    if (!hid.GetFeature(r, 160) || (r[0] != 0x11 && r[0] != 0x12) || r[1] != 0xF9) continue;
                    int vendor = (r[2] | (r[3] << 8)) ^ 0xFFFF;
                    if (vendor != 0x5253 && vendor != 0x3837 && vendor != 0x41E4 && vendor != 0x0BDA) continue;
                    var value = ReadLevel(255 - r[11], r[12] != 0xFF);
                    if (value == null) continue;
                    if (last != null && last.Level == value.Level && last.Charging == value.Charging) return value;
                    last = value;
                }
                if (last != null) return last;
            }
            return null;
        }

        static Reading Page(HidTransport hid)
        {
            // Battery status, page 00, command 83, radio target 02. No configuration commands.
            byte[] command = new byte[65]; command[3] = 2; command[4] = 2; command[6] = 0x83;
            if (!hid.SetFeature(command)) return null;
            for (int i = 0; i < 5; ++i)
            {
                Thread.Sleep(60);
                var r = new byte[65];
                if (!hid.GetFeature(r, 200) || r[0] != 0 || r[5] != 0 || r[6] != 0x83) continue;
                if (r[1] == 0xA4 || r[1] == 2) return null;
                if (r[1] == 0xA1 && r[4] >= 2 && r[4] <= 58 && r[7] <= 2) return ReadLevel(r[8], r[7] == 1);
            }
            return null;
        }

        static Reading Evision(HidTransport hid, bool aula, bool atk, int size)
        {
            if (aula)
            {
                // The AULA dongle caches the level. Require a live radio status broadcast first.
                byte[] status = Receive(hid, size, 800, r => r[0] == 4 && r[1] == 0xAA && r[2] == 0 && r[3] == 0xAA);
                if (status == null || status[8] != 255) return null;
            }
            int t = atk ? (++tag & 0xFFFF) : 0;
            byte arg = (byte)(atk || aula ? 0 : 6);
            byte[] request = {4,(byte)(t & 255),(byte)(t >> 8),0x1A,arg};
            byte[] reply = Ask(hid, size, request, aula ? 500 : atk ? 1000 : 2500, r =>
                r[0] == 4 && r[1] == request[1] && r[2] == request[2] &&
                (r[3] == 0xFF || (r[3] == 0x1A && (atk || r[4] == arg) && r[5] == 0 && r[6] == 0 && (!aula || r[7] == 0))));
            if (reply == null || reply[3] == 0xFF || reply[8] == 0 || reply[9] > 2) return null;
            return ReadLevel(reply[8], aula ? reply[9] == 1 : reply[9] != 0);
        }
    }
}

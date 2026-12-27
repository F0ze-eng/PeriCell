// Product IDs, collection descriptors, commands and byte positions documented
// in the device compatibility table and the K03S protocol note of
// krisgfx9/Wireless-Device-Battery-Monitor (see 第三方说明.txt).
// PeriCell implementation. Never probe a headset just because the page matches.
using System;
using System.Collections.Generic;
using System.Linq;
using BrimDeck.Core;

namespace PeriCell
{
    [BrandFamilies]
    internal static class ReceiverAudio
    {
        internal enum Method { Edifier, CM, K03, XB, Actions, Dark }
        internal static readonly (int Vid,int Pid,Method Format,string Name)[] Devices=[
            (0x35BB,0xA00B,Method.Edifier,"HECATE G5 Max"),
            (0x35BB,0xA211,Method.Edifier,"HECATE G5 Max"),
            (0x35BB,0xA228,Method.Edifier,"HECATE G5 Max"),
            (0x35BB,0xA008,Method.Edifier,"HECATE G5 Wireless"),
            (0x35BB,0xA22D,Method.Edifier,"HECATE G4 Max"),
            (0x35BB,0xA220,Method.Edifier,"HECATE G3 Wireless"),
            (0x35BB,0xA226,Method.Edifier,"HECATE G3 Max"),
            (0x35BB,0xA22B,Method.Edifier,"HECATE G3 Max"),
            (0x35BB,0xA239,Method.Edifier,"HECATE G2 Max"),
            (0x35BB,0xA217,Method.Edifier,"HECATE GX03 Ultra"),
            (0x35BB,0xA221,Method.Edifier,"HECATE GX05 Master"),
            (0x35BB,0xA213,Method.Edifier,"HECATE AIR 3"),
            (0x35BB,0xA250,Method.Edifier,"HECATE SX50"),
            (0x38A6,0x0002,Method.CM,"AULA A7"),
            (0x38A6,0x0020,Method.CM,"AULA A8"),
            (0x0D8C,0x0343,Method.CM,"MCHOSE V9 PRO"),
            (0x0D8C,0x05C7,Method.CM,"MCHOSE G9 PRO"),
            (0x0D8C,0x0331,Method.CM,"XIBERIA S21GS PRO"),
            (0x0D8C,0x0347,Method.CM,"XIBERIA K03S Wireless 7.1"),
            (0x0D8C,0x033B,Method.CM,"Lunacy Louder"),
            (0x0D8C,0x0379,Method.CM,"Graphite 2 Pro"),
            (0x2B0D,0x0168,Method.CM,"Lomz Clear W"),
            (0x3299,0x2725,Method.CM,"Crave Pro Wireless"),
            (0x1B1C,0x2A13,Method.CM,"Corsair HS35 v3 Wireless"),
            (0x10D6,0x0019,Method.CM,"VXE V1"),
            (0x10D6,0x0016,Method.Actions,"VXE V1"),
            (0x10D6,0xB011,Method.Actions,"Havit H2039BG"),
            (0x10D6,0xB011,Method.Dark,"Dark Project HS5 V2"),
            (0x36F9,0xC001,Method.K03,"XIBERIA K03S Wireless 7.1"),
            (0x36F9,0xF016,Method.XB,"XIBERIA K03S"),
            (0x36F9,0xC009,Method.XB,"XIBERIA K03S"),
            (0x36F9,0xC010,Method.XB,"XIBERIA K03S"),
            (0x36F9,0xF027,Method.XB,"XIBERIA K03S V2 PRO"),
            (0x36F9,0xF001,Method.XB,"XIBERIA T10 Wireless"),
            (0x36F9,0xF002,Method.XB,"XIBERIA K06S Wireless"),
            // F008 (T7) stays with Xiberia.Battery: only index 01 carries a level.
            (0x36F9,0xF009,Method.XB,"XIBERIA T7 GT"),
            (0x36F9,0xC004,Method.XB,"XIBERIA DM01 MAX"),
            (0x36F9,0xC006,Method.XB,"XIBERIA WG600S"),
            (0x36F9,0xC007,Method.XB,"XIBERIA WG800"),
            (0x36F9,0xD009,Method.XB,"XIBERIA WG550"),
        ];
        static readonly Dictionary<(int,int,bool),(Method Format,string Name)> ById=
            Devices.ToDictionary(d=>(d.Vid,d.Pid,d.Format==Method.Dark),d=>(d.Format,d.Name));
        internal static bool KnownReceiver(HidShape s)=>ById.ContainsKey((s.Vendor,s.Product,false));
        static (Method Format,string Name) Find(HidShape s){
            string name=s.Name?.Trim()??"";
            bool dark=s.Vendor==0x10D6 && s.Product==0xB011 && name.Equals("DP-HS-1015",StringComparison.OrdinalIgnoreCase);
            if(!ById.TryGetValue((s.Vendor,s.Product,dark),out var item))return default;
            if(item.Format==Method.K03 && (s.Interface!=0 || !name.Equals(item.Name,StringComparison.OrdinalIgnoreCase)))return default;
            if(item.Format==Method.Actions && s.Product==0xB011 &&
                name.IndexOf("H2039",StringComparison.OrdinalIgnoreCase)<0)return default;
            return item;
        }
        static bool EdifierPort(HidShape s,byte report) => s.InputIds.Contains(report) && s.OutputIds.Contains(report) &&
            (s.Product==0xA211 ? report==0xE0 : s.Product!=0xA00B || report==0xD0);
        internal static bool Matches(HidShape s){
            if(s.InputLength!=64 || s.OutputLength!=64)return false;
            var info=Find(s);
            if(info.Name==null)return false;
            if(info.Format==Method.Edifier)return s.UsagePage==0xFF02 && s.Usage==2 &&
                (EdifierPort(s,0xD0) || EdifierPort(s,0xE0));
            if(s.Usage!=1 || !(s.UsagePage==0xFF90 || info.Format==Method.XB && s.UsagePage is 0xFF82 or 0xFF00))return false;
            return (s.InputIds.Count==0 || s.InputIds.Contains(0x55)) && (s.OutputIds.Contains(0x55) || s.Unlisted(0x55));
        }
        static BatteryRead? Hecate(byte report,byte[] packet){
            if(packet.Length<8 || packet[0]!=report || packet[1]!=0x35 || packet[2]!=0xBB ||
               packet[3]!=(report==0xD0?10:7) || packet[4]!=0 || packet[5]!=1 ||
               packet[6] is 0 or >100)return null;
            return new BatteryRead(packet[6],packet[7]!=0);
        }
        static BatteryRead? Blk(byte[] packet,Method method){
            if(packet.Length<4 || packet[0]!=0x55)return null;
            if(packet[1]==10)return new BatteryRead(null,Asleep:true);
            if(packet[1]!=0x65)return null;
            int a=packet[2],b=packet[3];
            if(method==Method.Dark)return a==1 && b is >0 and <=100?new BatteryRead(b):null;
            if(method==Method.K03){
                if(packet.Length!=64 || a>100)return null;
                if(b==0 && a>1)return new BatteryRead(null,true);
                return b==2 && a>0?new BatteryRead(a):null;
            }
            if(method==Method.XB && a==1){
                // A 1% BLK packet and an indexed reply are indistinguishable
                // for some levels. Try the independent status request instead.
                if(b is 0 or 2 or 3 or 4 or 26 or >100)return null;
                return new BatteryRead(b);
            }
            if(b==26)return new BatteryRead(null,Asleep:true);
            if(a==0 || a>100 || b is not (2 or 3 or 4) || b==4 && a!=100)return null;
            return new BatteryRead(a,b==3);
        }
        static BatteryRead? XbLink(byte[] r){
            if(r.Length<8 || r[0]!=0x55 || r[1]!=16 || r[2]!=1 || r[4]!=1)return null;
            int pct=r[7]&127;
            return pct is >=1 and <=100?new BatteryRead(pct):null;
        }
        static IReadOnlyList<BrandWay> Routes(HidShape s){
            var info=Find(s);
            if(info.Name==null || !Matches(s))return [];
            if(info.Format==Method.Edifier)
                return new byte[]{0xD0,0xE0}.Where(report=>EdifierPort(s,report)).Select(report=>
                    new BrandWay("hecate."+report.ToString("X2"),WayTransport.Output,[report,0x35,0xBB,1],
                        p=>Hecate(report,p)){TimeoutMs=800,Attempts=1}).ToArray();
            BrandWay Query(string name,byte cmd,byte index,Func<byte[],BatteryRead?> parser)=>
                new BrandWay("receiver-audio."+name,WayTransport.Output,[0x55,cmd,index],parser){
                    Attempts=1,TimeoutMs=600,Undeclared=true
                };
            var first=Query(info.Format.ToString(),0x65,1,r=>Blk(r,info.Format));
            // Index 00 can be a static receiver level. Never turn it into a
            // headset reading. An alternative live status must include link=1.
            return info.Format==Method.XB?[first,Query("link",16,1,XbLink)]:[first];
        }
        public static IEnumerable<BrandFamily> Families=>[
            new BrandFamily("HECATE",s=>s.Vendor==0x35BB && Matches(s),Routes){
                Prefix="hecate",Kind=_=>DeviceKind.Headphones,DisplayName=s=>Find(s).Name
            },
            new BrandFamily("XIBERIA 状态接口",s=>s.Vendor==0x36F9 && Matches(s),Routes){
                Prefix="receiver-audio",Kind=_=>DeviceKind.Headphones,DisplayName=s=>Find(s).Name,
                StandAsideFor=[Xiberia.Hub]
            },
            new BrandFamily("无线耳机接收器",s=>s.Vendor is not (0x35BB or 0x36F9) && Matches(s),Routes){
                Prefix="receiver-audio",Kind=_=>DeviceKind.Headphones,DisplayName=s=>Find(s).Name
            }
        ];
    }
}

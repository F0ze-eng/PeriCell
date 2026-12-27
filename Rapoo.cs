using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace PeriCell
{
    // Known Rapoo VT model pairs, from BatteryTray devices/passive_mice.rs (MIT).
    // The status arrives unsolicited, roughly once per 3 seconds on a receiver.
    // Only open the matching FF00:0002 collection for shared read access.
    internal static class Rapoo
    {
        sealed class Spec
        {
            public string Name;
            public int Id;
            public bool Old, Cable;
        }
        static readonly Dictionary<int,Spec> Map=new Dictionary<int,Spec>();
        static void Pair(string model,int receiver,int cable,bool old)
        {
            Map[receiver]=new Spec {Id=receiver,Name="雷柏 "+model,Old=old};
            if(cable!=0) Map[cable]=new Spec {Id=receiver,Name="雷柏 "+model,Old=old,Cable=true};
        }
        static Rapoo()
        {
            Pair("VT9 Pro",0x1205,0x4405,true);
            Pair("VT3 Pro",0x1215,0x4415,true);
            Pair("VT1 Pro Max",0x1233,0x4433,true);
            Pair("VT3 Pro Max",0x1244,0,true);
            Pair("VT0",0x1410,0x4610,false);
            Pair("VT0 Air MAX",0x14A1,0x46A1,false);
            Pair("VT0 MAX",0x1420,0x4620,false);
            Pair("VT0 MAX MASTER",0x144A,0x464A,false);
            Pair("VT1",0x1415,0x4615,false);
            Pair("VT1 MAX",0x1444,0x4644,false);
            Pair("VT1S MAX V2",0x1B0A,0x4B0A,false);
            Pair("VT1S V2",0x146A,0x466A,false);
            Pair("VT2",0x1422,0x4622,false);
            Pair("VT2 Air MAX V2",0x1B12,0x4B12,false);
            Pair("VT2 MAX",0x1423,0x4623,false);
            Pair("VT2 MAX MASTER V2",0x1475,0x4675,false);
            Pair("VT2 MAX V2",0x1B09,0x4B09,false);
            Pair("VT2 V2",0x1468,0x4668,false);
            Pair("VT2K MAX",0x14A4,0x46A4,false);
            Pair("VT2S Air MAX V2",0x1B13,0x4B13,false);
            Pair("VT2S MAX MASTER V2",0x1476,0x4676,false);
            Pair("VT2S MAX V2",0x1B04,0x4B04,false);
            Pair("VT2S V2",0x145D,0x465D,false);
            Pair("VT3",0x1412,0x4612,false);
            Pair("VT3 Air MAX V2",0x1B0C,0x4B0C,false);
            Pair("VT3 MAX",0x1417,0x4617,false);
            Pair("VT3 MAX MASTER V2",0x146D,0x466D,false);
            Pair("VT3 MAX V2",0x1B06,0x4B06,false);
            Pair("VT3 PRO V2",0x14A5,0x46A5,false);
            Pair("VT3 V2",0x1462,0x4662,false);
            Pair("VT3S",0x1411,0x4611,false);
            Pair("VT3S Air Max",0x14A2,0x46A2,false);
            Pair("VT3S Air MAX V2",0x1B0D,0x4B0D,false);
            Pair("VT3S MAX",0x1421,0x4621,false);
            Pair("VT3S MAX MASTER",0x144B,0x464B,false);
            Pair("VT3S MAX MASTER V2",0x146E,0x466E,false);
            Pair("VT3S MAX V2",0x1B07,0x4B07,false);
            Pair("VT3S PRO V2",0x14A6,0x46A6,false);
            Pair("VT3S V2",0x1464,0x4664,false);
            Pair("VT4 Air MAX V2",0x1B14,0x4B14,false);
            Pair("VT4 MAX MASTER V2",0x1477,0x4677,false);
            Pair("VT4 MAX V2",0x1B03,0x4B03,false);
            Pair("VT4 V2",0x145B,0x465B,false);
            Pair("VT6",0x1451,0x4651,false);
            Pair("VT6 MAX",0x1452,0x4652,false);
            Pair("VT7",0x1413,0x4613,false);
            Pair("VT7 Air MAX V2",0x1B0E,0x4B0E,false);
            Pair("VT7 MAX",0x1416,0x4616,false);
            Pair("VT7 MAX MASTER V2",0x1470,0x4670,false);
            Pair("VT7 MAX V2",0x1B05,0x4B05,false);
            Pair("VT7 PRO V2",0x14A7,0x46A7,false);
            Pair("VT7 V2",0x1460,0x4660,false);
            Pair("VT7S Air MAX V2",0x1B0F,0x4B0F,false);
            Pair("VT7S MAX MASTER V2",0x1471,0x4671,false);
            Pair("VT7S MAX V2",0x1B02,0x4B02,false);
            Pair("VT7S PRO V2",0x14A8,0x46A8,false);
            Pair("VT7S V2",0x1459,0x4659,false);
            Pair("VT8 Air MAX V2",0x1B15,0x4B15,false);
            Pair("VT8 MAX MASTER V2",0x1478,0x4678,false);
            Pair("VT8 MAX V2",0x1B0B,0x4B0B,false);
            Pair("VT8 V2",0x146C,0x466C,false);
            Pair("VT9",0x1414,0x4614,false);
            Pair("VT9 Air MAX V2",0x1B10,0x4B10,false);
            Pair("VT9 MAX",0x1418,0x4618,false);
            Pair("VT9 MAX MASTER V2",0x1473,0x4673,false);
            Pair("VT9 MAX V2",0x1B08,0x4B08,false);
            Pair("VT9 PRO V2",0x14A9,0x46A9,false);
            Pair("VT9 V2",0x1466,0x4666,false);
            Pair("VT9S Air MAX V2",0x1B11,0x4B11,false);
            Pair("VT9S MAX MASTER V2",0x1474,0x4674,false);
            Pair("VT9S MAX V2",0x1B01,0x4B01,false);
            Pair("VT9S PRO V2",0x14AA,0x46AA,false);
            Pair("VT9S V2",0x1453,0x4653,false);
        }

        internal static int Decode(byte[] r,bool old,out bool charging)
        {
            charging=false;
            if(r==null) return -1;
            if(old)
            {
                if(r.Length!=7 || r[0]!=0xBB || r[1]!=0xB0 || r[5]<1 || r[5]>2 || r[6]<1 || r[6]>100) return -1;
                charging=r[5]==2;
                return r[6];
            }
            if(r.Length<9 || r[0]!=7 || r[7]<1 || r[7]>3 || r[8]<1 || r[8]>100) return -1;
            int mode=r[1]&15;
            if(mode>2 || (mode==0 && r.Length>=19 && (r[18]&128)==0)) return -1;
            charging=r[7]>1;
            return mode==2 && charging && r[8]==1 ? -1 : r[8];
        }

        public static void Scan(ScanResult s)
        {
            var clock=Stopwatch.StartNew();
            foreach(var path in HidTransport.Paths())
            {
                if(path.IndexOf("#vid_24ae&pid_",StringComparison.OrdinalIgnoreCase)<0) continue;
                int at=path.IndexOf("&pid_",StringComparison.OrdinalIgnoreCase)+5;
                int pid; Spec spec;
                if(at+4>path.Length || !Int32.TryParse(path.Substring(at,4),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out pid)
                   || !Map.TryGetValue(pid,out spec)) continue;
                // Newer VT devices publish their status periodically. The
                // continuous read-only listener covers them without polling.
                if(!spec.Old && BrimDeck.Core.Pushes.RapooMice.ContainsKey(pid))continue;
                var c=HidTransport.Caps(path);
                if(c==null || c[0]!=2 || c[1]!=0xFF00 || (spec.Old?c[2]!=7:c[2]<9 || c[2]>64)) continue;
                int deadline=Math.Min(6500,(int)clock.ElapsedMilliseconds+3800);
                bool found=false;
                using(var h=new HidTransport(path,0x80000000)) {
                    byte[] r=new byte[c[2]];
                    for(int n=0;n<96 && h.Read(r,deadline-(int)clock.ElapsedMilliseconds);n++)
                    {
                        bool charging;
                        int level=Decode(r,spec.Old,out charging);
                        if(level<0) continue;
                        Spec model=spec, pair;
                        if(!spec.Old && r.Length>=15 && Map.TryGetValue(r[13]+256*r[14],out pair) && pair.Cable) model=pair;
                        s.Add("rapoo-"+model.Id.ToString("x4"),model.Name,level,charging,
                              spec.Cable?"USB 直连":"2.4 GHz 接收器","mouse");
                        found=true;
                        break;
                    }
                }
                if(!found) s.Note(spec.Name+" 未主动上报电量，请移动鼠标唤醒后刷新。");
            }
        }
    }
}

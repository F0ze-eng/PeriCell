using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;

namespace PeriCell
{
    internal static class Gamepads
    {
        [StructLayout(LayoutKind.Sequential,Pack=1)]
        struct Info {public byte Type,Level;}
        [DllImport("xinput1_4.dll",ExactSpelling=true)]
        static extern uint XInputGetBatteryInformation(uint index,byte type,out Info info);

        static void Xbox(ScanResult s)
        {
            // A Windows Bluetooth reading takes priority over an XInput category.
            int bluetooth=s.Items.Count(d=>d.Kind=="gamepad" && d.Source=="Windows 蓝牙" &&
                d.Name.IndexOf("Xbox",StringComparison.OrdinalIgnoreCase)>=0);
            for(uint slot=0;slot<4;slot++)
            {
                Info info;
                if(XInputGetBatteryInformation(slot,0,out info)!=0 || (info.Type!=2 && info.Type!=3) || info.Level>3) continue;
                if(bluetooth>0) { bluetooth--; continue; }
                // These are ordered display positions, NOT reported percentages.
                string[] names={"极低","低","中","高"};
                int[] positions={5,20,55,90};
                string id="xinput-"+slot;
                s.Add(id,"XInput 手柄 "+(slot+1),positions[info.Level],null,"XInput 四档","gamepad");
                var pad=s.Items.Find(d=>d.Id==id);
                if(pad!=null) pad.Tier=names[info.Level];
            }
        }

        // Linux hid-playstation status layout. The Bluetooth short report has
        // no level. Do not change the report mode or configure a controller.
        internal static int SonyLevel(byte[] r,bool sense,bool bluetooth,bool adapter,out bool charging)
        {
            charging=false;
            int index=sense?(bluetooth?54:53):(bluetooth?32:30);
            if(r==null || r.Length<=index+1 || r[0]!=(bluetooth?(sense?0x31:0x11):1)) return -1;
            int level=r[index]&15;
            if(sense)
            {
                int status=r[index]>>4;
                if(status==2) return 100;
                if(status>1 || level>10) return -1;
                charging=status==1;
            }
            else
            {
                if(adapter && (r[index+1]&4)!=0) return -1;
                bool cable=(r[index]&0x10)!=0;
                if(cable && level==11) return 100;
                if(level>10) return -1;
                charging=cable;
            }
            return Math.Min(100,10*level+5);
        }
        static void Sony(ScanResult s)
        {
            foreach(var p in HidTransport.Paths())
            {
                Match m=Regex.Match(p.ToUpperInvariant(),@"VID(?:_054C&PID_|&000[12]054C_PID&)(0CE6|0DF2|05C4|09CC|0BA0)(?:[&#_])");
                if(!m.Success) continue;
                var caps=HidTransport.Caps(p);
                if(caps==null || caps[0]!=5 || caps[1]!=1 || caps[2]<32 || caps[2]>128) continue;
                bool bt=p.IndexOf("{00001124-",StringComparison.OrdinalIgnoreCase)>=0;
                string pid=m.Groups[1].Value;
                bool sense=pid=="0CE6" || pid=="0DF2";
                string name=pid=="0DF2"?"DualSense Edge":sense?"DualSense":"DualShock 4";
                if(bt && s.Items.Any(d=>d.Source=="Windows 蓝牙" && d.Kind=="gamepad" &&
                    (d.Name.Contains(name) || d.Name=="Wireless Controller"))) continue;
                using(var h=new HidTransport(p,0x80000000))
                {
                    var r=new byte[caps[2]];
                    if(!h.Read(r,220)) continue;
                    bool charging;
                    int n=SonyLevel(r,sense,bt,pid=="0BA0",out charging);
                    if(n<0) {s.Note(name+" 暂无电量数据。部分蓝牙手柄进入游戏后才上报完整状态。");continue;}
                    string key="ps-"+pid+"-"+p.ToUpperInvariant().GetHashCode().ToString("x8");
                    s.Add(key,"Sony "+name,n,charging,(bt?"蓝牙":pid=="0BA0"?"无线接收器":"USB")+" · 档位估算","gamepad");
                }
            }
        }
        public static void Scan(ScanResult s)
        {
            Sony(s);
            try { Xbox(s); }
            catch(DllNotFoundException) { }
            catch(EntryPointNotFoundException) { }
        }
    }
}

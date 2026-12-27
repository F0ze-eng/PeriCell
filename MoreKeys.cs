using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

namespace PeriCell
{
    // Keychron Launcher support (Link/Link-KM/Ultra-Link) and DAREU A980.
    // Protocol facts and product IDs from BatteryTray / devices/mice_platforms.rs (MIT).
    internal static class MoreKeys
    {
        static readonly Dictionary<int,string> Keychron = new Dictionary<int,string> {
            {0xD032,"M3"},{0xD033,"M3"},{0xD035,"M1"},{0xD036,"M3 Mini"},{0xD03E,"M3 Mini"},
            {0xD03B,"M2"},{0xD03D,"M2 Mini"},{0xD03F,"M6"},{0xD044,"M7"},{0xD048,"M5 8K"},
            {0xD049,"M6 8K"},{0xD050,"M3 8K"},{0xD051,"M3 Mini 8K"},{0xD052,"M2 8K"},
            {0xD053,"M4 8K"},{0xD054,"M1 8K"},{0xD055,"M2 Mini 8K"},{0xD056,"M7 8K"},
            {0xD060,"M6"},{0x0440,"Nape Pro"}
        };

        static byte[] Ask(HidTransport h, int input, byte[] request, Predicate<byte[]> match)
        {
            if (!h.Write(request)) return null;
            var watch=Stopwatch.StartNew();
            byte[] r=new byte[input];
            for(int k=0;k<12;k++)
            {
                if(!h.Read(r,600-(int)watch.ElapsedMilliseconds)) break;
                if(match(r)) return r;
            }
            return null;
        }

        static byte[] Feature(HidTransport h,int length,byte[] msg,Predicate<byte[]> check)
        {
            var q=new byte[length];
            msg.CopyTo(q,0);
            if(!h.SetFeature(q)) return null;
            var watch=Stopwatch.StartNew();
            for(int i=0;i<15 && watch.ElapsedMilliseconds<650;i++)
            {
                Thread.Sleep(30);
                byte[] r=new byte[length]; r[0]=msg[0];
                if(!h.GetFeature(r,180)) break;
                if(r[0]==msg[0] && check(r)) return r;
            }
            return null;
        }

        static int FindSlot(byte[] r,bool nape)
        {
            if(r==null) return 0;
            for(int a=3;a<18;a+=5)
            {
                if(r[a]!=0x34 || r[a+1]!=0x34 || r[a+4]!=1) continue;
                int pid=r[a+2]+256*r[a+3];
                if(nape ? pid==0x0440 : Keychron.ContainsKey(pid) && pid!=0x0440) return pid;
            }
            return 0;
        }
        static void KeyResult(ScanResult s,int pid,int value,bool charging,bool usb)
        {
            if(value<=0 || value>100) return;
            s.Add("keychron-"+pid.ToString("x4"),"Keychron "+Keychron[pid],value,charging,usb?"USB 直连":"2.4 GHz 接收器","mouse");
        }

        static void ReadKey(ScanResult s,string path,int pid,ushort[] caps)
        {
            int n=caps[2],w=caps[3];
            bool cable = Keychron.ContainsKey(pid);
            if(pid==0xD030 || pid==0xD031)
            {
                if(caps[0]!=1 || caps[1]!=0x8C || caps[4]<21 || caps[4]>1025) return;
                using(var h=new HidTransport(path,0)) {
                    int p=FindSlot(Feature(h,caps[4],new byte[]{0x51,3},b=>b[1]==3),false);
                    if(p==0) return;
                    var r=Feature(h,caps[4],new byte[]{0x51,6},b=>b[1]==6 && b[2]==1);
                    if(r==null || r[4]!=0x34 || r[5]!=0x34 || (r[6]+256*r[7])!=p || (r[10]&8)==0) return;
                    KeyResult(s,p,r[11],(r[12]&3)==1,false);
                }
                return;
            }
            if(pid==0xD026 || pid==0x0440)
            {
                if(caps[0]!=0x61 || caps[1]!=0xFF60 || n!=33 || w!=33) return;
                using(var h=new HidTransport(path)) {
                    if(!cable) {
                        var q=new byte[33]; q[1]=0xB2;
                        if(FindSlot(Ask(h,n,q,r=>r[0]==0 && r[1]==0xB2),true)!=0x0440) return;
                    }
                    var cmd=new byte[33]; cmd[1]=0xA7; cmd[2]=0x31;
                    var a=Ask(h,n,cmd,r=>r[0]==0 && r[1]==0xA7 && r[2]==0x31 && r[4]<=2);
                    if(a!=null) KeyResult(s,0x0440,a[3],a[4]==1,cable);
                }
                return;
            }
            if(caps[0]!=1 || caps[1]!=0xFFC1 || n<21 || n>128 || w<21 || w>128) return;
            using(var h=new HidTransport(path)) {
                if(!cable) {
                    var q=new byte[w]; q[0]=0xB5; q[1]=3;
                    pid=FindSlot(Ask(h,n,q,r=>r[1]==3),false);
                    if(pid==0) return;
                }
                var cmd=new byte[w]; cmd[0]=0xB3; cmd[1]=6;
                var a=Ask(h,n,cmd,r=>r[0]==0xB4 && r[1]==6);
                if(a!=null) KeyResult(s,pid,a[20]&127,(a[20]&128)!=0,cable);
            }
        }

        // DAREU's vendor driver uses the consumer collection and Feature 00/0A
        // depending on firmware. Let the HID descriptor select the report.
        static readonly Dictionary<int,string> TgDevices = new Dictionary<int,string> {
            {0x0030,"Z82"},{0x0043,"A104"},{0x0045,"EK75"},{0x0046,"EK75 Pro"},{0x0051,"A98"},
            {0x0056,"A87 PRO"},{0x0060,"EK87 PRO"},{0x0070,"Z82 PRO"},{0x0078,"A75 PRO"},
            {0x0101,"EK75"},{0x0136,"A98 RT"},{0x0161,"COOL 98"},{0x0178,"FK98"},
            {0x0206,"A104 PRO 8K V2"},{0x0210,"FLEX 87"},{0x1082,"CM610 PRO"},
            {0x1129,"A980 PRO MAX"},{0x1130,"A980 Pro"},{0x1147,"A950 AIR"},{0x1148,"A980 Pro"},
            {0x1150,"A980 PRO MAX"},{0x1151,"A980 PRO MAX"},{0x1166,"A980 Pro"},{0x1169,"A950 AIR"}
        };
        static readonly HashSet<int> TgReceivers=new HashSet<int>{0x0037,0x0042,0x0112,0x0211,0x1131};
        static void Dareu(ScanResult s,string path,int pid)
        {
            byte report;
            if(HidTransport.DeclaresFeature(path,10,65)) report=10;
            else if(HidTransport.DeclaresFeature(path,0,65)) report=0;
            else return;
            using(var h=new HidTransport(path,0)) {
                bool rx=TgReceivers.Contains(pid);
                byte[] list=null;
                int count=1;
                if(rx)
                {
                    list=Feature(h,65,new byte[]{report,0,(byte)(pid==0x1131?6:7),0,0xA0},b=>b[1]==2 && b[3]==0 && b[4]==0xA0);
                    if(list==null || list[7]>5) return;
                    count=list[7];
                }
                for(int i=0;i<count;i++)
                {
                    int at=8+3*i;
                    if(rx && list[at]!=1) continue;
                    int model=rx?list[at+1]*256+list[at+2]:pid;
                    if(!TgDevices.ContainsKey(model)) continue;
                    byte target=(byte)(rx?((i+1)<<4):0);
                    byte length=(byte)(pid==0x0112 || pid==0x1131 || pid==0x1148?4:3);
                    var r=Feature(h,65,new byte[]{report,target,length,7,0x80},b=>b[1]==target+2 && b[3]==7 && b[4]==0x80);
                    if(r==null || r[7]>2 || r[8]==0) continue;
                    int max=r[9]==0?100:r[9];
                    if(r[8]>max || max>100) continue;
                    s.Add("dareu-"+model.ToString("x4"),"DAREU "+TgDevices[model],(int)Math.Round(r[8]*100.0/max),r[7]==1 || (r[7]==2 && r[8]<max),
                        (rx?"2.4 GHz 接收器":"USB 直连")+(max<100?" · 档位":""),model<0x1000?"keyboard":"mouse");
                }
            }
        }
        public static void Scan(ScanResult s)
        {
            foreach(string p in HidTransport.Paths())
            {
                string[] parts=p.ToUpperInvariant().Split('#');
                if(parts.Length<4) continue;
                string[] ids=parts[1].Split('&');
                if(ids.Length<2 || ids[1].Length!=8 || !ids[1].StartsWith("PID_")) continue;
                int pid;
                if(!Int32.TryParse(ids[1].Substring(4),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out pid)) continue;
                if(ids[0]=="VID_3434" && (pid==0xD026 || pid==0xD028 || pid==0xD029 || pid==0xD030 || pid==0xD031 ||
                    pid==0x0440 || (pid>=0xD048 && Keychron.ContainsKey(pid))))
                {
                    var c=HidTransport.Caps(p);
                    if(c!=null) ReadKey(s,p,pid,c);
                }
                if(ids[0]=="VID_260D" && (TgReceivers.Contains(pid) || (pid!=0x0078 && TgDevices.ContainsKey(pid)))) {
                    var c=HidTransport.Caps(p);
                    if(c!=null && c[0]==1 && c[1]==12 && c[4]==65) Dareu(s,p,pid);
                }
            }
        }
    }
}

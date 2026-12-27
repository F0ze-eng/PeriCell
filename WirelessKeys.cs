// Specific status protocols for shared keyboard and mouse controllers.
// Hardware IDs and frame fields in the AULA F99 MAX capture (MyFinder #1158)
// and the HECATE protocol notes in Wireless-Device-Battery-Monitor.
// Independent implementation using PeriCell's validated collection routes.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BrimDeck.Core;

namespace PeriCell
{
    [BrandFamilies]
    internal static class WirelessKeys
    {
        static int sequence;
        internal static readonly Dictionary<(int,int),string> Evision=new Dictionary<(int,int),string>{
            [(0x320F,0x706B)]="HECATE G3M PRO",[(0x320F,0x7065)]="HECATE G3M PRO",
            [(0x320F,0x7063)]="HECATE G4M PRO",[(0x320F,0x7067)]="HECATE G4K",
            [(0x35BB,0xD00B)]="HECATE G5M Pro",[(0x35BB,0xD00F)]="HECATE RX01",
        };
        internal static bool F99Name(HidShape s)=>s.Vendor==0x05AC && s.Product==0x024F &&
            String.Equals(s.Name?.Trim(),"F99 MAX Dongle",StringComparison.OrdinalIgnoreCase);
        static bool F99Port(HidShape s)=>F99Name(s) && s.UsagePage==0xFF60 && s.Usage==0x61 &&
            s.Interface==3 && s.InputLength==33 && s.OutputLength==33 && s.OutputIds.Contains(0) &&
            (s.InputIds.Count==0 || s.InputIds.Contains(0));
        static byte[] ReadBoard(IHidExchange io,byte page){
            var query=new byte[33];query[1]=0xAA;query[2]=0x10;query[3]=24;query[4]=page;
            if(page==24)query[7]=1;
            io.Write(query);
            long until=Tick.Milliseconds+750;
            for(int i=0;i<16 && Tick.Milliseconds<until;i++){
                var p=io.Read((int)Math.Max(1,until-Tick.Milliseconds));
                if(p==null)break;
                if(p.Length==33 && p[0]==0)p=p.Skip(1).ToArray();
                if(p.Length!=32 || p[0]!=0x55 || p[1]!=16 || p[2]!=24 || p[3]!=page)continue;
                if(page==24){
                    if(p[4]==0 && p[5]==0 && p[6]==1)return p;
                }else if(p[12]==0x45 && p[13]==12 && p[14]==10 && p[15]==128 &&
                    p[25] is >=1 and <=100 && p[26]<=1)return p;
            }
            return null;
        }
        internal static BatteryRead? ReadBoard(IHidExchange io){
            var info=ReadBoard(io,0);
            if(info==null || ReadBoard(io,24)==null)return null;
            return new BatteryRead(info[25],info[26]==1);
        }
        static bool EvisionPort(HidShape s)=>Evision.ContainsKey((s.Vendor,s.Product)) &&
            s.UsagePage==0xFF1C && s.Usage==0x92 && s.InputLength==64 && s.OutputLength==64 &&
            s.OutputIds.Contains(4) && (s.InputIds.Count==0 || s.InputIds.Contains(4));
        static BrandWay EvisionWay(){
            int tag=1+(Interlocked.Increment(ref sequence)&0x7FFFFFFF)%65535;
            byte[] q=[4,(byte)tag,(byte)(tag>>8),0x1A,2];
            BatteryRead? Decode(byte[] p){
                if(p.Length<10 || p[0]!=4 || p[1]!=q[1] || p[2]!=q[2] || p[3]!=0x1A ||
                    p[5]!=0 || p[6]!=0 || p[8] is <1 or >100 || p[9]>2)return null;
                return new BatteryRead(p[8],p[9]!=0);
            }
            return new BrandWay("hecate.evision",WayTransport.Output,q,Decode){Attempts=1,TimeoutMs=1000};
        }
        internal static bool Dual(HidShape s)=>s.Vendor==0x35BB && s.Product is 0xD3F8 or 0xD3F9 &&
            s.UsagePage==0xFFA0 && s.Usage==2 && s.InputLength==64 && s.OutputLength==64 &&
            s.OutputIds.Contains(0xA0) && (s.InputIds.Count==0 || s.InputIds.Contains(0xA1));
        internal static BatteryRead? DualBattery(byte[] p,bool cable){
            if(p.Length!=64 || p[0]!=0xA1 || p[1]!=2 || p[26]!=2 || p[27]!=0x25 || p[28]!=1)return null;
            bool external=p[30]==2 && p[31]==0x26 && p[32]==1 && p[33]==3;
            if(cable && !external)return null;
            if(p[29]==0xBC && cable)return new BatteryRead(null,true);
            if(p[29]>100 || p[29]==0)return null;
            return new BatteryRead(p[29],external && p[29]<100);
        }
        internal sealed class FullGuard{
            readonly Dictionary<string,long> first=new Dictionary<string,long>();
            internal bool Publish(string key,BatteryRead? reading,long now){
                if(reading?.Percent is not int percent || reading.Value.Asleep){first.Remove(key);return false;}
                if(percent<100){first[key]=now-2000;return true;}
                if(!first.TryGetValue(key,out var time)){first[key]=now;return false;}
                return now-time>=2000;
            }
            internal void Keep(HashSet<string> active){
                foreach(var key in first.Keys.Where(k=>!active.Contains(k)).ToArray())first.Remove(key);
            }
        }
        public static IEnumerable<BrandFamily> Families=>[
            new BrandFamily("AULA F99 MAX",F99Port,s=>[
                new BrandWay("aula.f99max",WayTransport.Converse,[0],_=>null){
                    Attempts=1,TimeoutMs=1600,Converse=ReadBoard,MinIntervalMs=300000
                }]){Prefix="f99max",Kind=_=>DeviceKind.Keyboard,DisplayName=_=>"AULA F99 MAX"},
            new BrandFamily("HECATE G5M PRO Dual 8K",Dual,s=>[
                new BrandWay(s.Product==0xD3F8?"hecate.cable":"hecate.dual8k",WayTransport.Output,[0xA0,2],p=>DualBattery(p,s.Product==0xD3F8)){
                    Attempts=1,TimeoutMs=600
                }]){Prefix="hecate-dual",Kind=_=>DeviceKind.Mouse,DisplayName=_=>"HECATE G5M PRO Dual 8K"},
            new BrandFamily("HECATE Evision",EvisionPort,s=>[EvisionWay()]){
                Prefix="hecate-evision",Kind=_=>DeviceKind.Mouse,DisplayName=s=>Evision[(s.Vendor,s.Product)]
            }
        ];
    }
}

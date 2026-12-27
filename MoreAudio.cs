// USB audio state reads for PeriCell. Protocol details and the Stinger
// discharge table adapted from qu1ncky/BatteryTray (MIT), providers/devices/
// usb_headsets.rs and hyperx.rs. Only use product-bound status collections.
using System;
using System.Linq;
using System.Collections.Generic;
using BrimDeck.Core;

namespace PeriCell
{
    [BrandFamilies]
    internal static class MoreAudio
    {
        internal enum Protocol { Quantum, Legacy, Rog, Nova, Open, Stinger, Scape, Alienware, Poly }
        internal static readonly (int Vid,int Pid,Protocol Type,string Label)[] Products=[
            (0x0ECB,0x2125,Protocol.Quantum,"JBL Quantum 650 Wireless"),
            (0x0ECB,0x2126,Protocol.Quantum,"JBL Quantum 650 Wireless"),
            (0x0ECB,0x213B,Protocol.Quantum,"JBL Quantum 650X Wireless for Xbox"),
            (0x0ECB,0x213D,Protocol.Quantum,"JBL Quantum 650X Wireless for Xbox"),
            (0x0ECB,0x2127,Protocol.Quantum,"JBL Quantum 950 Wireless"),
            (0x0ECB,0x2128,Protocol.Quantum,"JBL Quantum 950 Wireless"),
            (0x0ECB,0x213E,Protocol.Quantum,"JBL Quantum 950X Wireless for Xbox"),
            (0x0ECB,0x2140,Protocol.Quantum,"JBL Quantum 950X Wireless for Xbox"),
            (0x0ECB,0x218D,Protocol.Quantum,"JBL Quantum 520 Wireless"),
            (0x0ECB,0x218E,Protocol.Quantum,"JBL Quantum 520 Wireless"),
            (0x0ECB,0x21A7,Protocol.Quantum,"JBL Quantum 520X Wireless for Xbox"),
            (0x0ECB,0x21A9,Protocol.Quantum,"JBL Quantum 520X Wireless for Xbox"),
            (0x0ECB,0x219A,Protocol.Quantum,"JBL Quantum 850 Wireless"),
            (0x0ECB,0x219B,Protocol.Quantum,"JBL Quantum 850 Wireless"),
            (0x0ECB,0x206B,Protocol.Legacy,"JBL Quantum 350 Wireless"),
            (0x0ECB,0x2115,Protocol.Legacy,"JBL Quantum 360 Wireless"),
            (0x0ECB,0x205C,Protocol.Legacy,"JBL Quantum 610 Wireless"),
            (0x0ECB,0x2069,Protocol.Legacy,"JBL Quantum 810 Wireless"),
            (0x0ECB,0x2088,Protocol.Legacy,"JBL Quantum 910 Wireless"),
            (0x0B05,0x1B84,Protocol.Rog,"ASUS ROG Pelta"),
            (0x0B05,0x1AFA,Protocol.Rog,"ASUS ROG Delta II"),
            (0x0B05,0x1D41,Protocol.Rog,"ASUS ROG Delta II"),
            (0x0B05,0x1AD3,Protocol.Nova,"ASUS ROG Cetra True Wireless SpeedNova"),
            (0x0B05,0x1CAC,Protocol.Open,"ASUS ROG Cetra Open Wireless"),
            (0x03F0,0x0A93,Protocol.Stinger,"HyperX Cloud Stinger Core Wireless"),
            (0x0951,0x1713,Protocol.Stinger,"HyperX Cloud Stinger Core Wireless"),
            (0x03F0,0x0A8E,Protocol.Stinger,"HyperX Cloud Stinger Core Wireless DTS"),
            (0x36BC,0x0001,Protocol.Scape,"Fractal Design Scape"),
            (0x36BC,0x2001,Protocol.Scape,"Fractal Design Scape"),
            (0x413C,0xA515,Protocol.Alienware,"Alienware AW920H"),
            (0x047F,0x02EE,Protocol.Poly,"Poly Voyager BT600"),
            (0x047F,0x02F7,Protocol.Poly,"Poly Voyager BT600"),
        ];
        static readonly Dictionary<(int,int),(Protocol Type,string Label)> Index=
            Products.ToDictionary(x=>(x.Vid,x.Pid),x=>(x.Type,x.Label));
        internal static bool Takes(HidShape s){
            if(!Index.TryGetValue((s.Vendor,s.Product),out var row))return false;
            bool Input(byte report) => s.InputIds.Count==0 || s.InputIds.Contains(report);
            return row.Type switch{
                Protocol.Quantum=>s.UsagePage==0xFF12 && s.FeatureLength is >=11 and <=128 &&
                    s.FeatureIds.Contains(0x88) && s.InputLength>=16 && Input(0x86),
                Protocol.Legacy=>s.FeatureLength is >=2 and <=128 && s.FeatureIds.Contains(0x68) &&
                    s.FeatureIds.Contains(0x49) && (s.Product==0x206B?s.UsagePage==1 && s.Usage==0 &&
                    s.Interface==3:UsagePages.Vendor(s.UsagePage)),
                Protocol.Rog or Protocol.Nova or Protocol.Open=>s.UsagePage==0xFF00 && s.InputLength>=9 &&
                    Input(0xCC) && s.OutputIds.Contains(0xCC) && s.OutputLength is 64 or 65,
                Protocol.Stinger=>s.Interface==3 && s.UsagePage==0xFF00 && s.Usage==1 &&
                    s.FeatureLength is >=32 and <=128 && s.FeatureIds.Contains(0xFF),
                Protocol.Scape=>s.UsagePage==0xFF00 && s.Usage==1 && s.InputLength>=24 &&
                    Input(2) && s.OutputLength is >=4 and <=65 && s.OutputIds.Contains(2),
                Protocol.Alienware=>s.UsagePage==0xFF13 && s.Usage==1 && s.Interface==5 &&
                    s.InputLength>=14 && Input(7) && s.OutputLength is >=62 and <=65 && s.OutputIds.Contains(6),
                Protocol.Poly=>s.UsagePage==0xFFA2 && s.Usage==3 && s.InputLength>=14 && Input(7) &&
                    s.OutputLength is >=11 and <=65 && s.OutputIds.Contains(6) && s.OutputIds.Contains(7),
                _=>false
            };
        }
        static bool Starts(byte[] r,params byte[] header) =>
            r.Length>=header.Length && r.Take(header.Length).SequenceEqual(header);
        static BatteryRead? Quantum(byte[] r){
            if(r.Length<16 || !Starts(r,0x86,0,0xDD,1,0,1) || (r[10]&128)!=0 ||
               r[11]!=13 || r[12]!=0 || r[13]+r[14]*256 is <1 || (r[15]&127)>100)return null;
            return new BatteryRead(r[15]&127,(r[15]&128)!=0);
        }
        static BrandWay Legacy() => new BrandWay("quantum.cached",WayTransport.FeatureGet,[0x49],
            r=>r.Length>=2 && r[0]==0x49 && r[1] is >=1 and <=100?new BatteryRead(r[1]):null) {
                Gate=[0x68], Gated=r=>r.Length>=2 && r[0]==0x68?r[1]==1:null, Attempts=1
            };
        static BrandWay Rog(Protocol type){
            byte sub=(byte)(type==Protocol.Open?0x12:7);
            BatteryRead? Parse(byte[] r){
                if(r.Length<9 || r[0]!=0xCC)return null;
                if(Starts(r,0xCC,0xFF,0xAA))return new BatteryRead(null,Asleep:true);
                if(r[1]!=0x12 || r[2]!=sub)return null;
                if(r[5]==0xFF && r[6]==0xAA)return new BatteryRead(null,Asleep:true);
                if(!r.Skip(3).Any(b=>b!=0))return null;
                if(type==Protocol.Rog)
                    return r[6]<=100?new BatteryRead(r[6]):null;
                int offset=type==Protocol.Open?5:6;
                var parts=new List<PartBattery>();
                foreach(var (part,index) in new[]{(BatteryPart.Left,0),(BatteryPart.Right,1),(BatteryPart.Case,2)}){
                    int p=r[offset+index];
                    if(p is >0 and <=100)parts.Add(new PartBattery(part,p,false));
                }
                if(parts.Count==0)return new BatteryRead(null,Asleep:true);
                return new BatteryRead(parts.Where(p=>p.Part!=BatteryPart.Case).Select(p=>p.Percent)
                    .DefaultIfEmpty(parts[0].Percent).Min()){Parts=parts};
            }
            var way=new BrandWay("rog.audio."+type,WayTransport.Output,[0xCC,0x12,sub],Parse){Attempts=1,TimeoutMs=1200};
            return type!=Protocol.Rog?way:way with{
                Then=[0xCC,0x12,8],
                Charging=r=>r.Length>=9 && Starts(r,0xCC,0x12,8) && r[5]<=1?r[5]==1:null
            };
        }
        static readonly int[] Curve=[3517,3651,3700,3738,3763,3785,3838,3905,3954,4042,4121];
        internal static BatteryRead? StingerLevel(byte[] r){
            if(r.Length<13 || !Starts(r,0xFF,0x12,5))return null;
            if(r[9]==5)return new BatteryRead(null,true);
            if(r[9]==6)return new BatteryRead(100);
            int mv=r[11]+256*r[12];
            if(r[9]!=3 || mv is <3000 or >4400)return null;
            int hi=Array.FindIndex(Curve,v=>v>mv);
            int estimate=hi<0?100:hi==0?0:10*(hi-1)+10*(mv-Curve[hi-1])/(Curve[hi]-Curve[hi-1]);
            return new BatteryRead(estimate,Accuracy:BatteryAccuracy.Voltage);
        }
        static BrandWay Stinger(HidShape s) =>
            new BrandWay("hyperx.stinger",WayTransport.Feature,
                BrandFamilies.Frame(s.FeatureLength,0xFF,7,0,0xFD,4,12,0xF1,2,1,4,0xF0,12),StingerLevel){
                Gate=BrandFamilies.Frame(s.FeatureLength,0xFF,7,0,0xFD,4,0,0,2,0x82,3,5,0x29,15,0,0,3,0x68,16,0,0),
                Gated=r=>r.Length>=13 && r[0]==0xFF && !Starts(r,0xFF,1,0) && !Starts(r,0xFF,7,0) &&
                    !Starts(r,0xFF,0x12,5) && r[11] is 1 or 3 ? r[11]==1:null,
                GapMs=20,Attempts=1,FeatureReads=10
            };
        static BrandWay Scape(HidShape s) =>
            new BrandWay("scape.status",WayTransport.Output,[2,0xF1,0x21],
                r=>r.Length>=24 && Starts(r,2,0xF1,0x21) && r[15]<=100 &&
                    r.Skip(3).Any(b=>b!=0)?new BatteryRead(r[15],r[23]==1):null){
                Gate=s.Product==1?[2,0x11,0x21]:null,
                Gated=r=>r.Length>=24 && Starts(r,2,0x11,0x21)?r[4]==1:null,
                Attempts=1,TimeoutMs=1000
            };
        internal static BatteryRead? Alienware(byte[] r){
            if(r.Length<14 || !Starts(r,7,0xC0,10,9) || r[6]==0)return null;
            int check=0;for(int i=3;i<=12;i++)check^=r[i];
            if(check!=r[13])return null;
            if(r[5]==0)return new BatteryRead(null,Asleep:true);
            int level=r[8]==1?r[11]:r[6];
            return level<=100?new BatteryRead(level,r[7]==1):null;
        }
        static BatteryRead? Poly(IHidExchange link){
            // Start the two status channels and ask for battery information only.
            byte[] Get(bool hello,byte to){
                byte group=(byte)(hello?1:10),item=(byte)(hello?2:26);
                link.Write([7,1,1,16,(byte)(hello?7:6),to,0,0,(byte)(hello?1:2),group,item]);
                long end=Tick.Milliseconds+900;
                for(int i=0;i<24 && Tick.Milliseconds<end;i++){
                    var r=link.Read((int)Math.Max(1,end-Tick.Milliseconds));
                    if(r==null)break;
                    if(r.Length>=11 && Starts(r,7,1,1,16) && r[5]==(to==0?0:2) &&
                       r[8]==(hello?8:3) && r[9]==group && r[10]==item)return r;
                }
                return null;
            }
            link.Write([6,1]);
            Get(true,0);
            if(Get(true,0x20)==null)return new BatteryRead(null,Asleep:true);
            var reply=Get(false,0x20);
            if(reply==null || reply.Length<13 || reply[12]<2 || reply[11]>=reply[12])return null;
            return new BatteryRead(reply[11]*100/(reply[12]-1),reply.Length>13 && reply[13]!=0,BatteryAccuracy.Steps);
        }
        static IReadOnlyList<BrandWay> Ways(HidShape s){
            if(!Takes(s))return [];
            var type=Index[(s.Vendor,s.Product)].Type;
            BrandWay way=type switch{
                Protocol.Quantum=>new BrandWay("quantum.info",WayTransport.FeatureListen,
                    BrandFamilies.Frame(s.FeatureLength,0x88,0,0xDD,1,0,1,0,2,0,13,0),Quantum){Attempts=1,TimeoutMs=800},
                Protocol.Legacy=>Legacy(),
                Protocol.Stinger=>Stinger(s),
                Protocol.Rog or Protocol.Nova or Protocol.Open=>Rog(type),
                Protocol.Scape=>Scape(s),
                Protocol.Alienware=>new BrandWay("alienware.aw920h",WayTransport.OutputGetInput,[6,0xC0,10],Alienware)
                    {ReplyId=7,Attempts=3,GapMs=15,TimeoutMs=180},
                Protocol.Poly=>new BrandWay("poly.bt600",WayTransport.Converse,[6],_=>null)
                    {Converse=Poly,Attempts=1,TimeoutMs=2800},
                _=>null
            };
            return way==null?[]:[way];
        }
        public static IEnumerable<BrandFamily> Families=>[
            new BrandFamily("USB 无线耳机",Takes,Ways){
                Prefix="more-audio",Kind=s=>DeviceKind.Headphones,
                DisplayName=s=>Index.TryGetValue((s.Vendor,s.Product),out var row)?row.Label:null
            }
        ];
    }
}

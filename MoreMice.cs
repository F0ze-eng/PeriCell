// Additional product-specific read requests. Based on the published protocol
// details in qu1ncky/BatteryTray src/providers/devices/mice_brands.rs (MIT).
using System;
using System.Collections.Generic;
using BrimDeck.Core;

namespace PeriCell
{
    [BrandFamilies]
    internal static class MoreMice
    {
        internal static readonly Dictionary<int,string> Vaxee=new Dictionary<int,string>{
            [0x0005]="VAXEE 无线鼠标",[0x1001]="VAXEE 无线鼠标",[0x1002]="VAXEE 无线鼠标",
            [0x2001]="VAXEE 无线鼠标",[0x2002]="VAXEE 无线鼠标",
            [0x1003]="VAXEE XE Wireless",[0x1004]="ZYGEN NP-01S Wireless",
            [0x1005]="VAXEE AX Wireless",[0x1006]="ZYGEN NP-01 Wireless",
            [0x1007]="VAXEE XE-S Wireless",[0x1008]="VAXEE XE-S-L Wireless",
            [0x1009]="VAXEE x NINJUTSO Sora Wireless",[0x1010]="VAXEE E1 Wireless",
            [0x1011]="ZYGEN NP-01S V2 Wireless",[0x1012]="VAXEE XE V2 Wireless",
            [0x1013]="ZYGEN NP-01S Ergo Wireless",[0x1014]="ZYGEN NP-01S V3 Wireless",
            [0x1015]="ZYGEN NP-01 Ergo Wireless",
        };
        static BrandWay VaxeeWay(HidShape s){
            byte[] Get(byte what)=>BrandFamilies.Frame(s.FeatureLength,14,0xA5,what,1,1);
            bool Valid(byte[] p,int what)=>p.Length>=6 && p[0]==14 && p[1]==0xA5 && p[2]==what && p[4]==1;
            return new BrandWay("vaxee.battery",WayTransport.Feature,Get(11),
                p=>Valid(p,11) && p[5] is >=1 and <=20?new BatteryRead(p[5]*5,Accuracy:BatteryAccuracy.Steps):null){
                    GapMs=100,Attempts=2,Then=Get(16),RequireChargingReply=true,
                    Charging=p=>Valid(p,16)?p[5]!=0:null
                };
        }
        static BatteryRead? Cooler(byte[] p,int product){
            if(p.Length<13 || p[0]!=0x47 || p[1]!=0x81 || p[10] is 0 or >100)return null;
            string name=product==0x0169 || product==0x01B7 && p[2]==0x50?"Cooler Master MM712":
                product==0x0167 || product==0x01B7 && p[2]==0x70?"Cooler Master MM731":null;
            return new BatteryRead(p[10],p[11]!=0){Model=name};
        }
        static BatteryRead? Zowie(byte[] p){
            if(p.Length<4 || p[3]!=0xEC)return null;
            int voltage=p[0]+256*p[1];
            if(voltage==0)return new BatteryRead(null,Asleep:true);
            return voltage is >=3000 and <=4500 && p[2] is >=1 and <=100 ? new BatteryRead(p[2]):null;
        }
        static BatteryRead? Kone(byte[] p){
            if(p.Length<11 || p[0]!=0x90 || p[1]!=10)return null;
            if(p[2]==3)return new BatteryRead(null,Asleep:true);
            return p[2]==4 && p[5]==p[10] && p[5] is >=1 and <=100?new BatteryRead(p[5]):null;
        }
        static bool Plain(HidShape s,int length)=>s.InputLength>=length && s.OutputLength is >=4 and <=65 &&
            s.OutputIds.Contains(0) && (s.InputIds.Count==0 || s.InputIds.Contains(0));
        public static IEnumerable<BrandFamily> Families=>[
            new BrandFamily("VAXEE",s=>s.Vendor==0x3057 && Vaxee.ContainsKey(s.Product) &&
                s.UsagePage==0xFF05 && s.Usage==1 && s.FeatureLength is 64 or 65 && s.FeatureIds.Contains(14),s=>[VaxeeWay(s)]){
                Prefix="vaxee",Kind=_=>DeviceKind.Mouse,DisplayName=s=>Vaxee.TryGetValue(s.Product,out var n)?n:null
            },
            new BrandFamily("BenQ ZOWIE EC-CW",s=>s.Vendor==0x04A5 && s.Product is 0x8005 or 0x8006 &&
                s.UsagePage is 0x00FF or >=0xFF00 && s.OutputLength==65 && Plain(s,5),
                s=>[new BrandWay("zowie.level",WayTransport.Output,[0,0xA5,3],Zowie){StripZero=true,TimeoutMs=1000,Attempts=1}]){
                Prefix="zowie",Kind=_=>DeviceKind.Mouse,DisplayName=_=>"BenQ ZOWIE EC-CW"
            },
            new BrandFamily("Cooler Master",s=>s.Vendor==0x2516 && s.Product is 0x0169 or 0x0167 or 0x01B7 &&
                s.UsagePage==0xFF0A && s.Usage==1 && s.Interface==3 && Plain(s,14),
                s=>[new BrandWay("cm.mouse",WayTransport.Output,[0,0x46,0x81,0],p=>Cooler(p,s.Product)){
                    StripZero=true,TimeoutMs=600,Attempts=1}]){
                Prefix="cm",Kind=_=>DeviceKind.Mouse,DisplayName=_=>"Cooler Master MM712 / MM731"
            },
            new BrandFamily("ROCCAT Kone Pro Air",s=>s.Vendor==0x1E7D && s.Product==0x2C8E &&
                s.Interface==2 && s.UsagePage==0xFF00 && s.Usage==1 && Plain(s,12),
                s=>[new BrandWay("roccat.kone",WayTransport.Output,[0,0x90,10],Kone){StripZero=true,TimeoutMs=500,Attempts=1}]){
                Prefix="roccat",Kind=_=>DeviceKind.Mouse,DisplayName=_=>"ROCCAT Kone Pro Air"
            }
        ];
    }
}

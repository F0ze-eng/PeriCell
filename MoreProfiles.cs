using System;
using System.Linq;
using System.Collections.Generic;
using BrimDeck.Core;

namespace PeriCell
{
    // Additional product-bound reads. Format references in 第三方说明.txt.
    [BrandFamilies]
    internal static class AdditionalProfiles
    {
        internal static readonly IReadOnlyDictionary<int,string> MiceAudio=new Dictionary<int,string>{
            {0x6009,"MCHOSE V9 Turbo 底座"},{0x600A,"MCHOSE V9 Turbo+"},{0x600D,"MCHOSE V9 Turbo"},
            {0x6011,"MCHOSE V9 Pro 2"},{0x6013,"MCHOSE R9"},{0x6045,"MCHOSE X9"},
            {0x6003,"MCHOSE K20 Pro"},{0x60C4,"MCHOSE K20"},{0x60C6,"MCHOSE K20 GT"}
        };

        internal static BatteryRead? McResponse(byte[] d)
        {
            if(d.Length<11 || d[0]!=0x55 || d[1]!=0xAA || d[2]!=1 || d[3]>1 || d[5]!=0)return null;
            if(!((d[6]==1 && d[7]==0x0B) || (d[6]==4 && d[7]==0x22)))return null;
            int length=d[4];if(length<3 || length+7>=d.Length)return null;
            byte xor=0;
            if(d[3]==1) for(int i=3;i<7+length;i++)xor^=d[i];
            if(xor!=d[7+length])return null;
            if(d[8]==0)return new BatteryRead(null,Asleep:true);
            int level=d[9]&127;
            return level<=100? new BatteryRead(level,(d[9]&128)!=0):null;
        }
        static IReadOnlyList<BrandWay> McWays(HidShape s)
        {
            var status=new BrandWay("mchose.receiver-status",WayTransport.Output,Dongles.MchoseStatusRequest(),
               Dongles.MchoseStatusHeadsets.Contains(s.Product)?Dongles.MchoseHeadsetStatus:Dongles.MchoseStatus) {
                TimeoutMs=650,Attempts=1,Undeclared=true};
            var mc=new BrandWay("mchose.mc-battery",WayTransport.Output,Dongles.MchoseAudioRequest(),McResponse){
                TimeoutMs=800,Attempts=1,Undeclared=true};
            if(Dongles.MchoseStatusHeadsets.Contains(s.Product))return [status];
            return s.Product==0x6011?[mc]:[mc,status];
        }
        static BatteryRead? Omnisound(byte[] r)
        {
            if(r.Length<3 || r[0]!=0x55 || r[1]!=0x65 || r[2]<1 || r[2]>100)return null;
            if(r[2]==1 && r.Skip(3).All(b=>b==0))return null;
            return new BatteryRead(r[2]);
        }
        static UsbAudioCodec.Kind? Audio(HidShape s) => (s.Vendor,s.Product) switch {
            (0x03F0,0x1743 or 0x1765)=>UsbAudioCodec.Kind.CloudAlpha,
            (0x03F0,0x0D93)=>UsbAudioCodec.Kind.CloudII,
            (0x03F0,0x069F)=>UsbAudioCodec.Kind.CloudIII,
            (0x0951,0x16EA or 0x16EB)=>UsbAudioCodec.Kind.CloudIIKingston,
            (0x0951,0x1749) or (0x03F0,0x0E90)=>UsbAudioCodec.Kind.CloudFlight,
            _=>UsbAudioCodec.Find(s.Vendor,s.Product)
        };
        static string AudioName(HidShape s) => (s.Vendor,s.Product) switch {
            (0x03F0,0x0D93)=>"HyperX Cloud Stinger 2 Wireless",
            (0x03F0,0x069F or 0x0795 or 0x0995)=>"HyperX Cloud II Core Wireless",
            (0x0951,0x16EA or 0x16EB)=>"HyperX Cloud Flight S",
            _=>UsbAudioCodec.Name(Audio(s).Value)
        };
        static IReadOnlyList<BrandWay> AudioWays(HidShape s)
        {
            var k=Audio(s).Value;
            var request=UsbAudioCodec.Request(k);
            BatteryRead? Parse(byte[] r) {
                if(r.Length>=request.Length && r.Take(request.Length).SequenceEqual(request) && r.Skip(request.Length).All(b=>b==0))return null;
                return UsbAudioCodec.Battery(k,r);
            }
            var way=new BrandWay("usb-audio."+k,WayTransport.Output,request,Parse){
                Gate=UsbAudioCodec.ConnectionRequest(k),Gated=r=>UsbAudioCodec.Connected(k,r),
                Then=UsbAudioCodec.ChargingRequest(k),Charging=r=>UsbAudioCodec.Charging(k,r),
                Attempts=1, TimeoutMs=UsbAudioCodec.Wait(k)
            };
            var candidates=new List<BrandWay>{way};
            if(UsbAudioCodec.FeatureFallback(k) && s.FeatureIds.Contains(request[0]) && s.FeatureLength>=request.Length)
                candidates.Add(way with{Name=way.Name+".feature",Transport=WayTransport.Feature,GapMs=80});
            return candidates;
        }
        static BatteryRead? Ajazz(byte[] r,bool cable)
        {
            var info=Dongles.AjazzParseInfo(r);
            if(info.HasValue) {
                var raw=Dongles.AjazzBattery(info.Value,cable);
                if(raw.HasValue)return raw.Value with{Model=Dongles.AjazzModel(info.Value.DeviceId)};
            }
            var status=Dongles.AjazzParseStatus(r);
            return status.HasValue ? new BatteryRead(status.Value.Percent,status.Value.Charging,Asleep:!status.Value.Online):null;
        }

        public static IEnumerable<BrandFamily> Families => [
            new BrandFamily("MCHOSE 耳机",s=>s.Vendor==0x3837 && MiceAudio.ContainsKey(s.Product)
                && s.UsagePage>=0xFF00 && s.InputLength>=4 && s.OutputLength>=64
                && (s.Product!=0x6011 || (s.UsagePage==0xFF07 && s.Usage==0x0222) || s.Name.IndexOf("V9",StringComparison.OrdinalIgnoreCase)>=0),McWays)
                {Kind=s=>s.Product is 0x6003 or 0x60C4 or 0x60C6 ?DeviceKind.Speaker:DeviceKind.Headphones, DisplayName=s=>MiceAudio[s.Product]},
            new BrandFamily("VGN OMNISOUND",s=>s.Vendor==0x372E && s.Product==0x10BB && s.UsagePage==12 && s.Usage==1 && s.OutputLength>=64 && s.InputLength>=3,
                s=>[new BrandWay("vgn.omnisound",WayTransport.Output,Dongles.MchoseStatusRequest(),Omnisound){TimeoutMs=720}])
                {Kind=_=>DeviceKind.Headphones,DisplayName=_=>"VGN OMNISOUND"},
            new BrandFamily("HyperX / SteelSeries",s=>Audio(s) is UsbAudioCodec.Kind k && UsbAudioCodec.Reads(k,s.Interface,s.UsagePage,s.Usage) &&
                (s.Product!=0x0D93 || s.Usage==0x0303) && s.InputLength>=3,AudioWays)
                {Kind=_=>DeviceKind.Headphones,DisplayName=AudioName},
            new BrandFamily("MCHOSE 键盘",s=>s.Vendor==0x3837 && Dongles.MchoseConfigProducts.Contains(s.Product) && s.UsagePage==1 &&
                s.Usage==0 && s.InputLength>=42 && s.OutputLength>=65,
                s=>[new BrandWay("mchose.keyboard-config",WayTransport.Output,Dongles.MchoseConfigRequest(),Dongles.MchoseConfig){StripZero=true,TimeoutMs=520,Attempts=1,MinIntervalMs=60000}])
                { Kind=_=>DeviceKind.Keyboard },
            new BrandFamily("MCHOSE G98",s=>s.Vendor==0x3837 && Dongles.MchoseQhwProducts.Contains(s.Product) && s.UsagePage==0xFF80 && s.Usage==1 &&
                s.Name.IndexOf("CH585",StringComparison.OrdinalIgnoreCase)<0 && s.OutputLength>=9 && s.InputLength>=11,
                s=>[new BrandWay("mchose.qhw",WayTransport.Output,Dongles.MchoseQhwRequest(1),r=>Dongles.MchoseQhw(r,1)) {TimeoutMs=520,MinIntervalMs=300000}])
                {Kind=_=>DeviceKind.Keyboard},
            new BrandFamily("MCHOSE BY 键盘",s=>((s.Vendor==0x3837 && s.Product==0x201B) || (s.Vendor==0x41E4 && s.Product is 0x2001 or 0x2004)) &&
                s.UsagePage==0xFF02 && s.InputLength>=20 && s.OutputLength>=20,
                s=>[new BrandWay("mchose.by",WayTransport.Output,Dongles.MchoseKeyboardRequest(),r=>Dongles.MchoseKeyboardBattery(r,true)){MinIntervalMs=300000}])
                {Kind=_=>DeviceKind.Keyboard},
            new BrandFamily("ATK / VGN 键盘",s=>s.Vendor==0x373B && Dongles.AtkKeyboard(s.Product)!=null && s.UsagePage==0xFF1C && s.Usage==0x92 &&
                s.InputLength>=10 && s.OutputLength>=64,
                s=>[new BrandWay("atk.evision",WayTransport.Output,Dongles.VgnRequest(),s.Product==0x1012?Dongles.EvisionKeyboardBattery:Dongles.AtkKeyboardBattery){
                    Attempts=1,TimeoutMs=1350,MinIntervalMs=35*60000}]){Kind=_=>DeviceKind.Keyboard,DisplayName=s=>Dongles.AtkKeyboard(s.Product)},
            new BrandFamily("AJAZZ AJ179 / 英菲克 IN9",s=>Dongles.IsAjazz(s.Vendor,s.Product) &&
                Dongles.AjazzCollection(s.Interface,s.UsagePage,s.Usage,s.InputLength,s.OutputLength) && s.InputLength>=33 && s.OutputLength==33,
                s=>[new BrandWay("ajazz.aj179",WayTransport.Output,Dongles.AjazzInfoRequest(),r=>Ajazz(r,Dongles.IsAjazzWired(s.Product))){TimeoutMs=640}])
                {Kind=_=>DeviceKind.Mouse}
        ];
    }
}

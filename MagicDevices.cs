// Apple HID input report 90. Model IDs and report format adapted from
// BrimDeck.Core/Brands/AppleMagic.cs (Apache-2.0) and BatteryTray's
// providers/apple_keyboard.rs (MIT). No input stream is opened.
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using BrimDeck.Core;
namespace PeriCell
{
    internal sealed partial class HidTransport
    {
        internal static int DeclaredInputSize(string path,byte report){
            using(var handle=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)){
                if(handle.IsInvalid || !HidD_GetPreparsedData(handle,out var data))return 0;
                try{
                    ushort[] caps=new ushort[32];
                    if(HidP_GetCaps(data,caps)!=0x110000 || caps[2] is <3 or >1024)return 0;
                    return Ids(data,0,caps).Contains(report)?caps[2]:0;
                }finally{HidD_FreePreparsedData(data);}
            }
        }
    }
    internal static class MagicDevices
    {
        internal static readonly Dictionary<int,string> Models=new Dictionary<int,string>{
            [0x0265]="Magic Trackpad",[0x0324]="Magic Trackpad",
            [0x0269]="Magic Mouse",[0x0323]="Magic Mouse",
            [0x0267]="Magic Keyboard",[0x026C]="Magic Keyboard 数字键盘版",
            [0x029C]="Magic Keyboard",[0x029A]="Magic Keyboard Touch ID",
            [0x029F]="Magic Keyboard Touch ID 数字键盘版",[0x0320]="Magic Keyboard",
            [0x0321]="Magic Keyboard Touch ID",[0x0322]="Magic Keyboard Touch ID 数字键盘版"
        };
        static readonly Regex DeviceId=new Regex(@"^\\\\\?\\hid#(?:vid_(?<vendor>05ac|004c)&pid_|[^#]*_vid&000[12](?<vendor>05ac|004c)_pid&)(?<pid>[a-f0-9]{4})(?=[&#_])",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal static bool Identify(string path,out string code,out string name,out bool wireless){
            name=code=null;wireless=false;
            var m=DeviceId.Match(path);
            if(!m.Success || !Models.TryGetValue(Convert.ToInt32(m.Groups["pid"].Value,16),out name))return false;
            string vid=m.Groups["vendor"].Value.ToUpperInvariant();
            code=vid+":"+m.Groups["pid"].Value.ToUpperInvariant();
            wireless=vid=="004C" || path.IndexOf("_vid&",StringComparison.OrdinalIgnoreCase)>=0;
            return true;
        }
        internal static BatteryRead? Decode(byte[] r){
            if(r.Length<3 || r[0]!=0x90 || r[2] is 0 or >100)return null;
            return new BatteryRead(r[2],(r[1]&2)!=0 && r[2]<100);
        }
        internal static void Scan(ScanResult result){
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string path in HidTransport.Paths()){
                if(!Identify(path,out var code,out var name,out var wireless))continue;
                int length=HidTransport.DeclaredInputSize(path,0x90);
                if(length==0)continue;
                string group=HidTransport.Group(path),btId="bt-"+group;
                if(seen.Contains(group) || result.Items.Any(d=>d.Id==btId))continue;
                using(var device=new HidTransport(path,0)){
                    if(!device.IsOpen)continue;
                    var report=new byte[length];report[0]=0x90;
                    if(!device.InputReport(report,350) || Decode(report) is not BatteryRead battery)continue;
                    seen.Add(group);
                    string kind=name.StartsWith("Magic Keyboard")?"keyboard":"mouse";
                    result.Add(wireless?btId:"magic-"+HidTransport.ShortKey(group),"Apple "+name,battery.Percent.Value,
                        battery.Charging,wireless?"蓝牙 HID":"USB HID",kind);
                    if(!wireless){ExtendedScan.Track(result,code);result.ReportedUsb.Add(code);}
                }
            }
        }
    }
}

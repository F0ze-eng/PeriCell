using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace PeriCell
{
    // USB-IF Generic Device Controls / Battery Strength (06:20).
    // Only fetch a Feature report which explicitly advertises that usage.
    // No requests to the device's key or pointer input stream.
    internal sealed partial class HidTransport
    {
        [StructLayout(LayoutKind.Explicit,Size=72)]
        struct ValueInfo
        {
            [FieldOffset(0)] public ushort Page;
            [FieldOffset(2)] public byte Id;
            [FieldOffset(6)] public ushort Collection;
            [FieldOffset(15)] public byte Absolute;
            [FieldOffset(18)] public ushort Bits;
            [FieldOffset(20)] public ushort Count;
            [FieldOffset(40)] public int Min;
            [FieldOffset(44)] public int Max;
        }
        [DllImport("hid.dll")]
        static extern int HidP_GetSpecificValueCaps(int type,ushort page,ushort collection,ushort usage,
            [Out] ValueInfo[] fields,ref ushort count,IntPtr data);
        [DllImport("hid.dll")]
        static extern int HidP_GetUsageValue(int type,ushort page,ushort collection,ushort usage,
            out uint value,IntPtr data,byte[] report,uint bytes);

        internal static int ToPercent(uint raw, int minimum,int maximum)
        {
            if(minimum<0 || maximum<=minimum || maximum>65535 || raw<minimum || raw>maximum) return -1;
            return (int)Math.Round(100.0*(raw-minimum)/(maximum-minimum));
        }

        static int StandardFeature(string path,ushort size, out bool estimate)
        {
            estimate=false;
            using(var handle=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero))
            {
                IntPtr data;
                if(handle.IsInvalid || !HidD_GetPreparsedData(handle,out data)) return -1;
                try
                {
                    ushort n=8;
                    var fields=new ValueInfo[n];
                    if(HidP_GetSpecificValueCaps(2,6,0,0x20,fields,ref n,data)!=0x110000 || n!=1) return -1;
                    ValueInfo f=fields[0];
                    if(f.Page!=6 || f.Absolute==0 || f.Count!=1 || f.Bits<2 || f.Bits>16 || f.Min<0 || f.Max<=f.Min) return -1;
                    byte[] report=new byte[size]; report[0]=f.Id;
                    using(var h=new HidTransport(path,0))
                        if(!h.GetFeature(report,280) || report[0]!=f.Id) return -1;
                    uint raw;
                    if(HidP_GetUsageValue(2,6,f.Collection,0x20,out raw,data,report,size)!=0x110000) return -1;
                    estimate=f.Max-f.Min<100;
                    return ToPercent(raw,f.Min,f.Max);
                }
                finally {HidD_FreePreparsedData(data);}
            }
        }

        public static void StandardBattery(ScanResult result)
        {
            foreach(string path in Paths())
            {
                string id=HardwareId(path);
                if(id.Length==0) continue;
                var c=Caps(path);
                if(c!=null && c[1]==1 && (c[0]==2 || c[0]==6) &&
                    Regex.IsMatch(id,@"^vid_[a-f0-9]{4}&pid_[a-f0-9]{4}$",RegexOptions.IgnoreCase))
                {
                    string code=(id.Substring(4,4)+":"+id.Substring(13,4)).ToUpperInvariant();
                    // A virtual G HUB keyboard isn't a physical receiver.
                    if(code!="046D:C232" && !result.Hardware.Contains(code)) result.Hardware.Add(code);
                }
                if(matched!=null && matched.Contains(id)) continue;
                if(c==null || c[4]<2 || c[4]>1025 || c[30]==0 || c[1]==0x84 || c[1]==0x85) continue;
                bool estimate;
                int value=StandardFeature(path,c[4],out estimate);
                if(value<0) continue;
                string name=Product(path);
                if(String.IsNullOrWhiteSpace(name)) name="HID 设备 "+id.Substring(13);
                if(result.Items.Any(d=>String.Equals(d.Name,name,StringComparison.OrdinalIgnoreCase))) continue;
                string kind="other";
                if((c[1]==1 && c[0]==6) || Regex.IsMatch(name,"keyboard|键盘",RegexOptions.IgnoreCase)) kind="keyboard";
                else if((c[1]==1 && c[0]==2) || Regex.IsMatch(name,"mouse|鼠标",RegexOptions.IgnoreCase)) kind="mouse";
                else if(c[1]==1 && (c[0]==4 || c[0]==5)) kind="gamepad";
                else if(Regex.IsMatch(name,"headset|耳机",RegexOptions.IgnoreCase)) kind="headset";
                result.Add("standard-"+id.ToLowerInvariant(),name,value,null,"标准 HID"+(estimate?" · 档位估算":""),kind);
            }
        }
    }
}

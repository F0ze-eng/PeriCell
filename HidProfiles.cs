using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using BrimDeck.Core;
using Microsoft.Win32.SafeHandles;

namespace PeriCell
{
    internal sealed partial class HidTransport
    {
        [DllImport("hid.dll")] static extern int HidP_GetButtonCaps(int reportType, [Out] byte[] caps, ref ushort count, IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int reportType, [Out] byte[] caps, ref ushort count, IntPtr data);
        [DllImport("hid.dll")] [return:MarshalAs(UnmanagedType.U1)] static extern bool HidD_FlushQueue(SafeFileHandle file);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node,string path,uint flags);
        [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid format; public int number; }
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint node,ref PropertyKey key,out uint type,out Guid value,ref int length,uint flags);

        public static bool AlreadyHandled(string path) => matched!=null && matched.Contains(HardwareId(path));
        internal static void Handled(string path) {matched?.Add(HardwareId(path));}
        public static string Group(string path)
        {
            int end=path.LastIndexOf("#{",StringComparison.Ordinal);
            if(path.StartsWith(@"\\?\",StringComparison.Ordinal) && end>4) {
                string instance=path.Substring(4,end-4).Replace('#','\\');
                if(CM_Locate_DevNodeW(out uint node,instance,0)==0) {
                    var k=new PropertyKey {format=new Guid("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C"),number=2};
                    int length=16;
                    if(CM_Get_DevNode_PropertyW(node,ref k,out uint type,out Guid g,ref length,0)==0 && type==13 && length==16 && g!=Guid.Empty) return g.ToString("N");
                }
            }
            return Regex.Replace(path,@"&col[0-9a-f]{2}","",RegexOptions.IgnoreCase);
        }
        public static string ShortKey(string identity)
        {
            uint hash=2166136261u;
            foreach(char c in identity.ToUpperInvariant())hash=unchecked((hash^c)*16777619u);
            return hash.ToString("X8");
        }

        // Read report IDs directly from the HID descriptor. Both structures are
        // 72 bytes; the third byte is ReportID. This never reads key presses.
        static HashSet<byte> Ids(IntPtr data,int type,ushort[] caps)
        {
            var ids=new HashSet<byte>();
            for(int k=0;k<2;k++){
                ushort count=caps[23+type*3+k];
                if(count==0 || count>2048)continue;
                var fields=new byte[72*count];
                int status=k==0?HidP_GetButtonCaps(type,fields,ref count,data):HidP_GetValueCaps(type,fields,ref count,data);
                if(status==0x110000 && count*72<=fields.Length)
                    for(int i=0;i<count;i++)ids.Add(fields[i*72+2]);
            }
            return ids;
        }

        internal static HidShape? Inspect(string path)
        {
            var m=Regex.Match(path,@"#vid_([a-f0-9]{4})&pid_([a-f0-9]{4})(?:&mi_([0-9a-f]{2}))?",RegexOptions.IgnoreCase);
            if(!m.Success)return null;
            int vid=Convert.ToInt32(m.Groups[1].Value,16),pid=Convert.ToInt32(m.Groups[2].Value,16);
            int iface=m.Groups[3].Success?Convert.ToInt32(m.Groups[3].Value,16):-1;
            using(var file=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)) {
                if(file.IsInvalid || !HidD_GetPreparsedData(file,out IntPtr data))return null;
                try {
                    var c=new ushort[32];
                    if(HidP_GetCaps(data,c)!=0x110000 || c[2]>4096 || c[3]>4096 || c[4]>4096)return null;
                    if(c[1]==1 && (c[0]==2 || c[0]==6))return null;
                    string name=Product(path);
                    return new HidShape(vid,pid,c[1],c[0],iface,c[2],c[3],c[4],Ids(data,1,c),Ids(data,2,c),name) {InputIds=Ids(data,0,c)};
                } finally { HidD_FreePreparsedData(data); }
            }
        }
        internal bool InputReport(byte[] bytes,int timeout) => Transfer(bytes,0xB01A2,timeout);
        internal void FlushInput(){if(IsOpen)HidD_FlushQueue(file);}
    }

    // Separating framing from transport lets tests exercise the exact I/O flow
    // without opening HID devices.
    internal interface IProfileIo : IHidExchange,IDisposable
    {
        void Flush();
        byte[] Feature(byte id,int length);
        void Set(byte[] bytes);
        byte[] Fetch(byte id);
    }
    internal sealed class ProfilePort:IProfileIo
    {
        readonly HidShape shape;
        readonly HidTransport io;
        readonly bool stripZero;
        long deadline;
        internal void AllowRestore() { deadline=Tick.Milliseconds+800; }
        public string Key {get;}
        public ProfilePort(string path,HidShape shape,BrandWay way)
        {
            this.shape=shape;
            stripZero=way.StripZero;
            Key=path;
            deadline=Tick.Milliseconds+Math.Max(3000,Math.Min(8500,way.TimeoutMs*Math.Max(1,way.Attempts)+2000));
            uint access=way.Transport==WayTransport.Listen?0x80000000:
                way.Transport==WayTransport.Feature || way.Transport==WayTransport.FeatureGet?0u:0xC0000000;
            io=new HidTransport(path,access);
            if(!io.IsOpen){io.Dispose();throw new IOException("接口正忙");}
        }
        int Limit(int ms)
        {
            int remain=(int)(deadline-Tick.Milliseconds);
            if(remain<=0)throw new TimeoutException();
            return Math.Min(ms,remain);
        }
        public void Flush() => io.FlushInput();
        public void Write(byte[] frame)
        {
            if(frame==null || frame.Length==0 || frame.Length>shape.OutputLength || shape.OutputLength>4096)throw new IOException();
            if(!shape.OutputIds.Contains(frame[0]) && !shape.Unlisted(frame[0]))throw new IOException();
            byte[] output=new byte[shape.OutputLength];
            Buffer.BlockCopy(frame,0,output,0,frame.Length);
            if(!io.Write(output,Limit(480))) throw new IOException();
        }
        public byte[] Read(int ms)
        {
            if(shape.InputLength<1 || ms<=0) return null;
            byte[] data=new byte[shape.InputLength];
            if(!io.Read(data,Limit(ms)))return null;
            return stripZero && data[0]==0 ? data.Skip(1).ToArray():data;
        }
        public void Set(byte[] frame)
        {
            if(frame.Length==0 || frame.Length>shape.FeatureLength ||
               (!shape.FeatureIds.Contains(frame[0]) && !(frame[0]==0 && shape.FeatureIds.Count==0)))throw new IOException();
            if(!io.SetFeature(frame,Limit(480)))throw new IOException();
        }
        public byte[] Feature(byte id,int length)
        {
            if(length<1 || length>shape.FeatureLength)return null;
            var bytes=new byte[length]; bytes[0]=id;
            return io.GetFeature(bytes,Limit(480)) && bytes[0]==id? bytes:null;
        }
        public byte[] Fetch(byte id)
        {
            if(shape.InputLength<1)return null;
            var bytes=new byte[shape.InputLength];bytes[0]=id;
            return io.InputReport(bytes,Limit(320)) && bytes[0]==id ? bytes:null;
        }
        public void Dispose() => io.Dispose();
    }

    internal static class ProfileReader
    {
        internal static BatteryRead? Exchange(IProfileIo port,HidShape shape,BrandWay way)
        {
            if(!shape.Declares(way))return null;
            bool feature=way.Transport==WayTransport.Feature || way.Transport==WayTransport.FeatureListen || way.Transport==WayTransport.FeatureGet;
            void Send(byte[] f) { if(feature)port.Set(f); else port.Write(f); }
            T? Request<T>(byte[] frame,Func<byte[],T?> parse) where T:struct
            {
                if(way.Step==WayStep.SetThenGet || way.Step==WayStep.Get){
                    if(way.Step==WayStep.SetThenGet)Send(frame);
                    int limit=Math.Min(10,Math.Max(1,way.FeatureReads));
                    for(int attempt=0;attempt<limit;attempt++){
                        if(way.Step==WayStep.SetThenGet || attempt>0)Thread.Sleep(way.GapMs);
                        var payload=port.Feature(frame[0],way.GetLength(frame,shape.FeatureLength));
                        if(payload==null)return null;
                        var parsed=parse(payload);
                        if(parsed.HasValue)return parsed;
                    }
                    return null;
                }
                if(way.Step==WayStep.WriteThenFetch)
                    return GetInputExchange.Run(()=>port.Fetch(way.ReplyId),()=>Send(frame),parse,way.TimeoutMs,way.GapMs,Thread.Sleep,()=>Tick.Milliseconds);
                if(way.Step!=WayStep.Listen){port.Flush(); Send(frame);}
                long until=Tick.Milliseconds+way.TimeoutMs;
                while(Tick.Milliseconds<until){
                    var bytes=port.Read((int)(until-Tick.Milliseconds));
                    if(bytes==null)break;
                    var value=parse(bytes);
                    if(value.HasValue)return value;
                }
                return null;
            }
            try{
                foreach(var packet in way.Before){Send(packet);Thread.Sleep(way.GapMs);}
                if(way.Transport==WayTransport.Converse){port.Flush();return way.Converse?.Invoke(port);}
                if(way.Gate!=null && way.Gated!=null){
                    var link=Request(way.Gate,way.Gated);
                    if(!link.HasValue)return null;
                    if(!link.Value)return new BatteryRead(null,Asleep:true);
                }
                BatteryRead? sample=null;
                for(int n=0;n<Math.Min(Math.Max(1,way.Attempts),4) && sample==null;n++){
                    if(n>0)Thread.Sleep(way.GapMs);
                    try {sample=Request(way.Request,way.Parse);}
                    catch(IOException) when(way.RetryRefused && n+1<way.Attempts){}
                }
                if(!sample.HasValue || !sample.Value.Percent.HasValue || way.Step==WayStep.Listen)return sample;
                var valid=sample.Value;
                if(way.Then!=null && way.Charging!=null)
                    try {
                        var sign=Request(way.Then,way.Charging);
                        if(way.RequireChargingReply && !sign.HasValue)return null;
                        valid=BrandWay.WithCharging(valid,sign);
                    }
                    catch(Exception e) when(e is IOException || e is TimeoutException){if(way.RequireChargingReply)return null;}
                if(way.Identify!=null && way.Identity!=null)
                    try {
                        string label=null;
                        Request<bool>(way.Identify,r=>{label=way.Identity(r);return label==null?(bool?)null:true;});
                        if(!String.IsNullOrWhiteSpace(label))valid=valid with{Model=label};
                    } catch(Exception e) when(e is IOException || e is TimeoutException){}
                return valid;
            } finally {
                if(way.After.Count>0 && port is ProfilePort native)native.AllowRestore();
                foreach(var packet in way.After)try{Send(packet);}catch(Exception e)when(e is IOException || e is TimeoutException){}
            }
        }
    }
}

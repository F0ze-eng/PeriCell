// Optional read-only HID++ 1.x path for Unifying. Register formats follow
// BatteryTray src/providers/logitech.rs (MIT). Slot metadata fields follow
// Logitech HID++ short and long replies as documented by Solaar.
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using BrimDeck.Core;
namespace PeriCell
{
    internal static class LogitechLegacy
    {
        internal static bool ShortPort(HidShape s)=>s.Vendor==0x046D && s.Product is 0xC52B or 0xC532 &&
            s.UsagePage==0xFF00 && s.Usage==1 && s.InputLength==7 && s.OutputLength==7 &&
            s.InputIds.Contains(16) && s.OutputIds.Contains(16);
        internal static bool LegacyReply(byte[] p,int slot,byte tag)=>
            slot is >=1 and <=6 && p is {Length:7} && p[0]==16 && p[1]==slot && p[2]==0x8F &&
            p[3]==0 && p[4]==tag && p[5]==1;
        internal static BatteryRead? Decode(byte[] p,int slot,int register){
            if(p==null || p.Length!=7 || slot is <1 or >6 || p[0]!=16 || p[1]!=slot ||
                p[2]!=0x81 || p[3]!=register)return null;
            if(register==13)return p[4] is >=1 and <=100?new BatteryRead(p[4],(p[6]&0xF0)==0x50):null;
            if(register!=7)return null;
            int level=p[4] switch {7=>90,5=>50,3=>20,1=>5,_=>-1};
            return level>=0?new BatteryRead(level,(p[5]&0x21)==0x21,BatteryAccuracy.Steps):null;
        }
        static bool Info(byte[] p,int slot,int section)=>slot is >=1 and <=6 && p is {Length:20} &&
            p[0]==17 && p[1]==255 && p[2]==0x83 && p[3]==0xB5 && p[4]==section+slot-1;
        internal static string Category(byte[] p,int slot) => !Info(p,slot,0x20)?null:(p[11]&15) switch {
            1 or 3=>"keyboard",2 or 8 or 9=>"mouse",_=>null
        };
        internal static string Name(byte[] p,int slot){
            if(!Info(p,slot,0x40) || p[5] is 0 or >14)return null;
            for(int i=6;i<6+p[5];i++)if(p[i]<32 || p[i]>126)return null;
            string text=Encoding.ASCII.GetString(p,6,p[5]).Trim();
            return text.Length==0?null:text;
        }
        // The receiver only needs a seven-byte query for both register sizes.
        // Do not use slot 0 or broadcast an unqualified device request.
        internal static bool ReadSlot(int slot,Func<byte[],bool,byte[]> ask,out BatteryRead battery,out string name,out string kind){
            battery=default;name=kind=null;
            if(slot is <1 or >6)return false;
            byte tag=(byte)(0x19+slot);
            var ping=ask([16,(byte)slot,0,tag,0,0,(byte)(0x61+slot)],false);
            if(!LegacyReply(ping,slot,tag))return false;
            foreach(byte reg in new byte[]{13,7}){
                var reply=Decode(ask([16,(byte)slot,0x81,reg,0,0,0],false),slot,reg);
                if(!reply.HasValue)continue;
                battery=reply.Value;
                byte[] Metadata(int section)=>ask([16,255,0x83,0xB5,(byte)(section+slot-1),0,0],true);
                kind=Category(Metadata(0x20),slot);
                name=Name(Metadata(0x40),slot);
                return true;
            }
            return false;
        }
        internal static bool Fallback(ScanResult result,string longPath,HidTransport primary,
            string pid,string prefix,List<int> missing)
        {
            if(missing.Count==0 || pid is not ("C52B" or "C532"))return false;
            var group=HidTransport.Group(longPath);
            string match=HidTransport.Paths().FirstOrDefault(path=>path.IndexOf("vid_046d&pid_"+pid,StringComparison.OrdinalIgnoreCase)>=0 &&
                HidTransport.Inspect(path) is HidShape shape && ShortPort(shape) &&
                String.Equals(group,HidTransport.Group(path),StringComparison.OrdinalIgnoreCase));
            if(match==null)return false;
            using(var port=new HidTransport(match)){
                if(!port.IsOpen)return false;
                bool found=false;
                long until=Tick.Milliseconds+2200;
                byte[] Exchange(byte[] request,bool large){
                    if(Tick.Milliseconds>=until)return null;
                    var reader=large?primary:port;
                    reader.FlushInput();
                    if(!port.Write(request,150))return null;
                    long end=Math.Min(until,Tick.Milliseconds+220);
                    for(int i=0;i<16 && Tick.Milliseconds<end;i++){
                        byte[] p=new byte[large?20:7];
                        if(!reader.Read(p,(int)Math.Max(1,end-Tick.Milliseconds)))break;
                        if(p[0]!=(large?17:16) || p[1]!=request[1])continue;
                        if(p[2]==0x8F && p[3]==request[2] && p[4]==request[3])return p;
                        if(p[2]==request[2] && p[3]==request[3] && (!large || p[4]==request[4]))return p;
                    }
                    return null;
                }
                foreach(int slot in missing){
                    if(!ReadSlot(slot,Exchange,out var reading,out var model,out var kind))continue;
                    string name=model==null?"罗技 Unifying · "+slot:"罗技 "+model;
                    found|=ExtendedScan.Store(result,prefix+slot,name,kind??"other","罗技 HID++ 1.0",reading);
                }
                return found;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
namespace PeriCell
{
    internal class HidTransport : IDisposable
    {
        private static Dictionary<string, ushort[]> caps = new Dictionary<string,ushort[]>();
        public static int opens;
        private static void Attach(string pid, int mi, ushort page = 0, ushort size = 65, ushort usage = 1)
        {
            string path = @"\\?\hid#vid_" + (pid.StartsWith("18")||pid.StartsWith("17") ? "1038":"1b1c") +
              "&pid_" + pid + (mi>=0 ? "&mi_0" + mi : "") + "#7&22a4&1&000" + caps.Count + "#{Guid}";
            if (page == 0) page=(ushort)(path.Contains("vid_1038")?0xffc0:0xff42);
            caps[path]=new ushort[]{usage,page,size,size,0};
        }
        public static string[] Paths()
        {
            Attach("1838",3); Attach("1842",3); Attach("1890",3); Attach("172b",-1); Attach("1830",3);
            Attach("183a",3); Attach("1892",3); Attach("185c",3); Attach("1872",3);
            Attach("1ba6",1); Attach("2b10",1,0xff42,1025); Attach("1b94",1); Attach("2b00",1);
            Attach("1b4c",1); Attach("1bb5",1); Attach("1bf2",1);
            // Unknown devices, wrong endpoints, and the Sabre v2 Pro CompX protocol.
            Attach("2b2a",1); Attach("1eee",1); Attach("1ba6",2); Attach("2b10",1,0xff42,64);
            Attach("1b94",1,0xff42,65,2); Attach("1b4c",1,0xff43); Attach("1bfb",1);
            Attach("1838",3,1); Attach("1838",2); Attach("172b",1); Attach("1872",3,0xffc0,2);
            return caps.Keys.ToArray();
        }
        public static ushort[] Caps(string path){return caps[path];}
        public bool IsOpen {get{return true;}}
        string pid; int size; byte slot; byte prop; int reads; int writes;
        public HidTransport(string path)
        {
            opens++;
            pid=path.Substring(path.IndexOf("pid_")+4,4);size=caps[path][2];
            if(opens>16)throw new Exception("invalid open "+path);
        }
        public void Dispose(){}
        public bool Write(byte[] b,int ms)
        {
            if(b[0]!=0 || b.Length!=size || ms<=0 || ms>300) throw new Exception();
            reads=0; writes++;
            if(pid.StartsWith("18")||pid.StartsWith("17")){
                if (pid=="172b"||pid=="1830"||pid=="1872"){
                    if(b[1]!=0xaa || b[2]!=1 || b.Skip(3).Any(v=>v!=0))throw new Exception("bad Rival request");
                }else{
                    if (b[1]!=(pid=="1842"||pid=="1892"||pid=="183a" ? 0x92:0xd2) || b.Skip(2).Any(v=>v!=0))throw new Exception("bad Aerox request");
                }
                return true;
            }
            slot=(byte)(b[1]-8);prop=b[3];
            if (b[2]!=2 || slot>7 || (prop!=0x0f && prop!=0x10 && prop!=0x12 && prop!=0x36) || b.Skip(4).Any(v=>v!=0)) throw new Exception("bad Bragi request");
            return true;
        }
        public bool Read(byte[] b,int ms)
        {
            if (ms<=0 || ms>350 || b.Length!=size)throw new Exception();
            Array.Clear(b,0,b.Length);
            ++reads;
            switch(pid){
                case "1838": if(reads<10){ b[1]=0x61; return true; } b[1]=0xd2;b[2]=0x95;return true;
                case "1842": b[1]=0x12;b[2]=0x0b;return true;
                case "1890": b[1]=0xd2;b[3]=0x36;return true;
                case "172b": b[1]=72;b[3]=1;return true;
                case "1830": b[1]=35;return true;
                case "183a": b[1]=0x40;b[2]=0xff;return true;
                case "1892": b[1]=0x92;b[3]=0xff;return true;
                case "185c": b[1]=0xd2;b[2]=0x00;return true;
                case "1872": b[1]=(byte)(writes==1?44:20);return true;
                case "1ba6": if (slot==0) return Bragi(b,6);
                  if (slot==1)return Bragi(b,prop==0x12?0x1b7e:prop==0x10?2:writes==5?0x1b7e:940);
                  if(slot==2)return Bragi(b,prop==0x12?0x1b6e:prop==0x10?1:873);
                  throw new Exception("unexpected slot");
                case "2b10": return Bragi(b,prop==0x10?3:1000);
                case "1b94": if(slot==0)return Bragi(b,2);
                  if(prop==0x12||prop==0x10){Bragi(b,0);b[3]=5;return true;}return Bragi(b,620);
                case "2b00": if(slot==0)return Bragi(b,2);
                  return Bragi(b,prop==0x12?0x1bf1:prop==0x10?1:320);
                case "1b4c": return Bragi(b,prop==0x10?1:1000);
                case "1bb5": return Bragi(b,prop==0x10?3:1001);
                case "1bf2": return Bragi(b,writes%2==0?300:800);
                default: throw new Exception("unexpected device "+pid);
            }
        }
        bool Bragi(byte[] b,int value){
            b[1]=(byte)(reads==1 ? 4:slot+(writes%2==0?0:8));b[2]=2;b[4]=(byte)value;b[5]=(byte)(value>>8);
            return true;
        }
    }
}

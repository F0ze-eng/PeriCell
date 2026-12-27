using System;
using System.Collections.Generic;
using System.Linq;
namespace PeriCell
{
    internal sealed class HidTransport:IDisposable
    {
        public static string Pair,Label;
        public static ushort[] Shape;
        public static byte Report=10;
        public static int Opens;
        public static readonly Queue<string> Requests=new Queue<string>();
        public static readonly Queue<byte[]> Replies=new Queue<byte[]>();
        public static void Exchange(string request,string reply) {
            Requests.Enqueue(request);
            Replies.Enqueue(reply.Split(' ').Select(x=>Convert.ToByte(x,16)).ToArray());
        }
        public static string[] Paths() {return new[]{@"\\?\hid#vid_"+Pair.Substring(0,4)+"&pid_"+Pair.Substring(5,4)+@"&mi_01#test#{0000}"};}
        public static ushort[] Caps(string path){return Shape;}
        public static string Product(string path){return Label;}
        public static bool DeclaresFeature(string path,byte id,ushort n){return id==Report && n==Shape[4];}
        public HidTransport(string s,uint rights=0xc0000000) {Opens++;}
        public bool IsOpen {get{return true;}}
        public bool Write(byte[] data,int ms=300)
        {
            if(Requests.Count==0) throw new Exception("unexpected write");
            byte[] wanted=Requests.Dequeue().Split(' ').Select(x=>Convert.ToByte(x,16)).ToArray();
            if (!wanted.SequenceEqual(data.Take(wanted.Length)) || data.Skip(wanted.Length).Any(x=>x!=0))
                throw new Exception("request mismatch "+BitConverter.ToString(data));
            return true;
        }
        public bool Read(byte[] data,int timeout=300) {
            if(Replies.Count==0) return false;
            Array.Clear(data,0,data.Length);
            var a=Replies.Dequeue();Array.Copy(a,data,a.Length);return true;
        }
        public bool SetFeature(byte[] b,int timeout=300){return Write(b,timeout);}
        public bool GetFeature(byte[] b,int timeout=300){return Read(b,timeout);}
        public void Dispose(){}
    }
    internal sealed class ScanResult
    {
        public int Result=-1;
        public string Kind;
        public bool? Charging;
        static int count;
        public void Add(string id,string name,int level,bool? ch,string src,string kind){
            if(Result!=-1) throw new Exception("duplicate");
            Result=level;Kind=kind;Charging=ch;
        }
        public void Note(string s){}
        static void Check(int wanted,string kind=null,bool? charging=null){
            var r=new ScanResult();MoreKeys.Scan(r);Rongyuan.Scan(r);
            if(r.Result!=wanted || kind!=r.Kind || charging!=r.Charging || HidTransport.Requests.Count>0 || HidTransport.Replies.Count>0)
                throw new Exception("unexpected result in fixture "+(count+1)+": "+r.Result);
            ++count;
        }
        static void Main() {
            HidTransport.Pair="3151:502F";HidTransport.Label="VGN Neon75 Keyboard";
            HidTransport.Shape=new ushort[]{2,65535,0,0,65};
            const string query="00 82 00 00 00 00 00 00 7D";
            HidTransport.Exchange(query,"00 82 64 00 1E 00 00 00 7D");
            Check(100,"keyboard");
            HidTransport.Exchange(query,query); Check(-1);
            HidTransport.Exchange(query,"00 82 FF"); Check(-1);
            HidTransport.Exchange(query,"00 F7 42"); Check(-1);
            int opens=HidTransport.Opens;
            HidTransport.Label="Other Keyboard";Check(-1);
            HidTransport.Label="VGN Neon75"; HidTransport.Shape[1]=65450;Check(-1);
            if(opens!=HidTransport.Opens) throw new Exception("wrong collection opened");
            HidTransport.Pair="3151:5038";HidTransport.Shape[1]=65535;
            const string status="00 F7 00 00 00 00 00 00 08";
            HidTransport.Exchange(status,"00 00 52 00 00 01 01 01");Check(82,"keyboard");
            HidTransport.Exchange(status,"00 00 52 00 01 01 01 01");Check(-1);
            HidTransport.Pair="391D:1A25";
            HidTransport.Exchange(status,"00 00 00 58 01 00");Check(88,"mouse");
            HidTransport.Shape=new ushort[]{1,0xffc1,64,64,0};HidTransport.Pair="3434:D028";
            HidTransport.Exchange("B5 03","B6 03 00 34 34 48 D0 01");
            HidTransport.Exchange("B3 06","B4 06 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 B2");Check(50,"mouse",true);
            HidTransport.Exchange("B5 03","B6 03 00 34 34 48 D0 00");Check(-1);
            HidTransport.Pair="3434:D030";HidTransport.Shape=new ushort[]{1,0x8c,0,0,1000};
            HidTransport.Exchange("51 03","51 03 00 34 34 32 D0 01");
            HidTransport.Exchange("51 06","51 06 01 00 34 34 32 D0 01 00 09 41 00");Check(65,"mouse",false);
            HidTransport.Pair="3434:D026";HidTransport.Shape=new ushort[]{0x61,0xff60,33,33,0};
            HidTransport.Exchange("00 B2","00 B2 00 34 34 40 04 01");
            HidTransport.Exchange("00 A7 31","00 A7 31 2D 01");Check(45,"mouse",true);
            HidTransport.Pair="260D:1131";HidTransport.Shape=new ushort[]{1,12,0,0,65};
            HidTransport.Exchange("0A 00 06 00 A0","0A 02 06 00 A0 00 00 01 01 11 48");
            HidTransport.Exchange("0A 10 04 07 80","0A 12 04 07 80 00 00 00 5B 64");Check(91,"mouse",false);
            HidTransport.Pair="260D:0037";HidTransport.Report=0;
            HidTransport.Exchange("00 00 07 00 A0","00 02 07 00 A0 00 00 01 01 00 51");
            HidTransport.Exchange("00 10 03 07 80","00 12 03 07 80 00 00 01 09 0A");Check(90,"keyboard",true);
            HidTransport.Exchange("00 00 07 00 A0","00 02 07 00 A0 00 00 01 00 00 51");Check(-1);
            Console.WriteLine(count+" wired, wireless, sleep, mismatched and invalid receiver cases passed.");
        }
    }
}

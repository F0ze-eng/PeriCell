using System;
using System.Collections.Generic;
using System.Linq;
namespace PeriCell
{
    internal class HidTransport : IDisposable
    {
        string path;
        internal static int writes;
        static Dictionary<string,ushort[]> caps = new Dictionary<string,ushort[]>();
        static Dictionary<string,string> reply = new Dictionary<string,string>();
        static Dictionary<string,string> expected = new Dictionary<string,string>();
        static void Device(string pid, int mi, ushort page, ushort length, string query, string response)
        {
            string path = @"\\?\hid#vid_0b05&pid_" + pid + "&mi_0" + mi + "&col0" + (caps.Count+1) + "#7&22a4&1&000" + caps.Count + "#{Guid}";
            caps[path]=new ushort[]{1,page,length,length,0};
            reply[path]=response;
            expected[path]=query;
        }
        public static string[] Paths()
        {
            Device("1ace",2,0xff02,64,"01 a0 00","01 a0 00 02 00 06 1b 02 04 65 1b 03 05");
            Device("1ace",2,0xff00,64,"02 12 01","02 12 01 00 00 00 42 02 01 00 14 42 27 0f");
            Device("1ace",2,0xff01,64,"03 12 07","03 12 07 00 00 37 02 0a ed 0e 00 00 01");
            Device("1AD0",2,0xff01,64,"03 12 07","03 12 07 00 00 35 02 14 fd 0e 00 00");
            Device("1A83",1,0xff00,65,"00 12 01","00 12 01 00 00 00 4d 02 00 01 14");
            Device("1C5A",0,0xff01,65,"00 12 07","00 12 07 00 00 2e 02 14 d7 0e 00 00 01");
            Device("18b4",1,0xff01,65,"00 12 07","00 12 07 00 00 02 01 03 00 00 01");
            Device("1960",0,0xff01,65,"00 12 07","00 12 07 00 00 02 01 03 00 00 01");
            Device("1908",0,0xff01,65,"00 12 07","00 12 07 00 00 05 01 03 00 00 01");
            Device("1A94",0,0xff01,65,"00 12 07","00 12 07 00 00 00 01 03 00 00 01");
            Device("1A72",0,0xff01,65,"00 12 07","00 ff aa");
            Device("1A68",0,0xff01,65,"00 12 07","00 12 01 00 00 2e 01 03 00 00 01");
            Device("19af",2,0xff01,65,null,null);
            Device("1a85",2,0xff00,65,null,null);
            Device("1a85",1,0xff01,65,null,null);
            Device("1a85",1,0xff00,64,null,null);
            Device("1ace",2,0xff03,64,null,null);
            Device("0000",0,0xff01,65,null,null);
            return caps.Keys.ToArray();
        }
        public HidTransport(string path){this.path=path;if(expected[path]==null)throw new Exception("illegal access "+path);}
        public static string Product(string path){return "";}
        public static ushort[] Caps(string path){return caps[path];}
        public bool IsOpen {get{return true;}}
        public void Dispose(){}
        private static byte[] Bytes(string text){return text.Split(' ').Select(x=>Convert.ToByte(x,16)).ToArray();}
        public bool Write(byte[] packet,int ms){writes++;if(!packet.Take(3).SequenceEqual(Bytes(expected[path]))||packet.Skip(3).Any(b=>b!=0)||ms>300||packet.Length!=caps[path][3]) throw new Exception("bad request"); return true;}
        public bool Read(byte[] packet,int ms){if(ms>500) throw new Exception("timeout");Array.Clear(packet,0,packet.Length);byte[] bytes=Bytes(reply[path]);Array.Copy(bytes,packet,bytes.Length);return true;}
    }
}

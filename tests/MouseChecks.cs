using System;
using System.Reflection;
using System.Collections.Generic;
namespace PeriCell
{
    class Smoke
    {
        static int tests = 0;
        const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;
        static object Call(Type type, string name, params object[] args) {
            return type.GetMethod(name, Flags).Invoke(null,args);
        }
        static void Assert(bool ok) {tests++; if (!ok) throw new Exception("Failed test "+tests);}
        static byte[] Packet(int a, int b, int c) {
            var bytes = new byte[20];
            bytes[4] = (byte)a; bytes[5] = (byte)b; bytes[6] = (byte)c;
            return bytes;
        }
        static int Level(object value) {return value == null ? -1 : (int)value.GetType().GetField("Percent").GetValue(value);}
        static bool? Charging(object value) {return (bool?)value.GetType().GetField("Charging").GetValue(value);}
        static void Main() {
            Type logi = typeof(Logitech), razer=typeof(Razer);
            Assert(((int[])Call(logi,"Slots","C54D")).Length==2);
            Assert(((int[])Call(logi,"Slots","C52B")).Length==6);
            Assert(Logitech.Deadline(0,0,true)>881);
            Assert(Logitech.Deadline(0,0,false)==510);
            Assert(Logitech.Deadline(200,1,true)==460);
            Assert(Logitech.Deadline(2780,3,true)==2800);
            Assert(Logitech.Deadline(2800,4,true)==2800);
            var caps = Packet(0xf,0xf,2);
            var actual = Call(logi,"Unified",Packet(66,4,0),caps);
            Assert(Level(actual) == 66 && Charging(actual) == false);
            Assert(Level(Call(logi,"Unified", Packet(102,1,0), caps)) == -1);
            Assert(Level(Call(logi,"Unified", Packet(0,1,0), caps)) == 0);
            Assert(Level(Call(logi,"Unified", Packet(0,2,0), Packet(15,0,0))) == 20);
            Assert(Level(Call(logi,"Unified", Packet(0,4,0), Packet(15,0,0))) == 55);
            Assert(Charging(Call(logi,"Unified", Packet(35,4,2),caps)) == true);
            Assert(Level(Call(logi,"Classic", Packet(0,0,3),caps)) == 100);
            Assert(Level(Call(logi,"Classic", Packet(0,0,1),caps)) == -1);
            Assert(Level(Call(logi,"Voltage", Packet(3810>>8,3810&255,0),false)) == 50);
            Assert(Level(Call(logi,"Voltage", Packet(3810>>8,3810&255,0),true)) == -1);
            Assert(Charging(Call(logi,"Voltage", Packet(3810>>8,3810&255,3),true)) == true);
            Assert(Call(razer,"Match","VID_1532&PID_00C1&MI_01") == null);
            Assert(Call(razer,"Match","VID_1532&PID_0000&MI_00") == null);
            Assert(Call(razer,"Match","VID_1531&PID_00C1&MI_00") == null);
            var data=(Array)razer.GetField("Models",Flags).GetValue(null);
            var pids=new HashSet<string>();
            foreach (object model in data) {
               Type m = model.GetType();
               string pid=(string)m.GetField("Product").GetValue(model);
               string mi=(string)m.GetField("Interface").GetValue(model);
               Assert(pids.Add(pid));
               Assert(Call(razer,"Match","vid_1532&pid_"+pid+"&mi_"+mi) == model);
               var frame=(byte[])Call(razer,"Request",model,(byte)0x80);
               Assert(frame.Length==91 && frame[7]==7 && frame[8]==0x80 && frame[89]==0x85);
               var charge=(byte[])Call(razer,"Request",model,(byte)0x84);
               Assert(charge.Length==91 && charge[7]==7 && charge[8]==0x84 && charge[89]==0x81);
            }
            object first = data.GetValue(0);
            var r=(byte[])Call(razer,"Request",first,(byte)0x80);
            r[1]=2; r[10]=128;
            Assert((int)Call(razer,"Decode",r,(byte)0x80)==50);
            r[10]=0; Assert((int)Call(razer,"Decode",r,(byte)0x80)==-1);
            r[10]=255; Assert((int)Call(razer,"Decode",r,(byte)0x80)==100);
            r[1]=4; Assert((int)Call(razer,"Decode",r,(byte)0x80)==-1);
            r[1]=2; Assert((int)Call(razer,"Decode",r,(byte)0x84)==-1);
            r[8]=0x84; Assert((int)Call(razer,"Decode",r,(byte)0x84)==-1);
            r[10]=1; Assert((int)Call(razer,"Decode",r,(byte)0x84)==1);
            Console.WriteLine("Passed {0} assertions for {1} Razer product IDs, Logitech and Razer parser cases.",tests,pids.Count);
        }
    }
}


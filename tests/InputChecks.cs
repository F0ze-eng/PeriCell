using System;
using System.Linq;
using System.Collections.Generic;
using PeriCell;
using BrimDeck.Core;

internal static class InputChecks
{
    static int count;
    static void Check(bool ok,string name){count++;if(!ok)throw new Exception(name);}
    static HidShape Shape(int v,int p,int page,int usage,int size,byte report,byte reply,int iface=3,string name="USB")
        =>new HidShape(v,p,page,usage,iface,size,size,0,new HashSet<byte>{report},new HashSet<byte>(),name) {
            InputIds=new HashSet<byte>{reply}
        };
    static BrandWay Only(HidShape shape,string category){
        var items=ExtendedScan.Candidates(shape,true).ToList();
        Check(items.Count==1 && items.Single().Kind==category,$"{shape.Vendor:X4}:{shape.Product:X4} category, count {items.Count}");
        Check(!ExtendedScan.Candidates(shape with{UsagePage=1, Usage=6},false).Any(),"ordinary keyboard ignored");
        Check(!ExtendedScan.Candidates(shape with{UsagePage=1, Usage=2},false).Any(),"ordinary mouse ignored");
        var way=items.Single().Way;
        for(int i=0;i<65;i++)Check(way.Parse(new byte[i])==null,"empty "+way.Name);
        return way;
    }
    sealed class Replay : IProfileIo{
        internal readonly Queue<byte[]> Answers=new Queue<byte[]>();
        internal readonly List<byte[]> Requests=new List<byte[]>();
        public string Key=>"fixture";
        public void Flush(){}
        public void Write(byte[] bytes)=>Requests.Add(bytes);
        public byte[] Read(int timeout)=>Answers.Count==0?null:Answers.Dequeue();
        public byte[] Feature(byte id,int length)=>Read(0);
        public void Set(byte[] frame)=>Write(frame);
        public byte[] Fetch(byte id)=>Read(0);
        public void Dispose(){}
    }
    static void Boards(){
        var port=Shape(0x05AC,0x024F,0xFF60,0x61,33,0,0,3,"F99 MAX Dongle");
        var way=Only(port,"keyboard");
        Check(way.Name=="aula.f99max" && way.MinIntervalMs>=300000,"F99 throttled");
        Check(!ExtendedScan.Candidates(port with{Interface=4},true).Any(),"wrong interface");
        Check(!ExtendedScan.Candidates(port with{OutputLength=65},true).Any(),"wrong length");
        Check(!ExtendedScan.Candidates(port with{Name="AULA F108 PRO"},true).Any(x=>x.Way.Name==way.Name),"different board");
        var info=BrandFamilies.Frame(33,0,85,16,24,0);info[13]=69;info[14]=12;info[15]=10;info[16]=128;info[26]=67;info[27]=1;
        var tail=BrandFamilies.Frame(32,85,16,24,24,0,0,1);
        var io=new Replay();io.Answers.Enqueue(info);io.Answers.Enqueue(tail);
        Check(ProfileReader.Exchange(io,port,way) is {Percent:67,Charging:true},"F99 complete");
        Check(io.Requests.Count==2 && io.Requests[0].SequenceEqual(BrandFamilies.Frame(33,0,170,16,24)) &&
            io.Requests[1].SequenceEqual(BrandFamilies.Frame(33,0,170,16,24,24,0,0,1)),"F99 exact frames");
        io.Answers.Enqueue(info);
        Check(ProfileReader.Exchange(io,port,way)==null,"missing confirmation");
        foreach(int offset in new[]{1,2,3,4,13,14,15,16,26,27}){
            var bad=info.ToArray();bad[offset]=0xFF;
            var test=new Replay();test.Answers.Enqueue(bad);test.Answers.Enqueue(tail);
            Check(ProfileReader.Exchange(test,port,way)==null && test.Requests.Count==1,"bad identity or value "+offset);
        }
    }
    static void Hecate(){
        foreach(var m in WirelessKeys.Evision){
            var s=Shape(m.Key.Item1,m.Key.Item2,0xFF1C,0x92,64,4,4);
            var w=Only(s,"mouse");var reply=BrandFamilies.Frame(64,w.Request);
            reply[8]=56;reply[9]=1;
            Check(w.Parse(reply) is {Percent:56,Charging:true},"HECATE Evision "+m.Value);
            reply[1]++;Check(w.Parse(reply)==null,"stale sequence");
            Check(!ExtendedScan.Candidates(s with{Usage=0x93},true).Any(),"specific usage");
        }
        var p=Shape(0x35bb,0xd3f9,0xffa0,2,64,160,161);
        var rx=Only(p,"mouse");var cable=Only(p with{Product=0xd3f8},"mouse");
        byte[] Power(byte level,byte mode){
            var r=BrandFamilies.Frame(64,161,2);new byte[]{2,37,1,level,2,38,1,mode}.CopyTo(r,26);return r;
        }
        Check(rx.Parse(Power(80,1)) is {Percent:80,Charging:false} && rx.Parse(Power(188,3))==null,"8K wireless");
        Check(cable.Parse(Power(188,3)) is {Percent:null,Charging:true} && cable.Parse(Power(100,3))?.Percent==100 &&
            cable.Parse(Power(100,1))==null,"8K cable");
        var guard=new WirelessKeys.FullGuard();
        Check(!guard.Publish("a",new BatteryRead(100),12) && !guard.Publish("a",new BatteryRead(100),1700) &&
            guard.Publish("a",new BatteryRead(81),1900),"placeholder before real level");
        Check(!guard.Publish("b",new BatteryRead(100),2100) && guard.Publish("b",new BatteryRead(100),4100),"independent real 100");
        guard.Keep(new HashSet<string>{"a"});
        Check(!guard.Publish("b",new BatteryRead(100),8312),"reset when unplugged");
        Check(!guard.Publish("a",null,8400) && !guard.Publish("a",new BatteryRead(100),10000),"reset when asleep");
    }
    static void More(){
        var s=Shape(0x3057,0x1003,0xFF05,1,64,0,0) with{OutputLength=0,FeatureLength=64,FeatureIds=new HashSet<byte>{14}};
        foreach(var e in MoreMice.Vaxee){
            var v=Only(s with{Product=e.Key},"mouse");
            Check(v.Parse([14,165,11,1,1,3]) is {Percent:15,Accuracy:BatteryAccuracy.Steps} && v.Parse([14,165,16,1,1,3])==null &&
                v.Parse([14,165,11,1,1,21])==null && v.Parse(v.Request)==null,"VAXEE format");
            Check(ModelRow.All.Any(r=>r.Name==e.Value && r.Ids.Contains("3057:"+e.Key.ToString("X4"))),"catalog "+e.Value);
        }
        var io=new Replay();var w=Only(s,"mouse") with{GapMs=1};
        io.Answers.Enqueue([14,165,11,1,1,20]);io.Answers.Enqueue([14,165,16,1,1,1]);
        Check(ProfileReader.Exchange(io,s,w) is {Percent:100,Charging:true,Accuracy:BatteryAccuracy.Steps} &&
            io.Requests.Count==2 && io.Requests.All(q=>q.Length==64 && q[3]==1),"VAXEE pair");
        io.Answers.Enqueue([14,165,11,1,1,19]);Check(ProfileReader.Exchange(io,s,w)==null,"no sign means no reading");
        var z=Only(Shape(0x04A5,0x8006,255,1,65,0,0),"mouse");
        Check(z.Request.SequenceEqual(new byte[]{0,0xA5,3}) && z.StripZero && z.Parse([0xA0,15,65,0xEC])?.Percent==65,"ZOWIE EC-CW");
        Check(z.Parse([0,0,92,236]) is {Asleep:true} && z.Parse([1,2,92,236])==null && z.Parse([0xA0,15,85,0])==null,"invalid voltage and signature");
        var cm=Shape(0x2516,0x1B7,0xFF0A,1,65,0,0);
        var c=Only(cm,"mouse");var d=new byte[13];d[0]=0x47;d[1]=0x81;d[2]=0x50;d[10]=81;d[11]=1;
        Check(c.Parse(d) is {Percent:81,Charging:true,Model:"Cooler Master MM712"},"cooler master 712");
        d[2]=0x70;Check(c.Parse(d)?.Model=="Cooler Master MM731","cooler master 731");
        Check(!ExtendedScan.Candidates(cm with{Interface=4},true).Any(),"Cooler Master interface");
        var r=Only(Shape(0x1E7D,0x2C8E,0xff00,1,65,0,0,2),"mouse");
        Check(r.Parse([0x90,10,4,0,0,23,0,0,0,0,23])?.Percent==23 && r.Parse([0x90,10,4,0,0,23,0,0,0,0,83])==null &&
            r.Parse([0x90,10,3,0,0,23,0,0,0,0,23]) is {Asleep:true},"Kone status");
    }
    static void Magic(){
        foreach(var device in MagicDevices.Models){
            string pid=device.Key.ToString("X4");
            Check(MagicDevices.Identify(@"\\?\hid#vid_05ac&pid_"+pid+"&mi_01#row",out string code,out string model,out bool bt) &&
                !bt && code=="05AC:"+pid && model==device.Value,"USB Apple "+pid);
            Check(MagicDevices.Identify(@"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0001004c_pid&"+pid+"#row",out code,out model,out bt) &&
                bt && code=="004C:"+pid && model==device.Value,"BT Apple "+pid);
            Check(ModelRow.All.Any(row=>row.Ids.Contains("004C:"+pid) && row.Ids.Contains("05AC:"+pid)),"Apple lookup "+pid);
        }
        foreach(string id in new[]{"05ac&pid_030d","05ac&pid_030e","05ac&pid_024f","1111&pid_0322","05ac&pid_0322b"})
            Check(!MagicDevices.Identify(@"\\?\hid#vid_"+id+"#row",out _,out _,out _),"Apple excludes "+id);
        Check(MagicDevices.Decode([144,3,100]) is {Percent:100,Charging:false} &&
            MagicDevices.Decode([144,2,44]) is {Percent:44,Charging:true} && MagicDevices.Decode([144,4,74]) is {Percent:74,Charging:false},"Apple charge status");
        Check(MagicDevices.Decode([144,4,0])==null && MagicDevices.Decode([144,4,101])==null && MagicDevices.Decode([144,4])==null &&
            MagicDevices.Decode([0,0,75])==null,"Apple ranges");
        Check(Bluetooth.Classify("Magic Trackpad")=="mouse","trackpad included");
    }
    static void Legacy(){
        var s=Shape(0x046D,0xC52B,0xFF00,1,7,16,16);
        Check(LogitechLegacy.ShortPort(s) && LogitechLegacy.ShortPort(s with{Product=0xC532}) &&
            !LogitechLegacy.ShortPort(s with{Product=0xC54D}) && !LogitechLegacy.ShortPort(s with{Product=0xC548}) &&
            !LogitechLegacy.ShortPort(s with{Usage=2}) && !LogitechLegacy.ShortPort(s with{InputLength=20}),"Unifying collection");
        for(int slot=1;slot<=6;slot++){
            byte i=(byte)slot;
            byte tag=(byte)(0x19+slot);
            byte[][] nope=[[],[16,i,0x8F,0,tag,4,0],[16,i,0x8F,0,tag,8,0],[16,i,0x8F,0,tag,9,0],
                [16,(byte)(i+1),0x8F,0,tag,1,0],[16,i,0x8F,0,0,1,0],[16,i,0,tag,2,1,55]];
            foreach(var bad in nope){
                int sent=0;
                Check(!LogitechLegacy.ReadSlot(slot,(p,l)=>{sent++;return bad;},out _,out _,out _) && sent==1,"no fallback without a 1.x indication");
            }
            byte[] Ask(byte[] p,bool large){
                Check(p[0]==16 && p.Length==7 && (large?p[1]==255:p[1]==slot),"matching slot");
                if(large){
                    Check(p[2]==0x83 && p[3]==0xB5 && (p[4]==0x20+slot-1 || p[4]==0x40+slot-1),"read-only metadata");
                    var row=BrandFamilies.Frame(20,17,255,0x83,0xB5,p[4]);
                    if(p[4]<64)row[11]=(byte)(slot%2==0?1:2);
                    else{row[5]=2;row[6]=(byte)'L';row[7]=(byte)('0'+i);}
                    return row;
                }
                if(p[2]==0)return [16,i,0x8F,0,p[3],1,0];
                Check(p[2]==0x81 && p[3] is 13 or 7,"battery registers only");
                if(p[3]==13)return slot%2==0?[16,i,0x81,13,(byte)(slot+50),0,0x51]:null;
                return [16,i,0x81,7,3,0,0];
            }
            Check(LogitechLegacy.ReadSlot(slot,Ask,out var status,out string name,out var kind) && name=="L"+slot,"name for slot "+i);
            Check(slot%2==0?kind=="keyboard" && status.Percent==slot+50 && status.Charging:
                kind=="mouse" && status.Percent==20 && status.Accuracy==BatteryAccuracy.Steps && !status.Charging,"associated battery "+i);
            Check(LogitechLegacy.Decode([16,i,129,13,30,0,0],slot%6+1,13)==null &&
                LogitechLegacy.Decode([16,i,129,7,7,0,0],slot,13)==null &&
                LogitechLegacy.Decode([16,i,129,13,111,0,0],slot,13)==null,"wrong slot, register or level");
        }
    }
    public static void Main(){
        Boards();Hecate();More();Magic();Legacy();
        Check(ModelRow.Search("狼蛛Ｆ７５",new List<string>()).First().Name=="AULA F75","base model first");
        Console.WriteLine("Passed "+count+" receiver, keyboard and mouse checks.");
    }
}

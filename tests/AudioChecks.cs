using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using PeriCell;
using BrimDeck.Core;

static class AudioChecks
{
    static int count;
    static void Assert(bool ok,string label) { ++count; if(!ok)throw new InvalidOperationException(label); }
    static HidShape Shape(int v,int p,int page,int u,byte report,int size=64,string name="Wireless")
        => new HidShape(v,p,page,u,4,size,64,0,new HashSet<byte>{report},new HashSet<byte>(),name);
    static byte[] Pad(params byte[] data) => BrandFamilies.Frame(64,data);
    sealed class Replay : IProfileIo
    {
        public string Key=>"test";
        public readonly Queue<byte[]> Replies=new Queue<byte[]>();
        public readonly List<byte[]> Sends=new List<byte[]>();
        public bool Disconnect;
        public void Write(byte[] value)=>Sends.Add(value);
        public byte[] Read(int ms) { if(Disconnect)throw new IOException();return Replies.Count==0?null:Replies.Dequeue(); }
        public byte[] Feature(byte id,int length)=>Read(1);
        public void Set(byte[] f)=>Write(f);
        public byte[] Fetch(byte id)=>Read(1);
        public void Flush(){}
        public void Dispose(){}
    }
    static BatteryRead? Exchange(HidShape shape,byte[] packet,string name)
    {
        var route=ExtendedScan.Candidates(shape,false).First();
        Assert(route.Kind=="headset",name+" category");
        Assert(!ExtendedScan.Candidates(shape,true).Any(),name+" skip audio in keyboard mode");
        var io=new Replay();
        io.Replies.Enqueue(route.Way.Request);
        io.Replies.Enqueue(packet);
        var data=ProfileReader.Exchange(io,shape,route.Way);
        Assert(io.Sends.Count>=1 && io.Sends[0].SequenceEqual(route.Way.Request),name+" command");
        return data;
    }
    static void Usb()
    {
        var ed=Shape(0x2D99,0xE049,0xFF14,1,0x2E);
        var ok=Pad(0x2F,0xBB,0xEC,0xD0,0,1,0x86,0xFE);
        Assert(Exchange(ed,ok,"Edifier")==new BatteryRead(35),"Edifier Halo Space");
        ok[7]^=1;
        Assert(Exchange(ed,ok,"Edifier checksum")==null,"invalid check byte");
        Assert(!ExtendedScan.Candidates(ed with{OutputIds=new HashSet<byte>{0x0F}},false).Any(),"report ID mismatch");
        var n9=Shape(0x373B,0x1262,0xFF90,1,0x55);
        Assert(Exchange(n9,Pad(0x55,0x65,90,2),"ATK")==new BatteryRead(90),"N9 V2");
        Assert(Exchange(n9,Pad(0x55,0x65,86,3),"ATK charge")==new BatteryRead(86,true),"N9 V2 charging");
        Assert(Exchange(n9,Pad(0x55,0x65,80,0x1A),"ATK sleep").Value.Asleep,"N9 sleeping");
        Assert(Exchange(n9,Pad(0x55,0x65,101,3),"ATK invalid")==null,"N9 invalid");
        Assert(!ExtendedScan.Candidates(n9 with{UsagePage=0xFF82},false).Any(),"wrong ATK interface");
        Assert(!ExtendedScan.Candidates(n9 with{InputLength=20},false).Any(),"short N9 report");
        var mc=Shape(0x3837,0x6011,0xFF07,0x0222,0x55);
        var answer=Pad(0x55,0xAA,1,0,3,0,1,0x0B,1,0xA6,0);
        Assert(Exchange(mc,answer,"MCHOSE")==new BatteryRead(38,true),"V9 Pro 2");
        answer[10]=1;
        Assert(Exchange(mc,answer,"MCHOSE corrupt")==null,"bad V9 checksum");
        Assert(Exchange(mc,new byte[3],"MCHOSE short")==null,"truncated packet");
        Assert(!ExtendedScan.Candidates(mc with{UsagePage=0xFF00},false).Any(),"not another 6011");
        var vgn=Shape(0x372E,0x10BB,12,1,0x55);
        Assert(Exchange(vgn,Pad(0x55,0x65,57),"VGN")==new BatteryRead(57),"Omnisound");
        Assert(Exchange(vgn,Pad(0x55,0x65,1),"VGN echo")==null,"not a 1% echo");
        Assert(!ExtendedScan.Candidates(Shape(0x03F0,0x0B92,12,1,0),false).Any(),"no battery on wired sound card");
        foreach(var sample in new[]{ed,mc,n9,vgn}){
            foreach(int usage in new[]{2,6})Assert(!ExtendedScan.Candidates(sample with{UsagePage=1,Usage=usage},false).Any(),"excluded keyboard/mouse input");
            Assert(!ExtendedScan.Candidates(sample with{Product=0},false).Any(),"unknown product");
            Assert(!ExtendedScan.Candidates(sample with{OutputLength=0},false).Any(),"input only");
        }
        var path=@"\\?\USB#VID_373B&PID_1204&MI_03#6&2AB&0&0003#{86e0d1e0-8089-11d0-9ce4-08003e301f73}";
        Assert(AtkSerial.MatchPort(path,out var product,out var key) && product==0x1204 && key.Contains("MI_03"),"N9 USB serial");
        Assert(!AtkSerial.MatchPort(path.Replace("1204","1208"),out _,out _),"unknown serial PID");
        Assert(!AtkSerial.MatchPort(path.Replace("373B","1234"),out _,out _),"foreign serial VID");
        var data=Pad(3,0,3,0,0xD7);
        Assert(AtkSerial.Decode(AtkSerial.Response(data,3))==new BatteryRead(87,true),"serial level");
        Assert(AtkSerial.Response(data,4)==null && AtkSerial.Response(AtkHeadsets.SerialRequest(),3)==null,"serial echo and wrong code");
        Assert(AtkSerial.Decode(255)==null && AtkSerial.Decode(0)==null && AtkSerial.Response(new byte[4],3)==null,"serial invalid");
        var query=new BrandWay("test",WayTransport.Output,new byte[]{0x55,1},_=>null){Before=[new byte[]{0x55,2}],After=[new byte[]{0x55,3}],GapMs=1};
        var io=new Replay{Disconnect=true};
        try {ProfileReader.Exchange(io,n9,query);} catch(IOException) {}
        Assert(io.Sends.Select(s=>s[1]).SequenceEqual(new byte[]{2,1,3}),"close session on USB failure");
        var result=new ScanResult();
        Assert(!ExtendedScan.Store(result,"a","ATK","headset","USB",new BatteryRead(5,Asleep:true)) && !result.Items.Any(),"no stale zero");
        Assert(ExtendedScan.Store(result,"b","Steps","headset","USB",new BatteryRead(75,Accuracy:BatteryAccuracy.Steps)) && result.Items.Single().Approx,"coarse reading labeled");
    }
    static void Wireless()
    {
        Assert(Bluetooth.Classify("Phone.SmartPhone Xiaomi Buds")=="phone","phone priority");
        foreach(var name in new[]{"华为 FreeBuds 6","OnePlus Buds","OPPO Enco X","小米真无线蓝牙耳机","HONOR Earbuds","vivo TWS 4","iQOO TWS","Redmi Buds 5","SONY WF-1000XM5","韶音 OpenRun","HUAWEI FreeClip"})
            Assert(Bluetooth.Classify(name)=="headset","classify "+name);
        Assert(Bluetooth.Classify("VGN Neon75 Keyboard")=="keyboard" && Bluetooth.Classify("蓝牙鼠标")=="mouse","keyboard/mouse");
        var target=new Bluetooth.Device{Id="test",Name="Redmi Buds 6",Kind="headset",Online=true,Classic=0xAABBCCDDEE00,Le=0xAABBCCDDEE01};
        Assert(BluetoothExtras.Eligible(target,true) && !BluetoothExtras.Eligible(target,false),"user control over earbuds");
        var read=new BudsAdvertReading(BudsBrand.Xiaomi,[],[]);
        Assert(BluetoothExtras.Match(target,target.Classic,read) && BluetoothExtras.Match(target,target.Le,read),"paired address");
        Assert(!BluetoothExtras.Match(target,0xAAAA,read),"reject neighbor");
        Assert(!BluetoothExtras.Match(target,target.Le,read with {Brand=BudsBrand.Oppo}),"reject unrelated manufacturer");
        Assert(!BluetoothExtras.Match(target,target.Le,read with {Addresses=["AABBCCDDEE02"]}),"reject mismatched address in advert");
        Assert(BluetoothExtras.Match(target,0xBB,read with {Addresses=["AABBCCDDEE00"]}),"embedded identity");
        target.Online=false;
        Assert(!BluetoothExtras.Match(target,target.Le,read) && !BluetoothExtras.Eligible(target,true),"offline");
        target.Online=true;
        var session=FastPairBuds.Protocols.Single().Start();
        session.Feed([3,3,0,3,0x57,0x41,0x7F]);
        var snap=new ScanResult();
        var parsed=BluetoothExtras.Measurement.FromSession(session,"fastpair");
        Assert(parsed.Append(target,snap) && snap.Items.Single().Percent==65 && snap.Items[0].Parts.Count==2,"Fast Pair left and right");
        var sample=new BluetoothExtras.Measurement{Source="test",Parts=[new PartBattery(BatteryPart.Case,3,false)]};
        snap=new ScanResult();target.Level=84;
        Assert(sample.Append(target,snap) && snap.Items.Single().Percent==84 && snap.Items.Single().Parts.Count==1,"case never replaces system headphone level");
        Assert(BluetoothExtras.Supplement([target],false,false).Count==0,"no supplemental reads for disabled buds with OS battery");
    }
    static void Cards()
    {
        var power=new ScanResult();
        Assert(ExtendedScan.Store(power,"us","K03S","headset","USB",new BatteryRead(null,true)) &&
            power.Items.Single().PowerOnly && !power.Items.Single().Value.Contains("%"),"no invented charge level");
        var powered=new MonitorState(new Preferences());
        powered.Merge(power);
        Assert(!powered.NewAlerts().Any() && TaskbarBand.ForBand(powered).Single().Tier=="供电","show power only without alerts");
        power.Add("keys","K75",93,false,"USB","keyboard");powered.Merge(power);
        powered.Options.Mode="min";Assert(powered.Targets().Single().Id=="keys","power is not minimum");
        powered.Merge(new ScanResult());Assert(!powered.Items.Any(x=>x.PowerOnly),"no supply reported after unplugging");
        var snap=new ScanResult();var state=new MonitorState(new Preferences());
        var parts=new[]{new PartBattery(BatteryPart.Right,66,false),new PartBattery(BatteryPart.Left,86,true),new PartBattery(BatteryPart.Case,9,false)};
        Assert(snap.AddParts("id","耳机","蓝牙",parts),"valid parts");
        Assert(!snap.AddParts("id","耳机","蓝牙",parts),"deduplicate");
        var h=snap.Items.Single();
        Assert(h.Percent==66 && h.Charging==false && h.PartsText.Contains("左耳 86%") && h.PartsText.Contains("充电盒 9%"),"lower ear primary");
        snap.Add("phone","Phone",12,false,"BT","phone");
        snap.Add("k","Keyboard",60,false,"USB","keyboard");
        snap.Add("m","Mouse",75,false,"USB","mouse");
        snap.Add("s","Speaker",78,false,"USB","speaker");
        state.Merge(snap);
        Assert(state.Targets().Count==3 && TaskbarBand.ForBand(state).Select(x=>x.Kind).SequenceEqual(new[]{"mouse","keyboard","headset"}),"taskbar trio");
        Assert(state.NewAlerts().Single().Kind=="phone","low case not mistaken for a low ear");
        state.Options.Mode="audio";
        Assert(state.Targets().Count==2 && state.Targets().All(x=>x.Kind=="headset" || x.Kind=="speaker"),"audio only");
        state.Options.Mode="separate";Assert(state.Targets().Count==2,"keyboard and mouse only");
        state.Options.Mode="gear";state.Options.OnlyKeys=true;
        Assert(state.Targets().Count==2,"filter has priority");
        var stale=new ScanResult();
        Assert(stale.AddParts("old","耳机","BT",[new PartBattery(BatteryPart.Left,11,false)],DateTime.Now.AddMinutes(-2)),"one cached ear");
        var device=new MonitorState(new Preferences());device.Merge(stale);
        Assert(!device.NewAlerts().Any() && device.Items.Single().Cached,"no alerts on old reading");
        Assert(!stale.AddParts("bad","invalid","test",[new PartBattery(BatteryPart.Case,101,false),new PartBattery(BatteryPart.Right,null,false)]),"reject invalid levels");
        var box=new ScanResult();
        box.AddParts("ear","耳机","蓝牙",[new PartBattery(BatteryPart.Case,8,false)]);
        var onlyBox=box.Items.Single();
        Assert(onlyBox.CaseOnly && onlyBox.Glyph=="case" && onlyBox.Name.EndsWith("充电盒") && onlyBox.Category=="充电盒","case explicitly labeled");
        var alerts=new MonitorState(new Preferences());alerts.Merge(box);
        Assert(alerts.NewAlerts().Single().CaseOnly,"case-only notification");
        var left=new ScanResult();
        left.AddParts("ear","耳机","蓝牙",[new PartBattery(BatteryPart.Left,8,false)]);
        alerts.Merge(left);
        Assert(alerts.NewAlerts().Single().Glyph=="headset","independent ear alert");
        var phone=new ScanResult();phone.Add("only","Xiaomi",33,false,"Windows","phone");
        var alone=new MonitorState(new Preferences());alone.Merge(phone);
        Assert(!alone.Targets().Any() && TaskbarBand.ForBand(alone).All(x=>x.Percent<0),"no phone as headset fallback");
    }
    static void MoreUsb(){
        var checkedIds=new HashSet<string>();
        foreach(var (vid,pid,type,label) in MoreAudio.Products){
            string code=$"{vid:X4}:{pid:X4}";
            Assert(checkedIds.Add(code),"duplicate audio ID "+code);
            Assert(ModelRow.All.Any(m=>m.Name==label && m.Ids.Contains(code) && m.Kind=="耳机"),"missing listing "+label);
            HidShape shape=type switch {
                MoreAudio.Protocol.Quantum=>Shape(vid,pid,0xFF12,1,0x87) with {FeatureLength=64,FeatureIds=new HashSet<byte>{0x88}},
                MoreAudio.Protocol.Legacy=>Shape(vid,pid,pid==0x206B?1:0xFF13,pid==0x206B?0:1,0)
                    with {Interface=3,FeatureLength=2,FeatureIds=new HashSet<byte>{0x68,0x49}},
                MoreAudio.Protocol.Stinger=>Shape(vid,pid,0xFF00,1,0) with{Interface=3,FeatureIds=new HashSet<byte>{255},FeatureLength=32},
                MoreAudio.Protocol.Poly=>Shape(vid,pid,0xFFA2,3,7) with{OutputIds=new HashSet<byte>{6,7}},
                MoreAudio.Protocol.Scape=>Shape(vid,pid,0xFF00,1,2),
                MoreAudio.Protocol.Alienware=>Shape(vid,pid,0xFF13,1,6) with{Interface=5},
                _=>Shape(vid,pid,0xFF00,1,0xCC)
            };
            var path=ExtendedScan.Candidates(shape,false).Single(x=>x.Family.Prefix=="more-audio");
            var way=path.Way;
            Assert(path.Kind=="headset" && path.Family.DisplayName(shape)==label,"audio label "+label);
            Assert(!ExtendedScan.Candidates(shape,true).Any(),"skip audio "+label);
            Assert(!MoreAudio.Takes(shape with{Vendor=0xABCD}) && !MoreAudio.Takes(shape with{Product=0xF00D}) &&
                !MoreAudio.Takes(shape with{UsagePage=1,Usage=6}) && !MoreAudio.Takes(shape with{UsagePage=1,Usage=2}),"strict collection "+label);
            Assert(!MoreAudio.Takes(shape with{OutputIds=new HashSet<byte>(),FeatureIds=new HashSet<byte>()}),"report required "+label);
            for(int len=0;len<=128;len++)Assert(way.Parse(new byte[len])==null,"empty report "+label);
            var io=new Replay();
            void Send(params byte[] bytes) => io.Replies.Enqueue(Pad(bytes));
            BatteryRead? Run()=>ProfileReader.Exchange(io,shape,way);
            switch(type){
                case MoreAudio.Protocol.Quantum:
                    Send(0x86,0,0xDD,1,0,1,0,7,0,0,128,13,0,1,0,45);
                    Send(0x86,0,0xDD,1,0,1,0,7,0,0,0,12,0,1,0,30);
                    Send(0x86,0,0xDD,1,0,1,0,7,0,0,0,13,0,1,0,128+48);
                    Assert(Run() is {Percent:48,Charging:true} && io.Sends.Single().Length==64,"JBL info "+label);
                    break;
                case MoreAudio.Protocol.Legacy:
                    Send(0x68,0);Assert(Run() is {Asleep:true},"offline JBL");
                    Send(0x68,1);Send(0x68,1);Assert(Run()==null,"wrong feature ID");
                    Send(0x68,1);Send(0x49,0);Assert(Run()==null,"no 0 from cache");
                    Send(0x68,1);Send(0x49,81);Assert(Run()?.Percent==81 && io.Sends.Count==0,"read only JBL");
                    break;
                case MoreAudio.Protocol.Stinger:
                    Send(0xFF,1,0,0,0,0,0,0,0,0,0,1,0);
                    Send(0xFF,0x12,6,0,0,0,0,0,0,0,0,3,0);
                    Assert(Run() is {Asleep:true} && io.Sends.Count==1,"idle and off Stinger");
                    Send(0xFF,0x12,6,0,0,0,0,0,0,0,0,1,0);
                    Send(0xFF,1,0,0xFE,12,4,31,11,1,3,5,0xF5,0x0F);
                    Send(0xFF,0x12,5,0xFE,12,4,31,11,1,3,5,0x12,0x0E);
                    Assert(Run() is {Percent:6,Accuracy:BatteryAccuracy.Voltage} && io.Sends.Count==3,"Stinger short polling");
                    break;
                case MoreAudio.Protocol.Rog:
                    Send(0xCC,0x12,7,0,0,0xFF,0xAA);Assert(Run() is {Asleep:true},"ROG disconnected");
                    Send(0xCC,0x12,7);Send(0xCC,0x12,7,0,0,0,79);Send(0xCC,0x12,8,0,0,1);
                    Assert(Run() is {Percent:79,Charging:true},"ROG headset");
                    break;
                case MoreAudio.Protocol.Open:
                case MoreAudio.Protocol.Nova:
                    if(type==MoreAudio.Protocol.Open)Send(0xCC,0x12,0x12,0,0,81,69,7);
                    else Send(0xCC,0x12,7,0,0,0,81,69,7);
                    var sample=Run();var result=new ScanResult();
                    Assert(sample is {Percent:69} && sample.Value.Parts.Count==3,"ROG three batteries");
                    Assert(ExtendedScan.Store(result,"rog",label,"headset","USB",sample.Value) && result.Items.Single().Percent==69,"case excluded");
                    if(type==MoreAudio.Protocol.Open)Send(0xCC,0x12,0x12,0,0,0,99,255);
                    else Send(0xCC,0x12,7,0,0,0,0,99,255);
                    var partial=Run();Assert(partial?.Percent==99 && partial?.Parts.Count==1,"one bud");
                    break;
                case MoreAudio.Protocol.Alienware:
                    var a=Pad(7,192,10,9,0,1,45,1,1,0,0,5,0);
                    for(int i=3;i<=12;i++)a[13]^=a[i];
                    Send(7,0,128);Send(7,0,128);io.Replies.Enqueue(a);
                    Assert(Run() is {Percent:5,Charging:true},"Alienware critical");
                    a[6]++;Assert(way.Parse(a)==null,"Alienware checksum");
                    break;
                case MoreAudio.Protocol.Scape:
                    if(pid==1){
                        Send(2,17,33,0,0); Assert(Run() is {Asleep:true},"Fractal offline");
                        Send(2,17,33,0,1);
                    }
                    var f=Pad(2,241,33);f[15]=49;f[23]=1;io.Replies.Enqueue(f);
                    Assert(Run() is {Percent:49,Charging:true},"Fractal live");
                    break;
                case MoreAudio.Protocol.Poly:
                    Send(7,1,1,16,7,0,0,0,8,1,2);
                    Send(7,1,1,16,7,2,0,0,8,1,2);
                    Send(7,1,1,16,7,0,0,0,3,10,26,9,11,0);
                    Send(7,1,1,16,7,2,0,0,3,10,26,7,11,1);
                    Assert(Run() is {Percent:70,Charging:true,Accuracy:BatteryAccuracy.Steps} &&
                        io.Sends.Count==4 && io.Sends[3][8]==2,"Poly headset response");
                    break;
            }
        }
    }
    static void ReceiverChecks(){
        foreach(var (vid,pid,kind,label) in ReceiverAudio.Devices){
            string id=$"{vid:X4}:{pid:X4}";
            bool edifier=kind==ReceiverAudio.Method.Edifier;
            byte report=(byte)(edifier?(pid==0xA211?0xE0:0xD0):0x55);
            string name=kind==ReceiverAudio.Method.Dark?"DP-HS-1015":label;
            var s=Shape(vid,pid,edifier?0xFF02:0xFF90,edifier?2:1,report,64,name)
                with {InputIds=new HashSet<byte>{report},Interface=0};
            Assert(ReceiverAudio.Matches(s) && ReceiverAudio.KnownReceiver(s),"match "+label);
            Assert(ModelRow.All.Any(m=>m.Name==label && m.Kind=="耳机" && m.Ids.Contains(id)),label+" "+id+" listing");
            Assert(!ExtendedScan.Candidates(s,true).Any(),"keys-only blocked "+label);
            foreach(var bad in new[]{s with{UsagePage=1,Usage=6},s with{InputLength=18},s with{InputIds=new HashSet<byte>{8}},
                                      s with{OutputIds=new HashSet<byte>{7}},s with{OutputLength=63},s with{Usage=3}}){
                Assert(!ReceiverAudio.Matches(bad),"bad shape rejected "+label);
                Assert(!ExtendedScan.Candidates(bad,false).Any(row=>row.Kind=="headset"),"no unsafe fallback "+label);
            }
            var routes=ExtendedScan.Candidates(s,false).Where(r=>r.Kind=="headset").ToList();
            Assert(routes.Count==(kind==ReceiverAudio.Method.XB?2:1) && routes[0].Family.DisplayName(s)==label,"route "+label);
            var way=routes[0].Way;
            Assert(way.Request[0]==report && way.Parse(Pad(way.Request))==null && way.Parse([])==null,"ignore echoes "+label);
            var io=new Replay();io.Replies.Enqueue(Pad(way.Request));
            if(edifier){
                byte cmd=(byte)(report==0xD0?10:7);
                io.Replies.Enqueue(Pad(report,0x35,0xBB,cmd,0,1,54,1));
                Assert(ProfileReader.Exchange(io,s,way) is {Percent:54,Charging:true},"HECATE "+label);
                Assert(way.Parse(Pad(report,0x35,0xBB,cmd,0,1,255,0))==null &&
                    way.Parse(Pad(report,0x35,0xBB,1,0,1,58,0))==null && way.Parse(Pad(report,0x35,0xBB,cmd,0,1,0,1))==null,"wrong HECATE payload");
                Assert(!ReceiverAudio.Matches(s with{Product=0xA009}) && !ReceiverAudio.Matches(s with{Product=0xA209}),"G2 Wireless excluded");
                continue;
            }
            if(kind==ReceiverAudio.Method.Dark){
                io.Replies.Enqueue(Pad(85,101,1,28));
                Assert(ProfileReader.Exchange(io,s,way)?.Percent==28 && way.Parse(Pad(85,101,20,2))==null,"DP indexed");
                continue;
            }
            io.Replies.Enqueue(Pad(85,101,45,2));
            Assert(ProfileReader.Exchange(io,s,way) is {Percent:45,Charging:false},"battery "+label);
            Assert(way.Parse(Pad(85,101,255,2))==null && way.Parse(Pad(85,101,52,6))==null &&
                   way.Parse(Pad(85,101,0,2))==null,"invalid "+label);
            if(kind==ReceiverAudio.Method.K03){
                Assert(way.Parse(Pad(85,101,52,0)) is {Percent:null,Charging:true},"K03S cable");
                Assert(!ExtendedScan.Candidates(s with{Name="S21"},false).Any() &&
                    !ExtendedScan.Candidates(s with{Interface=1},false).Any(),"C001 identity check");
                Assert(ExtendedScan.Candidates(s with{OutputIds=new HashSet<byte>()},false).Single().Way.Undeclared,"C001 unlisted output");
            }else{
                Assert(way.Parse(Pad(85,101,52,0))==null && way.Parse(Pad(85,101,52,3)) is {Percent:52,Charging:true} &&
                    way.Parse(Pad(85,101,100,4)) is {Percent:100,Charging:false} &&
                    way.Parse(Pad(85,101,52,26)) is {Asleep:true},"state "+label);
            }
            if(kind==ReceiverAudio.Method.XB){
                Assert(way.Parse(Pad(85,101,1,56))?.Percent==56 && !way.Parse(Pad(85,101,1,2)).HasValue,"ambiguous state");
                Assert(routes[1].Way.Parse(Pad(85,16,1,0,1,0,0,195))?.Percent==67 &&
                    routes[1].Way.Parse(Pad(85,16,1,0,2,0,0,75))==null &&
                    routes.All(r=>r.Way.Parse(Pad(85,101,0,100))==null),"reject receiver level 100");
            }
        }
    }
    public static void Main(){
        Usb(); Wireless(); Cards();MoreUsb();ReceiverChecks();
        var probe=Pad(255,18,5,254,12,4,31,11,1,3,5,0xF5,0x0F);
        Assert(MoreAudio.StingerLevel(probe)?.Percent==95,"voltage calibration");
        probe[9]=5;Assert(MoreAudio.StingerLevel(probe) is {Percent:null,Charging:true},"no estimate on charge");
        probe[9]=6;Assert(MoreAudio.StingerLevel(probe)?.Percent==100,"fully charged");
        probe[9]=3;probe[11]=probe[12]=0;Assert(MoreAudio.StingerLevel(probe)==null,"invalid mV");
        Console.WriteLine("Passed "+count+" audio, identity, session and display checks.");
    }
}

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PeriCell;
using BrimDeck.Core;

internal static class SupportChecks {
    static int count;
    static void Check(bool ok,string what){if(!ok)throw new Exception(what);count++;}
    static HidShape Test(int vendor,int product,int page,int usage,int iface=2,int input=64)=>
        new HidShape(vendor,product,page,usage,iface,input,0,0,new HashSet<byte>(),new HashSet<byte>(),"USB");
    static void Passive()
    {
        var samples=new (HidShape shape,Pushes.Kind expected,byte[] report,int value,string model)[]{
            (Test(0x1D57,0xFA60,10,1),Pushes.Kind.Beken,[3,0x8E,0x40,1,91],91,"AULA SC650"),
            (Test(0x1D57,0xFA62,10,1),Pushes.Kind.Beken,[3,0x85,0x40,1,6],60,"ATTACK SHARK X6"),
            (Test(0x1D57,0xFA65,10,1),Pushes.Kind.Delux,[3,0x30,0x40,1,45],45,"DELUX M900 Pro"),
            (Test(0x1D57,0xFA65,0xFF00,1),Pushes.Kind.InphicZhen,[3,0x71,0x41,3,47],47,"Inphic IN10 Pro"),
            (Test(0x1D57,0xFA65,0xFF00,1),Pushes.Kind.InphicZhen,[3,0x74,0x41,1,27],27,"Inphic IN10 MAX"),
            (Test(0x1D57,0xFA60,10,1),Pushes.Kind.Beken,[3,0x05,0x43,1,7],7,"FURYCUBE F1 Pro / F3"),
            (Test(0x1D57,0xFA60,10,1),Pushes.Kind.Beken,[3,0x10,0x40,6,4],40,"ATTACK SHARK X6 / R1"),
            (Test(0x1D57,0xFA60,10,1),Pushes.Kind.Beken,[3,0x20,0x40,1,52],52,"DELUX M600 Pro"),
            (Test(0x1D57,0xFA60,10,1),Pushes.Kind.Beken,[3,0x95,0x40,1,26],26,"Inphic IN9 Pro"),
            (Test(0x38A6,0x0030,0xFFAB,1),Pushes.Kind.AulaG9,[0xAB,0x47,0x4D,0x86,0,0,59,2],59,"AULA G9"),
            (Test(0x0ECB,0x2088,0xFF13,1),Pushes.Kind.Jbl,[8,81],81,"JBL Quantum 910 Wireless"),
            (Test(0x054C,0x0D5E,0xFF01,0x20),Pushes.Kind.Pulse3D,[0xB0,0,0,75,8],75,"PULSE 3D Wireless Headset"),
            (Test(0x03F0,0x0AC1,0xFF90,1),Pushes.Kind.CloudFlight2,[0xFB,0x13,0,44],44,"HyperX Cloud Flight 2"),
            (Test(0x24AE,0x1905,0xFF00,1),Pushes.Kind.RapooKeyboard,[0xBD,1,0,7,0,0x46,0,1,84,0],84,"Rapoo V700DIY-98"),
            (Test(0x24AE,0x1413,0xFF00,2,1,19),Pushes.Kind.Rapoo,[7,1,0,0,0,0,0,2,62],62,"Rapoo VT7")
        };
        foreach(var (shape,type,bytes,expected,model) in samples){
            Check(PassiveScan.Match(shape,false)==type,"status port "+model);
            Check(PassiveScan.Match(shape,true).HasValue==(Pushes.KindOf(type)==DeviceKind.Keyboard||Pushes.KindOf(type)==DeviceKind.Mouse),"only keys "+model);
            Check(!PassiveScan.Match(shape with{UsagePage=1,Usage=6},false).HasValue,"never ordinary keyboard");
            Check(!PassiveScan.Match(shape with{UsagePage=1,Usage=2},false).HasValue,"never ordinary mouse");
            var reader=new PassiveScan.Level(type,shape.Product);
            var t=DateTime.Now;
            Check(!reader.Accept(new byte[2],t) && !reader.Value.HasValue,"no bogus state "+model);
            if(Pushes.Names(type))Check(!reader.Accept(bytes,t.AddSeconds(-2)) && !reader.Value.HasValue,"confirm initial "+model);
            Check(reader.Accept(bytes,t) && reader.Value.Value.Percent==expected && reader.Name==model,model+" initial");
            Check(!reader.Accept(bytes,t.AddSeconds(1)),"suppress redundant paints");
            Check(!reader.Accept([0xFF,0xFF,0xFF],t.AddSeconds(9)) && reader.Seen==t.AddSeconds(1),"bad input cannot refresh old sample");
        }
        var headset=new PassiveScan.Level(Pushes.Kind.CloudFlight2,0x0AC1);
        var time=DateTime.Now;
        Check(headset.Accept([0xFB,9,1],time) && !headset.Value.Value.Percent.HasValue,"no percent in charge-only message");
        Check(headset.Accept([0x51,2,17],time) && headset.Value.Value.Charging && headset.Value.Value.Percent==17,"combine charge and level");
        Check(headset.Accept([0xFB,10,0],time.AddMinutes(1)) && headset.Value.Value.Asleep && headset.Seen==time,"sleep preserves last time");
        Check(!PassiveScan.Match(Test(0x1D57,0xFA60,10,1,0),false).HasValue,"Beken interface guard");
        Check(!PassiveScan.Match(Test(0x24AE,0x0123,0xFF00,2,0,19),false).HasValue,"no broad Rapoo guess");
        var primary=new ScanResult();
        primary.Add("mouse","Mouse",44,false,"USB","mouse");
        primary.Add("listen-h","Headset",37,false,"USB","headset");
        var m=new MonitorState(new Preferences());m.Merge(primary);var old=m.Last;
        var fresh=new ScanResult();
        fresh.Add("listen-h","Headset",22,true,"USB","headset");
        fresh.Items.AddRange(m.Items.Where(x=>x.Id=="mouse"));
        m.MergeItems(fresh.Items);
        Check(m.Items.Count==2 && m.Items[1].Percent==22 && m.Last==old,"passive update does not drop other devices");
        m.MergeItems(m.Items.Where(x=>!x.Id.StartsWith("listen-")));
        Check(m.Items.Single().Id=="mouse" && m.Last==old,"passive device disconnect drops it immediately");
    }
    static void Xenta()
    {
        var shape=Test(0x1D57,0xFA60,10,1);
        Check(PassiveScan.Match(shape with{InputLength=4},false)==null,"short collection");
        Check(PassiveScan.Match(shape with{InputIds=new HashSet<byte>{1,2}},false)==null,"report 03 absent");
        Check(PassiveScan.Match(shape with{InputIds=new HashSet<byte>{3}},true)==Pushes.Kind.Beken,"status present");
        var start=new DateTime(2026,1,2);
        var receiver=new PassiveScan.Level(Pushes.Kind.Beken,0xFA60);
        bool Feed(double second,byte model,byte pct,byte state=1) =>
            receiver.Accept([3,model,0x40,state,pct],start.AddSeconds(second));
        Check(!Feed(0,0x55,100) && !Feed(.01,0x55,100) && !receiver.Value.HasValue,"false link-up full and duplicate buffer");
        Check(!Feed(2,0x55,41) && Feed(4,0x55,41) && receiver.Value?.Percent==41,"actual reading");
        Check(!Feed(6,0x55,100) && receiver.Value?.Percent==41,"transient 100");
        Check(!Feed(8,0x55,40) && !Feed(10,0x55,101) && !Feed(12,0x55,40) && receiver.Value?.Percent==41,"invalid interrupts confirmation");
        Check(Feed(14,0x55,40) && receiver.Value?.Percent==40,"changed reading confirmed");
        Check(Feed(16,0x20,40) && !receiver.Value.HasValue && Feed(18,0x20,40) && receiver.Name=="DELUX M600 Pro","new mouse same level");
        Check(!receiver.Expire(start.AddSeconds(32)) && receiver.Expire(start.AddSeconds(33)) && receiver.Value.Value.Asleep,"link expired");
        Check(!Feed(34,0x20,100) && !Feed(36,0x20,7) && Feed(38,0x20,7) && receiver.Value?.Percent==7,"confirm on wake");
        Check(!Feed(40,0x20,99,2) && Feed(42,0x20,99,2) && receiver.Value is {Charging:true,Percent:null},"frozen on dock");
        Check(!Feed(44,0x20,100) && Feed(46,0x20,100) && receiver.Value?.Percent==100,"real full battery accepted");
        Check(Feed(48,0xFF,50) && !Feed(50,0xFF,50) && !receiver.Value.HasValue,"unknown model cannot replace known reading");
        Check(!Feed(52,0x24,10) && !Feed(54,0x24,10) && !Feed(56,0x85,9) && !Feed(58,0x85,9) && !receiver.Value.HasValue,"uncertain scale suppressed");
        Check(!Feed(60,0x10,100) && !Feed(62,0x10,5,4) && Feed(64,0x10,5,6) && receiver.Value is {Percent:50,Accuracy:BatteryAccuracy.Steps,Charging:false},"DPI is not charge state");
        Check(!Feed(70,0x10,6) && Feed(100,0x10,6) && receiver.Value.Value.Asleep && Feed(102,0x10,6),"long gap resets candidate");
        foreach(var cable in Pushes.CableNames){
            Check(PassiveScan.Match(shape with{Product=cable.Key},true)==Pushes.Kind.Beken,"known cable "+cable.Value);
            var level=new PassiveScan.Level(Pushes.Kind.Beken,cable.Key);
            byte[] frame=[3,0x55,0x40,1,100];
            Check(!level.Accept(frame,start) && level.Accept(frame,start.AddSeconds(2)) &&
                level.Value is {Percent:null,Charging:true} && level.Name==cable.Value,"no invented cable percentage");
        }
        foreach(var pair in Pushes.BekenNames){
            byte[] data=[3,(byte)pair.Key,0x40,1,(byte)(pair.Key==16?7:70)];
            Check(Pushes.Apply(Pushes.Kind.Beken,null,data,0xFA60)?.Percent==70,"known mouse "+pair.Value);
            data[4]=0;
            Check(!Pushes.Apply(Pushes.Kind.Beken,null,data,0xFA60).HasValue,"unmeasured "+pair.Value);
        }
    }
    static void Boards()
    {
        const string common="3554:FA09", shared="258A:01BB";
        var shape=Test(0x3554,0xFA09,0xFF02,2,1,20) with {OutputLength=20,OutputIds=new HashSet<byte>{19}};
        Check(SharedBoards.CanUse(shape) && !SharedBoards.CanUse(shape with{OutputLength=21}) &&
            !SharedBoards.CanUse(shape with{UsagePage=1,Usage=6}) && !SharedBoards.CanUse(shape with{Product=123}) &&
            !SharedBoards.CanUse(shape with{OutputIds=new HashSet<byte>{20}}),"specific keyboard collection");
        byte[] Frame(params byte[] bytes){
            var r=new byte[20];bytes.CopyTo(r,0);r[19]=(byte)r.Sum(b=>(int)b);return r;
        }
        foreach(var pair in SharedBoards.Models){
            int code=pair.Key;
            var frame=Frame(19,5,1,0,10,(byte)(code>>16),0,0,0,(byte)(code>>8),(byte)code);
            Check(SharedBoards.Identify(common,frame)==pair.Value,"identity "+pair.Value);
            frame[19]++;
            Check(SharedBoards.Identify(common,frame)==null,"bad checksum "+pair.Value);
            Check(ModelRow.All.Any(r=>r.Name==pair.Value && r.Ids.Contains(common)),"indexed keyboard "+pair.Value);
        }
        var reused=Frame(19,5,1,0,10,10,0,0,0,0,0x18);
        Check(SharedBoards.Identify(common,reused)=="MCHOSE G98 V2" && SharedBoards.Identify(shared,reused)=="Valkyrie VK99 Pro","scope per receiver");
        Check(SharedBoards.Identify("1234:ABCD",reused)==null && SharedBoards.Identify(common,SharedBoards.Request(5))==null,"reject unknown and echo");
        Check(SharedBoards.Identify(common,Frame(19,5,1,0,10,3,0,0,0,3,6))=="RK M70","RK identity");
        var level=Frame(19,0x4A,1,0,2,95,0x10);
        var push=Frame(19,0x0A,1,0,4,5,22,0);
        Check(SharedBoards.Level(common,level,"AULA F75") is {Percent:95,Charging:true} &&
          SharedBoards.Level(common,push,null) is {Percent:22,Charging:false},"push and level");
        for(int i=0;i<20;i++){
            var bad=(byte[])level.Clone();bad[i]^=0x80;
            Check(SharedBoards.Level(common,bad,null)==null,"single-bit fault byte "+i);
            Check(SharedBoards.Level(common,level.Take(i).ToArray(),null)==null,"truncation byte "+i);
        }
        Check(SharedBoards.Level(common,Frame(19,74,1,0,2,0,0),null)==null &&
            SharedBoards.Level(common,Frame(19,74,1,0,2,255,0),null)==null &&
            SharedBoards.Level(common,Frame(19,74,1,0,2,88,0x22),"MCHOSE G75 Pro")==null &&
            SharedBoards.Level(common,Frame(19,74,1,0,2,100,0x11),"MCHOSE G75 Pro") is {Percent:100,Charging:false},"flags, sleep and range");
        int writes=0;
        var value=SharedBoards.Read(common,(frame,timeout,accept)=>{
            writes++;Check(accept(frame)==false,"request loopback");
            Check(!accept(push) && accept(reused),"push before identity");
            return reused;
        });
        Check(writes==1 && value is {Percent:22,Model:"MCHOSE G98 V2"},"no redundant query");
        value=SharedBoards.Read(common,(frame,timeout,accept)=>{
            if(frame[1]==5)return null;
            accept(level);return level;
        });
        Check(value is {Percent:95,Model:null},"unknown model retains valid level");
    }
    static void Catalog()
    {
        var empty=new List<string>();
        foreach(var row in ModelRow.All){
            Check(!string.IsNullOrWhiteSpace(row.Tip) && !string.IsNullOrWhiteSpace(row.Name),"missing catalog note");
            Check(new[]{"本机实测","协议适配","待验证","仅识别","系统电量","随附组件"}.Contains(row.Status),row.Name+" status");
            foreach(string id in row.Ids.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries))
                Check(Regex.IsMatch(id,"^[A-F0-9]{4}:[A-F0-9]{4}$"),"bad id "+id);
        }
        foreach(var term in new[]{"迈从 耳机","狼蛛 F75","黑爵 AJ179","竹林鸟","荣耀","华为","红米","漫步者 耳机","vivo","音箱","一加","前行者","达摩鲨 M3","雷柏 A83","英菲克","多彩","声阔","罗技 鼠标","索尼","玄熊猫","西伯利亚 T7","飞智"})
            Check(ModelRow.Search(term,empty).Any(),"missing "+term);
        Check(ModelRow.Search("03F0:0B92",empty).Single().Status=="仅识别","wired HyperX not supported");
        Check(ModelRow.Search("X9",empty,"耳机").All(x=>x.Kind=="音箱" || x.Kind=="耳机"),"filter");
        Check(ModelRow.Search("",empty,"鼠标").All(x=>x.Kind=="键鼠" || x.Kind=="鼠标"),"mouse category");
        Check(ModelRow.Search("迈从",empty,"耳机").Any(x=>x.Ids.Contains("3837:6011")),"V9 Pro 2");
        Check(ModelRow.Search("华为FreeBudsPro3",empty,"耳机").Any(x=>x.Status=="协议适配"),"Huawei spelling");
        foreach(string term in new[]{"英菲克IN10MAX","攻鲨X11SE","多彩Ｍ６００Ｐｒｏ","狼蛛F99Pro","迈从G75Pro","珂芝K75Lite","灵宝K98","FURYCUBE G13S","旋风黑鲨V3X"})
            Check(ModelRow.Search(term,empty).Any(x=>x.Status=="协议适配"),"mixed search "+term);
        foreach(var name in Pushes.BekenNames.Values)
            Check(ModelRow.All.Any(r=>r.Name==name && r.Ids.Contains("1D57:FA60")),"indexed mouse "+name);
        foreach(var cable in Pushes.CableNames)
            Check(ModelRow.All.Any(r=>r.Status=="仅识别" && r.Ids.Contains("1D57:"+cable.Key.ToString("X4"))),"cable status "+cable.Value);
        Check(ModelRow.Search("vivo TWS4",empty,"耳机").Any(),"vivo model");
        Check(ModelRow.Search("FreeBuds 5i",empty,"耳机").Any(x=>x.Status=="系统电量"),"FreeBuds 5i exception");
        Check(ModelRow.Search("0BDA:FFD5",empty).Any(x=>x.Name.Contains("M3 8K")),"Realtek catalog");
        Check(!ModelRow.Search("1915:FFD5",empty).Any(),"avoid unsupported Nordic ID");
        Check(ModelRow.Search("20BC:5191",empty).Count()==0,"excluded controller ID");
        void Includes(string code,string name) {
            Check(ModelRow.All.Any(row=>row.Ids.Split(' ').Contains(code) && row.Name==name),name+" "+code);
        }
        foreach(var p in DarmosharkMice.RealtekMice)Includes("0BDA:"+p.Key.ToString("X4"),p.Value);
        foreach(var p in DarmosharkMice.NordicMice)Includes("1915:"+p.Key.ToString("X4"),p.Value);
        foreach(var p in RkKeyboard.Cables)Includes("258A:"+p.Product.ToString("X4"),p.Name);
        foreach(var p in RkKeyboard.Gcome.Where(g=>g.Name!=null))Includes("19F5:"+p.Product.ToString("X4"),p.Name);
        foreach(var p in AdditionalProfiles.MiceAudio)Includes("3837:"+p.Key.ToString("X4"),p.Value);
        foreach(var p in AtkHeadsets.SerialProducts)Includes("373B:"+p.Product.ToString("X4"),p.Name);
        foreach(var p in AulaMice.Models){
            Includes("38A6:"+p.Cable.ToString("X4"),p.Name);
            if(p.Receiver>0)Includes("38A6:"+p.Receiver.ToString("X4"),p.Name);
        }
        foreach(var row in ModelRow.All.Where(x=>x.Ids.StartsWith("363C:") && x.Name.StartsWith("AJAZZ ")))
            foreach(string id in row.Ids.Split(' '))Check(AjazzDevices.AhubModel(Convert.ToInt32(id.Substring(5),16))==row.Name,"AHUB match "+id);
        Console.WriteLine(ModelRow.All.Length+" catalog entries. "+ModelRow.All.Count(r=>r.Kind=="耳机")+" headphone rows including multiple transports and recognition-only entries.");
    }
    public static int Main(){
        try{Passive();Xenta();Boards();Catalog();Console.WriteLine("Passed "+count+" passive reader and catalog checks.");return 0;}
        catch(Exception e){Console.WriteLine("FAILED after "+count+" checks. "+e.GetType().Name+" "+e.Message);return 1;}
    }
}

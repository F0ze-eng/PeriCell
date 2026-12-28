using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using PeriCell;

class StateChecks
{
    static int count;
    static void Assert(bool v,string msg) {if(!v) throw new Exception("check failed: "+msg);count++;}
    static ScanResult Examples() {
        var r=new ScanResult();
        r.Add("mouse","Mouse",68,false,"HID","mouse");
        r.Add("keys","Keyboard",83,true,"USB","keyboard");
        r.Add("phone","Phone",11,null,"Windows 蓝牙","phone");
        r.Add("phone","duplicate",9,false,"Windows 蓝牙","phone");
        r.Add("off","Unavailable",-1,false,"HID","other");
        r.Add("bad","Invalid",150,false,"HID","other");
        return r;
    }
    static void Logic() {
        var opt=new Preferences();
        var st=new MonitorState(opt);
        var r=Examples();
        st.Merge(r);
        Assert(opt.DockOnTaskbar && opt.Mode=="gear" && st.Targets().Count==2,"two inline readings by default");
        opt.Mode="keys";
        Assert(st.Items.Count==3 && st.Visible.Count==3,"drop invalid and duplicate entries");
        Assert(st.Targets().Single().Id=="mouse","key/mouse first");
        Assert(st.NewAlerts().Single().Id=="phone" && st.NewAlerts().Count==0,"alert once");
        opt.Mode="min"; Assert(st.Targets().Single().Percent==11,"all minimum");
        opt.Mode="separate"; Assert(st.Targets().Count==2,"two badges");
        opt.Mode="all"; Assert(st.Targets().Count==3,"all badges");
        opt.Mode="rotate"; st.Position=5; Assert(st.Targets().Single().Id=="phone","rotation");
        opt.Mode="pin"; opt.Pinned="keys"; Assert(st.Targets().Single().Id=="keys","pin");
        opt.Pinned="missing"; Assert(st.Targets().Count==0,"do not substitute a different pinned device");
        opt.OnlyKeys=true; Assert(st.Visible.Count==2,"filter");
        opt.Mode="keys";opt.OnlyKeys=false;
        var r2=new ScanResult();r2.Add("keys","Keyboard",90,true,"USB","keyboard");st.Merge(r2);
        Assert(st.Targets().Single().Id=="keys" && st.Items.Count==1,"drop disconnected devices on the next scan");
        Assert(!st.Report().Contains("Mouse") && !st.Report().Contains("Phone"),"no history in diagnostics");
        st.Merge(new ScanResult()); Assert(st.Items.Count==0 && st.Targets().Count==0,"all disconnected");
        st.Merge(Examples()); Assert(st.Items.Count==3,"reconnect");
        var phone=st.Items.Single(x=>x.Id=="phone"); phone.Percent=21; st.NewAlerts(); phone.Percent=20;
        Assert(st.NewAlerts().Count==0,"hysteresis");
        phone.Percent=28;st.NewAlerts();phone.Percent=17;Assert(st.NewAlerts().Count==1,"rearm");
        phone.Charging=true; Assert(st.NewAlerts().Count==0,"never alert charging");
        phone.Charging=false; phone.Cached=true; Assert(st.NewAlerts().Count==0,"never alert from stale data");
        opt.Low=0; phone.Cached=false; Assert(st.NewAlerts().Count==0,"alerts disabled");
        var p=Path.Combine(Preferences.Folder,"settings.json");
        Directory.CreateDirectory(Preferences.Folder);
        opt.Mode="separate";opt.Seconds=30;opt.Save();opt.Save();var read=Preferences.Read();
        Assert(read.Seconds==30 && read.Mode=="separate" && read.DockOnTaskbar,"settings round trip");
        opt.DockOnTaskbar=false;opt.Save();
        Assert(!Preferences.Read().DockOnTaskbar,"remember tray preference");
        File.WriteAllText(p,@"{""Seconds"":60,""Low"":20,""Mode"":""separate"",""Pinned"":"""",""OnlyKeys"":false}");
        read=Preferences.Read();
        Assert(read.DockOnTaskbar && read.Mode=="gear" && !read.OnlyKeys && read.EarbudDetails,"upgrade existing v1.0 preferences");
        File.WriteAllText(p,@"{""Seconds"":2,""Low"":101,""Mode"":""bad""}");
        read=Preferences.Read();Assert(read.Realtime && read.Low==20 && read.Mode=="gear","reject out of range preferences");
        File.WriteAllText(p,"<broken");Assert(Preferences.Read().Realtime,"corrupt settings");
        opt.Seconds=1;opt.Save();Assert(Preferences.Read().Realtime && !File.ReadAllText(p).Contains("Realtime"),"explicit live refresh");
        foreach(int n in new[]{15,30,60,120,300}){opt.Seconds=n;opt.Save();Assert(Preferences.Read().Seconds==n && !Preferences.Read().Realtime,"preserve interval "+n);}
        File.Delete(p);
    }
    static void Taskbar() {
        var bar=new BandRect(0,1032,1920,48);
        var safe=BarPosition.SafeLeft(bar,new BandRect(649,1032,489,48),1663,1);
        var fit=BandLayout.Fit(bar,1663,safe,1,2);
        Assert(fit.Valid && fit.Box.L==1503 && fit.Box.R==1657 && fit.Box.T==1038 && fit.Box.B==1074,"right before notification area");
        Assert(fit.Shown==2 && !fit.Stack && fit.Remainder==0,"standard two-device band");
        fit=BandLayout.Fit(bar,1663,safe,1,3);
        Assert(fit.Shown==3 && fit.Box.L==1492 && fit.Box.R==1657 && !fit.Stack,"mouse, keyboard and headphones in selected strip");
        fit=BandLayout.Fit(bar,1663,1556,1,2);
        Assert(fit.Stack && fit.Shown==2 && fit.Box.L>=1556 && fit.Box.R<1663,"two rows on narrow bar");
        Assert(!BandLayout.Fit(bar,1663,1595,1,2).Valid,"narrower still falls back to tray");
        Assert(!BandLayout.Fit(bar,1663,1663,1,2).Valid,"no space");
        safe=BarPosition.SafeLeft(bar,new BandRect(345,1032,1318,48),1663,1);
        Assert(!BandLayout.Fit(bar,1663,safe,1,2).Valid,"no draw on full centered app group");
        Assert(!BandLayout.Fit(new BandRect(0,0,48,1080),100,0,1,2).Valid,"vertical bar falls back to tray");
        Assert(!BandLayout.Fit(bar,0,0,1,2).Valid,"no anchor");
        Assert(!BandLayout.Fit(bar,1663,1300,1,0).Valid,"zero visible devices");
        fit=BandLayout.Fit(bar,1663,1200,1,9);
        Assert(fit.Shown==5 && fit.Remainder==4 && fit.Box.L>=1200,"overflow summary");
        var mon=new BandRect(0,0,1920,1080);
        Assert(BarPosition.Covers(mon,mon) && BarPosition.Covers(new BandRect(-1,-1,1922,1082),mon),"fullscreen covered");
        Assert(!BarPosition.Covers(new BandRect(0,0,1920,1032),mon),"maximized still shows taskbar");
        Assert(!BarPosition.Covers(new BandRect(-1920,0,1920,1080),mon),"fullscreen on another display");
        Assert(BarPosition.MenuHost("StartMenuExperienceHost") && BarPosition.MenuHost("SearchHost") &&
            BarPosition.MenuHost("SearchApp") && BarPosition.MenuHost("ShellExperienceHost"),"Start and search hosts");
        Assert(!BarPosition.MenuHost("Game") && !BarPosition.MenuHost("OtherSearchHost") &&
            !BarPosition.MenuHost("ApplicationFrameHost"),"never exempt unrelated full-screen apps");
        var local=new BandRect(0,0,1920,48);
        Assert(TaskbarSurface.Fits(local,new BandRect(1503,6,154,36)) &&
            TaskbarSurface.Fits(local,new BandRect(0,0,77,48)),"client coordinates in strip");
        foreach(var outside in new[]{new BandRect(-1,0,154,36),new BandRect(1503,13,154,36),
            new BandRect(1850,3,77,36),new BandRect(1503,-3,154,36),new BandRect(1503,6,0,36),
            new BandRect(1503,1038,154,36)})Assert(!TaskbarSurface.Fits(local,outside),"no off-taskbar child");
        foreach(double scale in new[]{1.0,1.25,1.5,1.75,2.0,2.25,2.5,3.0}) {
            var area=new BandRect(-3840,0,3840,(int)(48*scale));
            int edge=-256;
            var full=BandLayout.Fit(area,edge,-2300,scale,2);
            Assert(full.Valid && !full.Stack && full.Shown==2 && full.Box.R==edge-(int)Math.Round(6*scale),"dpi "+scale);
            for(int count=1;count<=11;count++)
                for(int space=0;space<1400;space+=13) {
                    var plan=BandLayout.Fit(area,edge,edge-space,scale,count);
                    if(!plan.Valid) continue;
                    if(plan.Box.L<edge-space || plan.Box.R>=edge || plan.Box.T<area.T || plan.Box.B>area.B ||
                       plan.Shown<1 || plan.Shown>count || plan.Shown>5 || plan.Shown+plan.Remainder>count ||
                       (plan.Stack && plan.Shown!=2)) throw new Exception("invalid band geometry");
                }
        }
        var st=new MonitorState(new Preferences());
        Assert(TaskbarBand.ForBand(st).Count==0,"no fake devices at startup");
        var snap=new ScanResult();
        snap.Hardware.AddRange(new[]{"046D:C54D","3151:502F"});
        snap.Add("phone","Other",31,false,"Windows","phone");
        st.Merge(snap);
        var cells=TaskbarBand.ForBand(st);
        Assert(cells.Count==0,"receivers alone never create icons");
        Assert(st.Items.Count==1 && st.NewAlerts().Count==0,"no phone fallback");
        snap.Add("keys","Keyboard",100,false,"USB","keyboard");st.Merge(snap);
        cells=TaskbarBand.ForBand(st);
        Assert(cells.Count==1 && cells[0].Percent==100 && cells[0].Kind=="keyboard","only keyboard awake");
        snap.Add("m","Mouse",64,false,"HID","mouse");st.Merge(snap);
        cells=TaskbarBand.ForBand(st);
        Assert(cells.Count==2 && cells[0].Percent==64 && cells[1].Percent==100,"mouse wakes");
        st.Merge(new ScanResult());cells=TaskbarBand.ForBand(st);
        Assert(cells.Count==0,"no stale keyboard or mouse");
        st.Options.Mode="pin";st.Options.Pinned="absent";
        Assert(TaskbarBand.ForBand(st).Count==0,"pinned offline device has no substitute");
    }
    static void Protocols() {
        var empty=new List<string>();
        Assert(ModelRow.Search(@"USB\VID_046D&PID_C54D",empty).Count()==2,"narrow VID/PID");
        Assert(ModelRow.Search("VID_046D&PID_C54D",empty).Any(m=>m.Name.Contains("PRO X 2")),"receiver search");
        Assert(ModelRow.Search("3151502f",empty).Single().Name=="VGN Neon75","Neon wired");
        Assert(ModelRow.Search("雷蛇 viper",empty).Any(),"aliases");
        Assert(ModelRow.Search("xyz-no-device-xyz",empty).Count()==0,"empty search");
        Assert(ModelRow.Search("vt9 pro",empty).Any(x=>x.Ids.Contains("24AE:1205")),"Rapoo ids");
        Assert(ModelRow.Search("罗技",empty).Any(),"Chinese search");
        var t=typeof(Rapoo);
        var map=(System.Collections.IDictionary)t.GetField("Map",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
        Assert(map.Count>=140,"Rapoo table");
        bool charging; byte[] a=new byte[19]; a[0]=7; a[7]=2; a[8]=61;a[18]=0x82;
        Assert(Rapoo.Decode(a,false,out charging)==61 && charging,"VT charge");
        a[18]=0; Assert(Rapoo.Decode(a,false,out charging)<0,"VT sleeping");
        a[1]=2;a[8]=1; Assert(Rapoo.Decode(a,false,out charging)<0,"VT cable placeholder");
        Assert(Rapoo.Decode(new byte[]{0xBB,0xB0,0,0,0,1,53},true,out charging)==53 && !charging,"old VT");
        Assert(Rapoo.Decode(new byte[]{0xBB,0xB0,0,0,0,2,127},true,out charging)<0,"old VT placeholder");
        var s=new byte[65];s[7]=3;s[2]=31;s[3]=47;
        Assert(Rongyuan.Level(s,true,false)==47 && Rongyuan.Level(s,false,false)==31,"two device receiver");
        s[4]=1; Assert(Rongyuan.Level(s,false,false)<0,"sleep bit");
        s[5]=1; Assert(Rongyuan.Level(s,true,false)<0,"mouse sleep bit");
        s[4]=s[5]=0;s[7]=0;Assert(Rongyuan.Level(s,false,false)<0,"unpaired");
        s[1]=0xf7;Assert(Rongyuan.Level(s,true,true)<0,"command echo");
        Assert(HidTransport.ToPercent(128,0,255)==50 && HidTransport.ToPercent(2,1,5)==25,"HID scaling");
        Assert(HidTransport.ToPercent(255,0,100)<0 && HidTransport.ToPercent(1,0,0)<0,"HID invalid");
        var r=new byte[78]; r[0]=0x31; r[54]=0x17;
        Assert(Gamepads.SonyLevel(r,true,true,false,out charging)==75 && charging,"DualSense");
        r[54]=0xA1;Assert(Gamepads.SonyLevel(r,true,true,false,out charging)<0,"reject fault");
        r[54]=0x20;Assert(Gamepads.SonyLevel(r,true,true,false,out charging)==100 && !charging,"charge complete");
        r[0]=1;r[30]=0x14;Assert(Gamepads.SonyLevel(r,false,false,false,out charging)==45 && charging,"DS4");
        r[31]=4;Assert(Gamepads.SonyLevel(r,false,false,true,out charging)<0,"DS4 receiver asleep");
        Assert(Gamepads.SonyLevel(r,true,true,false,out charging)<0,"reject short BT");
        var hs=new ScanResult();
        typeof(Headsets).GetMethod("Parse",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{
            @"{""devices"":[{""device"":""Wireless"",""battery"":{""status"":""BATTERY_AVAILABLE"",""level"":0}},{""battery"":{""status"":""BATTERY_CHARGING"",""level"":-1}},{""battery"":{""status"":""BATTERY_AVAILABLE"",""level"":101}},{""battery"":{""status"":""BATTERY_UNAVAILABLE"",""level"":80}},{""battery"":{""status"":""BATTERY_CHARGING"",""level"":77}}]}",hs});
        Assert(hs.Items.Count==2 && hs.Items[0].Percent==0 && hs.Items[1].Charging==true && hs.Items[1].Percent==77,"headset status");
        for(int i=0;i<=100;i++) {
            var sample=new Reading{Percent=i,Kind=(i%2==0)?"keyboard":"mouse"};
            using(var icon=Badge.Make(sample,20))Assert(icon.Width>=16,"badge width");
        }
        foreach(string tier in new[]{"高","中","低","极低"})
            using(var icon=Badge.Make(new Reading{Percent=20,Kind="gamepad",Tier=tier},20)) Assert(icon.Height>=16,"grade badge");
    }
    [STAThread] static void Main() {
#if TESTS
        Logic();Taskbar();Protocols();
        Console.WriteLine("Passed "+count+" app logic, taskbar, packet parsing and icon checks.");
#else
        throw new Exception("Compile tests with /define:TESTS");
#endif
    }
}

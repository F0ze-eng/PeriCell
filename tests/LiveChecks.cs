using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PeriCell;
using BrimDeck.Core;

static class LiveChecks
{
    static int checks;
    static Dispatcher ui;
    static void Check(bool ok,string label)
    {
        if(!ok)throw new Exception(label);
        checks++;
    }
    static void Until(Func<bool> condition,string name)
    {
        var time=Stopwatch.StartNew();
        do {
            var frame=new DispatcherFrame();
            ui.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));
            Dispatcher.PushFrame(frame);
            if(condition()){checks++;return;}
            Thread.Sleep(1);
        }while(time.ElapsedMilliseconds<4000);
        throw new Exception("timeout "+name);
    }
    static LiveInventory Fixture()
    {
        string[] paths={@"\\?\hid#vid_046d&pid_c54d&mi_00#a",@"\\?\hid#vid_046d&pid_c54d&mi_01#b",
            @"\\?\hid#vid_3151&pid_502f&mi_02#a",@"\\?\hid#vid_3151&pid_502f&mi_03#b",
            @"\\?\hid#vid_046d&pid_c232#d",@"\\?\hid#vid_03f0&pid_0b92#x","no-vid"};
        return new LiveInventory(paths,(id,p)=>id=="046DC54D" && p.Contains("mi_01"),
            (id,p)=>id=="3151502F" && p.Contains("mi_02"));
    }
    static ScanResult Packet(string id,int value,string kind)
    {
        var r=new ScanResult();
        if(value>=0)r.Add(id,id,value,false,"report",kind);
        return r;
    }
    static void Models()
    {
        var groups=Fixture();
        Check(groups.Logi.Length==2 && groups.Neon.Length==2 && groups.Other.Length==3,"whole receiver groups");
        Check(groups.Logi.Concat(groups.Neon).Concat(groups.Other).Distinct().Count()==groups.All.Length,"no concurrent ownership");
        Check(groups.FastCodes.SequenceEqual(new[]{"046D:C54D","3151:502F"}),"mapped IDs");
        var cache=new LiveReadings();
        cache.Replace(ReadGroup.Logitech,Packet("m",78,"mouse"));
        cache.Replace(ReadGroup.Neon,Packet("k",80,"keyboard"));
        cache.Replace(ReadGroup.Radio,Packet("bt-a",55,"headset"));
        var snapshot=cache.Combine(groups.FastCodes,false);
        Check(snapshot.Items.Count==3 && cache.Combine(groups.FastCodes,true).Items.Count==2,"filters");
        cache.Replace(ReadGroup.Logitech,Packet("m",77,"mouse"));
        var changed=cache.Combine(groups.FastCodes,false);
        Check(!LiveReadings.Unchanged(snapshot.Items[0],changed.Items[0]) &&
            LiveReadings.Unchanged(snapshot.Items[1],changed.Items[1]),"only changed value repaints");
        var current=Packet("m",77,"mouse").Items[0];current.Seen=DateTime.Now.AddHours(1);
        Check(LiveReadings.Unchanged(current,changed.Items[0]),"unchanged fresh sample need not re-create controls");
        current.Charging=true;
        Check(!LiveReadings.Unchanged(current,changed.Items[0]),"charging is a visible change");
        cache.Replace(ReadGroup.Radio,new ScanResult());
        Check(cache.Combine(groups.FastCodes,false).Items.All(d=>d.Kind!="headset"),"negative result removes one source");
        var late=Packet("listen-ear",15,"headset");
        cache.Replace(ReadGroup.Other,late);
        Check(cache.Combine(groups.FastCodes,false).Items.Count==2,"no stale listener replay");
        cache.Clear();Check(!cache.Combine(groups.FastCodes,false).Items.Any(),"clear on mode change");
        var route=new Logitech.Route{Name="Mouse",Kind="mouse",Identified=DateTime.UtcNow};
        Check(route.Current(route.Identified.AddSeconds(44)) && !route.Current(route.Identified.AddSeconds(45)) &&
            !route.Current(route.Identified.AddSeconds(-1)),"short-lived identity cache only");
        var key=Packet("k",75,"keyboard");
        Check(LiveRefresh.OtherInterval(key)==1000,"active keys poll every second");
        var heavy=Packet("audio",78,"headset");heavy.Items[0].Source="HeadsetControl";
        Check(LiveRefresh.OtherInterval(heavy)>=5000,"bound external helper");
        var s=new MonitorState(new Preferences());s.Merge(key);
        var view=new PanelView(s);view.Rebuild();
        var original=view.Child;s.Last=s.Last.AddSeconds(1);view.UpdateStamp();
        Check(Object.ReferenceEquals(view.Child,original),"stamp update keeps controls");
    }
    static void IndependentUpdates()
    {
        var stopMouse=new ManualResetEventSlim();
        var stopAudio=new ManualResetEventSlim();
        int mouseCalls=0,keyCalls=0,radioCalls=0,parts=0,manual=0;
        long now=10000;
        bool paired=true;
        var delivered=new List<ScanResult>();
        var opt=new Preferences();
        ScanResult Scan(ReadGroup group,LiveInventory devices,bool byHand,bool keys,bool split,bool reset){
            if(byHand)Interlocked.Increment(ref manual);
            if(group==ReadGroup.Logitech){
                int seq=Interlocked.Increment(ref mouseCalls);
                if(seq==1)stopMouse.Wait(5000);
                return Packet("mouse",seq==1?87:seq==2?-1:71,"mouse");
            }
            if(group==ReadGroup.Neon)return Packet("keys",90-Interlocked.Increment(ref keyCalls),"keyboard");
            if(group==ReadGroup.Radio){
                Interlocked.Increment(ref radioCalls);
                var devicesNow=new List<Bluetooth.Device>();
                if(paired)devicesNow.Add(new Bluetooth.Device{Id="bt-original",Level=53,Online=true,Kind="headset",Name="Online"});
                return new ScanResult{ConnectedRadio=devicesNow};
            }
            return new ScanResult();
        }
        Dictionary<string,BluetoothExtras.Measurement> Rich(List<Bluetooth.Device> active,bool a,bool b,bool c)
        {
            if(Interlocked.Increment(ref parts)==1)stopAudio.Wait(5000);
            return new Dictionary<string,BluetoothExtras.Measurement>{{"bt-original",new BluetoothExtras.Measurement{
                Source="test",Parts=new[]{new PartBattery(BatteryPart.Left,37,false)}}}};
        }
        using(var live=new LiveRefresh(ui,delivered.Add,x=>Fixture(),Scan,()=>now,Rich)) {
            live.Request(opt,false,false);
            Until(()=>delivered.Count>0 && delivered.Last().Items.Count==2 && parts>0 && mouseCalls>0,"slow readers isolated");
            Check(delivered.Last().Items.Any(x=>x.Id=="bt-original" && x.Percent==53),"Windows value before parts");
            for(int i=0;i<15;i++)live.Pulse();
            Check(keyCalls==1 && radioCalls==1 && mouseCalls==1,"no double polling");
            paired=false;now+=1000;live.Pulse();
            Until(()=>delivered.Last().Items.Count==1 && delivered.Last().Items.Single().Percent==88,"radio disconnect during pending extra read");
            Check(mouseCalls==1 && radioCalls==2,"no overlapping mouse read");
            stopAudio.Set();
            stopMouse.Set();
            Until(()=>!live.Pending,"drain");
            Check(delivered.Last().Items.All(x=>x.Id!="bt-original") && delivered.Last().Items.Any(x=>x.Id=="mouse"),"late earbud packet rejected");
            now+=1000;live.Pulse();Until(()=>!live.Pending,"2nd mouse read");
            Check(!delivered.Last().Items.Any(x=>x.Id=="mouse"),"drop silent mouse");
            now+=1000;live.Pulse();Until(()=>!live.Pending,"3rd mouse read");
            Check(delivered.Last().Items.Any(x=>x.Percent==71),"wakes with new reading");
            live.Request(opt,true,false);Until(()=>!live.Pending,"manual");
            Check(manual==4,"manual bypass of timing without duplicate transactions");
            int count=delivered.Count;
            live.Invalidate();now+=2200;live.Pulse();live.OnReport();
            Check(delivered.Count==count,"blocked before inventory change");
            live.Request(opt,false,true);Until(()=>!live.Pending,"new inventory");
            Check(delivered.Count>count,"restarted after hotplug");
            live.Stop();count=delivered.Count;live.Pulse();live.OnReport();
            Check(delivered.Count==count && !live.Active,"switch back to timed mode");
        }
        stopMouse.Dispose();stopAudio.Dispose();
    }
    [STAThread] static int Main()
    {
        try {
            ui=Dispatcher.CurrentDispatcher;
            ThreadPool.GetMinThreads(out int workers,out int io);
            ThreadPool.SetMinThreads(Math.Max(8,workers),io);
            Models();IndependentUpdates();
            Console.WriteLine("Passed "+checks+" live dispatch, latency isolation, hotplug and stale-response checks.");
            return 0;
        } catch(Exception e){Console.WriteLine(e);return 1;}
    }
}

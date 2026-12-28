using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using BrimDeck.Core;
using PeriCell;

internal static class ConnectionChecks
{
    static int passed;
    static void Check(bool ok,string label){
        if(!ok)throw new InvalidOperationException(label);
        passed++;
    }
    static ScanResult Sample(bool mouse,bool keys,bool headphones,bool phone)
    {
        var r=new ScanResult();
        // Physical receivers stay plugged in for every transition.
        r.Hardware.AddRange(new[]{"046D:C54D","3151:502F","03F0:0B92"});
        if(mouse)r.Add("m","ProbeMouse",87,false,"HID++","mouse");
        if(keys)r.Add("k","ProbeKeys",100,false,"USB","keyboard");
        if(headphones)r.AddParts("bt-h","ProbeBuds","BT",[
            new PartBattery(BatteryPart.Left,14,false),new PartBattery(BatteryPart.Right,83,false)]);
        if(phone)r.Add("bt-p","ProbePhone",76,false,"Windows","phone");
        return r;
    }
    static IEnumerable<string> Labels(DependencyObject node)
    {
        if(node is TextBlock label)yield return label.Text;
        else foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            foreach(string line in Labels(child))yield return line;
    }
    static void Display()
    {
        foreach(string mode in new[]{"pin","keys","separate","gear","all","min","rotate","audio"})
        foreach(bool only in new[]{true,false}){
            var state=new MonitorState(new Preferences{Mode=mode,OnlyKeys=only,Pinned="m",Low=20});
            var view=new PanelView(state);
            state.Merge(Sample(true,true,true,true));
            Check(state.Items.Count==4,"initial data");
            view.Rebuild();
            Check(Labels(view).Contains("ProbeMouse"),"visible online mouse");
            state.Merge(Sample(false,true,false,false));
            Check(state.Visible.Single().Id=="k","single remaining device");
            bool empty=mode=="audio" || mode=="pin";
            Check(state.Targets().Count==(empty?0:1),"mode after removal "+mode);
            Check(TaskbarBand.ForBand(state).All(d=>d.Id=="k"),"no USB placeholder "+mode);
            Check(!state.NewAlerts().Any(),"disconnected ear cannot notify");
            Check(!state.Report().Contains("ProbeMouse") && !state.Report().Contains("ProbeBuds"),"no stale report");
            foreach(string page in new[]{"home","details"}){
                view.Page=page;view.Rebuild();
                var text=String.Join(" ",Labels(view));
                Check(text.Contains("ProbeKeys") && !text.Contains("ProbeMouse") && !text.Contains("ProbeBuds") &&
                    !text.Contains("ProbePhone"),"visible card list "+page);
            }
            state.Merge(Sample(false,false,false,false));
            Check(state.Visible.Count==0 && !state.Targets().Any() && !TaskbarBand.ForBand(state).Any(),"all disconnected "+mode);
            state.Merge(Sample(true,true,true,true));
            Check(state.Visible.Count==(only?2:4),"reconnect "+mode);
            if(mode=="pin")Check(state.Targets().Single().Id=="m","pin preserved");
            if(!only)Check(state.NewAlerts().Single().Id=="bt-h","fresh ear reading on reconnect");
        }
        var s=new MonitorState(new Preferences{Mode="all"});
        var values=new ScanResult();
        values.Add("zero","Zero",0,false,"test","mouse");
        values.AddPower("dc","Powered","test","headset");
        values.AddCached("bt","Bluetooth",41,null,"connected","keyboard",DateTime.Now.AddSeconds(-10));
        s.Merge(values);
        Check(s.Visible.Count==3 && s.NewAlerts().Single().Id=="zero","zero percent and external power are real states");
        s.Merge(new ScanResult());
        Check(!s.Visible.Any() && !s.NewAlerts().Any(),"cached, empty battery and power-only all disappear on removal");
    }
    static void Radio()
    {
        Guid g=Guid.NewGuid();
        var d=new Bluetooth.Device{Id="bt-"+g.ToString("N"),Online=true,Classic=0x1133557799aa,Le=0x223344556677};
        var c=new BluetoothLinks.Snapshot{Complete=true};
        var l=new BluetoothLinks.Snapshot{Complete=true};
        Check(!BluetoothLinks.Live(d,c,l),"paired but disconnected");
        l.Add(Guid.Empty,"22:33:44:55:66:77");
        Check(BluetoothLinks.Live(d,c,l),"LE link from address");
        d.Online=false;
        Check(!BluetoothLinks.Live(d,c,l),"no matching live PnP root");
        d.Online=true;
        d.Le=0;
        Check(!BluetoothLinks.Live(d,c,l),"other address must not leak");
        c.Add(g,null);
        Check(BluetoothLinks.Live(d,c,l),"matching container");
        c=new BluetoothLinks.Snapshot();
        Check(BluetoothLinks.Live(d,c,l),"old systems use direct live flags");
        c.Complete=true;l.Complete=false;
        Check(!BluetoothLinks.Live(d,c,l),"unrelated API outage cannot mask known disconnect");
        c.Add(Guid.Empty,"11-33-55-77-99-AA");
        Check(BluetoothLinks.Live(d,c,l),"classic link verified");
        var now=DateTime.Now;
        var h=new PassiveScan.Level(Pushes.Kind.Jbl,0x2088);
        Check(h.Accept([8,53],now) && h.Value?.Percent==53,"initial level");
        Check(h.Accept([9,0],now.AddSeconds(1)) && h.Value is {Asleep:true,Percent:null},"disconnect invalidates level");
        h.Accept([9,1],now.AddSeconds(2));
        Check(h.Value?.Percent==null,"link alone does not replay 53%");
        Check(h.Accept([8,50],now.AddSeconds(3)) && h.Value?.Percent==50,"live status reappears");
        Check(!h.Expire(now.AddSeconds(92)) && h.Expire(now.AddSeconds(93)) && h.Value?.Asleep==true,"silent dongle timeout");
        Check(h.Accept([8,38],now.AddSeconds(94)) && h.Value?.Percent==38,"reconnect after silence");
    }
    [STAThread] static int Main(){
        try { Display(); Radio(); Console.WriteLine("Passed "+passed+" disconnect, panel, radio and reconnect checks.");return 0; }
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
}

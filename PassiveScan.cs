using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using BrimDeck.Core;

namespace PeriCell
{
    // These models publish a separate status report at unpredictable intervals.
    // Only a read-only handle to the documented collection is held. A reader
    // copies validated battery fields, never stores the raw USB report.
    internal static class PassiveScan
    {
        internal static Pushes.Kind? Match(HidShape s,bool onlyKeys)
        {
            if(s.InputLength<2 || s.InputLength>256 || s.UsagePage==7 ||
               s.UsagePage==1 && s.Usage!=0)return null;
            var kind=Pushes.Find(s.Vendor,s.Product,s.UsagePage,s.Usage,s.Interface,s.InputLength);
            if(!kind.HasValue)return null;
            if(Pushes.Names(kind.Value) && s.InputIds.Count>0 && !s.InputIds.Contains(3))return null;
            var category=Pushes.KindOf(kind.Value);
            if(onlyKeys && category!=DeviceKind.Keyboard && category!=DeviceKind.Mouse)return null;
            if(kind.Value==Pushes.Kind.Rapoo && !Pushes.RapooMice.ContainsKey(s.Product) && !Pushes.RapooProducts.Contains(s.Product))return null;
            return kind;
        }

        internal sealed class Level
        {
            readonly Pushes.Kind type;
            readonly int product;
            int model=-1;
            DateTime pendingSince, lastFrame;
            BatteryRead? pending;
            internal string Name {get; private set;}
            internal DateTime Seen {get; private set;}
            internal BatteryRead? Value {get; private set;}
            public Level(Pushes.Kind type,int product){
                this.type=type;this.product=product;
                Name=Pushes.Name(type,null,product);
            }
            // The 1D57 receivers normally publish a frame about every 2 s.
            // Discard pending readings across silence, clock changes or a new mouse.
            public bool Expire(DateTime when)
            {
                if(!Pushes.Names(type)) {
                    // A read handle to an idle dongle is not a heartbeat.
                    // Drop a silent listener even with a 5-minute scan setting.
                    if(!Value.HasValue || Value.Value.Asleep || Seen==default(DateTime) ||
                        when>=Seen && (when-Seen).TotalSeconds<90)return false;
                    Value=new BatteryRead(null,Asleep:true);
                    return true;
                }
                if(model<0 || (when>=lastFrame && (when-lastFrame).TotalSeconds<15))return false;
                model=-1;pending=null;
                if(!Value.HasValue)return false;
                Value=new BatteryRead(null,Asleep:true);
                return true;
            }
            public bool Accept(byte[] data,DateTime when)
            {
                bool changed=Expire(when);
                var next=Pushes.Apply(type,Value,data,product);
                if(Pushes.Names(type)){
                    if(!Pushes.IsMouseFrame(data))return changed;
                    if(model!=data[1]){
                        if(model>=0 && Value.HasValue){Value=null;changed=true;}
                        pending=null;model=data[1];
                    }
                    if(!next.HasValue){pending=null;return changed;}
                    lastFrame=when;
                    if(next!=pending){
                        pending=next;pendingSince=when;return changed;
                    }
                    // Two deliveries of the same buffered USB event aren't two samples.
                    if((when-pendingSince).TotalMilliseconds<300)return changed;
                    string name=Pushes.Name(type,data,product);
                    if(name!=Name){Name=name;changed=true;}
                }
                if(!next.HasValue)return changed;
                // A radio reconnect flag is not a new battery report. Forget
                // the old level before any later link-only event can reuse it.
                if(next.Value.Asleep)next=new BatteryRead(null,Asleep:true);
                changed|=next!=Value;
                if(type==Pushes.Kind.Rapoo && data.Length>=15){
                    int paired=data[13]+256*data[14];
                    if(Pushes.RapooMice.TryGetValue(paired,out var pairedName) && Name!=pairedName){
                        Name=pairedName;changed=true;
                    }
                }
                Value=next;
                if(!next.Value.Asleep && (next.Value.Percent.HasValue || next.Value.Charging)){
                    if((when-Seen).TotalSeconds>=45)changed=true;
                    Seen=when;
                }
                return changed;
            }
        }
        internal sealed class Request
        {
            public readonly string Path,Code,Id,Category;
            public readonly HidShape Shape;
            public readonly Pushes.Kind Type;
            public Request(string path,string code,HidShape shape,Pushes.Kind kind){
                Path=path;Code=code;Shape=shape;Type=kind;
                string identity=HidTransport.Group(path);
                if(kind==Pushes.Kind.SteamPuck)identity+="-"+shape.Interface;
                Id="listen-"+code+"-"+HidTransport.ShortKey(identity);
                Category=ExtendedScan.Category(Pushes.KindOf(kind),shape.Name);
            }
        }
        sealed class Reader
        {
            internal readonly Request Info;
            internal readonly Level Sample;
            internal volatile bool Stop,Exited;
            internal Reader(Request request){
                Info=request;Sample=new Level(request.Type,request.Shape.Product);
            }
            public void Run()
            {
                try {
                    using(var io=new HidTransport(Info.Path,0x80000000)) {
                        if(!io.IsOpen)return;
                        var packet=new byte[Info.Shape.InputLength];
                        int errors=0;
                        while(!Stop){
                            long start=Tick.Milliseconds;
                            if(!io.Read(packet,1200)){
                                lock(Gate)if(!Stop && Sample.Expire(DateTime.Now))Changed();
                                if(Tick.Milliseconds-start<100){
                                    if(++errors>=3)break;
                                    Thread.Sleep(120);
                                }
                                continue;
                            }
                            errors=0;
                            lock(Gate) {
                                if(!Stop && Sample.Accept(packet,DateTime.Now))Changed();
                            }
                        }
                    }
                } catch(Exception) { }
                finally {lock(Gate){Exited=true;if(!Stop)Changed();}}
            }
        }
        static readonly object Gate=new object();
        static readonly Dictionary<string,Reader> Open=new Dictionary<string,Reader>(StringComparer.OrdinalIgnoreCase);
        static bool dirty,closed;
        internal static Action Notify;
        // Never block a HID reader on the UI. Notify only queues a dispatch.
        static void Changed()
        {
            if(dirty || closed)return;
            dirty=true;
            Notify?.Invoke();
        }
        internal static void AddLatest(ScanResult result)
        {
            lock(Gate)if(!closed)Append(result);
        }
        internal static void Synchronize(List<Request> inventory,ScanResult result)
        {
            lock(Gate) {
                if(closed)return;
                foreach(var path in Open.Keys.ToArray()){
                    var active=Open[path];
                    if(active.Exited || !inventory.Any(d=>String.Equals(d.Path,path,StringComparison.OrdinalIgnoreCase) && d.Shape.InputLength==active.Info.Shape.InputLength && d.Type==active.Info.Type)){
                        active.Stop=true;Open.Remove(path);
                    }
                }
                foreach(var d in inventory){
                    if(Open.ContainsKey(d.Path) || Open.Count>=16)continue;
                    var reader=new Reader(d);
                    Open[d.Path]=reader;
                    new Thread(reader.Run){IsBackground=true,Name="PeriCell status"}.Start();
                }
                Append(result);
            }
        }
        // Caller holds Gate. Overlapping control interfaces count as one device.
        static void Append(ScanResult result)
        {
            dirty=false;
            var now=DateTime.Now;
            foreach(var group in Open.Values.GroupBy(d=>d.Info.Id)){
                var newest=group.Where(r=>!r.Exited).OrderByDescending(r=>r.Sample.Seen).FirstOrDefault()??group.First();
                var d=newest.Info;var sample=newest.Sample;
                sample.Expire(now);
                bool valid=!newest.Exited && (sample.Value is {Asleep:false,Percent:>=0 and <=100} ||
                    sample.Value is {Asleep:false,Percent:null,Charging:true}) && now>=sample.Seen;
                if(!valid){
                    result.Note("接收器（"+d.Code+"）"+(newest.Exited?"状态接口暂不可用。":sample.Value?.Asleep==true?"已休眠或断开。":
                        sample.Value?.Charging==true?"已接通外部电源，设备未提供可靠百分比。":"等待设备上报电量，可尝试唤醒设备。"));
                    continue;
                }
                bool old=(now-sample.Seen).TotalSeconds>=45;
                if(ExtendedScan.Store(result,d.Id,sample.Name,d.Category,"USB 主动上报",sample.Value.Value,old?sample.Seen:(DateTime?)null)){
                    var stored=result.Items.First(x=>x.Id==d.Id);
                    stored.Seen=sample.Seen;
                    result.ReportedUsb.Add(d.Code);
                }
            }
        }
        internal static bool Update(MonitorState state)
        {
            lock(Gate){
                if(closed)return false;
                var now=DateTime.Now;
                foreach(var reader in Open.Values)if(reader.Sample.Expire(now))dirty=true;
                if(!dirty)return false;
                var partial=new ScanResult();
                Append(partial);
                // Leave every other source's time and online status untouched.
                var previous=state.Items.Where(x=>!x.Id.StartsWith("listen-",StringComparison.Ordinal)).ToArray();
                partial.Items.AddRange(previous);
                state.MergeItems(partial.Items);
                state.Notes.RemoveAll(note=>Open.Values.Any(x=>note.Contains("（"+x.Info.Code+"）")) &&
                    (note.EndsWith("等待设备上报电量，可尝试唤醒设备。") || note.EndsWith("已休眠或断开。") ||
                     note.EndsWith("已接通外部电源，设备未提供可靠百分比。") || note.EndsWith("状态接口暂不可用。")));
                state.Notes.AddRange(partial.Notes);
                return true;
            }
        }
        internal static void Shutdown(){
            lock(Gate){closed=true;Notify=null;foreach(var reader in Open.Values)reader.Stop=true;Open.Clear();}
        }
    }
}

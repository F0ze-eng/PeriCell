using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using BrimDeck.Core;

namespace PeriCell
{
    internal enum ReadGroup { Logitech, Neon, Radio, Other }

    // Split complete HID collections, not names. The fallback reader keeps
    // ownership of any interface without a verified dedicated protocol.
    internal sealed class LiveInventory
    {
        public readonly string[] All,Logi,Neon,Other;
        public readonly List<string> FastCodes=new List<string>();
        internal LiveInventory(string[] paths,Func<string,string,bool> logi,Func<string,string,bool> neon)
        {
            All=paths;
            var a=new List<string>();var b=new List<string>();var rest=new List<string>();
            foreach(var group in paths.GroupBy(path=>HidTransport.HardwareId(path).ToUpperInvariant())){
                string id=group.Key;
                var output=rest;
                if(id.Length==17 && id.StartsWith("VID_") && id.Substring(8,5)=="&PID_"){
                    string pair=id.Substring(4,4)+id.Substring(13,4);
                    try {
                        if(group.Any(p=>logi(pair,p)))output=a;
                        else if(group.Any(p=>neon(pair,p)))output=b;
                    } catch(Exception){output=rest;}
                    if(output!=rest)FastCodes.Add(pair.Insert(4,":"));
                }
                output.AddRange(group);
            }
            Logi=a.ToArray();Neon=b.ToArray();Other=rest.ToArray();
        }
        internal static LiveInventory Read(LiveInventory previous)
        {
            var all=HidTransport.Paths();
            if(previous!=null && previous.All.SequenceEqual(all,StringComparer.OrdinalIgnoreCase))return previous;
            return new LiveInventory(all,Logitech.MatchesRealtime,Rongyuan.MatchesRealtime);
        }
    }

    // All mutations below run on the dispatcher. A slot owns its previous
    // result until the SAME reader replaces it. No results survive a negative
    // reading from their own reader, even while other queries are pending.
    internal sealed class LiveReadings
    {
        readonly ScanResult[] latest=new ScanResult[4];
        public void Replace(ReadGroup group,ScanResult sample) {latest[(int)group]=sample;}
        public void Clear() {Array.Clear(latest,0,latest.Length);}
        internal ScanResult Combine(IEnumerable<string> codes,bool onlyKeys)
        {
            var combined=new ScanResult{OnlyKeys=onlyKeys};
            combined.Hardware.AddRange(codes);
            foreach(var result in latest){
                if(result==null)continue;
                foreach(string id in result.Hardware)ExtendedScan.Track(combined,id);
                foreach(string note in result.Notes)
                    if(!note.StartsWith("接收器（",StringComparison.Ordinal))combined.Note(note);
                foreach(var d in result.Items){
                    if(d.Id.StartsWith("listen-",StringComparison.Ordinal) || (onlyKeys && !d.IsKeyOrMouse))continue;
                    if(combined.Items.Any(r=>r.Id==d.Id))continue;
                    if(d.Id.StartsWith("standard-",StringComparison.Ordinal) &&
                        combined.Items.Any(r=>String.Equals(r.Name,d.Name,StringComparison.OrdinalIgnoreCase)))continue;
                    if(d.Id.StartsWith("ps-",StringComparison.Ordinal) && d.Source.StartsWith("蓝牙") &&
                        combined.Items.Any(r=>r.Kind=="gamepad" && r.Id.StartsWith("bt-") &&
                            (r.Name=="Wireless Controller" || r.Name.Contains(d.Name.Replace("Sony ","")))))continue;
                    combined.Items.Add(d);
                }
            }
            // Never replay a listener from a slow scan. Sample its current
            // status at presentation time, including an intervening disconnect.
            PassiveScan.AddLatest(combined);
            return combined;
        }
        internal static bool Unchanged(Reading a,Reading b)
        {
            return a.Id==b.Id && a.Name==b.Name && a.Kind==b.Kind && a.Source==b.Source &&
                a.Tier==b.Tier && a.Percent==b.Percent && a.Charging==b.Charging && a.Cached==b.Cached &&
                (!a.Cached || a.Seen==b.Seen) && a.CaseOnly==b.CaseOnly && a.PartsText==b.PartsText;
        }
    }

    internal sealed class LiveRefresh : IDisposable
    {
        sealed class Lane
        {
            public readonly ReadGroup Group;
            public long Next;
            public bool Busy,Manual,Reset;
            public Lane(ReadGroup group){Group=group;}
        }
        readonly Dispatcher ui;
        readonly Action<ScanResult> publish;
        readonly Lane[] lanes=Enum.GetValues(typeof(ReadGroup)).Cast<ReadGroup>().Select(g=>new Lane(g)).ToArray();
        readonly LiveReadings values=new LiveReadings();
        readonly Dictionary<string,Logitech.Route> routes=new Dictionary<string,Logitech.Route>();
        readonly Func<LiveInventory,LiveInventory> inventoryReader;
        readonly Func<ReadGroup,LiveInventory,bool,bool,bool,bool,ScanResult> reader;
        readonly Func<long> clock;
        readonly Func<List<Bluetooth.Device>,bool,bool,bool,Dictionary<string,BluetoothExtras.Measurement>> detailsReader;
        List<Bluetooth.Device> radio;
        Dictionary<string,BluetoothExtras.Measurement> details=new Dictionary<string,BluetoothExtras.Measurement>();
        long nextDetail;
        bool detailBusy,manualDetail;
        readonly Dictionary<string,DateTime> connectedSince=new Dictionary<string,DateTime>();
        int linkVersion;
        LiveInventory devices;
        long indexAt;
        int revision;
        bool waitingIndex,only,split,disposed,blocked;
        public bool Active {get;private set;}
        public bool Pending {get{return waitingIndex || detailBusy || lanes.Any(l=>l.Busy);}}
        internal LiveRefresh(Dispatcher dispatcher,Action<ScanResult> deliver,
            Func<LiveInventory,LiveInventory> inventory=null,
            Func<ReadGroup,LiveInventory,bool,bool,bool,bool,ScanResult> scan=null,
            Func<long> now=null, Func<List<Bluetooth.Device>,bool,bool,bool,Dictionary<string,BluetoothExtras.Measurement>> parts=null)
        {
            ui=dispatcher;publish=deliver;
            inventoryReader=inventory??LiveInventory.Read;reader=scan??Read;
            clock=now??(()=>Tick.Milliseconds);
            detailsReader=parts??BluetoothExtras.Supplement;
        }
        public void Invalidate()
        {
            if(!Active)return;
            revision++;blocked=true;
        }
        public void Stop()
        {
            revision++;Active=false;blocked=false;devices=null;values.Clear();
            radio=null;connectedSince.Clear();details.Clear();nextDetail=0;manualDetail=false;
            foreach(var l in lanes){l.Next=0;l.Manual=false;l.Reset=false;}
        }
        public void Request(Preferences options,bool manual,bool usbChanged)
        {
            if(disposed)return;
            bool first=!Active;
            if(first || only!=options.OnlyKeys || split!=options.EarbudDetails) {
                revision++;radio=null;details.Clear();nextDetail=0;
                values.Replace(ReadGroup.Radio,null);
            }
            Active=true;blocked=false;only=options.OnlyKeys;split=options.EarbudDetails;
            foreach(var l in lanes){l.Next=0;l.Manual|=manual;l.Reset|=usbChanged || first;}
            if(first || usbChanged || manual){devices=null;indexAt=0;}
            Pulse();
        }
        public void Pulse()
        {
            if(!Active || disposed || blocked)return;
            long now=clock();
            if(!waitingIndex && (devices==null || now>=indexAt)){
                waitingIndex=true;indexAt=now+15000;
                int ticket=revision;var previous=devices;
                Task.Run(()=>inventoryReader(previous)).ContinueWith(task=>{
                    var input=task.Status==TaskStatus.RanToCompletion?task.Result:null;
                    if(task.IsFaulted)GC.KeepAlive(task.Exception);
                    Post(delegate {
                        waitingIndex=false;
                        if(!Active || blocked)return;
                        if(ticket!=revision){Pulse();return;}
                        if(input==null) {
                            // A failed enumeration may not re-use unplugged paths.
                            input=new LiveInventory(new string[0],null,null);
                            indexAt=clock()+1000;
                        }
                        if(previous!=input && previous!=null){
                            revision++;
                            foreach(var l in lanes){l.Next=0;l.Reset=true;}
                        }
                        devices=input;
                        StartDue();
                    });
                },TaskScheduler.Default);
            }
            if(devices!=null)StartDue();
        }
        void Post(Action work)
        {
            if(ui.HasShutdownStarted)return;
            ui.BeginInvoke(DispatcherPriority.Background,new Action(delegate{if(!disposed)work();}));
        }
        public void OnReport()
        {
            if(Active && !blocked && devices!=null)publish(values.Combine(devices.FastCodes,only));
        }
        void RenderRadio()
        {
            var current=new ScanResult{OnlyKeys=only,EarbudDetails=split && !only};
            Bluetooth.Present(current,radio,details);
            values.Replace(ReadGroup.Radio,current);
        }
        // Windows connection/battery events must not wait behind a long
        // GATT, RFCOMM or advertisement read. A late part must not reconnect
        // an earbud which is no longer in the confirmed OS inventory.
        void AcceptRadio(List<Bluetooth.Device> active,bool manual)
        {
            bool changed=radio==null || radio.Count!=active.Count ||
                radio.Any(old=>!active.Any(d=>d.Id==old.Id && d.Classic==old.Classic && d.Le==old.Le));
            if(changed){
                linkVersion++;nextDetail=0;
                foreach(string key in connectedSince.Keys.Where(id=>!active.Any(d=>d.Id==id)).ToArray()){
                    details.Remove(key);connectedSince.Remove(key);
                }
                foreach(var d in active)if(radio==null || !radio.Any(old=>old.Id==d.Id && old.Classic==d.Classic && old.Le==d.Le)){
                    details.Remove(d.Id);connectedSince[d.Id]=DateTime.Now;
                }
            }
            radio=active;
            RenderRadio();
            manualDetail|=manual;
            if(detailBusy || !manualDetail && clock()<nextDetail)return;
            bool keys=only,rich=split && !keys,force=manualDetail;
            manualDetail=false;detailBusy=true;
            int ticket=revision,link=linkVersion;
            nextDetail=clock()+5000;
            Task.Run(delegate {
                try {return detailsReader(active,rich,force,keys).ToDictionary(p=>p.Key,p=>p.Value.Copy());}
                catch(Exception) {return new Dictionary<string,BluetoothExtras.Measurement>();}
            }).ContinueWith(task=>Post(delegate {
                detailBusy=false;
                if(!Active || blocked || ticket!=revision || link!=linkVersion){nextDetail=0;return;}
                if(task.Result.Count==0 && details.Count==0)return;
                details=task.Result.Where(x=>connectedSince.TryGetValue(x.Key,out var from) &&
                    (!x.Value.CachedAt.HasValue || x.Value.CachedAt>=from)).ToDictionary(p=>p.Key,p=>p.Value);
                RenderRadio();OnReport();
            }),TaskScheduler.Default);
        }
        void StartDue()
        {
            var plan=devices;
            if(!Active || blocked || disposed || plan==null)return;
            var now=clock();
            foreach(var l in lanes){
                if(l.Busy || l.Next>now+35)continue;
                if(l.Group==ReadGroup.Logitech && plan.Logi.Length==0 ||
                   l.Group==ReadGroup.Neon && plan.Neon.Length==0) {
                    if(l.Next==0) {values.Replace(l.Group,null);OnReport();}
                    l.Next=long.MaxValue;l.Manual=false;continue;
                }
                int ticket=revision;
                bool keys=only,ears=split,request=l.Manual,reset=l.Reset;
                l.Manual=false;l.Reset=false;l.Busy=true;l.Next=now+1000;
                Task.Run(delegate {
                    try {return reader(l.Group,plan,request,keys,ears,reset);}
                    catch(Exception ex){
                        var r=new ScanResult();r.Note("设备读取未完成（"+ex.GetType().Name+"）");return r;
                    }
                }).ContinueWith(task=>Post(delegate {
                    l.Busy=false;
                    if(!Active || blocked)return;
                    if(ticket!=revision) {l.Next=0;StartDue();return;}
                    var result=task.Result;
                    if(l.Next!=0 && l.Group==ReadGroup.Other)l.Next=now+OtherInterval(result);
                    if(l.Group==ReadGroup.Radio && result.ConnectedRadio!=null)AcceptRadio(result.ConnectedRadio,request);
                    else {
                        if(l.Group==ReadGroup.Radio){linkVersion++;details.Clear();radio=null;}
                        values.Replace(l.Group,result);
                    }
                    OnReport();
                    if(l.Next==0)StartDue();
                }),TaskScheduler.Default);
            }
        }
        internal static int OtherInterval(ScanResult result)
        {
            // An external process or serial handshake has a higher cost than
            // a status register. Respect device-specific holdoffs as well.
            if(result.ConfirmSoon)return 2000;
            if(result.Items.Any(x=>x.IsKeyOrMouse && !x.Id.StartsWith("listen-")))return 1000;
            if(result.Items.Any(x=>x.Source=="HeadsetControl" || x.Source.Contains("串口")))return 5000;
            if(result.Items.Any(x=>!x.Id.StartsWith("listen-")) || result.Notes.Contains(ReceiverStatus.NoReading))return 1000;
            if(result.Hardware.Any(x=>x!="03F0:0B92"))return 3000;
            return 15000;
        }
        ScanResult Read(ReadGroup group,LiveInventory plan,bool manual,bool keys,bool ears,bool reset)
        {
            var result=new ScanResult{Manual=manual,OnlyKeys=keys,EarbudDetails=ears && !keys};
            if(group==ReadGroup.Radio){result.Run("蓝牙",r=>r.ConnectedRadio=Bluetooth.Inventory());return result;}
            if(group==ReadGroup.Other){
                if(reset){CompX.ForgetConnections();ExtendedScan.ForgetConnections();}
                return ScanResult.PollDevices(manual,keys,ears,plan.Other,false,true);
            }
            try {
                HidTransport.BeginSnapshot(group==ReadGroup.Logitech?plan.Logi:plan.Neon);
                if(group==ReadGroup.Logitech){
                    if(reset || manual)routes.Clear();
                    result.Run("罗技",r=>Logitech.ScanNow(r,routes));
                } else result.Run("容圆",Rongyuan.Scan);
            }finally{HidTransport.EndSnapshot();}
            return result;
        }
        public void Dispose(){disposed=true;Stop();}
    }
}

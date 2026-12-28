using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace PeriCell
{
    // The Bluetooth battery property may survive disconnection and some
    // adapters keep a paired PnP node present. Check the connection endpoint
    // before accepting a level, including a cached left/right/case reading.
    internal sealed class BluetoothLinks : IDisposable
    {
        const string Connected="System.Devices.Aep.IsConnected", Container="System.Devices.Aep.ContainerId",
            Address="System.Devices.Aep.DeviceAddress";
        static readonly string[] Props={Connected,Container,Address};
        static string Filter(bool le)
        {
            var filter=le?BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected):
                BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
            return "("+filter+") AND System.Devices.Aep.IsPaired:=System.StructuredQueryType.Boolean#True";
        }

        internal sealed class Snapshot
        {
            readonly HashSet<string> ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            readonly HashSet<ulong> addresses=new HashSet<ulong>();
            public bool Complete;
            public void Add(Guid key,string address)
            {
                if(key!=Guid.Empty) ids.Add("bt-"+key.ToString("N"));
                if(String.IsNullOrWhiteSpace(address))return;
                string hex=address.Replace(":","").Replace("-","");
                if(hex.Length==12 && ulong.TryParse(hex,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out ulong n) && n!=0)
                    addresses.Add(n);
            }
            public bool Includes(string id,ulong address)
            {
                return ids.Contains(id) || (address!=0 && addresses.Contains(address));
            }
        }
        // A confirmed connection on either transport is sufficient for dual
        // mode headsets. If the OS does not implement this API, retain the
        // original positive connection test on that transport, never pairing.
        internal static bool Live(Bluetooth.Device d,Snapshot classic,Snapshot le)
        {
            if(!d.Online)return false;
            if(classic.Includes(d.Id,d.Classic) || le.Includes(d.Id,d.Le))return true;
            if(d.Classic==0 && d.Le==0)return !classic.Complete || !le.Complete;
            return (d.Classic!=0 && !classic.Complete) || (d.Le!=0 && !le.Complete);
        }
        static async Task<Snapshot> Read(bool le,CancellationToken token)
        {
            var snapshot=new Snapshot();
            try {
                var endpoints=await DeviceInformation.FindAllAsync(Filter(le),Props,DeviceInformationKind.AssociationEndpoint)
                    .Pending(token).ConfigureAwait(false);
                bool valid=true;
                foreach(var ep in endpoints) {
                    var values=ep.Properties;
                    if(!values.TryGetValue(Connected,out object status) || !(status is bool)){valid=false;continue;}
                    if(!(bool)status)continue;
                    values.TryGetValue(Container,out object cid);
                    values.TryGetValue(Address,out object address);
                    if(!(cid is Guid) && !(address is string)){valid=false;continue;}
                    snapshot.Add(cid is Guid g?g:Guid.Empty,address as string);
                }
                snapshot.Complete=valid;
            } catch(Exception) { /* Keep the independent PnP test on older systems. */ }
            return snapshot;
        }
        public static void Confirm(List<Bluetooth.Device> devices)
        {
            if(devices.Count==0)return;
            try {
                using(var timeout=new CancellationTokenSource(850)) {
                    var classic=Read(false,timeout.Token);
                    var le=Read(true,timeout.Token);
                    var results=Task.WhenAll(classic,le).GetAwaiter().GetResult();
                    devices.RemoveAll(d=>!Live(d,results[0],results[1]));
                }
            } catch(Exception) { }
        }

        // Request a scan on changes between normal polls. Do not trust a
        // single Removed event for a dual-transport device. The scan evaluates
        // both links and drops the reading when neither is connected.
        readonly Action changed;
        readonly List<DeviceWatcher> watchers=new List<DeviceWatcher>();
        volatile bool disposed;
        public BluetoothLinks(Action notify)
        {
            changed=notify;
            Start(false);
            Start(true);
        }
        void Start(bool le)
        {
            try {
                var watcher=DeviceInformation.CreateWatcher(Filter(le),new[]{Connected},DeviceInformationKind.AssociationEndpoint);
                watcher.Added+=Added;
                watcher.Removed+=Removed;
                watcher.Updated+=Updated;
                watchers.Add(watcher);
                watcher.Start();
            } catch(Exception) { /* Periodic scan still checks the link. */ }
        }
        void Added(DeviceWatcher sender,DeviceInformation info)
        {
            if(!disposed && sender.Status==DeviceWatcherStatus.EnumerationCompleted)changed();
        }
        void Removed(DeviceWatcher sender,DeviceInformationUpdate info)
        {
            if(!disposed)changed();
        }
        void Updated(DeviceWatcher sender,DeviceInformationUpdate info)
        {
            if(!disposed && info.Properties.ContainsKey(Connected))changed();
        }
        public void Dispose()
        {
            disposed=true;
            foreach(var watcher in watchers){
                try {
                    watcher.Added-=Added;
                    watcher.Removed-=Removed;
                    watcher.Updated-=Updated;
                    if(watcher.Status==DeviceWatcherStatus.Started || watcher.Status==DeviceWatcherStatus.EnumerationCompleted)
                        watcher.Stop();
                }catch(Exception){}
            }
            watchers.Clear();
        }
    }
}

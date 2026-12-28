using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Bluetooth.Rfcomm;
using Windows.Networking.Sockets;
using Windows.Storage.Streams;
using Windows.Foundation;
using BrimDeck.Core;

namespace PeriCell
{
    // Use the OS metadata shipped with Windows itself. The .NET Framework's
    // built-in AsTask overloads otherwise expect the SDK-only Windows.winmd.
    internal static class WinAwait
    {
        static async Task<T> Limited<T>(IAsyncInfo op, TaskCompletionSource<T> t, CancellationToken token)
        {
            using(token.Register(()=>{
                t.TrySetCanceled();
                try{op.Cancel();}catch{}
            })) return await t.Task.ConfigureAwait(false);
        }
        public static Task<T> Pending<T>(this IAsyncOperation<T> op,CancellationToken token) {
            var t=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            op.Completed=(r,status)=>{
                try{
                    if(status==AsyncStatus.Canceled)t.TrySetCanceled();
                    else if(status==AsyncStatus.Completed)t.TrySetResult(r.GetResults());
                    else t.TrySetException(r.ErrorCode??new IOException());
                } catch(Exception ex){t.TrySetException(ex);}
                finally{try{r.Close();}catch{}}
            };
            return Limited(op,t,token);
        }
        public static Task<bool> Pending(this IAsyncAction op,CancellationToken token) {
            var t=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            op.Completed=(r,status)=>{
                try{
                    if(status==AsyncStatus.Canceled)t.TrySetCanceled();
                    else if(status==AsyncStatus.Completed){r.GetResults();t.TrySetResult(true);}
                    else t.TrySetException(r.ErrorCode??new IOException());
                } catch(Exception ex){t.TrySetException(ex);}
                finally{try{r.Close();}catch{}}
            };
            return Limited(op,t,token);
        }
    }
    internal static class BluetoothExtras
    {
        internal sealed class Measurement
        {
            public string Source;
            public int Level=-1;
            public bool? Charging;
            public IReadOnlyList<PartBattery> Parts;
            public DateTime? CachedAt;
            internal Measurement Copy(){return (Measurement)MemberwiseClone();}
            public bool Append(Bluetooth.Device d,ScanResult dest)
            {
                if(Parts!=null) {
                    if(d.Level>=0 && !Parts.Any(p=>p.Part!=BatteryPart.Case && p.Percent>=0 && p.Percent<=100)){
                        dest.Add(d.Id,d.Name,d.Level,null,"Windows 蓝牙",d.Kind);
                        var device=dest.Items.Find(p=>p.Id==d.Id);
                        if(device!=null)device.Parts=Parts.Where(p=>p.Part==BatteryPart.Case && p.Percent>=0 && p.Percent<=100).Take(1).ToList();
                        return true;
                    }
                    if(dest.AddParts(d.Id,d.Name,Source,Parts,CachedAt))return true;
                }
                if(Level<0 || Level>100)return false;
                if(CachedAt.HasValue)dest.AddCached(d.Id,d.Name,Level,Charging,Source,d.Kind,CachedAt.Value);
                else dest.Add(d.Id,d.Name,Level,Charging,Source,d.Kind);
                return true;
            }
            public static Measurement FromSession(IBudsSession session,string protocol)
            {
                if(session.Parts==null || !session.Parts.Any(p=>p.Percent>=0 && p.Percent<=100))return null;
                var level=session.Parts.First(p=>p.Percent>=0 && p.Percent<=100);
                return new Measurement {
                    Source=protocol=="fastpair"?"蓝牙 Fast Pair":"耳机蓝牙服务",
                    Parts=session.Single?null:session.Parts.ToList(),Level=level.Percent.Value,Charging=level.Charging
                };
            }
        }
        sealed class Target {
            public DateTime Scanned;
            public Measurement Value;
            public DateTime OpenedAt;
            public bool Rich;
            public volatile bool Stop;
        }
        static readonly Dictionary<string,Target> Recent=new Dictionary<string,Target>();
        static readonly HashSet<string> Disabled=new HashSet<string>();
        static readonly Guid Bas=new Guid("0000180F-0000-1000-8000-00805F9B34FB");
        static readonly Guid Battery=new Guid("00002A19-0000-1000-8000-00805F9B34FB");

        // Windows can expose a standard Battery Service without exposing a PnP
        // percentage. No arbitrary GATT UUIDs are enumerated or written.
        static async Task<Measurement> Gatt(Bluetooth.Device d,CancellationToken token)
        {
            if(d.Le==0 || !d.Online || d.Level>=0 || !d.StandardService)return null;
            try{
                using(var le=await BluetoothLEDevice.FromBluetoothAddressAsync(d.Le).Pending(token).ConfigureAwait(false)){
                    if(le==null || le.ConnectionStatus!=BluetoothConnectionStatus.Connected || !le.DeviceInformation.Pairing.IsPaired)return null;
                    var services=await le.GetGattServicesForUuidAsync(Bas,BluetoothCacheMode.Cached).Pending(token).ConfigureAwait(false);
                    if(services.Status!=GattCommunicationStatus.Success)return null;
                    List<int> all=new List<int>();
                    try {
                        foreach(var service in services.Services.Take(4)){
                            var chars=await service.GetCharacteristicsForUuidAsync(Battery,BluetoothCacheMode.Cached).Pending(token).ConfigureAwait(false);
                            if(chars.Status!=GattCommunicationStatus.Success)continue;
                            foreach(var ch in chars.Characteristics.Take(3)) {
                                if((ch.CharacteristicProperties & GattCharacteristicProperties.Read)==0)continue;
                                var result=await ch.ReadValueAsync(BluetoothCacheMode.Uncached).Pending(token).ConfigureAwait(false);
                                if(result.Status!=GattCommunicationStatus.Success || result.Value==null || result.Value.Length!=1)continue;
                                using(var r=DataReader.FromBuffer(result.Value)) {byte v=r.ReadByte();if(v<=100)all.Add(v);}
                            }
                        }
                    }finally{foreach(var service in services.Services)service.Dispose();}
                    if(all.Count>0)return new Measurement {Level=all.Min(),Source=all.Count==1?"蓝牙电池服务":"蓝牙电池服务 · 最低值"};
                }
            }catch(Exception){}
            return null;
        }

        internal static bool Eligible(Bluetooth.Device d,bool enabled)
        {
            return enabled && d.Online && d.Kind=="headset" && (d.Classic!=0 || d.Le!=0);
        }

        internal static bool Match(Bluetooth.Device d,ulong sender,BudsAdvertReading frame)
        {
            if(frame==null || !d.Online || d.Kind!="headset" || BudsAdvert.Brand(d.Name)!=frame.Brand)return false;
            // Never use just proximity or just the brand to match somebody else's buds.
            if(frame.Addresses.Count!=0)
                return d.Classic!=0 && frame.Addresses.Contains(d.Classic.ToString("X12",CultureInfo.InvariantCulture));
            return sender!=0 && (sender==d.Classic || sender==d.Le);
        }

        static byte[] ReadBuffer(IBuffer input)
        {
            if(input==null || input.Length==0 || input.Length>512)return new byte[0];
            byte[] result=new byte[input.Length];
            using(var reader=DataReader.FromBuffer(input))reader.ReadBytes(result);
            return result;
        }
        static async Task<Measurement> Advertisement(Bluetooth.Device d,CancellationToken token)
        {
            var brand=BudsAdvert.Brand(d.Name);
            if(!brand.HasValue)return null;
            var readings=new List<(DateTimeOffset At,IReadOnlyList<PartBattery> Parts)>();
            var signal=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            BluetoothLEAdvertisementWatcher watcher=null;
            void Receive(BluetoothLEAdvertisementWatcher w,BluetoothLEAdvertisementReceivedEventArgs e)
            {
                try {
                    if(token.IsCancellationRequested || e.RawSignalStrengthInDBm< -92)return;
                    void Add(BudsAdvertReading read){
                        if(!Match(d,e.BluetoothAddress,read))return;
                        lock(readings){
                            if(readings.Count>=32)return;
                            readings.Add((DateTimeOffset.UtcNow,read.Parts));
                            if(read.Parts.Count(p=>p.Percent.HasValue)==3)signal.TrySetResult(true);
                        }
                    }
                    foreach(var item in e.Advertisement.ManufacturerData) {
                        if(item.CompanyId==BudsAdvert.XiaomiCompany && brand==BudsBrand.Xiaomi)
                            Add(BudsAdvert.XiaomiManufacturer(ReadBuffer(item.Data)));
                        if((item.CompanyId==BudsAdvert.OppoCompany || item.CompanyId==BudsAdvert.OnePlusCompany) && brand==BudsBrand.Oppo)
                            Add(BudsAdvert.OppoManufacturer(ReadBuffer(item.Data)));
                    }
                    if(brand==BudsBrand.Xiaomi)foreach(var section in e.Advertisement.GetSectionsByType(0x16)) {
                        var b=ReadBuffer(section.Data);
                        if(b.Length>=17 && b[0]==0x2D && b[1]==0xFD)Add(BudsAdvert.XiaomiServiceData(b.Skip(2).ToArray()));
                    }
                }catch(Exception){}
            }
            try{
                watcher=new BluetoothLEAdvertisementWatcher {ScanningMode=BluetoothLEScanningMode.Passive};
                watcher.Received+=Receive;
                watcher.Start();
                await Task.WhenAny(signal.Task,Task.Delay(3000,token)).ConfigureAwait(false);
            }catch(Exception){}
            finally{
                if(watcher!=null)try{watcher.Received-=Receive;watcher.Stop();}catch(Exception){}
            }
            lock(readings) {
                var parts=BudsAdvert.Merge(readings,DateTimeOffset.UtcNow,TimeSpan.FromSeconds(5));
                if(parts.Any(p=>p.Percent.HasValue))return new Measurement{Source="蓝牙广播",Parts=parts};
            }
            return null;
        }

        // Reads an existing paired audio endpoint's own published service only.
        // At most one connection is made per pass. No pairing, mode, EQ or
        // firmware commands. Fast Pair is a receive-only message stream.
        static async Task<Measurement> Stream(Bluetooth.Device d,Target target,CancellationToken token)
        {
            if(d.Classic==0 || target.Stop)return null;
            var protocols=BudsLinks.For(d.Name);
            if(protocols.Count==0)return null;
            try {
                using(var device=await BluetoothDevice.FromBluetoothAddressAsync(d.Classic).Pending(token).ConfigureAwait(false)){
                    if(device==null || device.ConnectionStatus!=BluetoothConnectionStatus.Connected || !device.DeviceInformation.Pairing.IsPaired)return null;
                    var listed=await device.GetRfcommServicesAsync(BluetoothCacheMode.Cached).Pending(token).ConfigureAwait(false);
                    if(listed.Error!=BluetoothError.Success)return null;
                    try{
                        foreach(var protocol in protocols)foreach(var uuid in protocol.Services) {
                            var service=listed.Services.FirstOrDefault(x=>x.ServiceId.Uuid==uuid);
                            if(service==null)continue;
                            if(device.ConnectionStatus!=BluetoothConnectionStatus.Connected || target.Stop)return null;
                            using(var socket=new StreamSocket())
                            using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
                                limit.CancelAfter(2100);
                                await socket.ConnectAsync(service.ConnectionHostName,service.ConnectionServiceName,
                                    SocketProtectionLevel.BluetoothEncryptionAllowNullAuthentication).Pending(limit.Token).ConfigureAwait(false);
                                target.OpenedAt=DateTime.UtcNow;
                                limit.CancelAfter(protocol.Wait);
                                var session=protocol.Start();
                                using(var writer=new DataWriter(socket.OutputStream))
                                using(var reader=new DataReader(socket.InputStream){InputStreamOptions=InputStreamOptions.Partial}){
                                    int sent=0;
                                    async Task Write(IReadOnlyList<byte[]> frames){
                                        foreach(var f in frames){
                                            if(f.Length==0 || f.Length>1024 || ++sent>24 || target.Stop)throw new IOException();
                                            writer.WriteBytes(f);
                                            await writer.StoreAsync().Pending(limit.Token).ConfigureAwait(false);
                                        }
                                    }
                                    try{
                                        await Write(session.Opening).ConfigureAwait(false);
                                        for(int n=0;!session.Done && n<40;n++) {
                                            uint count=await reader.LoadAsync(512).Pending(limit.Token).ConfigureAwait(false);
                                            if(count==0 || count>512)break;
                                            var input=new byte[count];reader.ReadBytes(input);
                                            await Write(session.Feed(input)).ConfigureAwait(false);
                                        }
                                    } catch(Exception){}
                                    if(device.ConnectionStatus!=BluetoothConnectionStatus.Connected){
                                        target.Stop=true;return null;
                                    }
                                    return Measurement.FromSession(session,protocol.Id);
                                }
                            }
                        }
                    } finally {foreach(var service in listed.Services)service.Dispose();}
                }
            }catch(Exception){}
            return null;
        }

        static async Task<Measurement> Read(Bluetooth.Device d,Target target,bool rich)
        {
            using(var timeout=new CancellationTokenSource(6200)){
                try{
                    var token=timeout.Token;
                    if(!rich)return await Gatt(d,token).ConfigureAwait(false);
                    var ads=Advertisement(d,token);
                    var stream=Stream(d,target,token);
                    var gatt=Gatt(d,token);
                    var response=await stream.ConfigureAwait(false);
                    if(response?.Parts!=null && response.Parts.Count(x=>x.Percent.HasValue)==3)timeout.Cancel();
                    var broadcast=await ads.ConfigureAwait(false);
                    var standard=await gatt.ConfigureAwait(false);
                    if(response==null)return broadcast??standard;
                    if(broadcast==null || response.Parts==null)return response;
                    response.Parts=response.Parts.Concat(broadcast.Parts).Where(x=>x.Percent.HasValue)
                        .GroupBy(x=>x.Part).Select(g=>g.First()).OrderBy(x=>x.Part).ToList();
                    return response;
                }catch(Exception){return null;}
            }
        }

        public static Dictionary<string,Measurement> Supplement(List<Bluetooth.Device> all,bool enabled,bool manual,bool onlyKeys=false)
        {
            var result=new Dictionary<string,Measurement>();
            var now=DateTime.UtcNow;
            foreach(var key in Recent.Keys.Where(k=>!all.Any(d=>d.Id==k)).ToArray()){
                var t=Recent[key];
                if((now-t.OpenedAt).TotalSeconds<12)Disabled.Add(key);
                Recent.Remove(key);
            }
            var pending=new List<(Bluetooth.Device Device, Target Target,Task<Measurement> Work)>();
            foreach(var d in all){
                bool rich=Eligible(d,enabled) && !Disabled.Contains(d.Id);
                if((onlyKeys && d.Kind!="mouse" && d.Kind!="keyboard") ||
                   !rich && (d.Level>=0 || d.Le==0 || !d.StandardService || d.Kind=="phone")){Recent.Remove(d.Id);continue;}
                if(!Recent.TryGetValue(d.Id,out Target target) || target.Rich!=rich)Recent[d.Id]=target=new Target{Rich=rich};
                if(target.Stop){Disabled.Add(d.Id);continue;}
                double min=manual?8:rich?(target.Value==null?140:60):35;
                if((now-target.Scanned).TotalSeconds<min){
                    if(target.Value!=null) {target.Value.CachedAt=target.Scanned.ToLocalTime();result[d.Id]=target.Value;}
                    continue;
                }
                if(pending.Count>=5)continue;
                target.Scanned=now;
                pending.Add((d,target,Task.Run(()=>Read(d,target,rich))));
            }
            if(pending.Count>0)try{Task.WhenAll(pending.Select(p=>p.Work)).Wait(6900);}catch(Exception){}
            foreach(var p in pending){
                if(p.Work.Status!=TaskStatus.RanToCompletion){p.Target.Stop=true;continue;}
                p.Target.Value=p.Work.Result;
                if(p.Target.Stop){Disabled.Add(p.Device.Id);continue;}
                if(p.Target.Value!=null)result[p.Device.Id]=p.Target.Value;
            }
            return result;
        }
    }
}

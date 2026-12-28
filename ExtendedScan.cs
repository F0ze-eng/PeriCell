using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text.RegularExpressions;
using BrimDeck.Core;

namespace PeriCell
{
    internal static class ExtendedScan
    {
        sealed class Previous
        {
            internal string Path;
            internal long Next;
            internal BatteryRead? Data;
            internal DateTime When;
        }
        static readonly Dictionary<string,Previous> Cache=new Dictionary<string,Previous>();
        static readonly WirelessKeys.FullGuard DualLevels=new WirelessKeys.FullGuard();
        internal static void ForgetConnections(){
            Cache.Clear();
            DualLevels.Keep(new HashSet<string>());
        }
        internal static string Category(DeviceKind? kind,string name)
        {
            switch(kind){
                case DeviceKind.Mouse: return "mouse";
                case DeviceKind.Keyboard: return "keyboard";
                case DeviceKind.Earbuds: case DeviceKind.Headphones: return "headset";
                case DeviceKind.Speaker:return "speaker";
                case DeviceKind.Controller:return "gamepad";
                case DeviceKind.Phone:return "phone";
            }
            return Bluetooth.Classify(name??"");
        }

        // Reading the manufacturer string alone must never trigger a write.
        // A vendor/product, collection and report IDs have to match as well.
        internal static IEnumerable<(BrandFamily Family,BrandWay Way,string Kind)> Candidates(HidShape s,bool onlyKeys)
        {
            if(s.Vendor==0 || s.Product==0 || s.InputLength>4096 || s.FeatureLength>4096 || s.OutputLength>4096 ||
               (s.UsagePage==1 && (s.Usage==2 || s.Usage==6))) yield break;
            foreach(var family in BrandFamilies.All){
                if(!family.Takes(s))continue;
                if(WirelessKeys.F99Name(s) && family.Prefix!="f99max")continue;
                if(family.Brand=="XIBERIA" && ReceiverAudio.KnownReceiver(s))continue;
                foreach(var way in family.Ways(s)){
                    if(!s.Declares(way)) continue;
                    string kind=Category(family.WayKind(way.Name)??family.Kind(s),s.Name);
                    if(onlyKeys && kind!="mouse" && kind!="keyboard")continue;
                    if(way.Transport==WayTransport.Listen && (s.UsagePage==7 || s.UsagePage==1 && (s.Usage==6 || s.Usage==2))) continue;
                    if(way.Transport==WayTransport.Feature || way.Transport==WayTransport.FeatureListen || way.Transport==WayTransport.FeatureGet){
                        if(way.GetLength(way.Request,s.FeatureLength)>s.FeatureLength || way.Request.Length>s.FeatureLength)continue;
                    } else if(way.Transport!=WayTransport.Listen && way.Request.Length>s.OutputLength)continue;
                    yield return (family,way,kind);
                }
            }
        }

        static bool Busy(string program)
        {
            var name=Path.GetFileNameWithoutExtension(program);
            if(String.IsNullOrEmpty(name))return false;
            var rows=Process.GetProcessesByName(name);
            foreach(var p in rows)p.Dispose();
            return rows.Length!=0;
        }
        internal static bool Store(ScanResult dest,string id,string name,string kind,string source,BatteryRead value,DateTime? cached=null)
        {
            if(value.Asleep) return false;
            if(value.Parts!=null && value.Parts.Count!=0)
                return dest.AddParts(id,name,source,value.Parts,cached);
            if(!value.Percent.HasValue && value.Charging){
                dest.AddPower(id,name,source,kind,cached);
                return true;
            }
            if(value.Percent==null || value.Percent<0 || value.Percent>100)return false;
            if(value.Accuracy!=BatteryAccuracy.Exact)source+=value.Accuracy==BatteryAccuracy.Voltage?" · 电压估算":" · 档位估算";
            if(cached.HasValue) dest.AddCached(id,name,value.Percent.Value,value.Charging,source,kind,cached.Value);
            else dest.Add(id,name,value.Percent.Value,value.Charging,source,kind);
            return true;
        }

        internal static void Track(ScanResult dest,string code) { if(!dest.Hardware.Contains(code))dest.Hardware.Add(code); }
        static string ReadableName(string product,string family,string label)
        {
            if(!String.IsNullOrWhiteSpace(label))return label.Trim();
            if(!String.IsNullOrWhiteSpace(product) && !Regex.IsMatch(product,@"^(USB|HID|2\.4G|Wireless)?\s*(Gaming|USB)?\s*(Mouse|Keyboard|Headset|Dongle|Receiver|Device|Audio)?\s*(Receiver|Device)?$",RegexOptions.IgnoreCase))
                return product;
            return family;
        }
        internal static void Scan(ScanResult result,bool onlyKeys,bool live=false)
        {
            long now=Tick.Milliseconds;
            foreach(var expired in Cache.Where(p=>p.Value.Next<now-3600000).Select(p=>p.Key).ToArray())Cache.Remove(expired);
            var paths=HidTransport.Paths().Where(p=>!HidTransport.AlreadyHandled(p)).ToArray();
            DualLevels.Keep(new HashSet<string>(paths));
            foreach(string key in Cache.Where(p=>p.Value.Path!=null &&
                !paths.Contains(p.Value.Path,StringComparer.OrdinalIgnoreCase)).Select(p=>p.Key).ToArray())Cache.Remove(key);
            var previouslyReported=new HashSet<string>(result.ReportedUsb,StringComparer.OrdinalIgnoreCase);
            var done=new HashSet<string>();
            var tried=new Dictionary<string,string>();
            var others=new Dictionary<string,string>();
            var budgets=new Dictionary<string,long>();
            var listeners=new List<PassiveScan.Request>();
            foreach(string path in paths) {
                try {
                    var optional=HidTransport.Inspect(path);
                    if(!optional.HasValue)continue;
                    var s=optional.Value;
                    string code=String.Format("{0:X4}:{1:X4}",s.Vendor,s.Product);
                    bool audio=s.UsagePage==0x0B || (s.UsagePage==12 && Bluetooth.Classify(s.Name)=="headset");
                    if(audio && !onlyKeys) {
                        Track(result,code);
                        if(code=="03F0:0B92")others[code]="HyperX Virtual Surround Sound（03F0:0B92）是 USB 音频接口，未检测到电量。若耳机接在 3.5 mm 插孔上，该接口无法传回电量。";
                        else if(!String.IsNullOrWhiteSpace(s.Name))others[code]=s.Name+"（"+code+"）已识别为音频设备，暂未获取电量。";
                    }
                    if(previouslyReported.Contains(code))continue;
                    var channel=PassiveScan.Match(s,onlyKeys);
                    if(channel.HasValue && !(channel.Value==Pushes.Kind.Jbl && MoreAudio.Takes(s))) {
                        HidTransport.Handled(path);
                        Track(result,code);
                        others.Remove(code);
                        listeners.Add(new PassiveScan.Request(path,code,s,channel.Value));
                        continue;
                    }
                    string group=null;
                    foreach(var item in Candidates(s,onlyKeys)) {
                        if(group==null)group=code+"-"+HidTransport.ShortKey(HidTransport.Group(path));
                        if(done.Contains(group))break;
                        if(!budgets.ContainsKey(group))budgets[group]=Tick.Milliseconds+7000;
                        if(Tick.Milliseconds>budgets[group])break;
                        Track(result,code);
                        var family=item.Family;
                        string name=ReadableName(s.Name,family.Brand,family.DisplayName(s));
                        if(family.StandAsideFor.Any(Busy)) {
                            tried[group]=name+"（"+code+"）的原厂软件正在运行，本轮跳过查询以避免冲突。";break;
                        }
                        var way=item.Way;
                        string ck=group+":"+way.Name+":"+HidTransport.ShortKey(path);
                        BatteryRead? sample=null;
                        DateTime? cached=null;
                        bool slowKeys=way.Name.StartsWith("sonix.") || way.Name.StartsWith("eweadn.") || way.Name=="vgn.v108" || way.Name=="aula.f99max";
                        bool askNow=result.Manual && (slowKeys || way.Name=="atk.evision" || way.Name=="mchose.qhw" || way.Name=="mchose.by");
                        if(!askNow && Cache.TryGetValue(ck,out Previous prev) && prev.Next>Tick.Milliseconds) {
                            sample=prev.Data;cached=prev.When;
                        } else {
                            int minimum=way.MinIntervalMs;
                            if(slowKeys && !live)minimum=Math.Max(minimum,300000);
                            try {
                                using(var port=new ProfilePort(path,s,way)) sample=ProfileReader.Exchange(port,s,way);
                            }
                            catch(Exception ex) when(ex is TimeoutException || ex is IOException || ex is UnauthorizedAccessException){}
                            if(minimum>0)Cache[ck]=new Previous { Next=Tick.Milliseconds+minimum,When=DateTime.Now,Data=sample,Path=path };
                        }
                        if(way.Name=="hecate.dual8k" && !DualLevels.Publish(path,sample,Tick.Milliseconds) && sample?.Percent==100){
                            result.ConfirmSoon=true;
                            tried[group]=name+"（"+code+"）正在确认连接后的首次满电读数。";
                            continue;
                        }
                        string status=name+"（"+code+"）";
                        if(sample.HasValue) {
                            var val=sample.Value;
                            if(val.Asleep) {
                                tried[group]=ReceiverStatus.NoReading;
                                if(!way.ProbeOnAsleep)break;
                                continue;
                            }
                            if(!String.IsNullOrWhiteSpace(val.Model))name=val.Model;
                            if(Store(result,"usb-"+group,name,item.Kind,way.Transport==WayTransport.Listen?"USB 主动上报":"USB 设备报告",val,cached)){
                                done.Add(group);result.ReportedUsb.Add(code);tried.Remove(group);others.Remove(code);break;
                            }
                            if(val.Charging){tried[group]=status+" 正在充电，设备未返回可用百分比。";break;}
                        }
                        if(!tried.ContainsKey(group))tried[group]=ReceiverStatus.NoReading;
                    }
                } catch(Exception ex) {result.Note("外设接口检查未完成（"+ex.GetType().Name+"）");}
            }
            // Some JBL dongles expose a second status-only collection next
            // to the feature reports. Do not show the same physical unit twice.
            listeners.RemoveAll(d=>d.Type==Pushes.Kind.Jbl &&
                done.Contains(d.Code+"-"+HidTransport.ShortKey(HidTransport.Group(d.Path))));
            PassiveScan.Synchronize(listeners,result);
            foreach(var t in tried)if(!done.Contains(t.Key))result.Note(t.Value);
            foreach(var pair in others)
                if(!result.ReportedUsb.Contains(pair.Key) && !listeners.Any(d=>d.Code==pair.Key) && !tried.Keys.Any(x=>x.StartsWith(pair.Key+"-")) &&
                   !result.Items.Any(r=>r.Kind=="headset" && r.Name!="" && pair.Value.StartsWith(r.Name))) result.Note(pair.Value);
        }
    }
}

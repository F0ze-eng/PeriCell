using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;
using System.Diagnostics;
using Microsoft.Win32;

namespace PeriCell
{
    internal sealed class Reading
    {
        public string Id, Name, Source, Kind, Tier;
        public int Percent;
        public bool? Charging;
        public bool Lost, Cached;
        public DateTime Seen;
        public bool IsKeyOrMouse { get { return Kind=="mouse" || Kind=="keyboard"; } }
        public bool Approx { get { return Source.Contains("估算") || Source.Contains("档位"); } }
        public string Value { get { return Tier==null ? (Approx ? "≈" : "") + Percent + "%" : "电量"+Tier; } }
        public string Category
        {
            get { switch (Kind) {
                case "mouse": return "鼠标";
                case "keyboard": return "键盘";
                case "phone": return "手机";
                case "headset": return "耳机";
                case "gamepad": return "手柄";
                default: return "设备";
            }}
        }
        public string Subtitle
        {
            get {
                if(Lost) return "暂未响应  ·  上次 " + Seen.ToString("HH:mm");
                if(Cached) return Category+"  ·  "+Seen.ToString("HH:mm")+" 读数";
                return Category + "  ·  " + Source + (Charging == true ? "  ·  充电中" : "");
            }
        }
        public string Tip {
            get { return Name+"   "+Value+" \n"+Subtitle+"   "+Seen.ToString("HH:mm:ss"); }
        }
    }

    internal sealed class ScanResult
    {
        public readonly List<Reading> Items = new List<Reading>();
        public readonly List<string> Notes = new List<string>();
        public readonly List<string> Hardware = new List<string>();
        public bool Manual;
        public void Note(string text) { if(!String.IsNullOrWhiteSpace(text) && !Notes.Contains(text.Trim())) Notes.Add(text.Trim()); }
        public void Add(string id,string name,int percent,bool? charging,string source,string kind)
        {
            Record(id,name,percent,charging,source,kind,DateTime.Now,false);
        }
        public void AddCached(string id,string name,int percent,bool? charging,string source,string kind,DateTime seen)
        {
            Record(id,name,percent,charging,source,kind,seen,true);
        }
        void Record(string id,string name,int percent,bool? charging,string source,string kind,DateTime seen,bool cached)
        {
            if (String.IsNullOrWhiteSpace(id) || percent < 0 || percent > 100) return;
            if (Items.Any(d => d.Id == id)) return;
            string clean = new string((name ?? "").Where(c => !Char.IsControl(c)).ToArray()).Trim();
            if(clean.Length>100) clean=clean.Substring(0,100);
            Items.Add(new Reading { Id=id, Name=clean.Length==0 ? "无线外设" : clean, Percent=percent, Charging=charging,
                Kind=kind ?? "other", Source=source ?? "HID", Seen=seen, Cached=cached });
        }

        void Run(string title,Action<ScanResult> scan)
        {
            try { scan(this); } catch(Exception ex) { Note(title+" 读取失败（"+ex.GetType().Name+"）"); }
        }
        public static ScanResult Poll(bool manual, bool onlyKeys)
        {
            var result = new ScanResult {Manual=manual};
            try {
                HidTransport.BeginSnapshot();
                result.Run("罗技",Logitech.Scan);
                result.Run("容圆",Rongyuan.Scan);
                result.Run("雷蛇",Razer.Scan);
                result.Run("华硕",Asus.Scan);
                result.Run("CompX",CompX.Scan);
                result.Run("赛睿与海盗船",Extra.Scan);
                result.Run("其他键鼠",MoreKeys.Scan);
                result.Run("雷柏",Rapoo.Scan);
                result.Run("蓝牙",Bluetooth.Scan);
                if (!onlyKeys) result.Run("游戏手柄",Gamepads.Scan);
                if (!onlyKeys) result.Run("USB 耳机",Headsets.Scan);
                result.Run("标准 HID",HidTransport.StandardBattery);
            } finally {HidTransport.EndSnapshot();}
            return result;
        }
    }

    internal sealed class Preferences
    {
        public int Seconds {get;set;}
        public int Low {get;set;}
        public string Mode {get;set;}
        public string Pinned {get;set;}
        public bool OnlyKeys {get;set;}
        public bool DockOnTaskbar {get;set;}
        public Preferences() { Seconds=60; Low=20; Mode="separate"; Pinned=""; DockOnTaskbar=true; }
        public static string Folder { get {
#if TESTS
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-storage");
#else
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PeriCell");
#endif
        }}
        const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string StartupName = "PeriCell";
        static string StartupValue { get {return "\""+System.Reflection.Assembly.GetExecutingAssembly().Location+"\" --quiet";}}
        public static bool StartsWithWindows {
            get {
                try { using(var k=Registry.CurrentUser.OpenSubKey(StartupKey)) return k!=null && (string)k.GetValue(StartupName)==StartupValue; }
                catch { return false; }
            }
            set {
                using(var k=Registry.CurrentUser.CreateSubKey(StartupKey))
                {
                    if(value) k.SetValue(StartupName,StartupValue);
                    else k.DeleteValue(StartupName,false);
                }
            }
        }
        static string Config {get { return Path.Combine(Folder, "settings.json"); }}
        public static Preferences Read()
        {
            try {
                if(File.Exists(Config)) {
                    var p=new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(Config));
                    if(!new[]{15,30,60,120,300}.Contains(p.Seconds)) p.Seconds=60;
                    if(!new[]{0,10,15,20,25,30}.Contains(p.Low)) p.Low=20;
                    if(!new[]{"keys","min","rotate","separate","all","pin"}.Contains(p.Mode)) p.Mode="separate";
                    if(p.Mode=="pin" && String.IsNullOrEmpty(p.Pinned)) p.Mode="separate";
                    return p;
                }
            } catch { }
            return new Preferences();
        }
        public void Save()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Config+".tmp",new JavaScriptSerializer().Serialize(this),new UTF8Encoding(false));
            if(File.Exists(Config)) File.Replace(Config+".tmp",Config,null);
            else File.Move(Config+".tmp",Config);
        }
    }

    internal sealed class MonitorState
    {
        public Preferences Options;
        public List<Reading> Items = new List<Reading>();
        public List<string> Notes = new List<string>();
        public List<string> Hardware = new List<string>();
        public DateTime Last;
        public bool Busy;
        public int Position;
        readonly HashSet<string> alerted = new HashSet<string>();
        public MonitorState(Preferences p) { Options=p; }
        public List<Reading> Visible {
            get {return Items.Where(d=> !Options.OnlyKeys || d.IsKeyOrMouse).ToList();}
        }
        public void Merge(ScanResult fresh)
        {
            Last=DateTime.Now;
            Notes=fresh.Notes;
            Hardware=fresh.Hardware;
            var all = fresh.Items.ToList();
            foreach (var previous in Items)
                if (!all.Any(d=>d.Id==previous.Id) && (Last-previous.Seen).TotalMinutes<30) {
                    previous.Lost=true;
                    all.Add(previous);
                }
            Items=all.OrderBy(x=>x.Lost).ThenBy(x=>x.Kind=="mouse"?0:x.Kind=="keyboard"?1:x.Kind=="headset"?2:x.Kind=="phone"?4:3).ThenBy(x=>x.Name).ToList();
        }

        public List<Reading> NewAlerts()
        {
            List<Reading> low=new List<Reading>();
            if (Options.Low==0) { alerted.Clear(); return low; }
            foreach(var d in Visible.Where(x=>!x.Lost && !x.Cached)) {
                if (d.Charging==true || d.Percent>Options.Low+3) alerted.Remove(d.Id);
                else if(d.Percent<=Options.Low && alerted.Add(d.Id)) low.Add(d);
            }
            return low;
        }

        public List<Reading> Targets()
        {
            var all = Visible;
            if(all.Count==0) return all;
            var active=all.Where(d=>!d.Lost).ToList();
            var set=active.Count==0?all:active;
            if (Options.Mode=="pin")
            {
                var pin=all.FirstOrDefault(d=>d.Id==Options.Pinned);
                if(pin!=null) return new List<Reading>{pin};
                return new List<Reading>();
            }
            if(Options.Mode=="all") return all;
            if(Options.Mode=="separate") {
                var pair=all.Where(d=>d.IsKeyOrMouse).ToList();
                if(pair.Count!=0) return pair;
            }
            if(Options.Mode=="keys" && set.Any(d=>d.IsKeyOrMouse)) set=set.Where(d=>d.IsKeyOrMouse).ToList();
            if(Options.Mode=="rotate") return new List<Reading>{ set[Position%set.Count] };
            return new List<Reading>{ set.OrderBy(d=>d.Percent).First() };
        }
        public string ModeText {
            get { switch(Options.Mode) {
                case "all": return "全部设备";
                case "pin": var device=Visible.Find(d=>d.Id==Options.Pinned); return device==null?"固定设备离线":"固定  ·  "+device.Name;
                case "rotate": return "每 5 秒轮换";
                case "separate": return "键鼠分开显示";
                case "min": return "所有设备最低电量";
                default: return "键鼠最低电量";
            }}
        }
        public string Report()
        {
            var b = new StringBuilder("PeriCell 1.1   "+(Last==default(DateTime)?"正在检测":Last.ToString("yyyy-MM-dd HH:mm:ss")));
            foreach(var d in Items)
                b.Append("\r\n").Append(d.Name+"   "+d.Value+"   "+d.Subtitle);
            if(Hardware.Count>0) b.Append("\r\n键鼠 USB 编号  ").Append(String.Join("  ",Hardware));
            if(Options.OnlyKeys) b.Append("\r\n已启用仅显示键鼠，USB 耳机检测已暂停。");
            foreach(string s in Notes) b.Append("\r\n").Append(s);
            return b.ToString();
        }
    }
}

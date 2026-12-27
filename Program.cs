using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

[assembly: AssemblyTitle("PeriCell 外设电量")]
[assembly: AssemblyProduct("PeriCell")]
[assembly: AssemblyDescription("任务栏键鼠、耳机与蓝牙设备电量监视器")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
namespace PeriCell
{
    internal static class Program
    {
        static readonly string SingleId=@"Local\PeriCell_40AD6120_AF33_4A53_A01D_41968867C59B";
        [STAThread]
        static int Main(string[] args)
        {
            bool first;
            using(var mutex=new Mutex(true,SingleId,out first))
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,SingleId+"_open"))
            {
                if(!first)
                {
                    if(!args.Contains("--quiet")) signal.Set();
                    return 0;
                }
                try {
                    Forms.Application.EnableVisualStyles();
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    using(var program=new Controller(app,signal))
                    {
                        app.Startup+=delegate { program.Start(args.Contains("--quiet")); };
                        return app.Run();
                    }
                }
                catch(Exception ex)
                {
                    Error(ex);
                    MessageBox.Show("打开外设电量时遇到问题。错误类型为 "+ex.GetBaseException().GetType().Name+
                        "。\n请查看 %LOCALAPPDATA%\\PeriCell\\error.txt。","PeriCell",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return 1;
                }
                finally {mutex.ReleaseMutex();}
            }
        }
        public static void Error(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Preferences.Folder);
                File.WriteAllText(Path.Combine(Preferences.Folder,"error.txt"), DateTime.Now.ToString("s")+
                    Environment.NewLine+ex.GetBaseException().GetType().FullName+Environment.NewLine+ex.GetBaseException().StackTrace);
            } catch { }
        }
    }

    internal sealed class TraySlot : IDisposable
    {
        public readonly Forms.NotifyIcon Icon = new Forms.NotifyIcon();
        Drawing.Icon image;
        string last;
        public void Set(Reading d,string tip,int low)
        {
            string key=d==null?"blank":d.Tier+d.Percent+"-"+Badge.ColorOf(d,low);
            if(key!=last)
            {
                var rendered=Badge.Make(d,low);
                var previous=image;
                image=rendered;
                Icon.Icon=rendered;
                if(previous!=null) previous.Dispose();
                last=key;
            }
            if(tip.Length>63) tip=tip.Substring(0,Char.IsHighSurrogate(tip[61])?61:62)+"…";
            if(Icon.Text!=tip) Icon.Text=tip;
            if(!Icon.Visible) Icon.Visible=true;
        }
        public void Dispose()
        {
            Icon.Visible=false; Icon.Dispose();
            if(image!=null) image.Dispose();
        }
    }

    internal sealed class Controller : IDisposable
    {
        readonly Application app;
        readonly MonitorState state=new MonitorState(Preferences.Read());
        readonly Window window;
        readonly PanelView view;
        readonly EventWaitHandle signal;
        readonly DispatcherTimer timer = new DispatcherTimer {Interval=TimeSpan.FromSeconds(1)};
        readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
        readonly List<TraySlot> slots=new List<TraySlot>();
        TaskbarBand band;
        TraySlot alertIcon;
        DateTime alertUntil=DateTime.MaxValue;
        bool onBar;
        DateTime nextRead=DateTime.MinValue, nextRotate=DateTime.MinValue, clearMessage=DateTime.MaxValue;
        DateTime hiddenAt=DateTime.MinValue, queuedScan=DateTime.MaxValue;
        bool ending, locked, pendingManual;
        bool waitingForActivity;
        DateTime lastFastRetry=DateTime.MinValue;
        string toast;
        IntPtr hwnd;
        HwndSource source;
        Forms.Screen screen;
        const uint BottomFlags=0x0015; // NOSIZE | NOZORDER | NOACTIVATE
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint flags);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out WinRect bounds);
        [StructLayout(LayoutKind.Sequential)] struct WinRect { public int L,T,R,B; }
        [StructLayout(LayoutKind.Sequential)] struct LastActivity { public uint Size,Tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastActivity data);
        // This only requests the OS idle time. No input hook or input content.
        static uint IdleMs()
        {
            var v=new LastActivity{Size=8};
            return GetLastInputInfo(ref v)?unchecked((uint)Environment.TickCount-v.Tick):UInt32.MaxValue;
        }

        public Controller(Application a,EventWaitHandle evt)
        {
            app=a; signal=evt;
            view=new PanelView(state);
            view.Command=Do;
            window=new Window {
                ShowInTaskbar=false,ShowActivated=true,AllowsTransparency=true,Topmost=true,
                ResizeMode=ResizeMode.NoResize,WindowStyle=WindowStyle.None,
                WindowStartupLocation=WindowStartupLocation.Manual,SizeToContent=SizeToContent.WidthAndHeight,
                Background=Brushes.Transparent,Content=view,Title="PeriCell 外设电量",Left=0,Top=0
            };
            window.Deactivated+=delegate {
                if(!ending && window.IsVisible) {hiddenAt=DateTime.UtcNow; window.Hide();}
            };
            window.PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Key==Key.Escape) {Do(view.Page=="home"?"hide":"back"); e.Handled=true;}
                if(e.Key==Key.F5) {Refresh(true);e.Handled=true;}
            };
            window.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
                if(!ending && !app.Dispatcher.HasShutdownStarted) {e.Cancel=true;window.Hide();}
            };
            window.SizeChanged+=delegate { if(window.IsVisible) Reposition(); };
            menu.ShowImageMargin=false;
            menu.Items.Add("打开外设电量",null,delegate{Open("home");});
            menu.Items.Add("立即刷新",null,delegate{Refresh(true);});
            menu.Items.Add("任务栏显示方式",null,delegate{Open("modes");});
            menu.Items.Add("设置",null,delegate{Open("settings");});
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出 PeriCell",null,delegate{Do("quit");});
            timer.Tick+=delegate { Tick(); };
            app.SessionEnding+=delegate {ending=true;};
        }
        public void Start(bool quiet)
        {
            hwnd=new WindowInteropHelper(window).EnsureHandle();
            source=HwndSource.FromHwnd(hwnd);
            source.AddHook(Messages);
            SystemEvents.PowerModeChanged+=PowerChange;
            SystemEvents.SessionSwitch+=SessionChange;
            state.Busy=false;
            try { band=new TaskbarBand(view,BandAction); } catch(Exception ex) {Program.Error(ex);}
            DrawIcons();
            Refresh(false);
            if(!quiet) Open("home");
            timer.Start();
        }
        IntPtr Messages(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
            // Re-enumerate after a USB arrival/removal; coalesce bursts of messages.
            if(msg==0x219 && (w.ToInt64()==7 || w.ToInt64()==0x8000 || w.ToInt64()==0x8004))
                queuedScan=DateTime.UtcNow.AddSeconds(2);
            return IntPtr.Zero;
        }
        void PowerChange(object s,PowerModeChangedEventArgs e)
        {
            if(e.Mode==PowerModes.Resume && !ending)
                app.Dispatcher.BeginInvoke(new Action(delegate {queuedScan=DateTime.UtcNow.AddSeconds(3);}));
        }
        void SessionChange(object s,SessionSwitchEventArgs e)
        {
            if(ending) return;
            app.Dispatcher.BeginInvoke(new Action(delegate{
                if(e.Reason==SessionSwitchReason.SessionLock) {locked=true;window.Hide();if(band!=null)band.Pause();}
                if(e.Reason==SessionSwitchReason.SessionUnlock) {locked=false;queuedScan=DateTime.UtcNow.AddSeconds(1);}
            }));
        }
        void Tick()
        {
            if(ending || locked) return;
            DateTime now=DateTime.UtcNow;
            if(alertIcon!=null && now>=alertUntil) {alertIcon.Dispose();alertIcon=null;}
            PositionBand();
            if(signal.WaitOne(0)) Open("home");
            if(!state.Busy && PassiveScan.Update(state))PresentReadings();
            if(waitingForActivity && !state.Busy && IdleMs()<1800 && (now-lastFastRetry).TotalSeconds>15)
            {
                waitingForActivity=false;
                lastFastRetry=now;
                queuedScan=now.AddMilliseconds(300);
            }
            if(!state.Busy && (now>=nextRead || now>=queuedScan)) Refresh(false);
            if(now>=nextRotate)
            {
                nextRotate=now.AddSeconds(5);
                if(state.Options.Mode=="rotate") {state.Position=(state.Position+1)%100000; DrawIcons();}
            }
            if(now>=clearMessage)
            {
                clearMessage=DateTime.MaxValue; toast=null;
                if(window.IsVisible) Repaint();
            }
        }
        void Refresh(bool manual)
        {
            if(ending) return;
            if(state.Busy) { if(manual) pendingManual=true; return; }
            state.Busy=true;
            queuedScan=DateTime.MaxValue;
            if(window.IsVisible && view.Page=="home") Repaint();
            bool only=state.Options.OnlyKeys;
            bool split=state.Options.EarbudDetails;
            Task.Run(delegate {
                try {return ScanResult.Poll(manual,only,split);}
                catch(Exception ex) {
                    var bad=new ScanResult(); bad.Note("本次检测未能完成（"+ex.GetType().Name+"）"); return bad;
                }
            }).ContinueWith(t=>{
                if(ending || app.Dispatcher.HasShutdownStarted) return;
                app.Dispatcher.BeginInvoke(new Action(delegate {
                    if(ending) return;
                    state.Busy=false;
                    nextRead=DateTime.UtcNow.AddSeconds(state.Options.Seconds);
                    if(state.Options.OnlyKeys!=only || state.Options.EarbudDetails!=split) {Refresh(false);return;}
                    state.Merge(t.Result);
                    if(t.Result.ConfirmSoon)queuedScan=DateTime.UtcNow.AddMilliseconds(2200);
                    waitingForActivity=IdleMs()>3000 && (state.Items.Any(x=>x.IsKeyOrMouse && x.Lost) ||
                        state.Notes.Any(x=>x.Contains("休眠") || x.Contains("唤醒")));
                    PresentReadings();
                    if(pendingManual) {pendingManual=false;Refresh(true);}
                }));
            },TaskScheduler.Default);
        }
        void PresentReadings()
        {
            DrawIcons();
            if(window.IsVisible && (view.Page=="home" || view.Page=="details")) Repaint();
            var alerts=state.NewAlerts();
            if(!locked && alerts.Count>0)
            {
                var text=String.Join("\n",alerts.Take(5).Select(d=>d.Name+"  "+d.Value));
                Forms.NotifyIcon notify;
                if(slots.Count>0) notify=slots[0].Icon;
                else {
                    if(alertIcon==null) {
                        alertIcon=new TraySlot();
                        alertIcon.Icon.BalloonTipClicked+=delegate {Open("home");};
                        alertIcon.Icon.MouseClick+=delegate {Open("home");};
                    }
                    alertIcon.Set(alerts[0],text,state.Options.Low);
                    alertUntil=DateTime.UtcNow.AddSeconds(10);
                    notify=alertIcon.Icon;
                }
                notify.ShowBalloonTip(6000,"外设电量偏低",text,Forms.ToolTipIcon.Warning);
            }
        }
        void BandAction(string action)
        {
            if(ending || locked) return;
            if(action=="position") { PositionBand(); return; }
            if(action=="toggle") {
                if(window.IsVisible) window.Hide();
                else if((DateTime.UtcNow-hiddenAt).TotalMilliseconds>190) Open("home");
            }
            else if(action=="settings") Open("settings");
            else if(action=="refresh") Refresh(true);
        }
        void PositionBand()
        {
            bool wasOnBar=onBar;
            UpdateBand();
            if(wasOnBar!=onBar) DrawTray();
        }
        void UpdateBand()
        {
            onBar=false;
            if(band==null || locked || ending) return;
            try { onBar=band.Sync()!=BandAvailability.Unavailable; }
            catch(Exception ex) {
                Program.Error(ex);
                band.Pause();
                band.Dispose();
                band=null;
            }
        }
        void DrawIcons()
        {
            UpdateBand();
            DrawTray();
        }
        void DrawTray()
        {
            var list=state.Targets();
            int count=onBar?0:Math.Max(1,list.Count);
            while(slots.Count>count) { slots[slots.Count-1].Dispose(); slots.RemoveAt(slots.Count-1); }
            while(slots.Count<count)
            {
                var s=new TraySlot();
                s.Icon.ContextMenuStrip=menu;
                s.Icon.MouseUp+=delegate(object sender,Forms.MouseEventArgs e){
                    if(e.Button!=Forms.MouseButtons.Left) return;
                    if(window.IsVisible) {window.Hide(); return;}
                    if((DateTime.UtcNow-hiddenAt).TotalMilliseconds>220) Open("home");
                };
                s.Icon.BalloonTipClicked+=delegate { Open("home"); };
                slots.Add(s);
            }
            for(int i=0;i<count;i++)
            {
                Reading d=list.Count==0?null:list[i];
                    string tip;
                if(d==null) tip=state.Last==default(DateTime)?"正在查找外设…":state.Options.Mode=="pin"?"固定的设备暂无读数，单击查看其他设备":"暂无可用电量，单击查看详情";
                else
                {
                    tip=d.Name+"   "+d.Value+(d.Lost?" · 上次 "+d.Seen.ToString("HH:mm"):
                        d.Cached?" · "+d.Seen.ToString("HH:mm")+" 读数":d.Charging==true?" · 充电中":"");
                    if(count==1)
                        foreach(var other in state.Visible.Where(x=>x.Id!=d.Id))
                        {
                            string extra="\n"+other.Name+"   "+other.Value+(other.Lost?" · 上次":other.Cached?" · 缓存":"");
                            if(tip.Length+extra.Length>63) break;
                            tip+=extra;
                        }
                }
                if(d!=null && d.HasParts)tip=d.Name+"  "+d.Value+"\n"+d.PartsText;
                slots[i].Set(d,tip,state.Options.Low);
            }
        }
        void Reposition()
        {
            if(screen==null || hwnd==IntPtr.Zero || source==null || source.CompositionTarget==null) return;
            var rect=screen.WorkingArea;
            var transform=source.CompositionTarget.TransformToDevice;
            int inset=(int)Math.Round(12*transform.M11);
            WinRect bounds;
            if(!GetWindowRect(hwnd,out bounds)) return;
            int width=bounds.R-bounds.L, height=bounds.B-bounds.T;
            if(width<=0 || height<=0) return;
            int x=Math.Max(rect.Left,rect.Right-width-inset);
            int y=Math.Max(rect.Top,rect.Bottom-height-inset);
            if(bounds.L!=x || bounds.T!=y) SetWindowPos(hwnd,IntPtr.Zero,x,y,0,0,BottomFlags);
        }
        void Open(string page)
        {
            if(ending) return;
            screen=Forms.Screen.FromPoint(Forms.Cursor.Position);
            view.Page=page; toast=null;
            Repaint();
            window.Show();
            window.UpdateLayout();
            Reposition();
            SetForegroundWindow(hwnd);
            window.Activate();
            if(!state.Busy && (DateTime.Now-state.Last).TotalSeconds>Math.Min(state.Options.Seconds,20)) Refresh(false);
        }
        void Repaint()
        {
            if(screen!=null && source!=null && source.CompositionTarget!=null)
            {
                double available=screen.WorkingArea.Height/source.CompositionTarget.TransformToDevice.M22;
                view.MaxBody=Math.Min(438,Math.Max(120,available-230));
            }
            view.Rebuild(toast);
            if(window.IsVisible) {
                window.UpdateLayout();
                Reposition();
            }
        }
        void Message(string s)
        {
            toast=s;
            clearMessage=DateTime.UtcNow.AddSeconds(3);
        }
        void Do(string action)
        {
            if(ending) return;
            toast=null;
            var opt=state.Options;
            bool save=false;
            if(action=="quit") { ending=true; app.Shutdown(); return; }
            if(action=="hide") { window.Hide(); return; }
            if(action=="back") view.Page=view.Page=="catalog"?"details":"home";
            if(action=="settings" || action=="modes" || action=="details" || action=="catalog") view.Page=action;
            if(action=="refresh") Refresh(true);
            if(action=="copy") {
                try {Clipboard.SetText(state.Report()); Message("已复制本次检测结果。");}
                catch {Message("剪贴板暂时不可用，请重试。");}
            }
            if(action=="startup") {
                try {Preferences.StartsWithWindows=!Preferences.StartsWithWindows;}
                catch { Message("无法更改当前用户的启动设置。"); }
            }
            if(action=="dock") {
                opt.DockOnTaskbar=!opt.DockOnTaskbar;
                save=true;
            }
            if(action.StartsWith("mode:") || action.StartsWith("pin:"))
            {
                bool pin=action.StartsWith("pin:");
                opt.Pinned=pin?action.Substring(4):"";
                opt.Mode=pin?"pin":action.Substring(5);
                if(opt.OnlyKeys && (opt.Mode=="audio" || opt.Mode=="gear")){
                    opt.OnlyKeys=false;queuedScan=DateTime.UtcNow;
                }
                state.Position=0;
                nextRotate=DateTime.UtcNow.AddSeconds(5);
                view.Page="home"; save=true;
            }
            if(action=="earbuds"){
                opt.EarbudDetails=!opt.EarbudDetails;
                if(!opt.EarbudDetails) {
                    state.Items.RemoveAll(r=>r.Id.StartsWith("bt-",StringComparison.Ordinal) &&
                        r.Kind=="headset" && r.HasParts && r.Source!="Windows 蓝牙");
                    foreach(var entry in state.Items.Where(r=>r.Kind=="headset" && r.Id.StartsWith("bt-",StringComparison.Ordinal)))entry.Parts=null;
                }
                save=true;queuedScan=DateTime.UtcNow;
            }
            if(action=="filter") {
                opt.OnlyKeys=!opt.OnlyKeys;
                if(opt.OnlyKeys && opt.Mode=="audio")opt.Mode="separate";
                if(opt.OnlyKeys && opt.Mode=="pin" && !state.Visible.Any(d=>d.Id==opt.Pinned))
                {opt.Pinned=""; opt.Mode="separate";}
                save=true; queuedScan=DateTime.UtcNow;
            }
            if(action.StartsWith("low:")) {
                opt.Low=Int32.Parse(action.Substring(4)); save=true;
                if(opt.Low==0) state.NewAlerts();
            }
            if(action.StartsWith("rate:")) {
                opt.Seconds=Int32.Parse(action.Substring(5)); save=true;
                nextRead=DateTime.UtcNow.AddSeconds(opt.Seconds);
            }
            if(save)
            {
                try { opt.Save(); } catch {Message("本次更改已生效，但未能写入本地设置。");}
                DrawIcons();
            }
            Repaint();
        }
        public void Dispose()
        {
            ending=true; timer.Stop();
            PassiveScan.Shutdown();
            SystemEvents.PowerModeChanged-=PowerChange;
            SystemEvents.SessionSwitch-=SessionChange;
            if(source!=null && !source.IsDisposed) source.RemoveHook(Messages);
            if(band!=null)band.Dispose();
            if(alertIcon!=null)alertIcon.Dispose();
            foreach(var s in slots) s.Dispose();
            slots.Clear(); menu.Dispose();
        }
    }
}

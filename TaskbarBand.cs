using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PeriCell
{
    // Own top-level surface, positioned inside the primary taskbar bounds.
    // It never reparents, injects code into, or modifies Explorer.
    internal sealed class TaskbarBand : IDisposable
    {
        readonly Window surface;
        readonly IntPtr handle;
        readonly HwndSource source;
        readonly MonitorState state;
        readonly PanelView art;
        readonly Action<string> invoke;
        readonly LocationEvent movedCallback;
        readonly DispatcherTimer reposition;
        IntPtr watchedBar,movedHook;
        bool light;
        DateTime themeCheck=DateTime.MinValue;
        string lastDrawing;
        bool closed;
        static readonly IntPtr Topmost=new IntPtr(-1);
        static readonly Brush Clear=BrushFor("#02000000");
        static readonly FontFamily Font=new FontFamily("Segoe UI, Microsoft YaHei UI");
        public IntPtr Handle {get{return handle;}}
        public bool Visible {get{return surface.IsVisible && !closed;}}
        public FrameworkElement Face {get{return surface.Content as FrameworkElement;}}
        public string Description {get;private set;}
        [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetLong(IntPtr h,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetLong(IntPtr h,int index,IntPtr value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint process);
        [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
        delegate void LocationEvent(IntPtr hook,uint evt,IntPtr hwnd,int objectId,int childId,uint thread,uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,LocationEvent callback,uint pid,uint tid,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr handle);

        public TaskbarBand(PanelView view,Action<string> onAction)
        {
            art=view;state=view.State;invoke=onAction;
            movedCallback=BarMoved;
            reposition=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(16)};
            reposition.Tick+=delegate {
                reposition.Stop();
                if(!closed) invoke("position");
            };
            surface=new Window {
                Title="PeriCell 任务栏电量", ShowInTaskbar=false,ShowActivated=false,
                AllowsTransparency=true,Background=Clear,WindowStyle=WindowStyle.None,
                ResizeMode=ResizeMode.NoResize,Topmost=true,Focusable=false,
                WindowStartupLocation=WindowStartupLocation.Manual,
                Width=1,Height=1,Left=-3000,Top=-3000,UseLayoutRounding=true
            };
            TextOptions.SetTextFormattingMode(surface,TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(surface,TextRenderingMode.Grayscale);
            handle=new WindowInteropHelper(surface).EnsureHandle();
            source=HwndSource.FromHwnd(handle);
            long flags=GetLong(handle,-20).ToInt64();
            SetLong(handle,-20,new IntPtr((flags|0x08000080L)&~0x00040000L)); // NOACTIVATE, TOOLWINDOW
            source.AddHook(Message);
            surface.MouseUp+=delegate(object sender,MouseButtonEventArgs e){
                if(e.ChangedButton==MouseButton.Left) invoke("toggle");
                else if(e.ChangedButton==MouseButton.Right) invoke("settings");
                else if(e.ChangedButton==MouseButton.Middle) invoke("refresh");
                e.Handled=true;
            };
            surface.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
                if(!closed && !surface.Dispatcher.HasShutdownStarted) { e.Cancel=true; }
            };
        }

        // Only the thread owning Shell_TrayWnd, only window location events.
        // The callback runs on our own UI thread, outside the Explorer process.
        // The periodic check also covers Explorer restarts and missed events.
        void Observe(IntPtr bar)
        {
            if(watchedBar==bar) return;
            if(movedHook!=IntPtr.Zero) {UnhookWinEvent(movedHook);movedHook=IntPtr.Zero;}
            watchedBar=bar;
            reposition.Stop();
            if(bar==IntPtr.Zero) return;
            uint pid;
            uint tid=GetWindowThreadProcessId(bar,out pid);
            if(tid!=0 && pid!=0)
                movedHook=SetWinEventHook(0x800b,0x800b,IntPtr.Zero,movedCallback,pid,tid,2);
        }
        void BarMoved(IntPtr hook,uint evt,IntPtr hwnd,int objectId,int childId,uint thread,uint time)
        {
            if(closed || hook!=movedHook || objectId!=0 || childId!=0 || hwnd==IntPtr.Zero ||
               watchedBar==IntPtr.Zero || surface.Dispatcher.HasShutdownStarted || reposition.IsEnabled) return;
            if(hwnd==watchedBar || IsChild(watchedBar,hwnd)) reposition.Start();
        }
        IntPtr Message(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
            if(msg==0x21) {handled=true;return new IntPtr(3);} // MA_NOACTIVATE
            if(msg==0x1a || msg==0x31a || msg==0x7e) themeCheck=DateTime.MinValue;
            return IntPtr.Zero;
        }
        static Brush BrushFor(string code)
        {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(code));b.Freeze();return b;
        }
        static TextBlock Text(string body,double size,string color,bool bold)
        {
            return new TextBlock {Text=body,FontFamily=Font,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                Foreground=BrushFor(color),VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.NoWrap};
        }
        static string ShortValue(Reading d)
        {
            if(d.Percent<0) return d.Tier??"—";
            return d.Tier??d.Value;
        }
        static string LongValue(Reading d)
        {
            if(d.Percent<0 && !d.PowerOnly) return d.Name+"   "+d.Source;
            return d.Name+"   "+d.Value+(d.HasParts?"\n"+d.PartsText:"")+"\n"+d.Subtitle;
        }
        internal static List<Reading> ForBand(MonitorState state)
        {
            var list=state.Targets();
            if((state.Options.Mode=="separate" || state.Options.Mode=="gear") && state.Hardware.Count!=0)
            {
                // Reserve matching mouse/keyboard positions before the first
                // valid packet. An em dash is never treated as a battery level.
                foreach(string kind in new[]{"mouse","keyboard"})
                {
                    if(list.Any(d=>d.Kind==kind)) continue;
                    var category=kind=="mouse"?"鼠标":"键盘";
                    foreach(string code in state.Hardware)
                    {
                        var candidates=ModelRow.All.Where(r=>r.Ids.Contains(code) && (r.Kind=="鼠标" || r.Kind=="键盘")).ToList();
                        if(candidates.Count==0 || candidates.Any(r=>r.Kind!=category)) continue;
                        list.RemoveAll(r=>!r.IsKeyOrMouse && !(state.Options.Mode=="gear" && r.Kind=="headset"));
                        list.Add(new Reading {Id="waiting-"+code,Kind=kind,Name=candidates.Count==1?candidates[0].Name:category,
                            Percent=-1,Lost=true,Source="暂未收到电量，唤醒设备后刷新"});
                        break;
                    }
                }
            }
            if(list.Count==0)
            {
                bool busy=state.Last==default(DateTime);
                bool audio=state.Options.Mode=="audio";
                list.Add(new Reading{Id="empty",Kind=audio?"headset":"other",Name=audio?"耳机和音箱":"外设电量",Percent=-1,Tier=busy?"…":"—",
                    Source=busy?"正在读取":audio?"暂无音频设备电量":state.Options.Mode=="pin"?"固定的设备暂未响应":"点击查看检测详情"});
            }
            return list.OrderBy(d=>d.Kind=="mouse"?0:d.Kind=="keyboard"?1:2).ToList();
        }

        FrameworkElement Cell(Reading d,double cellWidth,double height,bool stacked,bool tight,bool bright)
        {
            string normal=bright?"#1C2229":"#F5F8FB";
            string dim=bright?"#5C6472":"#ABB3C0";
            string color=d.Lost || d.Percent<0 && !d.PowerOnly ? dim : normal;
            if(!d.Lost && d.Percent>=0 && d.Charging!=true && d.Percent<=Math.Max(10,state.Options.Low))
                color=d.Percent<=10?(bright?"#B01925":"#FF8F88"):(bright?"#914200":"#FFCA72");
            string text=ShortValue(d);
            bool slim=tight || text.Length>=5;
            bool small=!stacked && cellWidth<60;
            double icon=stacked || small?15:slim?17:20;
            double fontSize=stacked?12.0:small?12.5:slim?13:14.5;
            var line=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center};
            var figure=new Grid{Width=icon,Height=icon,VerticalAlignment=VerticalAlignment.Center};
            figure.Children.Add(art.Icon(d.Glyph,icon,color,stacked?1.9:1.75));
            if(d.Charging==true && !d.Lost)
            {
                var lightning=art.Icon("bolt",11,bright?"#08794F":"#68EDAF",1.4);
                lightning.HorizontalAlignment=HorizontalAlignment.Right;lightning.VerticalAlignment=VerticalAlignment.Bottom;
                lightning.Margin=new Thickness(0,0,-3,-1);
                figure.Children.Add(lightning);
            }
            line.Children.Add(figure);
            var label=Text(text,fontSize,color,true);
            label.Margin=new Thickness(small?3:stacked || tight?4:5,0,0,0);
            if(d.Lost && d.Percent>=0) label.Text="~"+label.Text.TrimStart('≈');
            if(label.Text.Length>=5) label.FontSize=stacked?11:12.5;
            if(d.Percent<0 && d.Tier==null) label.Width=stacked?25:30;
            label.TextAlignment=TextAlignment.Center;
            line.Children.Add(label);
            var fitting=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=line,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            var tile=new Border{Width=cellWidth,Height=height,Child=fitting,CornerRadius=new CornerRadius(5),
                Background=Brushes.Transparent,Padding=new Thickness(stacked?2:3,0,stacked?2:3,0),Cursor=Cursors.Hand};
            Brush hover=BrushFor(bright?"#62FFFFFF":"#21FFFFFF");
            tile.MouseEnter+=delegate{tile.Background=hover;};
            tile.MouseLeave+=delegate{tile.Background=Brushes.Transparent;};
            string info=LongValue(d);
            AutomationProperties.SetName(tile,info);
            tile.ToolTip=new ToolTip{ Content=info+"\n左键查看   ·   右键设置   ·   中键刷新",Placement=PlacementMode.Top,
                VerticalOffset=-7,Padding=new Thickness(10,7,10,7)};
            ToolTipService.SetInitialShowDelay(tile,460);
            return tile;
        }
        internal FrameworkElement BuildFace(IList<Reading> data,BandLayout layout,double scale,bool bright)
        {
            int n=layout.Shown; double w=layout.Box.Width/scale,h=layout.Box.Height/scale;
            double extra=layout.Remainder>0?32:0;
            var g=new Grid {Width=w,Height=h,Background=Brushes.Transparent,UseLayoutRounding=true,SnapsToDevicePixels=true};
            TextOptions.SetTextFormattingMode(g,TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(g,TextRenderingMode.Grayscale);
            var stack=new StackPanel {Orientation=layout.Stack?Orientation.Vertical:Orientation.Horizontal,
                HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center};
            double cell=layout.Stack?w:(w-extra)/n;
            double rowHeight=layout.Stack?h/2:h;
            for(int i=0;i<n;i++)
                stack.Children.Add(Cell(data[i],cell,rowHeight,layout.Stack,cell<72,bright));
            if(layout.Remainder>0)
            {
                var tail=Text("+"+layout.Remainder,12.5,bright?"#3E4853":"#D5DCEA",true);
                tail.TextAlignment=TextAlignment.Center;tail.Width=extra;tail.Cursor=Cursors.Hand;
                tail.ToolTip=String.Join("\n",data.Skip(n).Select(d=>d.Name+"  "+ShortValue(d)));
                stack.Children.Add(tail);
            }
            g.Children.Add(stack);
            if(!layout.Stack) for(int i=1;i<n;i++)
            {
                g.Children.Add(new Border{IsHitTestVisible=false,Background=BrushFor(bright?"#2D101822":"#44FFFFFF"), 
                    Width=1,Height=Math.Min(16,h-4),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
                    Margin=new Thickness(Math.Round(i*cell),0,0,0)});
            }
            return g;
        }
        internal void Pause()
        {
            if(Visible) surface.Hide();
        }
        public BandAvailability Sync()
        {
            if(closed || source.IsDisposed || !state.Options.DockOnTaskbar) {Observe(IntPtr.Zero);Pause();return BandAvailability.Unavailable;}
            var data=ForBand(state);
            double scale=source.CompositionTarget.TransformToDevice.M11;
            if(scale<=0) scale=1;
            BandLayout layout; IntPtr bar;
            var available=BarPosition.Measure(scale,data.Count,out bar,out layout);
            Observe(bar);
            if(available!=BandAvailability.Ready) {Pause();return available;}
            if(DateTime.UtcNow>=themeCheck) {light=BarPosition.IsLight();themeCheck=DateTime.UtcNow.AddSeconds(8);}
            BandRect b=layout.Box;
            string name=String.Join("   ",data.Select(d=>d.Name+"  "+ShortValue(d)));
            string key=light+"/"+b.Width+"/"+b.Height+"/"+layout.Shown+"/"+layout.Stack+"/"+scale+"/"+state.Options.Low+
                String.Join("",data.Select(d=>"|"+d.Id+"/"+d.Kind+"/"+d.Lost+"/"+d.Cached+"/"+d.Charging+"/"+LongValue(d)));
            if(lastDrawing!=key)
            {
                surface.Width=b.Width/scale;
                surface.Height=b.Height/scale;
                surface.Content=BuildFace(data,layout,scale,light);
                AutomationProperties.SetName(surface,name);Description=name;
                lastDrawing=key;
            }
            bool initial=!surface.IsVisible;
            if(surface.WindowState==WindowState.Minimized) surface.WindowState=WindowState.Normal;
            if(initial)
            {
                surface.Left=b.L/scale;surface.Top=b.T/scale;
                surface.Show();
                surface.UpdateLayout();
            }
            BandRect current;
            bool moved=!BarPosition.GetWindowRect(handle,out current) || current.L!=b.L || current.T!=b.T ||
                current.Width!=b.Width || current.Height!=b.Height;
            if(initial || moved || BarPosition.RootAt(b.L+b.Width/2,b.T+b.Height/2)==bar)
            {
                if(!SetWindowPos(handle,Topmost,b.L,b.T,b.Width,b.Height,0x0050)) // SWP_NOACTIVATE | SHOWWINDOW
                {Pause();return BandAvailability.Unavailable;}
            }
            return BandAvailability.Ready;
        }
        public void Dispose()
        {
            if(closed) return;
            closed=true;
            Observe(IntPtr.Zero);
            reposition.Stop();
            if(!source.IsDisposed) {source.RemoveHook(Message);surface.Close();}
        }
    }
}

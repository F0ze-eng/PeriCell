using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using PeriCell;

// Optional interactive desktop regression test. Uses only local scratch
// windows, no mouse/keyboard input, Explorer commands or foreground changes.
class OrderChecks
{
    const uint Keep=0x213;
    const uint Show=0x40;
    static readonly IntPtr Top=new IntPtr(-1);
    static readonly List<IntPtr> windows=new List<IntPtr>();
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateWindowEx(uint ex,string cls,string title,uint style,int x,int y,int width,int height,
        IntPtr parent,IntPtr menu,IntPtr instance,IntPtr data);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h,uint color,byte alpha,uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr behind,int x,int y,int w,int ht,uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int command);
    static BandRect box;
    static Dispatcher ui;
    static void Check(bool okay,string msg){if(!okay)throw new Exception(msg);}
    static IntPtr Make(string name)
    {
        // WS_EX_TOOLWINDOW | LAYERED | NOACTIVATE. Alpha=1 is hit-testable.
        var w=CreateWindowEx(0x08080080,"STATIC","PeriCell test "+name,0x80000100,box.L,box.T,box.Width,box.Height,
            IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
        Check(w!=IntPtr.Zero,"CreateWindowEx: "+Marshal.GetLastWin32Error());
        windows.Add(w);
        Check(SetLayeredWindowAttributes(w,0,1,2),"layer alpha");
        Raise(w);
        return w;
    }
    static void Raise(IntPtr w)
    {
        Check(SetWindowPos(w,Top,0,0,0,0,Keep|Show),"raise scratch window");
    }
    static IntPtr Hit(){return BarPosition.RootAt(box.L+box.Width/2,box.T+box.Height/2);}
    static void Pump()
    {
        var frame=new DispatcherFrame();
        ui.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));
        Dispatcher.PushFrame(frame);
    }
    static void For(int milliseconds)
    {
        var watch=Stopwatch.StartNew();
        do { Pump(); Thread.Sleep(1); }while(watch.ElapsedMilliseconds<milliseconds);
    }
    static double WaitFor(IntPtr w,string scenario)
    {
        var time=Stopwatch.StartNew();
        while(Hit()!=w && time.ElapsedMilliseconds<650){Pump();if(Hit()!=w)Thread.Sleep(1);}
        Check(Hit()==w,scenario+" did not restore band");
        return time.Elapsed.TotalMilliseconds;
    }
    static void RealTaskbar()
    {
        var status=BarPosition.Measure(1,1,out var bar,out var layout);
        Check(status==BandAvailability.Ready,"primary taskbar is hidden or unavailable");
        var b=layout.Box;
        box=new BandRect(b.L+5,b.T+5,4,4);
        if(Hit()!=bar) {
            // The user's instance, if present, may already occupy this slot.
            box=new BandRect(b.L-8,b.T-4,4,4);
            Check(Hit()==bar,"no clear test slot");
        }
        var test=Make("order probe");
        For(25);
        Check(Hit()==test,"test probe visible");
        using(var order=new BandOrder(test,ui)) {
            var times=new List<double>();
            order.Track(bar,box);
            for(int i=0;i<12;i++){
                // Only our own tiny probe moves. Never move, raise or activate Explorer.
                Check(SetWindowPos(test,bar,0,0,0,0,Keep),"move probe below real taskbar");
                Check(Hit()==bar,"setup of probe behind taskbar");
                times.Add(WaitFor(test,"real taskbar"));
                Check(GetForegroundWindow()!=test,"probe did not receive focus");
                For(23);
            }
            Console.WriteLine("PASS live taskbar. {0} z-order changes, median {1:F2} ms, max {2:F2} ms.",
                times.Count,times.OrderBy(x=>x).ElementAt(times.Count/2),times.Max());
            Check(times.Max()<180,"late live restore");
        }
    }
    [STAThread] static int Main(string[] args)
    {
        try {
            ui=Dispatcher.CurrentDispatcher;
            if(args.Contains("--taskbar")) {RealTaskbar();return 0;}
            var fg=GetForegroundWindow();
            var area=System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            box=new BandRect(area.Right-8,area.Bottom-8,6,6);
            var tray=Make("tray");
            var band=Make("band");
            var popup=Make("other");
            Raise(band);
            For(30);
            Check(Hit()==band,"test setup: "+box+" hit "+Hit()+" instead of "+band+" (tray "+tray+" popup "+popup+")");
            using(var order=new BandOrder(band,ui)) {
                var times=new List<double>();
                order.Track(tray,box);
                // No location changes, and no periodic Sync. The older
                // location-only design leaves the cover here indefinitely.
                Raise(tray);
                Check(Hit()==tray,"reproduced a z-order-only occlusion");
                times.Add(WaitFor(band,"z-order only"));
                For(350);
                for(int i=0;i<24;i++){
                    if(i%3==0) {
                        ShowWindow(tray,0); Pump();
                        Raise(tray);
                    } else if(i%3==1) {
                        order.AfterInteraction(); For(40); Raise(tray);
                    } else {
                        Raise(tray);order.AfterInteraction();
                    }
                    times.Add(WaitFor(band,"interaction "+i));
                    order.Track(tray,box);
                }
                Raise(popup);
                order.AfterInteraction();
                For(90);
                Check(Hit()==popup,"never cover unrelated popups");
                order.Suspend();
                Raise(tray);
                For(70);
                Check(Hit()==tray,"suspended band stays hidden");
                order.Track(tray,box);
                order.AfterInteraction();
                times.Add(WaitFor(band,"resume"));
                order.Track(popup,box);
                Raise(popup);
                times.Add(WaitFor(band,"taskbar recreation"));
                Check(GetForegroundWindow()!=band && GetForegroundWindow()!=tray && GetForegroundWindow()!=popup,"no focus stolen");
                Console.WriteLine("Restored {0} occlusions. Median {1:F2} ms, max {2:F2} ms. Foreground unchanged: {3}.",
                    times.Count,times.OrderBy(x=>x).ElementAt(times.Count/2),times.Max(),fg==GetForegroundWindow());
                Check(times.Max()<180,"late restore");
            }
            Raise(popup);
            For(80);
            Check(Hit()==popup,"unhook on dispose");
            Console.WriteLine("PASS no focus, unrelated flyout, pause, shell recreation and cleanup.");
            return 0;
        } catch(Exception e) {Console.WriteLine("FAIL "+e.Message);return 1;}
        finally {foreach(var w in windows)DestroyWindow(w);}
    }
}

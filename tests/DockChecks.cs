using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using PeriCell;

// Optional desktop test. This tiny surface occupies unused taskbar space
// immediately to the left of the normal strip. It never sends input.
internal static class DockChecks
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetThreadDpiAwarenessContext();
    [DllImport("user32.dll")] static extern bool AreDpiAwarenessContextsEqual(IntPtr a,IntPtr b);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr Style(IntPtr h,int index);
    static int count,draws,losses;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);count++;}
    static void Pump(int ms){
        var watch=Stopwatch.StartNew();
        var ui=Dispatcher.CurrentDispatcher;
        do{
            var frame=new DispatcherFrame();
            ui.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));
            Dispatcher.PushFrame(frame);
            Thread.Sleep(1);
        }while(watch.ElapsedMilliseconds<ms);
    }
    static FrameworkElement Draw(){
        draws++;
        return new Border{Background=new SolidColorBrush(Color.FromRgb(16,148,118)),CornerRadius=new CornerRadius(3)};
    }
    static IntPtr Messages(IntPtr h,int message,IntPtr a,IntPtr b,ref bool handled){
        if(message==0x21){handled=true;return new IntPtr(3);}
        return IntPtr.Zero;
    }
    [STAThread] static int Main(){
        try{
            var fg=GetForegroundWindow();
            double dpi=SystemParameters.PrimaryScreenWidth>0?
                System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width/SystemParameters.PrimaryScreenWidth:1;
            var available=BarPosition.Measure(dpi,3,out var bar,out var plan);
            Check(available==BandAvailability.Ready,"No visible horizontal taskbar");
            Check(BarPosition.GetWindowRect(bar,out var before),"No taskbar bounds");
            var x=plan.Box.L-15;
            var y=plan.Box.T+3;
            Check(BarPosition.RootAt(x+5,y+5)==bar,"No clear location");
            var old=GetThreadDpiAwarenessContext();
            IntPtr previous=IntPtr.Zero;
            using(var dock=new TaskbarSurface(delegate{},Messages,()=>losses++)) {
                for(int i=0;i<8;i++) {
                    var box=new BandRect(x,y+i%2,9+i%2,9);
                    bool fresh=previous==IntPtr.Zero;
                    Check(dock.TryShow(bar,box,dpi,"icon"+i,"test",Draw),"Surface not available");
                    Pump(i==0?340:50);
                    var h=dock.Handle;
                    Check(h!=IntPtr.Zero && dock.Visible && GetParent(h)==bar,"Not in shell");
                    Check(AreDpiAwarenessContextsEqual(old,GetThreadDpiAwarenessContext()),"Unexpected DPI change");
                    Check(BarPosition.GetWindowRect(h,out var actual) && actual.Equals(box),"Incorrect bounds");
                    Check((Style(h,-16).ToInt64()&0x40000000)!=0 && (Style(h,-20).ToInt64()&0x08080000)==0x08080000,"Window styles");
                    Check(GetWindowThreadProcessId(h,out uint pid)!=0 && pid==(uint)Process.GetCurrentProcess().Id,"Not test-owned");
                    var hit=BarPosition.WindowAt(x+5,y+5);
                    Check(hit==h && BarPosition.RootAt(x+5,y+5)==bar,"Hit testing failed "+hit+" expected "+h);
                    Check(GetForegroundWindow()!=h,"Unexpected activation");
                    Check(fresh || previous==h,"Recreated the child on update");
                    Check(dock.TryShow(bar,box,dpi,"icon"+i,"test",Draw) && draws==i+1,"Redundant repaint");
                    previous=h;
                    if(i==3){
                        dock.Detach();Pump(24);
                        Check(!IsWindow(h) && !dock.Visible && dock.Face==null,"Old child survived detach");
                        previous=IntPtr.Zero;
                    }
                    if(i==4){
                        // The host may destroy just our child as it rebuilds
                        // its tree. Simulate that loss on our test window only.
                        HwndSource.FromHwnd(h).Dispose();
                        Pump(24);
                        Check(!IsWindow(h) && !dock.Visible && losses==1,"Lost child notification");
                        previous=IntPtr.Zero;
                    }
                    if(i==6){
                        Check(!dock.TryShow(IntPtr.Zero,box,dpi,"none","",Draw) && !IsWindow(h) &&
                            !dock.Visible && dock.Face==null,"No host retains no old cells");
                        previous=IntPtr.Zero;
                    }
                }
            }
            Pump(60);
            Check(!IsWindow(previous) && losses==1,"Detach notified as failure");
            Check(BarPosition.GetWindowRect(bar,out var after) && after.Equals(before),"Moved shell");
            Console.WriteLine("PASS {0} embedded taskbar checks. Foreground unchanged: {1}.",count,fg==GetForegroundWindow());
            return 0;
        }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
    }
}

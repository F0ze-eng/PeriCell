using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace PeriCell
{
    // Start and Search can place the taskbar above ordinary topmost windows.
    // Create our own small layered child in the vacant strip so it participates
    // in that transition. Never change ownership, styles or bounds of a shell
    // window. The independent surface is still available if this is unsupported.
    internal sealed class TaskbarSurface : IDisposable
    {
        const int Child=0x40000000,ClipSiblings=0x04000000,NoActivate=0x08000000,
            NoParentNotify=0x00000004;
        const uint KeepFocus=0x0010|0x0200,Show=0x0040,KeepSizePosition=0x0003;
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr w);
        [DllImport("user32.dll")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr w);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
        [DllImport("user32.dll")] static extern int MapWindowPoints(IntPtr from,IntPtr to,ref BandRect rect,int count);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr w,out BandRect box);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,uint flags);

        readonly MouseButtonEventHandler click;
        readonly HwndSourceHook messages;
        readonly Action lost;
        HwndSource source;
        Border root;
        IntPtr shell,failedBar;
        BandRect bounds;
        long nextTry;
        string last;
        bool disposed;

        public TaskbarSurface(MouseButtonEventHandler clicked,HwndSourceHook message,Action onLost)
        {
            click=clicked;messages=message;lost=onLost;
        }
        public IntPtr Handle=>source!=null && !source.IsDisposed?source.Handle:IntPtr.Zero;
        public bool Visible=>Handle!=IntPtr.Zero && IsWindowVisible(Handle);
        public FrameworkElement Face=>root?.Child as FrameworkElement;

        internal static bool Fits(BandRect client,BandRect local) =>
            local.Width>0 && local.Height>0 && local.L>=client.L && local.T>=client.T &&
            local.R<=client.R && local.B<=client.B;

        static bool ShellProcess(IntPtr bar)
        {
            var desktop=GetShellWindow();
            if(desktop==IntPtr.Zero || bar==IntPtr.Zero)return false;
            return GetWindowThreadProcessId(desktop,out uint a)!=0 &&
                GetWindowThreadProcessId(bar,out uint b)!=0 && a==b;
        }
        // Create at the correct DPI from the outset. Do not reparent an
        // existing WPF window or change the app's DPI policy.
        void Create(IntPtr bar,BandRect local)
        {
            var context=GetWindowDpiAwarenessContext(bar);
            var previous=context==IntPtr.Zero?IntPtr.Zero:SetThreadDpiAwarenessContext(context);
            if(previous==IntPtr.Zero)throw new InvalidOperationException("No taskbar DPI context");
            try {
                var spec=new HwndSourceParameters("PeriCell 任务栏电量",local.Width,local.Height) {
                    ParentWindow=bar, PositionX=local.L, PositionY=local.T,
                    WindowStyle=Child|ClipSiblings, ExtendedWindowStyle=NoActivate|NoParentNotify,
                    UsesPerPixelTransparency=true
                };
                source=new HwndSource(spec);
                shell=bar;
                source.AddHook(messages);
                source.Disposed+=LostWindow;
                source.CompositionTarget.BackgroundColor=Colors.Transparent;
                // A very small non-zero alpha also makes the gaps clickable.
                root=new Border{Background=new SolidColorBrush(Color.FromArgb(2,0,0,0)),
                    ClipToBounds=true,Focusable=false,UseLayoutRounding=true,SnapsToDevicePixels=true};
                root.MouseUp+=click;
                source.RootVisual=root;
            } finally {SetThreadDpiAwarenessContext(previous);}
        }
        void LostWindow(object sender,EventArgs e)
        {
            if(!disposed && sender==source)lost?.Invoke();
        }
        bool Place(IntPtr bar,BandRect box,double scale,string key,string name,Func<FrameworkElement> draw)
        {
            if(shell!=bar || Handle==IntPtr.Zero || GetParent(Handle)!=bar)Detach();
            if(source==null && !ShellProcess(bar))return false;
            if(!GetClientRect(bar,out var client))return false;
            var local=box;
            MapWindowPoints(IntPtr.Zero,bar,ref local,2);
            if(!Fits(client,local))return false;
            bool created=source==null;
            if(created)Create(bar,local);
            var child=Handle;
            if(child==IntPtr.Zero || GetParent(child)!=bar || source.CompositionTarget==null ||
               Math.Abs(source.CompositionTarget.TransformToDevice.M11-scale)>0.01)return false;
            if(last!=key) {
                root.Child=draw();
                AutomationProperties.SetName(root,name);
                last=key;
            }
            if(created || !Visible || !BarPosition.GetWindowRect(child,out var actual) || !actual.Equals(box)) {
                if(!SetWindowPos(child,IntPtr.Zero,local.L,local.T,local.Width,local.Height,Show|KeepFocus))return false;
                if(!Visible || !BarPosition.GetWindowRect(child,out actual) || !actual.Equals(box))return false;
                root.UpdateLayout();
            }
            bounds=box;
            if(!created)CheckOrder();
            return true;
        }
        public bool TryShow(IntPtr bar,BandRect box,double scale,string key,string name,Func<FrameworkElement> draw)
        {
            if(disposed)return false;
            if(bar==IntPtr.Zero || box.Width<=0 || box.Height<=0){Detach();return false;}
            if(failedBar==bar && Tick.Milliseconds<nextTry)return false;
            try {
                if(Place(bar,box,scale,key,name,draw)){
                    failedBar=IntPtr.Zero;
                    return true;
                }
            } catch(Exception) { /* Unsupported shell, restart or incompatible graphics context. */ }
            Detach();
            failedBar=bar;nextTry=Tick.Milliseconds+10000;
            return false;
        }
        public void CheckOrder()
        {
            if(!Visible || bounds.Width<=0)return;
            int x=bounds.L+bounds.Width/2,y=bounds.T+bounds.Height/2;
            // A separate flyout, game or system UI must stay in front. Only
            // adjust our own sibling position inside the current taskbar.
            if(BarPosition.WindowAt(x,y)!=Handle && BarPosition.RootAt(x,y)==shell)
                SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,KeepSizePosition|KeepFocus);
        }
        public void Detach()
        {
            var old=source;
            source=null;shell=IntPtr.Zero;last=null;bounds=default;
            if(root!=null){root.MouseUp-=click;root=null;}
            if(old==null)return;
            old.Disposed-=LostWindow;
            if(!old.IsDisposed) {
                old.RemoveHook(messages);
                old.Dispose();
            }
        }
        public void Dispose(){disposed=true;Detach();}
    }
}

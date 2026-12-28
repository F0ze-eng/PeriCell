using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace PeriCell
{
    // Explorer can raise its topmost taskbar WITHOUT moving any window.
    // A location hook alone misses this when the overflow flyout opens or
    // activation returns to the shell after our own panel is dismissed.
    internal sealed class BandOrder : IDisposable
    {
        const uint Foreground=3, CaptureEnd=9, Show=0x8002, Hide=0x8003, Reorder=0x8004, Focus=0x8005;
        const uint KeepBoundsAndFocus=0x1|0x2|0x10|0x200; // NOSIZE | NOMOVE | NOACTIVATE | NOOWNERZORDER
        static readonly IntPtr Topmost=new IntPtr(-1);
        delegate void WinEvent(IntPtr hook,uint code,IntPtr window,int objectId,int childId,uint thread,uint stamp);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr dll,WinEvent callback,uint pid,uint tid,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);

        readonly IntPtr band,desktop;
        readonly Dispatcher ui;
        readonly DispatcherTimer follow;
        readonly WinEvent callback;
        readonly List<IntPtr> hooks=new List<IntPtr>();
        IntPtr shell;
        BandRect box;
        bool disposed,queued,checking;
        int remaining;
        public BandOrder(IntPtr hwnd,Dispatcher dispatcher)
        {
            band=hwnd;ui=dispatcher;desktop=GetDesktopWindow();callback=Event;
            follow=new DispatcherTimer(DispatcherPriority.Input,ui){Interval=TimeSpan.FromMilliseconds(15)};
            follow.Tick+=delegate {
                if(--remaining<=0)follow.Stop();
                RestoreIfCovered();
            };
        }

        void Watch(uint first,uint last,uint process,uint thread)
        {
            // Out of context. Windows posts notifications to this dispatcher.
            // No shell ownership, input hooks, window parenting or injected code.
            var hook=SetWinEventHook(first,last,IntPtr.Zero,callback,process,thread,0);
            if(hook!=IntPtr.Zero)hooks.Add(hook);
        }
        public void Track(IntPtr bar,BandRect current)
        {
            if(disposed)return;
            if(shell!=bar) {
                Suspend();
                if(bar==IntPtr.Zero)return;
                uint tid=GetWindowThreadProcessId(bar,out uint pid);
                if(tid==0 || pid==0)return;
                shell=bar;
                Watch(Foreground,CaptureEnd,pid,0);
                Watch(Show,Hide,pid,0);
                Watch(Focus,Focus,pid,tid);
                // A top-level z-order change is reported on the desktop, which
                // may belong to a different thread. Ignore all list reorders.
                Watch(Reorder,Reorder,0,0);
            }
            box=current;
        }
        void Event(IntPtr hook,uint code,IntPtr hwnd,int objectId,int childId,uint thread,uint stamp)
        {
            if(disposed || shell==IntPtr.Zero || hwnd==IntPtr.Zero || ui.HasShutdownStarted)return;
            if(code==Reorder) {
                if(hwnd!=desktop && hwnd!=shell)return;
            } else if(code==Focus) {
                if(hwnd!=shell && !IsChild(shell,hwnd))return;
            } else if((code==Show || code==Hide) && (objectId!=0 || childId!=0))return;
            // A single check on the very next dispatch catches reorders before
            // the next paint. Never reposition windows from a WinEvent callback.
            QueueCheck();
            if(code!=Reorder || hwnd==shell)FollowTransition();
        }
        void QueueCheck()
        {
            if(queued || disposed || shell==IntPtr.Zero || ui.HasShutdownStarted)return;
            queued=true;
            ui.BeginInvoke(DispatcherPriority.Send,new Action(delegate {
                queued=false;
                RestoreIfCovered();
            }));
        }
        void FollowTransition()
        {
            // A flyout animation can raise the tray again after focus changed.
            // The short, bounded burst ends automatically. No fast idle timer.
            remaining=18;
            if(!follow.IsEnabled)follow.Start();
        }
        public void AfterInteraction()
        {
            if(disposed || shell==IntPtr.Zero || ui.HasShutdownStarted)return;
            RestoreIfCovered();
            QueueCheck();
            FollowTransition();
        }
        void RestoreIfCovered()
        {
            if(disposed || checking || shell==IntPtr.Zero || box.Width<=0 || box.Height<=0 ||
               ui.HasShutdownStarted || !IsWindowVisible(band))return;
            checking=true;
            try {
                // Only correct a collision with the taskbar itself. Don't raise
                // over games, menus, other utilities or a relocated taskbar.
                int x=box.L+box.Width/2, y=box.T+box.Height/2;
                if(BarPosition.RootAt(x,y)!=shell)return;
                if(!BarPosition.GetWindowRect(band,out var actual) ||
                   actual.L!=box.L || actual.T!=box.T || actual.R!=box.R || actual.B!=box.B)return;
                SetWindowPos(band,Topmost,0,0,0,0,KeepBoundsAndFocus);
            } finally {checking=false;}
        }
        public void Suspend()
        {
            shell=IntPtr.Zero;
            follow.Stop();
            remaining=0;
            foreach(var hook in hooks)UnhookWinEvent(hook);
            hooks.Clear();
        }
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            Suspend();
        }
    }
}

using System;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using Microsoft.Win32;

namespace PeriCell
{
    // Geometry is measured in desktop pixels. WPF sizes are in DIPs.
    // The anchor is always the near edge of TrayNotifyWnd, never a fixed x.
    internal struct BandRect
    {
        public int L,T,R,B;
        public int Width {get{return R-L;}}
        public int Height {get{return B-T;}}
        public BandRect(int x,int y,int width,int height){L=x;T=y;R=x+width;B=y+height;}
        public override string ToString(){return L+","+T+" "+Width+"x"+Height;}
    }

    internal struct BandLayout
    {
        public BandRect Box;
        public int Shown, Remainder;
        public bool Stack;
        public bool Valid { get { return Box.Width>0 && Box.Height>0; } }

        public static BandLayout Fit(BandRect bar,int trayLeft,int safeLeft,double scale,int items)
        {
            var p=new BandLayout();
            if(scale<=0 || items<1 || bar.Height < 25*scale || bar.Width<bar.Height*3 ||
               trayLeft<=bar.L || trayLeft>bar.R || safeLeft>=trayLeft) return p;
            int gap=Math.Max(4,(int)Math.Round(6*scale));
            int x2=trayLeft-gap;
            int space=x2-Math.Max(bar.L+gap,safeLeft);
            int slot=(int)Math.Round(77*scale);
            int compact=(int)Math.Ceiling(66*scale);
            int more=(int)Math.Ceiling(32*scale);
            int w=0,h=Math.Min(bar.Height-(int)Math.Ceiling(4*scale),(int)Math.Round(36*scale));
            if(space<compact) return p;
            // On a 48px taskbar the requested strip left of the notification
            // area fits a mouse, keyboard and headset in three 55px cells.
            int trio=(int)Math.Round(165*scale);
            if(items==3 && space>=trio)
            {
                p.Shown=3;w=trio;
            }
            else if(items==2 && space<compact*2 && bar.Height>=38*scale)
            {
                p.Stack=true; p.Shown=2; w=Math.Min(space,slot);
                h=Math.Min(bar.Height-2,(int)Math.Round(40*scale));
            }
            else
            {
                p.Shown=Math.Min(5,Math.Min(items,space/compact));
                if(p.Shown<items && space-p.Shown*compact<more && p.Shown>1) p.Shown--;
                bool showMore=p.Shown<items && space>=p.Shown*compact+more;
                if(showMore) p.Remainder=items-p.Shown;
                w=Math.Min(space,slot*p.Shown+(showMore?more:0));
            }
            p.Box=new BandRect(x2-w,bar.T+(bar.Height-h)/2,w,h);
            return p;
        }
    }

    internal enum BandAvailability { Ready, Covered, Unavailable }

    internal static class BarPosition
    {
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo {
            public int Size; public BandRect Monitor,Work; public uint Flags;
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string name);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr prev,string cls,string name);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int size);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m,ref MonitorInfo i);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out BandRect r);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point p);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out BandRect rect,int size);

        public static IntPtr WindowAt(int x,int y)=>WindowFromPoint(new System.Drawing.Point(x,y));
        public static IntPtr RootAt(int x,int y)
        {
            return GetAncestor(WindowAt(x,y),2);
        }
        internal static bool Fullscreen(IntPtr bar,BandRect mon,IntPtr fg)
        {
            if(fg==IntPtr.Zero || fg==bar || fg==GetShellWindow() || IsIconic(fg))return false;
            BandRect r;
            if(!GetWindowRect(fg,out r) || !Covers(r,mon)) return false;
            var name=new StringBuilder(80);GetClassName(fg,name,80);
            switch(name.ToString()){
                case "Progman": case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd": return false;
            }
            BandRect visible;
            if(DwmGetWindowAttribute(fg,9,out visible,16)==0 && visible.Width>0)r=visible;
            if(!Covers(r,mon))return false;
            // A full-screen Start surface still shares a visible taskbar.
            // Do not exempt every CoreWindow: games also use that class.
            if(name.ToString()=="Windows.UI.Core.CoreWindow" && GetWindowThreadProcessId(fg,out var pid)!=0) {
                try {using(var p=Process.GetProcessById((int)pid))
                    if(MenuHost(p.ProcessName))return false;
                }catch(Exception){ /* The window has already closed. */ }
            }
            return true;
        }
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        internal static bool MenuHost(string process) => process=="StartMenuExperienceHost" ||
            process=="SearchHost" || process=="SearchApp" || process=="ShellExperienceHost";
        internal static bool Covers(BandRect frame,BandRect monitor)
        {
            return frame.L<=monitor.L+1 && frame.T<=monitor.T+1 && frame.R>=monitor.R-1 && frame.B>=monitor.B-1;
        }
        public static bool IsLight()
        {
            if(SystemParameters.HighContrast) return SystemColors.WindowColor.R>135;
            try {
                using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) {
                    if(key==null) return false;
                    if(Convert.ToInt32(key.GetValue("ColorPrevalence",0))!=0) return false;
                    return Convert.ToInt32(key.GetValue("SystemUsesLightTheme",0))!=0;
                }
            } catch {return false;}
        }
        // Keep a margin for the XAML search surface and the last pinned apps.
        // Do not resize the task list or change Explorer's window hierarchy.
        internal static int SafeLeft(BandRect bar,BandRect apps,int trayLeft,double scale)
        {
            if(apps.Width>0 && apps.L>=bar.L && apps.Height>0)
            {
                int x=apps.R+(int)Math.Round(130*scale);
                if(apps.L>bar.L+bar.Width/6 && apps.L<bar.L+bar.Width/2)
                    return Math.Max(x,bar.R-(apps.L-bar.L)+(int)Math.Round(16*scale));
                if(apps.R<trayLeft-(int)Math.Round(2*scale)) return x;
            }
            // Windows 10 sometimes reports a full-length toolbar irrespective
            // of visible buttons. Limit the fallback to a short strip.
            return Math.Max(bar.L+bar.Width/2,trayLeft-(int)Math.Ceiling(165*scale));
        }

        public static BandAvailability Measure(double scale,int items,out IntPtr shell,out BandLayout layout)
        {
            layout=new BandLayout();
            shell=FindWindow("Shell_TrayWnd",null);
            BandRect bar,tray,apps;
            if(shell==IntPtr.Zero || !GetWindowRect(shell,out bar) || bar.Width<bar.Height) return BandAvailability.Unavailable;
            if(!IsWindowVisible(shell)) return BandAvailability.Covered;
            IntPtr area=FindWindowEx(shell,IntPtr.Zero,"TrayNotifyWnd",null);
            if(area==IntPtr.Zero || !GetWindowRect(area,out tray) || tray.Width<1 || tray.L<=bar.L+bar.Width/3) return BandAvailability.Unavailable;
            var monitor=new MonitorInfo { Size=Marshal.SizeOf(typeof(MonitorInfo)) };
            if(!GetMonitorInfo(MonitorFromWindow(shell,1),ref monitor)) return BandAvailability.Unavailable;
            BandRect m=monitor.Monitor;
            if(bar.B>m.B+2 || bar.T<m.T-2 || bar.T>=m.B-3 || bar.B<=m.T+3 || Fullscreen(shell,m,GetForegroundWindow()))
                return BandAvailability.Covered;
            IntPtr group=FindWindowEx(shell,IntPtr.Zero,"ReBarWindow32",null);
            if(group==IntPtr.Zero || !GetWindowRect(group,out apps))apps=new BandRect();
            int left=SafeLeft(bar,apps,tray.L,scale);
            layout=BandLayout.Fit(bar,tray.L,left,scale,items);
            return layout.Valid?BandAvailability.Ready:BandAvailability.Unavailable;
        }
    }
}

using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PeriCell
{
    internal static class Badge
    {
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int n);
        internal const string Mint="#77EEBF", Sky="#8FC4FF", Purple="#C0AAFF", Yellow="#FFC36C", Red="#FF8D86";
        public static string ColorOf(Reading r, int alert)
        {
            if(r==null) return Mint;
            if(r.Lost) return "#A3ABB9";
            if(r.Charging!=true && r.Percent<=Math.Max(10,alert)) return r.Percent<=10 ? Red : Yellow;
            switch(r.Kind) {
                case "keyboard":return Sky;
                case "headset":return Purple;
                case "phone":return "#67DDEB";
                case "gamepad":return "#F3B7E5";
                default:return Mint;
            }
        }
        static GraphicsPath Rounded(float x,float y,float w,float h,float diameter)
        {
            var p=new GraphicsPath();
            p.AddArc(x,y,diameter,diameter,180,90); p.AddArc(x+w-diameter,y,diameter,diameter,270,90);
            p.AddArc(x+w-diameter,y+h-diameter,diameter,diameter,0,90); p.AddArc(x,y+h-diameter,diameter,diameter,90,90);
            p.CloseFigure(); return p;
        }
        public static Bitmap Render(int size, string digits, string color)
        {
            var bmp = new Bitmap(size,size,PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(bmp))
            using(var body=new SolidBrush(ColorTranslator.FromHtml(color)))
            using(var ink=new SolidBrush(Color.FromArgb(13,30,38)))
            using(var tile=Rounded(0,0,64,64,digits==null ? 29 : 16))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.ScaleTransform(size/64f,size/64f);
                g.FillPath(body,tile);
                if(digits==null)
                {
                    g.FillPolygon(ink,new[]{new Point(34,8),new Point(14,36),new Point(29,36),new Point(24,56),
                        new Point(50,26),new Point(35,26),new Point(41,8)});
                }
                else if(digits.StartsWith("level"))
                {
                    int fill=Int32.Parse(digits.Substring(5));
                    using(var pen=new Pen(ink,5))
                    using(var outline=Rounded(8,17,43,30,7))
                        g.DrawPath(pen,outline);
                    g.FillRectangle(ink,55,25,5,14);
                    if(fill!=0) g.FillRectangle(ink,14,23,fill*10,18);
                }
                else
                using(var path=new GraphicsPath())
                using(var font=new FontFamily("Arial"))
                {
                    path.AddString(digits,font,(int)FontStyle.Bold,50f,PointF.Empty,StringFormat.GenericTypographic);
                    var rect=path.GetBounds();
                    float w=digits.Length>2?55:digits.Length>1?52:28, h=40f;
                    using(var matrix=new Matrix(w/rect.Width,0,0,h/rect.Height,(64-w)/2-rect.Left*w/rect.Width,12-rect.Top*h/rect.Height))
                    {
                        path.Transform(matrix);
                        g.FillPath(ink,path);
                    }
                }
            }
            return bmp;
        }
        public static Icon Make(Reading d,int threshold)
        {
            string glyph=d==null || d.PowerOnly?null:d.Tier==null?d.Percent.ToString():"level"+(d.Percent<10?0:d.Percent<30?1:d.Percent<75?2:3);
            using(Bitmap bmp=Render(Math.Max(16,GetSystemMetrics(49)),glyph,ColorOf(d,threshold)))
            {
                IntPtr ptr=bmp.GetHicon();
                try { using(Icon icon=Icon.FromHandle(ptr)) return (Icon)icon.Clone(); }
                finally {DestroyIcon(ptr);}
            }
        }
    }
}

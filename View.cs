using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Effects;
using System.Windows.Markup;
using System.Windows.Controls.Primitives;

namespace PeriCell
{
    internal sealed partial class PanelView : Border
    {
        const string Bg="#161A20", Card="#222831", Hover="#2B333E", Line="#333B46",
            White="#F4F7FC", Quiet="#A7B2C2", Mint=Badge.Mint;
        public const int PanelWidth=404;
        public readonly MonitorState State;
        public Action<string> Command;
        public string Page="home";
        public double MaxBody=430;
        readonly Dictionary<string,Brush> brushes = new Dictionary<string,Brush>();
        static readonly FontFamily MainFont = new FontFamily("Segoe UI, Microsoft YaHei UI");
        static readonly FontFamily NumberFont = new FontFamily("Segoe UI Semibold, Segoe UI");
        static readonly ControlTemplate ButtonTemplate = MakeTemplate();
        static readonly ControlTemplate ScrollTemplate=(ControlTemplate)XamlReader.Parse(
            @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
                <Border Width='9' Background='Transparent' Padding='5,1,0,1'>
                  <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
                    <Track.Thumb><Thumb MinHeight='16' Cursor='Hand'><Thumb.Template>
                       <ControlTemplate TargetType='Thumb'><Border Background='#566170' CornerRadius='2'/></ControlTemplate>
                    </Thumb.Template></Thumb></Track.Thumb>
                  </Track>
                </Border>
              </ControlTemplate>");
        static ControlTemplate MakeTemplate()
        {
            var t=new ControlTemplate(typeof(Button));
            var f=new FrameworkElementFactory(typeof(ContentPresenter));
            f.SetValue(ContentPresenter.ContentSourceProperty, "Content");
            f.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Stretch);
            f.SetValue(VerticalAlignmentProperty,VerticalAlignment.Stretch);
            t.VisualTree=f;
            t.Seal();
            return t;
        }
        Brush C(string color)
        {
            Brush b;
            if(!brushes.TryGetValue(color,out b))
            {
                var sc = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
                sc.Freeze(); brushes.Add(color,sc); b=sc;
            }
            return b;
        }
        TextBlock Label(string text, double size=13, string color=White, bool bold=false)
        {
            return new TextBlock { Text=text, FontSize=size, FontFamily=MainFont, Foreground=C(color),
                VerticalAlignment=VerticalAlignment.Center, TextTrimming=TextTrimming.CharacterEllipsis,
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal };
        }
        TextBlock Paragraph(string text, double size=12, string color=Quiet)
        {
            var t=Label(text,size,color);
            t.TextWrapping=TextWrapping.Wrap; t.LineHeight=size+8; return t;
        }
        Grid Row(UIElement left,UIElement right)
        {
            var g=new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            g.Children.Add(left); Grid.SetColumn(right,1); g.Children.Add(right); return g;
        }
        StackPanel H(params UIElement[] a)
        {
            var h=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            foreach(var x in a) h.Children.Add(x);
            return h;
        }
        StackPanel V(params UIElement[] a)
        {
            var v=new StackPanel();
            foreach(var x in a) v.Children.Add(x);
            return v;
        }
        T Space<T>(T item,double l=0,double t=0,double r=0,double b=0) where T:FrameworkElement
        {
            item.Margin=new Thickness(l,t,r,b); return item;
        }
        Border Tile(UIElement child,string color,double round,double pad=0)
        {
            return new Border {Background=C(color),Child=child,CornerRadius=new CornerRadius(round),Padding=new Thickness(pad)};
        }
        Button Tap(Border tile, string tip, Action action, string hover=Hover)
        {
            var b=new Button { Content=tile, Template=ButtonTemplate, BorderThickness=new Thickness(0),
                Background=Brushes.Transparent, Cursor=Cursors.Hand, FocusVisualStyle=null,
                HorizontalContentAlignment=HorizontalAlignment.Stretch, VerticalContentAlignment=VerticalAlignment.Stretch };
            var normal=tile.Background;
            if(!String.IsNullOrEmpty(tip))
            {
                AutomationProperties.SetName(b,tip);
                b.ToolTip=tip; ToolTipService.SetInitialShowDelay(b,400);
            }
            b.Click+=delegate { action(); };
            b.MouseEnter+=delegate { tile.Background=C(hover); };
            b.MouseLeave+=delegate { if(!b.IsKeyboardFocused) tile.Background=normal; };
            b.GotKeyboardFocus+=delegate { tile.Background=C(hover); };
            b.LostKeyboardFocus+=delegate { if(!b.IsMouseOver) tile.Background=normal; };
            return b;
        }
        void Send(string cmd) { if(Command!=null) Command(cmd); }

        // A hand-drawn set of 24-unit line icons, shared by the cards and controls.
        static readonly Dictionary<string,string> Paths = new Dictionary<string,string> {
            {"mouse","M12 2 C7.6 2 5 5.1 5 9.4 V14.6 C5 19 7.7 22 12 22 C16.3 22 19 19 19 14.6 V9.4 C19 5.1 16.4 2 12 2 Z M12 2 V5 M12 6.5 V9 M5 11 H19"},
            {"keyboard","M3.3 5.2 H20.7 Q22.5 5.2 22.5 7 V17 Q22.5 18.8 20.7 18.8 H3.3 Q1.5 18.8 1.5 17 V7 Q1.5 5.2 3.3 5.2 Z M5 9 H5.3 M8.45 9 H8.75 M11.85 9 H12.15 M15.25 9 H15.55 M18.7 9 H19 M5 12.1 H5.3 M8.45 12.1 H8.75 M11.85 12.1 H12.15 M15.25 12.1 H15.55 M18.7 12.1 H19 M8 15.2 H16"},
            {"phone","M8 2 H16 Q18.5 2 18.5 4.5 V19.5 Q18.5 22 16 22 H8 Q5.5 22 5.5 19.5 V4.5 Q5.5 2 8 2 Z M10.4 5 H13.6 M11 19 H13"},
            {"headset","M3 15 V11 A9 9 0 0 1 21 11 V15 M5 12 H7 V20 H5 Q3 20 3 18 V14 Q3 12 5 12 M19 12 H17 V20 H19 Q21 20 21 18 V14 Q21 12 19 12"},
            {"case","M7 4 H17 Q22 4 22 9 V15 Q22 20 17 20 H7 Q2 20 2 15 V9 Q2 4 7 4 Z M2 10 H22 M11 14 H13"},
            {"speaker","M6 2 H18 Q20 2 20 4 V20 Q20 22 18 22 H6 Q4 22 4 20 V4 Q4 2 6 2 Z M13.4 6.5 A1.4 1.4 0 1 1 10.6 6.5 A1.4 1.4 0 1 1 13.4 6.5 Z M16 14.5 A4 4 0 1 1 8 14.5 A4 4 0 1 1 16 14.5 Z"},
            {"gamepad","M8 6 H16 Q20 6 21 11 L22 17 Q22 22 18 19 L15 16 H9 L6 19 Q2 22 2 17 L3 11 Q4 6 8 6 Z M5.5 11 H9.5 M7.5 9 V13 M15.5 12 H15.7 M18 10 H18.2"},
            {"other","M4 5 H17 Q19 5 19 7 V17 Q19 19 17 19 H4 Q2 19 2 17 V7 Q2 5 4 5 Z M22 10 V14 M6 9 V15 M10 9 V15"},
            {"refresh","M20.7 9 A9 9 0 0 0 5 6.1 L3.5 8 M3.5 3 V8 H8.5 M3.3 15 A9 9 0 0 0 19 17.9 L20.5 16 M20.5 21 V16 H15.5"},
            {"settings","M9.3 4 L10 1.8 H14 L14.7 4 L17 5.3 L19.35 4.9 L21.45 8.5 L19.8 10.2 V13.8 L21.45 15.5 L19.35 19.1 L17 18.7 L14.7 20 L14 22.2 H10 L9.3 20 L7 18.7 L4.65 19.1 L2.55 15.5 L4.2 13.8 V10.2 L2.55 8.5 L4.65 4.9 L7 5.3 Z M15.4 12 A3.4 3.4 0 1 1 8.6 12 A3.4 3.4 0 1 1 15.4 12 Z"},
            {"close","M5.5 5.5 L18.5 18.5 M18.5 5.5 L5.5 18.5"},
            {"tray","M4 4 H20 Q22 4 22 6 V18 Q22 20 20 20 H4 Q2 20 2 18 V6 Q2 4 4 4 Z M2 14 H22 M17.5 17 H18"},
            {"next","M9 5 L16 12 L9 19"},
            {"back","M18 12 H4 M11 5 L4 12 L11 19"},
            {"check","M4.5 12 L10 17.5 L20 6.5"},
            {"pin","M14 2 L22 10 L18.5 11 L14 15.5 L13.5 20 L4 10.5 L8.5 10 L13 5.5 Z M8.5 15.5 L2 22"},
            {"bolt","M13.5 2 L4.5 13 H11 L9 22 L19.5 10.5 H12 Z"},
            {"copy","M9 9 H21 V21 H9 Z M15 6 V3 H3 V15 H6"},
            {"exit","M14 5 V3 H4 V21 H14 V19 M10 12 H22 M17 7 L22 12 L17 17"},
            {"moon","M13 2 A10 10 0 1 0 22 14 A9 9 0 0 1 13 2 Z"},
            {"bell","M4 17 H20 L18.4 14 V9 A6.4 6.4 0 0 0 5.6 9 V14 Z M10 20 Q12 23 14 20"},
            {"power","M12 2 V11 M6 5 A9 9 0 1 0 18 5"},
            {"arrow","M5 9 L12 16 L19 9"},
            {"list","M8 6 H21 M8 12 H21 M8 18 H21 M3 6 H3.2 M3 12 H3.2 M3 18 H3.2"},
            {"search","M17.4 10.2 A7.2 7.2 0 1 1 3 10.2 A7.2 7.2 0 1 1 17.4 10.2 M15.5 15.5 L21.3 21.3"}
        };
        internal FrameworkElement Icon(string key, double size=20, string color=Quiet,double stroke=1.75)
        {
            string path;
            if(!Paths.TryGetValue(key,out path)) path=Paths["other"];
            var canvas = new Canvas { Width=24, Height=24 };
            canvas.Children.Add(new Path{Data=Geometry.Parse(path), Stroke=C(color),StrokeThickness=stroke,
                Fill=key=="bolt"?C(color):null,StrokeStartLineCap=PenLineCap.Round,
                StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round});
            return new Viewbox{Child=canvas,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
        }
        Button Small(string path,string tip,string cmd)
        {
            var t=Tile(Icon(path,18,"#C3CEDB",1.8),"Transparent",9);
            t.Width=32; t.Height=32;
            return Tap(t,tip,delegate{Send(cmd);});
        }
        UIElement Header(string title)
        {
            bool main=Page=="home";
            var mark = Tile(Icon("bolt",22,"#14352D",1.6),Mint,9);
            mark.Width=30; mark.Height=30;
            UIElement first=main ? (UIElement)mark : Small("back","返回","back");
            var header=H(first,Space(Label(title,17.5,White,true),main?11:6));
            var actions=H();
            if(main || Page=="details") actions.Children.Add(Small("refresh","立即刷新","refresh"));
            if(main) actions.Children.Add(Space(Small("settings","设置","settings"),3,0,3));
            actions.Children.Add(Small("close","收起到任务栏","hide"));
            return Space(Row(header,actions),2,1,-3,16);
        }

        Button Device(Reading d)
        {
            string color=Badge.ColorOf(d,State.Options.Low);
            bool pin=State.Options.Mode=="pin" && State.Options.Pinned==d.Id;
            var glyph = Tile(Icon(d.Glyph,27,color,1.6),"#18"+color.Substring(1),12);
            glyph.Width=48; glyph.Height=48; glyph.VerticalAlignment=VerticalAlignment.Center;
            var title=Label(d.Name,15,White,true);
            FrameworkElement name=title;
            if (pin) name=Row(title,Space(Icon("pin",14,color),5));
            var subtitle=Label(d.Subtitle,11.8,Quiet);
            var text=V(name,Space(subtitle,0,2));
            text.VerticalAlignment=VerticalAlignment.Center;
            var number=Label(d.Tier??((d.Approx?"≈":"")+d.Percent.ToString()),d.Tier==null?25.5:19,color,true);
            if(d.Tier==null) number.FontFamily=NumberFont;
            var unit=Space(Label(d.Tier==null?"%":"",13.5,color,true),2,7);
            var value=H(number,unit);
            if(d.Charging==true) value.Children.Insert(0,Space(Icon("bolt",14,color),0,3,3));
            var top=Row(text,Space(value,9,0,0,1));
            var bar=new Grid{Height=4,Margin=new Thickness(0,10,0,0)};
            if(d.PowerOnly)bar.Visibility=Visibility.Collapsed;
            int level=Math.Max(0,d.Percent);
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(level,GridUnitType.Star)});
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100-level,GridUnitType.Star)});
            var baseLine=Tile(null,"#39414B",2); Grid.SetColumnSpan(baseLine,2); bar.Children.Add(baseLine);
            if(d.Percent>0) bar.Children.Add(Tile(null,color,2));
            var content=V(top,bar);
            var row=new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(Space(glyph,0,0,14)); Grid.SetColumn(content,1); row.Children.Add(content);
            var all=V(row);
            if(d.HasParts && !d.CaseOnly) {
                var parts=new UniformGrid {Rows=1,Columns=d.Parts.Count};
                foreach(var part in d.Parts) {
                    var tone=part.Charging?Mint:part.Percent<=Math.Max(10,State.Options.Low)?Badge.Yellow:Badge.Purple;
                    var info=H(Label(Reading.PartName(part.Part),11.5,Quiet),Space(Label(part.Percent+"%",13,tone,true),5));
                    if(part.Charging)info.Children.Add(Space(Icon("bolt",11,Mint),3));
                    info.HorizontalAlignment=HorizontalAlignment.Center;
                    parts.Children.Add(Space(Tile(info,"#181F28",8,7),2,0,2));
                }
                all.Children.Add(Space(parts,-2,12,-2));
            }
            var box=Tile(all,Card,14);
            box.Padding=new Thickness(14,13,15,14);
            return Tap(box,d.Tip+"\n"+(pin?"单击取消固定":"单击固定到任务栏"),
                delegate{Send(pin?(State.Options.OnlyKeys?"mode:separate":"mode:gear"):"pin:"+d.Id);});
        }

        TextBlock stamp;
        string StampText()
        {
            return State.Busy?"正在读取电量…":State.Last==default(DateTime)?"正在查找外设…":
                (State.Options.Realtime?"实时  ·  ":"更新于 ")+State.Last.ToString("HH:mm:ss");
        }
        internal void UpdateStamp()
        {
            if(stamp==null)return;
            string value=StampText();
            if(stamp.Text!=value)stamp.Text=value;
        }
        UIElement Status(bool details)
        {
            stamp=Label(StampText(),12,Quiet);
            bool ok=State.Visible.Count>0;
            var dot=new Ellipse{Fill=C(State.Busy?Badge.Sky:ok?Mint:Quiet),Width=6,Height=6};
            var status=H(dot,Space(stamp,7));
            if(!details) return status;
            var content=H(Label("检测详情",12,Quiet),Space(Icon("next",12,Quiet),3,1));
            var box=Tile(content,"Transparent",7);
            box.Padding=new Thickness(6,5,3,5);
            return Space(Row(status,Tap(box,"查看检测结果与连接提示",delegate{Send("details");})),3,8,-2,-4);
        }
        UIElement Scroll(StackPanel panel,double height)
        {
            var scroll=new ScrollViewer { Content=panel, MaxHeight=Math.Max(110,height),
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                CanContentScroll=false, PanningMode=PanningMode.VerticalOnly,Focusable=false };
            var style = new Style(typeof(ScrollBar));
            style.Setters.Add(new Setter(ScrollBar.TemplateProperty,ScrollTemplate));
            style.Setters.Add(new Setter(ScrollBar.WidthProperty,9.0));
            scroll.Resources[typeof(ScrollBar)]=style;
            scroll.PreviewMouseWheel+=delegate(object o,MouseWheelEventArgs e) {
                scroll.ScrollToVerticalOffset(scroll.VerticalOffset - e.Delta/2.0); e.Handled=true;
            };
            return scroll;
        }
        UIElement Home()
        {
            var devices=new StackPanel();
            foreach(var d in State.Visible) devices.Children.Add(Space(Device(d),0,0,0,9));
            if(devices.Children.Count==0)
            {
                bool running=State.Busy || State.Last==default(DateTime);
                string title=running?"正在查找外设":State.Options.OnlyKeys?"暂未读到键鼠电量":"暂未读到外设电量";
                var tip=Paragraph(running?"正在检查 USB 接收器和蓝牙连接。":"请移动鼠标或轻按键盘唤醒设备，然后点击右上角刷新。");
                tip.TextAlignment=TextAlignment.Center;
                var t=Label(title,15,White,true); t.HorizontalAlignment=HorizontalAlignment.Center;
                devices.Children.Add(Space(Tile(V(Icon("other",34,Mint),Space(t,0,12,0,5),tip),Card,14,24),0,0,0,9));
            }
            var mode=H(Icon("tray",18,"#BCC7D4"),Space(Label("任务栏显示",13,"#E1E7EE",true),9));
            var current=Label(State.ModeText,13,Quiet); current.MaxWidth=186;
            var row=Row(mode,H(current,Space(Icon("next",15,Quiet),6)));
            var selector=Tile(row,"#1E242C",11); selector.Padding=new Thickness(14,12,11,12);
            return V(Header("外设电量"),Scroll(devices,MaxBody),Space(Tap(selector,"更改任务栏显示方式",delegate{Send("modes");}),0,3),Status(true));
        }
        UIElement Choice(string id,string label,string sub)
        {
            bool selected=(State.Options.OnlyKeys && State.Options.Mode=="gear"?"separate":State.Options.Mode)==id;
            var contents=Row(V(Label(label,13.7,selected?Mint:White,true),Space(Label(sub,11.9,Quiet),0,1)),
                Space(Icon(selected?"check":"next",18,selected?Mint:Quiet),9));
            var item=Tile(contents,selected?"#19352E":Card,10);
            item.Padding=new Thickness(13,7,13,7);
            var b=Tap(item,label,delegate{ Send("mode:"+id); });
            return Space(b,0,0,0,5);
        }
        UIElement Modes()
        {
            var options=V(Toggle("在任务栏上直接显示","显示在通知区域左侧，关闭后改用托盘图标。",State.Options.DockOnTaskbar,"tray","dock"),
                Choice("gear","键鼠和耳机","鼠标、键盘和耳机并排显示"),
                Choice("separate","键鼠分开显示","只在任务栏显示鼠标和键盘"),
                Choice("audio","仅耳机和音箱","显示音频设备，悬停查看分耳电量"),
                Choice("keys","键鼠最低电量","优先显示电量最低的鼠标或键盘"),
                Choice("min","所有设备最低电量","显示在线设备中的最低电量"),
                Choice("rotate","每 5 秒轮换","依次显示在线设备的电量"),
                Choice("all","全部设备","同时显示多台设备，点击查看完整列表"));
            var tip=Paragraph("点击首页的设备卡片可以固定或取消固定。");
            return V(Header("任务栏显示"),Scroll(options,MaxBody+24),Space(tip,3,4,3,0));
        }
        Button Toggle(string name,string text,bool enabled,string icon,string cmd)
        {
            var knob=new Ellipse {Width=13, Height=13, Fill=C(enabled?"#142A23":"#D7DFE9"),
                HorizontalAlignment=enabled?HorizontalAlignment.Right:HorizontalAlignment.Left };
            var track=Tile(knob,enabled?Mint:"#485361",11,3);
            track.Width=34; track.Height=19; track.VerticalAlignment=VerticalAlignment.Center;
            var row=Row(H(Icon(icon,18),Space(Label(name,14,White,true),10)),track);
            var b=Tile(V(row,Space(Paragraph(text),28,5,10)),Card,11,13);
            return Space(Tap(b,name+(enabled?"，已开启":"，已关闭"),delegate { Send(cmd); }),0,0,0,8);
        }
        UIElement Segments(string title,string hint,int[] values,int value,string prefix,Func<int,string> format)
        {
            var grid=new System.Windows.Controls.Primitives.UniformGrid {Rows=1,Columns=values.Length};
            foreach(int item in values)
            {
                int n=item;
                var t=Label(format(n),12.5,n==value?"#122D24":White,true);
                t.HorizontalAlignment=HorizontalAlignment.Center;
                var pill=Tile(t,n==value?Mint:"#303741",8); pill.Height=31;
                var button=Tap(pill,title+" "+format(n),delegate {Send(prefix+n);},n==value?"#90F8D0":"#3D4755");
                grid.Children.Add(Space(button,2,0,2));
            }
            var panel=V(Label(title,14,White,true),Space(grid,-2,11,-2));
            if(hint!=null) panel.Children.Add(Space(Paragraph(hint,11.5),0,7));
            return Space(Tile(panel,Card,11,13),0,0,0,8);
        }
        UIElement Settings()
        {
            var p=State.Options;
            var content=V(
                Toggle("仅显示键鼠","隐藏其他外设，暂停耳机和手柄的专用查询。",p.OnlyKeys,"keyboard","filter"),
                Toggle("蓝牙耳机分耳电量","尝试读取已连接耳机的左耳、右耳和充电盒。",p.EarbudDetails,"headset","earbuds"),
                Segments("低电量提醒","电量降到所选阈值时，通过 Windows 通知提醒。",new[]{0,10,15,20,25,30},p.Low,"low:",n=>n==0?"关闭":n+"%"),
                Segments("自动刷新","上报即更新，支持快速查询的设备约每秒读取一次。",new[]{1,15,30,60,120,300},p.Seconds,"rate:",n=>n==1?"实时":n<60?n+" 秒":n/60+" 分钟"),
                Toggle("登录时启动","仅为当前 Windows 用户开启，启动时收起面板。",Preferences.StartsWithWindows,"power","startup"));
            var exit=Tap(Tile(H(Icon("exit",16,"#FFAAA4"),Space(Label("退出程序",12.5,"#FFAAA4"),7)),"Transparent",8,6),"退出程序",delegate{Send("quit");});
            return V(Header("设置"),Scroll(content,MaxBody+55),Space(Row(Label("PeriCell   1.4.1",12,Quiet),exit),2,1,-2,-4));
        }
        UIElement Details()
        {
            var list=V(Space(Label("本次检测",14,White,true),1,0,0,6));
            var visible=State.Visible;
            foreach(var d in visible)
                list.Children.Add(Space(Paragraph(d.Name+"    "+d.Value+"    "+d.Subtitle+(d.HasParts?"\n"+d.PartsText:""),12.2,"#DFE7F1"),0,2,0,5));
            if(visible.Count==0) list.Children.Add(Paragraph("暂无有效电量读数。"));
            if(State.Notes.Count!=0)
            {
                list.Children.Add(Space(Label("连接提示",14,White,true),1,14,0,6));
                foreach(string line in State.Notes)
                    list.Children.Add(Space(Paragraph(line,12.5),0,0,0,8));
            }
            list.Children.Add(Space(Label("找不到设备？",14,White,true),1,12,0,6));
            list.Children.Add(Paragraph("唤醒设备后刷新。真无线耳机可尝试打开充电盒。2.4 GHz 接收器需要匹配型号和固件。≈ 表示估算，分耳电量取有读数的耳机中较低值。"));
            list.Children.Add(Space(Paragraph(State.Options.DockOnTaskbar?"电量显示在通知区域左侧。全屏时自动隐藏，空间不足时会转到托盘。":"如果只看到小箭头，请展开隐藏图标，把数字拖到时钟旁。"),0,8));
            var copy=Tap(Tile(H(Icon("copy",15,Mint),Space(Label("复制结果",12.5,Mint),6)),"Transparent",7,6),"复制检测结果到剪贴板",delegate{Send("copy");});
            var lookup=Tap(Tile(H(Icon("search",16,Mint),Space(Label("兼容查询",12.5,Mint),6)),"Transparent",7,6),"查找兼容型号",delegate{Send("catalog");});
            return V(Header("检测详情"),Tile(Scroll(list,MaxBody+15),Card,12,15),Space(Row(Status(false),H(lookup,Space(copy,5))),3,10,-2,-3));
        }

        public PanelView(MonitorState state)
        {
            State=state;
            Width=PanelWidth;
            Background=C(Bg);
            CornerRadius=new CornerRadius(20);
            BorderThickness=new Thickness(1);
            BorderBrush=C("#3B424D");
            Padding=new Thickness(18,16,18,16);
            UseLayoutRounding=true;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
        }
        public void Rebuild(string message=null)
        {
            stamp=null;
            var inner=Page=="settings"?Settings():Page=="modes"?Modes():Page=="details"?Details():Page=="catalog"?Catalog():Home();
            if(String.IsNullOrWhiteSpace(message)) Child=inner;
            else Child=V(inner,Space(Tile(Paragraph(message,12,Mint),"#19352E",9,9),0,10));
        }
    }
}

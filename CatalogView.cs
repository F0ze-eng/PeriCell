using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;

namespace PeriCell
{
    internal class ModelRow
    {
        public readonly string Name,Kind,Ids,Tip,Index,Status,NameKey;
        public static readonly ModelRow[] All=CatalogData.Rows.Select(x=>new ModelRow(x)).ToArray();
        ModelRow(string s)
        {
            var fields=s.Split('\t');
            Name=fields[0]; Kind=fields[1]; Ids=fields[2]; Tip=fields[3];
            Status=fields.Length>5?fields[5]:"协议适配";
            Index=Normalize(s);NameKey=Normalize(Name);
        }
        static string Normalize(string s)
        {
            var sb=new StringBuilder();
            foreach(char c in s.ToUpperInvariant()) if(Char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }
        public static IEnumerable<ModelRow> Search(string query,List<string> devices,string category="全部")
        {
            string cleaned=new string((query??"").Select(c=>c>='！' && c<='～'?(char)(c-0xFEE0):c).ToArray());
            cleaned=Regex.Replace(cleaned,@"(?i)^.*VID_([a-f0-9]{4})&PID_([a-f0-9]{4}).*$","$1$2");
            cleaned=Regex.Replace(cleaned,@"(?i)VID_|PID_|&MI_[0-9a-f]{2}.*","");
            cleaned=Regex.Replace(cleaned,@"(?<=[\u3400-\u9FFF])(?=[a-zA-Z0-9])|(?<=[a-zA-Z0-9])(?=[\u3400-\u9FFF])"," ");
            string[] terms=cleaned.Split(new[]{' ','　','\t',',','，'},StringSplitOptions.RemoveEmptyEntries)
                .Select(Normalize).Where(x=>x.Length!=0).ToArray();
            string target=String.Concat(terms.Where(x=>x.Any(c=>c>='0' && c<='9' || c>='A' && c<='Z')));
            return All.Where(r=>(category=="全部" || category==r.Kind ||
                    category=="耳机" && r.Kind=="音箱" ||
                    (category=="鼠标" || category=="键盘") && r.Kind=="键鼠") && terms.All(term=>r.Index.Contains(term)))
                .OrderByDescending(r=>target.Length>1 && r.NameKey.EndsWith(target,StringComparison.Ordinal))
                .ThenByDescending(r=>devices.Any(d=>r.Ids.Contains(d)))
                .ThenByDescending(r=>r.Status=="本机实测")
                .ThenByDescending(r=>r.Status=="仅识别" && devices.Any(d=>r.Ids.Contains(d)))
                .ThenByDescending(r=>r.Name.Equals(query,StringComparison.OrdinalIgnoreCase));
        }
    }

    internal sealed partial class PanelView
    {
        UIElement Catalog()
        {
            var input=new TextBox{FontFamily=MainFont, FontSize=14,MaxLength=72,BorderThickness=new Thickness(0),
                Foreground=C(White),Background=Brushes.Transparent,CaretBrush=C(Mint),SelectionBrush=C("#448A78"),
                VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(0),Height=26};
            AutomationProperties.SetName(input,"搜索型号、品牌或 USB 编号");
            var hint=Label("型号、品牌或 USB 编号",13.5,Quiet);
            hint.IsHitTestVisible=false;
            var layer=new Grid();layer.Children.Add(hint);layer.Children.Add(input);
            var search=new Grid();
            search.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            search.ColumnDefinitions.Add(new ColumnDefinition());
            search.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            search.Children.Add(Space(Icon("search",18),0,0,9));
            Grid.SetColumn(layer,1);search.Children.Add(layer);
            var clear=Tap(Tile(Icon("close",16,Quiet),"Transparent",6,4),"清除搜索",delegate{input.Text="";input.Focus();});
            Grid.SetColumn(clear,2);search.Children.Add(clear);
            var box=Tile(search,Card,11);box.Padding=new Thickness(12,8,9,8);
            var chips=new WrapPanel();
            var filters=H();
            string category="全部";
            Action show=null,redraw=null;
            redraw=delegate{
                filters.Children.Clear();
                foreach(var name in new[]{"全部","耳机","鼠标","键盘","手柄"}){
                    string label=name;
                    bool on=label==category;
                    var text=Label(label,12.3,on?Mint:Quiet,on);
                    text.HorizontalAlignment=HorizontalAlignment.Center;
                    var filter=Tile(text,on?"#213E36":"#212831",8);
                    filter.Width=65;
                    filter.Padding=new Thickness(1,6,1,6);
                    filters.Children.Add(Space(Tap(filter,"筛选"+label,delegate{
                        if(category!=label){category=label;redraw();show();}
                    },on?"#284D40":Hover),0,0,7));
                }
            };
            redraw();
            chips.Children.Add(Space(Label("本机外设",12,Quiet),1,0,10,6));
            foreach(string code in State.Hardware.Take(5))
            {
                string key=code;
                var chip=Tile(Label(code,11.8,Mint,true),"#233833",6);
                chip.Padding=new Thickness(8,4,8,4);
                chips.Children.Add(Space(Tap(chip,"按 "+code+" 查询",delegate{
                    category="全部";redraw();input.Text=key;show();input.Focus();input.SelectAll();
                },"#284D40"),0,0,7,6));
            }
            if(State.Hardware.Count==0) chips.Visibility=Visibility.Collapsed;
            var results=V();
            var count=Label("",11.8,Quiet);
            double available=Math.Max(110,MaxBody-62-(State.Hardware.Count==0?0:State.Hardware.Count>=4?60:30));
            var scroll=(ScrollViewer)Scroll(results,available);
            scroll.Height=available;
            List<ModelRow> matches=null;
            int shown=0;
            Action append=null;
            append=delegate {
                foreach(var row in matches.Skip(shown).Take(14))
                {
                    var title=Paragraph(row.Name,13.8,White);
                    title.FontWeight=FontWeights.SemiBold;
                    bool pending=row.Status is "仅识别" or "待验证";
                    string ink=row.Status=="本机实测"?Mint:pending?"#FFBE77":"#A7BBCF";
                    var tag=Tile(Label(row.Status,11.2,ink),row.Status=="本机实测"?"#203C34":pending?"#3F3025":"#2B3542",5);
                    tag.Padding=new Thickness(6,3,6,3);
                    var badge=Space(H(Label(row.Kind,11.5,Quiet),Space(tag,6)),9);
                    var block=V(Row(title,badge));
                    if(!String.IsNullOrEmpty(row.Ids)) block.Children.Add(Space(Paragraph(row.Ids.Replace(" ","   "),11.8,Mint),0,3));
                    block.Children.Add(Space(Paragraph(row.Tip,12,Quiet),0,4));
                    var card=Tile(block,Card,10);
                    card.Padding=new Thickness(13,10,13,11);
                    results.Children.Add(Space(card,0,0,0,7));
                    shown++;
                }
                if(matches.Count==0)
                    results.Children.Add(Tile(Paragraph("未找到对应条目。请试试品牌或接收器编号。使用蓝牙时，只要 Windows 已提供电量，仍有机会读到。",13),Card,10,14));
                if(shown<matches.Count)
                {
                    var btn=Label("继续查看",13,Mint); btn.HorizontalAlignment=HorizontalAlignment.Center;
                    var more=Tap(Tile(btn,Card,10,10),"查看更多型号",delegate{
                        results.Children.RemoveAt(results.Children.Count-1);append();
                    });
                    results.Children.Add(more);
                }
            };
            show=delegate {
                hint.Visibility=String.IsNullOrEmpty(input.Text)?Visibility.Visible:Visibility.Collapsed;
                clear.Visibility=String.IsNullOrEmpty(input.Text)?Visibility.Hidden:Visibility.Visible;
                results.Children.Clear();shown=0;
                matches=ModelRow.Search(input.Text.Trim(),State.Hardware,category).ToList();
                count.Text=matches.Count+" 条记录  ·  "+(category=="耳机"?"包含耳机和音箱":"同一型号可能有多种连接方式");
                scroll.ScrollToTop(); append();
            };
            input.TextChanged+=delegate {show();};
            input.Loaded+=delegate {input.Focus();};
            show();
            var foot=Paragraph("待验证型号可能不响应。仅识别的设备没有电量读数。",11.5);
            return V(Header("兼容查询"),box,Space(filters,0,10,0,5),Space(chips,0,5),Space(count,1,3,0,9),scroll,Space(foot,1,8));
        }
    }
}

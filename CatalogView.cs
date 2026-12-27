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
        public readonly string Name,Kind,Ids,Tip,Index;
        public static readonly ModelRow[] All=CatalogData.Rows.Select(x=>new ModelRow(x)).ToArray();
        ModelRow(string s)
        {
            var fields=s.Split('\t');
            Name=fields[0]; Kind=fields[1]; Ids=fields[2]; Tip=fields[3];
            Index=Normalize(s);
        }
        static string Normalize(string s)
        {
            var sb=new StringBuilder();
            foreach(char c in s.ToUpperInvariant()) if(Char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }
        public static IEnumerable<ModelRow> Search(string query,List<string> devices)
        {
            string cleaned=Regex.Replace(query,@"(?i)^.*VID_([a-f0-9]{4})&PID_([a-f0-9]{4}).*$","$1$2");
            cleaned=Regex.Replace(cleaned,@"(?i)VID_|PID_|&MI_[0-9a-f]{2}.*","");
            string[] terms=cleaned.Split(new[]{' ','　','\t',',','，'},StringSplitOptions.RemoveEmptyEntries)
                .Select(Normalize).Where(x=>x.Length!=0).ToArray();
            return All.Where(r=>terms.All(term=>r.Index.Contains(term)))
                .OrderByDescending(r=>devices.Any(d=>r.Ids.Contains(d)))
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
            chips.Children.Add(Space(Label("本机键鼠",12,Quiet),1,0,10,6));
            foreach(string code in State.Hardware.Take(5))
            {
                string key=code;
                var chip=Tile(Label(code,11.8,Mint,true),"#233833",6);
                chip.Padding=new Thickness(8,4,8,4);
                chips.Children.Add(Space(Tap(chip,"按 "+code+" 查询",delegate{
                    input.Text=key;input.Focus();input.SelectAll();
                },"#284D40"),0,0,7,6));
            }
            if(State.Hardware.Count==0) chips.Visibility=Visibility.Collapsed;
            var results=V();
            var count=Label("",11.8,Quiet);
            var scroll=(ScrollViewer)Scroll(results,MaxBody-60);
            scroll.Height=Math.Max(120,MaxBody-60);
            List<ModelRow> matches=null;
            int shown=0;
            Action append=null;
            append=delegate {
                foreach(var row in matches.Skip(shown).Take(14))
                {
                    var title=Paragraph(row.Name,13.8,White);
                    title.FontWeight=FontWeights.SemiBold;
                    var badge=Space(Label(row.Kind,11.5,Quiet),9);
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
            Action show=delegate {
                hint.Visibility=String.IsNullOrEmpty(input.Text)?Visibility.Visible:Visibility.Collapsed;
                clear.Visibility=String.IsNullOrEmpty(input.Text)?Visibility.Hidden:Visibility.Visible;
                results.Children.Clear();shown=0;
                matches=ModelRow.Search(input.Text.Trim(),State.Hardware).ToList();
                count.Text=matches.Count+" 条匹配记录  ·  同一型号可能有多种连接方式";
                scroll.ScrollToTop(); append();
            };
            input.TextChanged+=delegate {show();};
            input.Loaded+=delegate {input.Focus();};
            show();
            var foot=Paragraph("列表按支持的协议和编号整理，具体取决于接收器及固件。",11.5);
            return V(Header("兼容查询"),box,Space(chips,0,12),Space(count,1,3,0,9),scroll,Space(foot,1,8));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
namespace PeriCell
{
    internal class ScanResult
    {
        internal List<string> entries = new List<string>();
        internal List<string> notes = new List<string>();
        public void Note(string text) { Console.WriteLine(text);notes.Add(text); }
        public void Add(string id,string name,int level,bool? charging,string source,string kind)
        {
            Console.WriteLine("{0} {1} {2} {3} {4}% {5}", id, name, source, kind, level, charging);
            entries.Add(name + "/" + level + "/" + charging + "/" + kind);
        }
        static int Main()
        {
            var r = new ScanResult();
            Extra.Scan(r);
            Console.WriteLine("rows="+r.entries.Count+" notes="+r.notes.Count);
#if MOCK
            string[] wanted = new[] {
                "SteelSeries Aerox 3 Wireless/100/True/mouse",
                "SteelSeries Prime Wireless/50/False/mouse",
                "SteelSeries Aerox 3 Wireless Gen 2/54/False/mouse",
                "SteelSeries Rival 650 Wireless/72/True/mouse",
                "SteelSeries Rival 3 Wireless/35/False/mouse",
                "Corsair Dark Core RGB Pro SE/94/False/mouse",
                "Corsair K57 RGB Wireless/87/True/keyboard",
                "Corsair K65 Plus Wireless/100/False/keyboard",
                "Corsair Katar Pro Wireless/62//mouse",
                "Corsair M75 Wireless/32/True/mouse"};
            if (!r.entries.OrderBy(v=>v).SequenceEqual(wanted.OrderBy(v=>v))) return 1;
            if (r.notes.Count!=7) return 2;
            if (HidTransport.opens != 16) return 3;
#endif
            return 0;
        }
    }
}

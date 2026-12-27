using System;
using System.Collections.Generic;
using System.Linq;
namespace PeriCell
{
    internal class ScanResult
    {
        public List<string> items = new List<string>();
        public List<string> notes = new List<string>();
        public void Add(string id, string name, int percent, bool? charging, string source, string kind)
        {
            Console.WriteLine("{0} {1}% {2} {3} {4}", name, percent, charging, source, kind);
            items.Add(name + "/" + percent + "/" + charging);
        }
        public void Note(string text) { notes.Add(text); Console.WriteLine(text); }
        public static int Main()
        {
            ScanResult r = new ScanResult();
            Asus.Scan(r);
            Console.WriteLine("rows=" + r.items.Count + " notes=" + r.notes.Count);
#if MOCK
            bool ok = r.items.Count == 7 && r.notes.Count == 4 && HidTransport.writes == 12 &&
                r.items.Contains("ROG Harpe II Ace/53/False") &&
                r.items.Contains("ROG Harpe Ace Mini/55/False") &&
                r.items.Contains("ROG Falchion RX Low Profile/66/False") &&
                r.items.Contains("ROG Azoth/77/True") &&
                r.items.Contains("ASUS TX Gaming Mini Miku Edition/46/False") &&
                r.items.Contains("ROG Strix Carry/75/False") &&
                r.items.Contains("ROG Keris Wireless/50/True");
            Console.WriteLine("writes="+HidTransport.writes);
            return ok ? 0 : 1;
#else
            return 0;
#endif
        }
    }
}

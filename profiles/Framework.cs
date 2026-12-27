using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Diagnostics;
namespace System {
    public readonly struct Index {
        public bool IsFromEnd { get; }
        public int Value { get; }
        public Index(int value,bool fromEnd=false){if(value<0)throw new ArgumentOutOfRangeException();Value=value;IsFromEnd=fromEnd;}
        public int GetOffset(int length)=>IsFromEnd?length-Value:Value;
        public static implicit operator Index(int value)=>new Index(value);
        public static Index Start=>new Index(0);
        public static Index End=>new Index(0,true);
    }
    public readonly struct Range {
        public Index Start{get;} public Index End{get;}
        public Range(Index start,Index end){Start=start;End=end;}
        public static Range StartAt(Index start)=>new Range(start,Index.End);
        public static Range EndAt(Index end)=>new Range(Index.Start,end);
        public static Range All=>new Range(Index.Start,Index.End);
        public (int Offset,int Length) GetOffsetAndLength(int length){
            int s=Start.GetOffset(length),e=End.GetOffset(length);
            if(s<0 || e<s || e>length)throw new ArgumentOutOfRangeException();
            return (s,e-s);
        }
    }
}
namespace System.Runtime.CompilerServices {
    internal sealed class IsExternalInit { }
    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class ModuleInitializerAttribute:Attribute {}
}
namespace PeriCell {
    internal static class Tick { public static long Milliseconds => (long)(Stopwatch.GetTimestamp()*(1000.0/Stopwatch.Frequency)); }
}
namespace BrimDeck.Core {
    internal static class ByteText {
        public static int Clamp(int value,int low,int high)=>Math.Min(high, Math.Max(value, low));
        public static int Percent(int value)=>Clamp(value,0,100);
        public static string Hex(ReadOnlySpan<byte> bytes)=>BitConverter.ToString(bytes.ToArray()).Replace("-","");
        public static byte[] FromHex(string text)=>Enumerable.Range(0,text.Length/2).Select(i=>Convert.ToByte(text.Substring(i*2,2),16)).ToArray();
        public static bool Contains(this string s,string value,StringComparison comparison)=>s.IndexOf(value,comparison)>=0;
        public static T GetValueOrDefault<K,T>(this IReadOnlyDictionary<K,T> dict,K key)=>dict.TryGetValue(key,out var v)?v:default(T);
        public static IOrderedEnumerable<T> Order<T>(this IEnumerable<T> source)=>source.OrderBy(x=>x);
        public static bool ContainsAnyExcept(this Span<byte> source,byte except)=>source.IndexOfAnyExcept(except)>=0;
        public static int IndexOfAnyExcept(this Span<byte> source,byte except) {
            for(int i=0;i<source.Length;++i)if(source[i]!=except)return i;
            return -1;
        }
        public static int IndexOfAnyExcept(this ReadOnlySpan<char> source,string allowed) {
            for(int i=0;i<source.Length;++i)if(allowed.IndexOf(source[i])<0)return i;
            return -1;
        }
    }
}

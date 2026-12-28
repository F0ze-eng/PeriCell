using System;
using System.Collections.Generic;
using System.Linq;
using BrimDeck.Core;
namespace PeriCell {
static class ExtendedScan { public static void Track(ScanResult r,string id){} }
class HidTransport: IDisposable
{
 public static string Id = "0000:0000", ProductName = "";
 public static ushort[] Host;
 public static int Writes;
 public static string[] Paths(){return Id==null ? new string[0] : new[]{@"\\?\hid#vid_"+Id.Split(':')[0]+"&pid_"+Id.Split(':')[1]+"&mi_01#device"};}
 public static string Product(string x){return ProductName;}
 public static ushort[] Caps(string x){return Host;}
 public static void Handled(string x){}
 public void FlushInput(){}
 public static HidShape? Inspect(string path)=>new HidShape(Convert.ToInt32(Id.Substring(0,4),16),Convert.ToInt32(Id.Substring(5),16),
    Host[1],Host[0],1,Host[2],Host[3],0,new HashSet<byte>{0x13},new HashSet<byte>(),ProductName);
 public bool IsOpen {get{return true;}}
 public HidTransport(string path,uint access=0xC0000000){}
 public void Dispose(){}
 public static Queue<byte[]> Replies = new Queue<byte[]>();
 public static Queue<byte[]> Requests = new Queue<byte[]>();
 public static byte[] H(string text) { return text.Split(' ').Select(x => Convert.ToByte(x,16)).ToArray(); }
 public static void Add(string ask,string response) { if(ask!=null) Requests.Enqueue(H(ask)); Replies.Enqueue(H(response)); }
 public bool Write(byte[] bytes, int timeout=300){Writes++;if(Requests.Count==0)throw new Exception("Extra request");var b=Requests.Dequeue(); if(!b.SequenceEqual(bytes.Take(b.Length)) || bytes.Skip(b.Length).Any(x=>x!=0)) throw new Exception("Wrong request: " + BitConverter.ToString(bytes));return true;}
 public bool Read(byte[] bytes, int timeout=300){if(Replies.Count==0)return false;var b=Replies.Dequeue();if(b==null)return false;Array.Copy(b,bytes,b.Length);return true;}
 public bool SetFeature(byte[] bytes,int timeout=300){return Write(bytes,timeout);}
 public bool GetFeature(byte[] bytes,int timeout=300){return Read(bytes, timeout);}
}
class ScanResult {
 public readonly HashSet<string> ReportedUsb=new HashSet<string>();
 public bool Manual;
 public int Level=-1;
 public bool? Charging;
 public bool Cached;
 public string Name;
 public static int TestCount;
 public void Add(string id,string name,int level,bool? charging,string src,string kind){Level=level; Charging=charging; Name=name;}
 public void AddCached(string id,string name,int level,bool? charging,string src,string kind,DateTime seen){Add(id,name,level,charging,src,kind);Cached=true;}
 public void Note(string s){if(s.Contains("失败")) throw new Exception(s);}
 static void Check(int level, bool? charging=null,bool cached=false,bool manual=false,string model=null,bool live=false){
  ScanResult r=new ScanResult {Manual=manual};CompX.Scan(r,live);
  if(model!=null && r.Name!=model)throw new Exception("Model "+r.Name+" expected "+model);
  if(r.Level!=level||r.Charging!=charging||r.Cached!=cached||HidTransport.Requests.Count!=0||HidTransport.Replies.Count!=0)throw new Exception("Wrong result at "+HidTransport.Id+" expected "+level+", returned "+r.Level+" "+r.Charging+" test "+(TestCount+1));
  TestCount++;
 }
 static void Main(){
 var askPower="08 04 00 00 00 00 00 00 00 00 00 00 00 00 00 00 49";
 var askBy="13 4A 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 5E";
 HidTransport.Host = new ushort[]{2,0xff02,17,17,0}; HidTransport.Id="3554:F58E";
 HidTransport.Add(askPower,"08 04 00 00 00 02 5F 00 10 00 00 00 00 00 00 00 D8"); Check(95,false);
 HidTransport.Add(askPower,"08 04 00 00 00 02 5F 00 10 00 00 00 00 00 00 00 D7"); Check(-1);
 HidTransport.Add(askPower,askPower); Check(-1);
 HidTransport.Id="FFFF:FFFE"; Check(-1);
 HidTransport.Id="3554:FB56";
 HidTransport.Add("08 03 00 00 00 00 00 00 00 00 00 00 00 00 00 00 4A","08 03 00 00 00 01 00 00 00 00 00 00 00 00 00 00 49"); Check(-1);
 HidTransport.Id="258A:024F"; Check(-1);
 HidTransport.Host=new ushort[]{2,0xff02,20,20,0};
 HidTransport.Add(askBy,"13 4A 01 00 02 63 00 00 00 00 00 00 00 00 00 00 00 00 00 C3");Check(99,false); Check(99,false,true);
 HidTransport.Add(askBy,"13 4A 01 00 02 63 10 00 00 00 00 00 00 00 00 00 00 00 00 D3");Check(99,true,false,true);
 HidTransport.Id=null; Check(-1);
 HidTransport.Id="258A:024F"; HidTransport.Add(askBy,askBy);Check(-1);Check(-1);
 HidTransport.Id="3554:FA09";
 var askName="13 05 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 19";
 HidTransport.Add(askName,"13 05 01 00 0A 03 00 00 00 01 58 00 00 00 00 00 00 00 00 7F");
 HidTransport.Add(null,"13 0A 01 00 04 05 2B 10 00 00 00 00 00 00 00 00 00 00 00 62");
 Check(43,true,model:"AULA F99 Pro");Check(43,true,true,model:"AULA F99 Pro");
 HidTransport.Add(askName,"13 05 01 00 03 00 00 00 01 15 00 00 00 00 00 00 00 00 00 00");
 HidTransport.Replies.Enqueue(null);
 HidTransport.Add(askBy,"13 4A 01 00 02 63 10 00 00 00 00 00 00 00 00 00 00 00 00 D3");
 Check(99,true,false,true,"MCHOSE G75 Pro");
 HidTransport.Id="373B:1216";HidTransport.Host=new ushort[]{1,0xff05,64,64,0};
 HidTransport.Add("08 7D 72 02 00 01 07 01","08 72 00 05 00 07 01 5A BC 10");
 HidTransport.Add("08 85 72 02 00 01 0F 01","08 72 00 05 00 0F 01 00");Check(90,false);
 HidTransport.Id="320F:5088";HidTransport.Host=new ushort[]{0x92,0xff1c,64,64,0};HidTransport.ProductName="Unknown";Check(-1);
 HidTransport.ProductName="VGN S99 2.4G Dongle";
 HidTransport.Add("04 00 00 1A 06","04 00 00 1A 06 00 00 00 34 01");Check(52,true);Check(52,true,true);
 HidTransport.Add("04 00 00 1A 06","04 00 00 1A 06 00 00 00 33 00");Check(51,false,live:true);
 HidTransport.Add("04 00 00 1A 06","04 00 00 1A 06 00 00 00 FF 00");Check(-1,live:true);
 HidTransport.Id="320F:22A0";HidTransport.ProductName="AULA-8K Dongle";
 HidTransport.Add(null,"04 AA 00 AA 00 00 00 00 00");Check(-1);
 HidTransport.Add(null,"04 AA 00 AA 00 00 00 00 FF");HidTransport.Add("04 00 00 1A","04 00 00 1A 00 00 00 00 36 00");Check(54,false);
 HidTransport.Id="3837:1018";HidTransport.Host=new ushort[]{1,0xff01,64,64,0};HidTransport.ProductName="MCHOSE A7 V3 Ultra+";
 var data=HidTransport.H("4D 01 01 10 00 09 00 00 37 38 26 40 04 00 00 00 00 10 02 01 55 00 08 E4 00");
 for(int i=2;i<data.Length-1;i++)data[data.Length-1]^=data[i];
 HidTransport.Add("4D 01 01 00 00 09 00 00 08",BitConverter.ToString(data).Replace("-"," "));Check(85,true);
 data[20]++; HidTransport.Add("4D 01 01 00 00 09 00 00 08",BitConverter.ToString(data).Replace("-"," ")); Check(-1);
 HidTransport.Id="5253:1020";HidTransport.Host=new ushort[]{1,0xff01,0,0,21};
 for(int i=0;i<2;i++) HidTransport.Add("11 F9 FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF","11 F9 25 F4 9D B8 FF FD F5 FC F6 C3 FF C0");Check(60,false);
 HidTransport.Id="37B0:000F";HidTransport.Host=new ushort[]{0,0xffff,0,0,65};
 HidTransport.Add("00 00 00 02 02 00 83","00 A1 00 02 02 00 83 01 2A");Check(42,true);
 HidTransport.Add("00 00 00 02 02 00 83","00 A4 00 02 02 00 83 00 64");Check(-1);
 Console.WriteLine(TestCount + " checks passed using offline protocol fixtures.");
 }
}}

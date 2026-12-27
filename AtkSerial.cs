using System;
using System.Linq;
using System.IO;
using System.IO.Ports;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;
using BrimDeck.Core;

namespace PeriCell
{
    internal sealed partial class HidTransport
    {
        internal static string[] Interfaces(Guid type)
        {
            for(int n=0;n<2;n++){
                if(CM_Get_Device_Interface_List_SizeW(out int count,ref type,null,0)!=0 || count<2 || count>1024*1024)break;
                char[] value=new char[count];
                if(CM_Get_Device_Interface_ListW(ref type,null,value,count,0)==0)
                    return new string(value).Split(new[]{'\0'},StringSplitOptions.RemoveEmptyEntries);
            }
            return new string[0];
        }
    }

    // ATK N9 Pro and Ultra use a serial side channel, distinct from the firmware
    // HID collection. Only the two documented status requests are sent.
    internal static class AtkSerial
    {
        static readonly Guid Ports=new Guid("86E0D1E0-8089-11D0-9CE4-08003E301F73");
        static readonly Regex Target=new Regex(@"^\\\\\?\\USB#(VID_373B&PID_(11CB|11CA|1204|1203)(?:&MI_[0-9A-F]{2})?)#([0-9A-Z_&.\-]+)#\{86E0D1E0-8089-11D0-9CE4-08003E301F73\}$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal static bool MatchPort(string path,out int product,out string key)
        {
            var match=Target.Match(path);
            product=0;key=null;
            if(!match.Success)return false;
            product=Convert.ToInt32(match.Groups[2].Value,16);
            key=@"SYSTEM\CurrentControlSet\Enum\USB\"+match.Groups[1].Value+@"\"+match.Groups[3].Value+@"\Device Parameters";
            return true;
        }
        internal static int? Response(byte[] data,byte code)
        {
            if(data==null || data.Length!=64 || data[0]<3 || data[0]>=64 || data[1]!=0 || data[2]!=code || (code!=3 && code!=4))return null;
            return data[4];
        }
        internal static BatteryRead? Decode(int? value){
            if(value==null || value<0 || value>255)return null;
            int pct=value.Value&127;
            if(pct<=0 || pct>100)return null;
            return new BatteryRead(pct,(value.Value&128)!=0);
        }
        static int? Ask(SerialPort serial,byte command)
        {
            if(command!=3 && command!=4)throw new ArgumentOutOfRangeException("command");
            byte[] query=AtkHeadsets.SerialRequest();query[2]=command;
            serial.Write(query,0,query.Length);
            var t=Stopwatch.StartNew();
            byte[] data=new byte[64];
            int count=0;
            while(t.ElapsedMilliseconds<980){
                try{count+=serial.Read(data,count,data.Length-count);}catch(TimeoutException){continue;}
                if(count!=data.Length)continue;
                var response=Response(data,command);
                if(response.HasValue)return response;
                count=0;
            }
            return null;
        }
        public static void Scan(ScanResult result)
        {
            foreach(string path in HidTransport.Interfaces(Ports)){
                if(!MatchPort(path,out int pid,out string key))continue;
                string code="373B:"+pid.ToString("X4");
                string model=AtkHeadsets.SerialProducts.Single(x=>x.Product==pid).Name;
                ExtendedScan.Track(result,code);
                try {
                    string port;
                    using(var k=Registry.LocalMachine.OpenSubKey(key))port=k?.GetValue("PortName") as string;
                    if(port==null || !Regex.IsMatch(port,@"^COM[1-9][0-9]{0,3}$",RegexOptions.IgnoreCase)) {result.Note(model+" 没有可用的 USB 状态端口。");continue;}
                    using(var serial=new SerialPort(port,9600,Parity.None,8,StopBits.One){ReadTimeout=130,WriteTimeout=420,DtrEnable=false,RtsEnable=false,Handshake=Handshake.None}){
                        serial.Open();
                        if(pid==0x11CB || pid==0x1204){
                            int? link=Ask(serial,4);
                            if(link!=1){result.Note(model+(link==null?" 的接收器未响应。":" 未开机或已离开接收范围。"));continue;}
                        }
                        var sample=Decode(Ask(serial,3));
                        if(sample.HasValue){
                            ExtendedScan.Store(result,"atk-usb-"+pid.ToString("X4")+"-"+HidTransport.ShortKey(path),model,"headset","ATK USB 状态",sample.Value);
                            result.ReportedUsb.Add(code);
                        }else result.Note(model+" 未返回有效的耳机电量。");
                    }
                }catch(UnauthorizedAccessException){result.Note(model+" 的状态通道被占用，可能正在使用 ATK HUB。");}
                catch(Exception){result.Note(model+" 的 USB 状态端口暂时不可用。");}
            }
        }
    }
}

// 20-byte keyboard protocol. Model codes adapted from MoFeng2223/BrimDeck,
// DeviceProtocols.cs (Apache-2.0) and qu1ncky/BatteryTray, aula_mchose.rs
// (MIT). Receiver scoping, push handling and validation for PeriCell.
using System;
using System.Collections.Generic;
using BrimDeck.Core;
namespace PeriCell
{
    internal static class SharedBoards
    {
        // family byte + 16-bit number. Three intervening bytes must be zero.
        internal static readonly Dictionary<int,string> Models=new Dictionary<int,string>{
            [0x030158]="AULA F99 Pro",
            [0x030212]="LINGBAO K98",
            [0x030115]="MCHOSE G75 Pro",
            [0x0300CD]="AULA F75",
            [0x0303A2]="KZZI K75 V2",
            [0x0301C7]="MCHOSE KX75",
            [0x030144]="KZZI K75 Lite",
            [0x0303F3]="KZZI I98",
            [0x030168]="KZZI I75",
            [0x0303BB]="KZZI Z75",
            [0x0300A2]="LEOBOG Hi75",
            [0x03009B]="LEOBOG Hi75 RGB",
            [0x0300A3]="LEOBOG Hi75C Pro",
            [0x030065]="LEOBOG A75",
            [0x03033C]="LEOBOG A98",
            [0x0300CA]="LEOBOG Hi8",
            [0x03013F]="LEOBOG Hi8SE",
            [0x03018D]="LEOBOG Hi86",
            [0x030121]="LEOBOG Hi98",
            [0x0301AD]="LANGTU L18",
            [0x03021C]="MCHOSE G87",
            [0x030077]="MCHOSE K99",
            [0x0301DF]="MCHOSE K99 V2",
            [0x030132]="MCHOSE G98",
            [0x0300D6]="MCHOSE X75",
            [0x0A0003]="MCHOSE G98 Pro",
            [0x0301C6]="MCHOSE X75 V2",
            [0x0A0018]="MCHOSE G98 V2",
            [0x0A002B]="MCHOSE UT98",
            [0x0A0001]="MCHOSE Z75",
            [0x0A0009]="MCHOSE Z75S",
            [0x030174]="MCHOSE GX87",
            [0x0301ED]="MCHOSE GX87 V2",
            [0x030135]="MCHOSE K87",
            [0x030335]="MCHOSE G75 V2",
            [0x0A0034]="MCHOSE G87 V2",
            [0x030006]="Darmoshark TOP87 / K6",
            [0x03000F]="Darmoshark K9 PRO",
            [0x0303BE]="Darmoshark SK88",
            [0x0303E5]="Darmoshark SK88 PRO",
            [0x03006A]="Redragon Horus Pro",
            [0x0303DA]="Redragon Horus Pro V2",
        };
        internal static bool Supported(string id) =>
            id is "3554:FA09" or "41E4:2001" or "05AC:024F" or "258A:01BB";
        internal static bool CanUse(HidShape s) =>
            Supported($"{s.Vendor:X4}:{s.Product:X4}") &&
            s.UsagePage==0xFF02 && s.Usage==2 && s.InputLength==20 && s.OutputLength==20 &&
            s.OutputIds.Contains(0x13) && (s.InputIds.Count==0 || s.InputIds.Contains(0x13));
        static byte Sum(byte[] frame){
            int s=0;for(int i=0;i<19;i++)s+=frame[i];return (byte)s;
        }
        internal static byte[] Request(byte command){
            if(command is not (0x05 or 0x4A))throw new ArgumentOutOfRangeException(nameof(command));
            var r=new byte[20];r[0]=0x13;r[1]=command;r[2]=1;r[19]=Sum(r);return r;
        }
        static bool Header(byte[] r) => r is {Length:20} && r[0]==0x13 && r[2]==1 && r[3]==0;
        internal static string Identify(string id,byte[] r){
            if(!Supported(id) || !Header(r) || (r[1]&0x7F)!=5)return null;
            // Some older M HUB keyboards send an unpadded six-byte identity
            // at offset 4. Only use that exact, zero-tailed shape for a label.
            int start=5;
            if(r[4]==3 || (r[4]==10 && r[5]==0)){
                for(int i=10;i<20;i++)if(r[i]!=0)return null;
                start=4;
            } else if(r[4]<6 || r[19]!=Sum(r))return null;
            if(r[start+1]!=0 || r[start+2]!=0 || r[start+3]!=0)return null;
            int code=r[start]<<16 | r[start+4]<<8 | r[start+5];
            if(id=="258A:01BB"){
                // This receiver reuses identifiers with different meanings.
                if(code==0x0A0012)return "iLovBee B75";
                if(code==0x0A0018)return "Valkyrie VK99 Pro";
                return RkKeyboard.Model(r);
            }
            if(Models.TryGetValue(code,out var model)){
                if(id=="3554:FA09" || model.StartsWith("MCHOSE ") || model.StartsWith("Redragon "))return model;
            }
            return id=="41E4:2001"?null:RkKeyboard.Model(r);
        }
        internal static BatteryRead? Level(string id,byte[] r,string model){
            if(!Supported(id) || !Header(r) || r[19]!=Sum(r))return null;
            int i=(r[1]&0x7F)==0x4A && r[4]==2 ? 5 :
                r[1]==0x0A && r[4]==4 && r[5]==5 ? 6 : -1;
            if(i<0 || r[i] is 0 or >100)return null;
            if(id=="41E4:2001" || model?.StartsWith("MCHOSE ")==true)
                return Dongles.ByFlags(r[i],r[i+1],true);
            return new BatteryRead(r[i],(r[i+1]&0xF0)!=0);
        }
        // Query at the same interval as the level. A valid 13 0A status event
        // can supply the level in the first exchange, before or after the ID.
        internal static BatteryRead? Read(string id,Func<byte[],int,Predicate<byte[]>,byte[]> ask){
            if(!Supported(id))return null;
            string name=null;
            byte[] status=null;
            bool Inspect(byte[] r){
                var label=Identify(id,r);
                if(label!=null)name=label;
                if(Level(id,r,name)!=null)status=r;
                return status!=null && name!=null;
            }
            ask(Request(5),450,Inspect);
            var battery=Level(id,status,name);
            if(!battery.HasValue){
                ask(Request(0x4A),2400,r=>{Inspect(r);return Level(id,status,name).HasValue;});
                battery=Level(id,status,name);
            }
            return battery.HasValue ? battery.Value with{Model=name}:null;
        }
    }
}

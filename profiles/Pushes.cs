// Adapted for PeriCell from MoFeng2223/BrimDeck DeviceProtocols.cs (Apache-2.0).
// Changed for .NET Framework 4.8. The listener and inventory are local to PeriCell.
// 1D57 status collections and additional model codes adapted from BatteryTray
// src/providers/xenta.rs (MIT). Confirmation and expiry are in PassiveScan.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
namespace BrimDeck.Core;

public static class Pushes
{
    public enum Kind { Beken, Delux, InphicZhen, Rapoo, AulaG9, SteamPuck, Jbl, Pulse3D, CloudFlight2, RapooKeyboard, RapooTelink, RapooGcome }
    // The listed ones also on a longer report; then VT0 Air Max (14A1, measured by pedro3z0) and VT3 PRO V2 (14A5) from
    // vigil-watt's rapoo.md, VT7 (1413 receiver, 4613 cable, measured) and VT9 Pro V2 (14A9) from HaloBattery's rapoo.py, and
    // VT9S V2 (1453, MouseDock's profile verified upstream). The other mice of Rapoo's table (RapooMice) on a report of 9 bytes
    // or more: the VT2 MAX's report 7 is 13 bytes, without the link byte at 18, and Rapoo's web driver (A HUB, hid.rapoo.cn)
    // parses every field after the level only when the report is long enough for it.
    public static readonly int[] RapooProducts = [0x1412, 0x4612, 0x1B13, 0x4B13, 0x1460, 0x4660, 0x1406, 0x4606, 0x1410, 0x1411, 0x1417,
        0x14A1, 0x14A5, 0x1413, 0x4613, 0x14A9, 0x1453];
    public static readonly int[] RapooKeyboards = [0x1924, 0x4824, 0x1905, 0x4805, 0x1906, 0x4806, 0x1907, 0x4807];
    public static readonly int[] RapooTelinkKeyboards = [0x1914, 0x4814, 0x7204, 0x6204];
    public const int RapooVt68 = 0x4832;
    // The keyboards listened to, which are sent nothing (their 0xBA is the keyboard's control channel, not the mice's query).
    public static bool RapooListenedKeyboard(int product) => RapooKeyboards.Contains(product) || RapooTelinkKeyboards.Contains(product) || product == RapooVt68;
    private static readonly Dictionary<int, string> RapooKeyboardNames = new()
    {
        [0x1905] = "Rapoo V700DIY-98", [0x4805] = "Rapoo V700DIY-98", [0x1906] = "Rapoo V700DIY-87", [0x4806] = "Rapoo V700DIY-87",
        [0x1907] = "Rapoo V700DIY-75", [0x4807] = "Rapoo V700DIY-75",
        [0x1924] = "Rapoo V700DIY-98 Long Battery Edition", [0x4824] = "Rapoo V700DIY-98 Long Battery Edition",
        [0x7204] = "Rapoo V700DIY-75 Long Battery Edition", [0x6204] = "Rapoo V700DIY-75 Long Battery Edition",
        [0x1914] = "Rapoo A83 Air", [0x4814] = "Rapoo A83 Air", [RapooVt68] = "Rapoo VT68",
    };
    // Rapoo's mice by the id they show up under: each model's receiver and the mouse itself on its cable (VT7: 1413, 4613), from
    // the device table of Rapoo's web driver (hub.rapoo.cn) as pedro3z0's rapoo-software-linux extracted it (MIT; MyFinder's
    // Rapoo list names the same receivers alike). Its keyboards, docks and wired-only mice are left out. Another id: "Rapoo Mouse".
    public static readonly IReadOnlyDictionary<int, string> RapooMice = new (int Receiver, int Cable, string Model)[]
    {
        (0x1410, 0x4610, "VT0"), (0x1411, 0x4611, "VT3S"), (0x1412, 0x4612, "VT3"), (0x1413, 0x4613, "VT7"),
        (0x1414, 0x4614, "VT9"), (0x1415, 0x4615, "VT1"), (0x1416, 0x4616, "VT7 MAX"), (0x1417, 0x4617, "VT3 MAX"),
        (0x1418, 0x4618, "VT9 MAX"), (0x1420, 0x4620, "VT0 MAX"), (0x1421, 0x4621, "VT3S MAX"), (0x1422, 0x4622, "VT2"),
        (0x1423, 0x4623, "VT2 MAX"), (0x1444, 0x4644, "VT1 MAX"), (0x144A, 0x464A, "VT0 MAX MASTER"),
        (0x144B, 0x464B, "VT3S MAX MASTER"), (0x1451, 0x4651, "VT6"), (0x1452, 0x4652, "VT6 MAX"), (0x1453, 0x4653, "VT9S V2"),
        (0x1459, 0x4659, "VT7S V2"), (0x145B, 0x465B, "VT4 V2"), (0x145D, 0x465D, "VT2S V2"), (0x1460, 0x4660, "VT7 V2"),
        (0x1462, 0x4662, "VT3 V2"), (0x1464, 0x4664, "VT3S V2"), (0x1466, 0x4666, "VT9 V2"), (0x1468, 0x4668, "VT2 V2"),
        (0x146A, 0x466A, "VT1S V2"), (0x146C, 0x466C, "VT8 V2"), (0x146D, 0x466D, "VT3 MAX MASTER V2"),
        (0x146E, 0x466E, "VT3S MAX MASTER V2"), (0x1470, 0x4670, "VT7 MAX MASTER V2"), (0x1471, 0x4671, "VT7S MAX MASTER V2"),
        (0x1472, 0x4672, "VT2 ULTRA V2"), (0x1473, 0x4673, "VT9 MAX MASTER V2"), (0x1474, 0x4674, "VT9S MAX MASTER V2"),
        (0x1475, 0x4675, "VT2 MAX MASTER V2"), (0x1476, 0x4676, "VT2S MAX MASTER V2"), (0x1477, 0x4677, "VT4 MAX MASTER V2"),
        (0x1478, 0x4678, "VT8 MAX MASTER V2"), (0x14A1, 0x46A1, "VT0 Air MAX"), (0x14A2, 0x46A2, "VT3S Air MAX"),
        (0x14A4, 0x46A4, "VT2K MAX"), (0x14A5, 0x46A5, "VT3 PRO V2"), (0x14A6, 0x46A6, "VT3S PRO V2"),
        (0x14A7, 0x46A7, "VT7 PRO V2"), (0x14A8, 0x46A8, "VT7S PRO V2"), (0x14A9, 0x46A9, "VT9 PRO V2"),
        (0x14AA, 0x46AA, "VT9S PRO V2"), (0x1A00, 0x4A00, "VT7 SE"), (0x1A11, 0x4A11, "VT1 SE"), (0x1B01, 0x4B01, "VT9S MAX V2"),
        (0x1B02, 0x4B02, "VT7S MAX V2"), (0x1B03, 0x4B03, "VT4 MAX V2"), (0x1B04, 0x4B04, "VT2S MAX V2"),
        (0x1B05, 0x4B05, "VT7 MAX V2"), (0x1B06, 0x4B06, "VT3 MAX V2"), (0x1B07, 0x4B07, "VT3S MAX V2"),
        (0x1B08, 0x4B08, "VT9 MAX V2"), (0x1B09, 0x4B09, "VT2 MAX V2"), (0x1B0A, 0x4B0A, "VT1S MAX V2"),
        (0x1B0B, 0x4B0B, "VT8 MAX V2"), (0x1B0C, 0x4B0C, "VT3 Air MAX V2"), (0x1B0D, 0x4B0D, "VT3S Air MAX V2"),
        (0x1B0E, 0x4B0E, "VT7 Air MAX V2"), (0x1B0F, 0x4B0F, "VT7S Air MAX V2"), (0x1B10, 0x4B10, "VT9 Air MAX V2"),
        (0x1B11, 0x4B11, "VT9S Air MAX V2"), (0x1B12, 0x4B12, "VT2 Air MAX V2"), (0x1B13, 0x4B13, "VT2S Air MAX V2"),
        (0x1B14, 0x4B14, "VT4 Air MAX V2"), (0x1B15, 0x4B15, "VT8 Air MAX V2"), (0x1B20, 0x4B20, "VT2 RT V2"),
        (0x1B21, 0x4B21, "VT2 RT MASTER V2")
    }.SelectMany(mouse => new[] { (Id: mouse.Receiver, mouse.Model), (Id: mouse.Cable, mouse.Model) }).ToDictionary(each => each.Id, each => "Rapoo " + each.Model);
    // The collection Rapoo's status report comes on, for a product of its vendor id.
    public static bool RapooStatus(int product, int usagePage, int usage, int inputLength)
        => product is not (0x1231 or 0x4431)
        && (RapooProducts.Contains(product) && usagePage == 0xFF00 && usage == 0x0002 && inputLength >= 19
            || RapooMice.ContainsKey(product) && (UsagePages.Is(usagePage, 0xFF00) || usage == 0xFF00) && inputLength >= 9
            || (UsagePages.Is(usagePage, 0xFF00) || usage == 0xFF00) && inputLength == 19);
    public static Kind? Find(int vendor, int product, int usagePage, int usage, int iface, int inputLength) => (vendor, product) switch
    {
        (0x1D57, 0xFA60 or 0xFA62) when iface == 2 && usagePage == 0x000A && inputLength>=5 => Kind.Beken,
        (0x1D57, 0xFA65) when usagePage == 0x000A && inputLength>=5 => Kind.Delux,
        (0x1D57, 0xFA65) when usagePage == 0xFF00 && usage == 0x0001 && inputLength>=5 => Kind.InphicZhen,
        (0x1D57, _) when CableNames.ContainsKey(product) && usagePage==0x000A && inputLength>=5 => Kind.Beken,
        (0x24AE, _) when RapooKeyboards.Contains(product) && (UsagePages.Vendor(usagePage) || usage == 0xFF00) && inputLength >= 9 => Kind.RapooKeyboard,
        (0x24AE, _) when RapooTelinkKeyboards.Contains(product) && (UsagePages.Vendor(usagePage) || usage == 0xFF00) && inputLength >= 17 => Kind.RapooTelink,
        (0x24AE, RapooVt68) when usagePage == 0x0001 && usage == 0x0000 && inputLength >= 65 => Kind.RapooGcome,
        (0x24AE, _) when RapooStatus(product, usagePage, usage, inputLength) => Kind.Rapoo,
        (0x38A6, 0x0030) when usagePage == 0xFFAB => Kind.AulaG9,
        (0x28DE, 0x1304 or 0x1305) when iface is >= 2 and <= 5 && usagePage >= 0xFF00 => Kind.SteamPuck,
        (0x0ECB, 0x2088) when usagePage == 0xFF13 && usage == 0x0001 => Kind.Jbl,
        (0x054C, 0x0D5E) when usagePage == 0xFF01 && usage == 0x0020 => Kind.Pulse3D,
        (0x03F0, 0x0AC1) when usagePage == 0xFF90 => Kind.CloudFlight2,
        _ => null
    };

    internal static readonly Dictionary<int, string> CableNames = new()
    {
        [0xFA55]="ATTACK SHARK X11", [0x2155]="ATTACK SHARK", [0xFA71]="DELUX M600 Pro",
        [0x2126]="ATTACK SHARK X8 Pro", [0x2015]="IO Nova SE", [0x212C]="ATTACK SHARK G3 Pro",
    };
    internal static readonly Dictionary<int, string> BekenNames = new()
    {
        [0x01] = "ATTACK SHARK X3 Pro", [0x02] = "ATTACK SHARK X8 SE", [0x04] = "ATTACK SHARK G3", [0x06] = "ATTACK SHARK X8 Plus",
        [0x07] = "ATTACK SHARK X11 SE", [0x08] = "ATTACK SHARK X8 Pro", [0x0E] = "ATTACK SHARK G3 Pro", [0x10] = "ATTACK SHARK X6 / R1",
        [0x24] = "ATTACK SHARK V6", [0x4D] = "ATTACK SHARK X3", [0x4E] = "ATTACK SHARK X3 Max", [0x55] = "ATTACK SHARK X11",
        [0x85] = "ATTACK SHARK X6", [0xB1] = "ATTACK SHARK X1", [0xBE] = "ATTACK SHARK X11 Pro", [0xE5] = "ATTACK SHARK V3 Pro",
        [0xEA] = "ATTACK SHARK V3",
        [0x30] = "DELUX M900 Pro", [0x41] = "Inphic IN6", [0x42] = "Inphic IN9", [0x90] = "Inphic IN9 Ultra", [0x92] = "Inphic IN6 SE",
        [0x93] = "Inphic IN10", [0x99] = "Inphic INX",
        // Inphic's web driver's product table for FA60 (76/79 ZHEN, 78 IN10, 77 IN9 PRO V2, 07/E8 X11 SE), and the AULA SC650 (8E,
        // a user's frames 03 8E 40 01 5B at 91 %, 31 at 49 %): myfinder-device-battery's upstream-protocols.md and
        // fa6x_passive.py (AGPL; facts only). Inphic's model bytes are its web driver's (the native program's IN10 is 93).
        [0x76] = "Inphic ZHEN", [0x79] = "Inphic ZHEN", [0x78] = "Inphic IN10", [0x77] = "Inphic IN9 PRO V2", [0xE8] = "ATTACK SHARK X11 SE",
        [0x8E] = "AULA SC650",
        [0x20] = "DELUX M600 Pro", [0x50] = "DELUX M900 Pro", [0x3D] = "DELUX M900 Mini",
        [0x73] = "Inphic IN10R MAX", [0x74] = "Inphic IN10 MAX", [0x95] = "Inphic IN9 Pro",
        [0x66] = "FURYCUBE G3", [0x05] = "FURYCUBE F1 Pro / F3", [0xC2] = "FURYCUBE F1",
        [0xC3] = "FURYCUBE G9", [0xC9] = "FURYCUBE G9 PRO", [0x9F] = "FURYCUBE G13S",
        [0x47] = "IO Nova SE", [0xBC] = "MAMBASNAKE M3",
    };
    // The same web table's models on FA65's vendor collection (InphicZhen), its events 40 and 41 alike (the page takes 41 as 40).
    private static readonly Dictionary<int, string> InphicFa65Names = new()
    {
        [0x71] = "Inphic IN10 Pro", [0x90] = "Inphic IN9 Ultra", [0x76] = "Inphic ZHEN", [0x79] = "Inphic ZHEN", [0x78] = "Inphic IN10",
        [0x77] = "Inphic IN9 PRO V2",
    };
    // The receiver sends a placeholder on first link. PassiveScan only publishes
    // a reading after a second matching frame, including when the mouse changes.
    public static bool IsMouseFrame(byte[] r) =>
        r.Length>=5 && r[0]==3 && r[2] is 0x40 or 0x41 or 0x43;
    private static BatteryRead? MouseFrame(Kind kind, int product, byte[] r)
    {
        if(!IsMouseFrame(r))return null;
        int model=r[1], state=r[3], level=r[4];
        bool vendor=kind==Kind.InphicZhen && InphicFa65Names.ContainsKey(model);
        if(!vendor && !BekenNames.ContainsKey(model))return null;
        // Cable mode has no dependable numeric reading. Never substitute 100%.
        if(CableNames.ContainsKey(product))return new(null,true);
        if(model==0x10 || (model==0x85 && product==0xFA62 && level<=10))
            return level is >0 and <=10 ? new(level*10, Accuracy:BatteryAccuracy.Steps) : null;
        // Only the documented FA65 vendor events carry percent while charging.
        if(vendor && state==3 && level is >0 and <=100)return new(level,true);
        if(state is 2 or 3 or 0x80)return new(null,true);
        if(state!=1 || level is 0 or >100)return null;
        if(model is 0x24 or 0x85 && level<=10)return null; // uncertain scale
        return new(level);
    }

    // A report applied to the device's last state (null before anything was heard): the new state, or null when the report says
    // nothing about the battery. Asleep: the device says it is off, or its radio link is down; its level stands.
    public static BatteryRead? Apply(Kind kind, BatteryRead? last, byte[] r, int product=0)
    {
        switch (kind)
        {
            case Kind.Beken or Kind.Delux or Kind.InphicZhen:
                return MouseFrame(kind,product,r);
            case Kind.Rapoo or Kind.RapooKeyboard when r.Length >= (kind == Kind.Rapoo ? 9 : 19) && r[0] == 0x07:
                // The link byte at 18 only where the report reaches it (the VT2 MAX's is 13 bytes).
                if (r.Length >= 19 && (r[1] & 0x0F) == 0 && (r[18] & 0x80) == 0) return (last ?? new(null)) with { Charging = false, Asleep = true };
                // A mouse's battery status at 7: 1 on battery, 2 and 3 charging; 0 is no battery reading (Rapoo's web driver,
                // A HUB: a status of 0 gives no level; its parser is the mice's, so the keyboards keep the earlier rule). 0 and
                // 1 % come for a moment as the cable goes in (vigil-watt, measured): no reading.
                if (kind == Kind.Rapoo && r[7] is not (>= 1 and <= 3)) return null;
                return r[8] is >= 2 and <= 100 ? new(r[8], r[7] is 0x02 or 0x03) : null;
            case Kind.RapooKeyboard when r.Length >= 9 && r[0] == 0xBD && r[1] == 0x01 && r[7] is 1 or 2 && r[8] <= 100:
                return new(r[8], r[7] == 2);
            case Kind.RapooTelink when r.Length >= 17 && r[0] == 0xBD && r[1] == 0x01 && (r[11] >> 6) is >= 1 and <= 3 && r[9] <= 100:
                return new(r[9], r[11] >> 6 >= 2);
            case Kind.RapooGcome when GcomeData(r) is { Length: >= 4 } data && data[0] == 0xFA && data[1] == 0xFB:
                if (data[2] == 0x07 && data.Length >= 6 && data[4] <= 4 && data[5] <= 100) return new(data[5], data[4] > 0);
                if (data[2] == 0x06 && data[3] is 0 or 1) return last is { } linked ? linked with { Asleep = data[3] == 0 } : null;
                return null;
            case Kind.AulaG9 when r.Length >= 8 && r[0] == 0xAB && r[1] == 0x47 && r[2] == 0x4D && r[3] == 0x86 && r[6] <= 100 && (r[6] != 0 || r[7] != 0):
                return new(r[6], r[7] == 0x02);
            case Kind.SteamPuck when r.Length >= 15 && r[0] == 0x43 && r[1] is 1 or 2 or 4 && r[2] <= 100:
                return new(r[2], r[1] == 2);
            // The slot's wireless status (0x79 or 0x46): 1 the controller disconnected, 2 connected.
            case Kind.SteamPuck when r.Length >= 2 && r[0] is 0x79 or 0x46 && r[1] is 1 or 2:
                return last is { } slot ? slot with { Charging = slot.Charging && r[1] == 2, Asleep = r[1] == 1 } : null;
            case Kind.Jbl when r.Length >= 2 && r[0] == 0x08 && r[1] <= 100:
                return new(r[1]);
            case Kind.Jbl when r.Length >= 2 && r[0] == 0x09 && r[1] is 0 or 1:
                return last is { } heard ? heard with { Asleep = r[1] == 0 } : null;
            case Kind.Pulse3D when r.Length >= 5 && r[0] == 0xB0:
                if ((r[4] & 0x08) == 0) return (last ?? new(null)) with { Charging = false, Asleep = true };
                if (r[3] == 0x80) return (last ?? new(null, Accuracy: BatteryAccuracy.Steps)) with { Charging = true, Asleep = false };
                return r[3] <= 100 ? new(r[3], Accuracy: BatteryAccuracy.Steps) : null;
            case Kind.CloudFlight2 when r.Length >= 4 && r[0] == 0xFB && r[1] == 0x13 && r[2] == 0x00 && r[3] <= 100:
                return (last ?? new(null)) with { Percent = r[3], Asleep = false };
            case Kind.CloudFlight2 when r.Length >= 3 && r[0] == 0xFB && r[1] == 0x09 && r[2] is 0 or 1:
                return (last ?? new(null)) with { Charging = r[2] == 1 };
            case Kind.CloudFlight2 when r.Length >= 3 && r[0] == 0xFB && r[1] == 0x0A && r[2] is 0 or 1:
                return last is { } known ? known with { Asleep = r[2] == 0 } : null;
            case Kind.CloudFlight2 when r.Length >= 3 && r[0] == 0x51 && r[1] == 0x02 && r[2] <= 100:
                return (last ?? new(null)) with { Percent = r[2], Asleep = false };
            default:
                return null;
        }
    }
    public static BatteryRead? Battery(Kind kind, byte[] r) => Apply(kind, null, r);

    // A GCOME_AP report's data: the frame (after the 0 report id Windows puts first) unmasked and checked, else, as the driver
    // falls back to, the report as it came.
    public static byte[]? GcomeData(byte[] r)
    {
        var frame = r.Length == 65 && r[0] == 0x00 ? r.Skip(1).ToArray() : r;
        if (frame.Length != 64) return null;
        var s = (byte[])frame.Clone();
        if (s[2] != 0) for (int i = 3; i < s.Length; i++) s[i] ^= s[2];
        int length = s[4];
        if (s[0] != 0xAA || length > 56) return frame;
        int sum = 0;
        for (int i = 4; i < 8 + length; i++) sum = (sum + s[i]) & 0xFF;
        return sum == s[3] ? s.Skip(8).Take(length).ToArray() : frame;
    }

    // The device's name: a Beken report names its mouse, a Rapoo mouse is named by its product id (RapooMice); the rest are fixed.
    public static string Name(Kind kind, byte[]? report, int product = 0) => kind switch
    {
        Kind.Beken when CableNames.TryGetValue(product,out var cable) => cable,
        Kind.InphicZhen when report is { Length: > 1 } && InphicFa65Names.TryGetValue(report[1], out var inphic) => inphic,
        Kind.Beken or Kind.Delux when report is { Length: > 1 } && report[1]==0x77 => "Inphic IN9 PRO V2 / FURYCUBE G11",
        Kind.Beken or Kind.Delux or Kind.InphicZhen => report is { Length: > 1 } && BekenNames.TryGetValue(report[1], out var name) ? name : "无线鼠标接收器",
        Kind.Rapoo => RapooMice.TryGetValue(product,out var mouse)?mouse:"Rapoo Mouse",
        Kind.AulaG9 => "AULA G9",
        Kind.Jbl => "JBL Quantum 910 Wireless", Kind.Pulse3D => "PULSE 3D Wireless Headset", Kind.CloudFlight2 => "HyperX Cloud Flight 2",
        Kind.RapooKeyboard or Kind.RapooTelink or Kind.RapooGcome => RapooKeyboardNames.TryGetValue(product,out var keyboard)?keyboard:"Rapoo Keyboard", _ => "Steam Controller"
    };
    // Whether a report names the device (a Beken or Inphic report carries its mouse's id).
    public static bool Names(Kind kind) => kind is Kind.Beken or Kind.InphicZhen or Kind.Delux;
    public static DeviceKind KindOf(Kind kind) => kind switch
    {
        Kind.AulaG9 or Kind.Jbl or Kind.Pulse3D or Kind.CloudFlight2 => DeviceKind.Headphones, Kind.SteamPuck => DeviceKind.Controller,
        Kind.RapooKeyboard or Kind.RapooTelink or Kind.RapooGcome => DeviceKind.Keyboard, _ => DeviceKind.Mouse
    };

}

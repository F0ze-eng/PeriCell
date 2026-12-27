// Adapted for PeriCell from MoFeng2223/BrimDeck (Apache-2.0, see Licenses).
// Changed for .NET Framework 4.8, isolated from the original application.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
namespace BrimDeck.Core;
public static class UsbAudioCodec
{
    public const int SteelSeries = 0x1038, HyperXHp = 0x03F0, HyperXKingston = 0x0951;
    public enum Kind { Arctis7, Arctis7Linked, Arctis9, Nova7Percent, Nova7Steps, NovaPro, CloudAlpha, CloudII, CloudFlight, CloudIII, CloudIIIS, CloudAlpha2, CloudIIKingston }

    // Which headset a vendor and product are.
    // The classic SteelSeries models (Arctis 7, Arctis 9, Nova Pro Wireless): HeadsetControl (GPL; facts only) as
    // myfinder-device-battery's steelseries.py has it (AGPL; facts only), not measured. The Arctis 7 of 2018 (12AD) is asked
    // whether its headset is linked first (Arctis7Linked); the Arctis 7 (1260) and Arctis Pro Wireless 2019 (1252) are not.
    public static Kind? Find(int vendor, int product) => (vendor, product) switch
    {
        (SteelSeries, 0x1260 or 0x1252) => Kind.Arctis7,
        (SteelSeries, 0x12AD) => Kind.Arctis7Linked,
        (SteelSeries, 0x12C2 or 0x12C4) => Kind.Arctis9,
        // Nova 7P uses the same status request as the 7/7X: 220A reports steps; 22A7 and 2298 report percent.
        // Product IDs and scales: HeadsetControl lib/devices/steelseries_arctis_nova_7p.hpp (protocol facts only).
        (SteelSeries, 0x22A1 or 0x227E or 0x2258 or 0x229E or 0x22AD or 0x22A9 or 0x22A5 or 0x22A7 or 0x2298) => Kind.Nova7Percent,
        (SteelSeries, 0x2202 or 0x2206 or 0x223A or 0x227A or 0x22A4 or 0x220A) => Kind.Nova7Steps,
        (SteelSeries, 0x12E0 or 0x12E5) => Kind.NovaPro,
        (HyperXHp, 0x098D) => Kind.CloudAlpha,
        (HyperXHp, 0x0696 or 0x018B) => Kind.CloudII,
        (HyperXKingston, 0x16C4 or 0x1723) => Kind.CloudFlight,
        // The Kingston-branded Cloud II Wireless (HaloBattery's hyperx.py, from HeadsetControl's and HyperHeadset's notes; read
        // on the reporter's dongle, #192): its own 62-byte exchange on 0xFF13, answered under report id 0x0B.
        (HyperXKingston, 0x1718) => Kind.CloudIIKingston,
        // HaloBattery's hyperx_cloud3.py (the Cloud III Wireless, and the Cloud II Core Wireless on 0995 and 0795 from a
        // capture of NGENUITY), hyperx_cloud3s.py and hyperx_alpha2.py (captures of NGENUITY). The Cloud III Wireless on 0FCC:
        // myfinder-device-battery's hyperx_cloud3.py (AGPL; facts only), read by a user there (#186): 66 89 answered 90 %.
        (HyperXHp, 0x05B7 or 0x0C9D or 0x0FCC or 0x0995 or 0x0795) => Kind.CloudIII,
        (HyperXHp, 0x02CC or 0x06BE) => Kind.CloudIIIS,
        (HyperXHp, 0x08BE) => Kind.CloudAlpha2,
        _ => null
    };
    // Whether a collection (its interface, MI_xx or -1 when the path names none, usage page and usage) is the one the request
    // goes to. Where no page is named, only a vendor-defined page (0xFF00 and up) is asked, so a request never goes to the
    // headset's consumer or audio control collections. The classic SteelSeries models on their interface's vendor collections
    // (myfinder-device-battery's steelseries.py; AGPL, facts only): the Arctis 7 on 5, the Arctis 9 on 0, the Nova Pro
    // Wireless on 3 or 4 (HeadsetControl names 4, the Nova 7 and Nova 5 dongles answer on 3). The Cloud Alpha 2 on its 0xFF13
    // usage 0xFF00 collection alone (hyperx_alpha2.py there, from captures of NGENUITY).
    public static bool Reads(Kind kind, int iface, int usagePage, int usage)
    {
        bool vendor = usagePage >= 0xFF00;
        return kind switch
        {
            Kind.Arctis7 or Kind.Arctis7Linked => iface == 5 && vendor,
            Kind.Arctis9 => iface == 0 && vendor,
            Kind.NovaPro => iface is 3 or 4 && vendor,
            Kind.Nova7Percent or Kind.Nova7Steps => usagePage == 0xFFC0,
            Kind.CloudII => usagePage == 0xFF90,
            Kind.CloudIII or Kind.CloudIIKingston => usagePage == 0xFF13,
            Kind.CloudAlpha2 => usagePage == 0xFF13 && usage == 0xFF00,
            Kind.CloudIIIS => iface == 3 && vendor,
            _ => vendor
        };
    }
    // Where the request goes to more than one collection of the device until one answers (the Nova Pro Wireless on interfaces 3
    // and 4): once one has answered, only that one is asked.
    public static bool AsksOne(Kind kind) => kind == Kind.NovaPro;
    // The Cloud III S answers on whichever collection of its interface declares the reply's report, not always the one asked:
    // its siblings on that interface are read too.
    public static bool ReadsSiblings(Kind kind) => kind == Kind.CloudIIIS;
    // Some Cloud III dongles take the request only as a feature report: Windows refuses the output report with "Incorrect
    // function", and the same bytes go as a feature report (HyperHeadset's fallback, as HaloBattery has it).
    public static bool FeatureFallback(Kind kind) => kind == Kind.CloudIII;
    // How long a reply may take, in milliseconds.
    public static int Wait(Kind kind) => kind switch { Kind.CloudAlpha2 => 1500, Kind.CloudIII or Kind.CloudIIIS or Kind.CloudIIKingston => 1000, _ => 600 };

    // The requests, report id first.
    public static byte[] Request(Kind kind) => kind switch
    {
        Kind.Arctis7 or Kind.Arctis7Linked => [0x06, 0x18],
        Kind.Arctis9 => [0x00, 0x20],
        Kind.Nova7Percent or Kind.Nova7Steps => [0x00, 0xB0],
        Kind.NovaPro => Padded([0x06, 0xB0], 31),
        Kind.CloudAlpha => Padded([0x21, 0xBB, 0x0B], 31),
        Kind.CloudII => Padded([0x06, 0xFF, 0xBB, 0x02], 52),
        Kind.CloudFlight => Padded([0x21, 0xFF, 0x05], 20),
        Kind.CloudIII => Padded([0x66, 0x89], 62),
        // 01 at 3 asks for a value; 00 would set one, which is never sent.
        Kind.CloudIIIS => Padded([0x0C, 0x02, 0x03, 0x01, 0x00, 0x06], 64),
        Kind.CloudAlpha2 => Padded([0x50, 0x02], 64),
        Kind.CloudIIKingston => KingstonRequest(0x02),
        _ => []
    };
    // A request asking whether the headset is connected to its dongle at all, where the level alone would not tell (a dongle
    // whose headset is off may still answer with a level).
    public static byte[]? ConnectionRequest(Kind kind) => kind switch
    {
        Kind.CloudAlpha => Padded([0x21, 0xBB, 0x03], 31), Kind.Arctis7Linked => [0x06, 0x14], _ => null
    };
    // The answer: false when the headset is not connected (Cloud Alpha: 0x01 at 3; the Arctis 7 of 2018: anything but 03 at 2
    // in the answer 06 14 <link>); null for another report.
    public static bool? Connected(Kind kind, byte[] r) => kind switch
    {
        Kind.CloudAlpha when r.Length >= 4 && r[0] == 0x21 && r[1] == 0xBB && r[2] == 0x03 => r[3] != 0x01,
        Kind.Arctis7Linked when r.Length >= 4 && r[0] == 0x06 && r[1] == 0x14 => r[2] == 0x03,
        _ => null
    };
    // A second request for the charging state, where it comes apart from the level.
    public static byte[]? ChargingRequest(Kind kind) => kind switch
    {
        Kind.CloudAlpha => Padded([0x21, 0xBB, 0x0C], 31), Kind.CloudII => Padded([0x06, 0xFF, 0xBB, 0x03], 52),
        Kind.CloudIII => Padded([0x66, 0x8A], 62), Kind.CloudIIIS => Padded([0x0C, 0x02, 0x03, 0x01, 0x00, 0x48], 64),
        Kind.CloudIIKingston => KingstonRequest(0x03), _ => null
    };
    // 06 00 02 00 9A 00 00 68 4A 8E 0A 00 00 00 BB <command>: 02 the level, 03 the charging state.
    private static byte[] KingstonRequest(byte command) => Padded([0x06, 0x00, 0x02, 0x00, 0x9A, 0x00, 0x00, 0x68, 0x4A, 0x8E, 0x0A, 0x00, 0x00, 0x00, 0xBB, command], 62);
    private static byte[] Padded(byte[] head, int length) { var frame = new byte[length]; head.CopyTo(frame, 0); return frame; }

    // The reading in a reply; null for another report, or a headset that is off or not connected.
    public static BatteryRead? Battery(Kind kind, byte[] r) => kind switch
    {
        // The replies are read at the documented offsets, the report id at 0 (the id 0 of an unnumbered report taken off, as
        // hidapi does). The queue is flushed before each request (Hid.Transact), so the first report after it is the reply, as
        // HeadsetControl reads it. The classic SteelSeries models as myfinder-device-battery's steelseries.py reads them (AGPL;
        // facts only):
        // - Arctis 7: 06 18 <level>, the request echoed; a level over 100 counts as 100 (it sometimes reports more). The 1260
        //   and 1252 report 0 with the headset off (no link question is documented for them): asleep.
        // - Arctis 9: AA 01 <?> <raw level> <charging>; another answer starting AA or 55 is the headset off. The raw level runs
        //   from 0x64 to 0x9A (clamped into it), rounded down to a percent.
        Kind.Arctis7 when r.Length >= 4 && r[0] == 0x06 && r[1] == 0x18 => r[2] == 0 ? new(null, Asleep: true) : new(Math.Min((int)r[2], 100)),
        Kind.Arctis7Linked when r.Length >= 4 && r[0] == 0x06 && r[1] == 0x18 => new(Math.Min((int)r[2], 100)),
        Kind.Arctis9 when r.Length >= 5 && r[0] is 0xAA or 0x55 => r[0] == 0xAA && r[1] == 0x01
            ? new((ByteText.Clamp((int)r[3], 0x64, 0x9A) - 0x64) * 100 / (0x9A - 0x64), r[4] == 0x01) : new(null, Asleep: true),
        // The Nova 7's link byte at 1: 02 the headset not connected, when the dongle repeats the last level it had (seen on a 22A1,
        // myfinder-device-battery's steelseries.py; AGPL, facts only).
        Kind.Nova7Percent or Kind.Nova7Steps when r.Length >= 4 && r[1] == 0x02 => new(null, Asleep: true),
        Kind.Nova7Percent when r.Length >= 4 && r[3] != 0 && r[2] <= 100 => new(r[2], r[3] is 0x01 or 0x02),
        Kind.Nova7Steps when r.Length >= 4 && r[3] != 0 && r[2] <= 4 => new(r[2] * 25, r[3] is 0x01 or 0x02, Accuracy: BatteryAccuracy.Steps),
        // Nova Pro Wireless: the reply does not echo the request, so only the documented states at 15 are taken: 01 the headset
        // off or out of range, 02 charging on the cable, 08 on battery; the level a step of eight at 6, rounded down.
        Kind.NovaPro when r.Length >= 16 && r[15] == 0x01 => new(null, Asleep: true),
        Kind.NovaPro when r.Length >= 16 && r[15] is 0x02 or 0x08 && r[6] <= 8 => new(r[6] * 100 / 8, r[15] == 0x02, Accuracy: BatteryAccuracy.Steps),
        Kind.CloudAlpha when r.Length >= 4 && r[0] == 0x21 && r[1] == 0xBB && r[2] == 0x0B && r[3] <= 100 => new(r[3]),
        Kind.CloudII when r.Length >= 8 && r[0] == 0x06 && r[1] == 0xFF && r[2] == 0xBB && r[3] == 0x02 && r[7] <= 100 => new(r[7]),
        // Millivolts; above 4107 the headset is on its cable. The level is a line between 3648 and 3975 mV.
        Kind.CloudFlight when r.Length >= 5 && r[0] == 0x21 && r[1] == 0xFF && r[2] == 0x05 && ((r[3] << 8) | r[4]) is var mv && mv > 3000
            => new(mv > 4107 ? null : ByteText.Percent((int)Math.Round((mv - 3648) * 100.0 / (3975 - 3648))), mv > 4107, Accuracy: BatteryAccuracy.Voltage),
        // 66 89 (or its response id 0D): the percent at 4, unless 2 and 3 are both 0 (no reading yet).
        Kind.CloudIII when r.Length >= 5 && r[0] == 0x66 && r[1] is 0x89 or 0x0D && (r[2] != 0 || r[3] != 0) && r[4] <= 100 => new(r[4]),
        // 0C .. .. .. .. 06 <percent> (0xFF: no value), or the headset's own notice 0D with 1 at 4 and the percent at 5.
        Kind.CloudIIIS when r.Length >= 7 && r[0] == 0x0C && r[5] == 0x06 && r[6] <= 100 => new(r[6]),
        Kind.CloudIIIS when r.Length >= 6 && r[0] == 0x0D && r[4] == 0x01 && r[5] <= 100 => new(r[5]),
        // 51 02 <percent> .. .. .. <flags>, bit 7 of the flags while charging.
        Kind.CloudAlpha2 when r.Length >= 7 && r[0] == 0x51 && r[1] == 0x02 && r[2] <= 100 => new(r[2], (r[6] & 0x80) != 0),
        // 0B .. BB 02 .. .. .. <percent>.
        Kind.CloudIIKingston when r.Length >= 8 && r[0] == 0x0B && r[2] == 0xBB && r[3] == 0x02 && r[7] <= 100 => new(r[7]),
        _ => null
    };
    public static bool? Charging(Kind kind, byte[] r) => kind switch
    {
        Kind.CloudAlpha when r.Length >= 4 && r[0] == 0x21 && r[1] == 0xBB && r[2] == 0x0C => r[3] == 1,
        Kind.CloudII when r.Length >= 5 && r[0] == 0x06 && r[1] == 0xFF && r[2] == 0xBB && r[3] == 0x03 => r[4] == 1,
        // 0 not charging, 1 charging, 2 full (still on its cable): both of those count as charging, as myfinder-device-battery's
        // hyperx_cloud3.py and hyperx_cloud3s.py take them (AGPL; facts only); anything else says nothing.
        Kind.CloudIII when r.Length >= 3 && r[0] == 0x66 && r[1] is 0x8A or 0x0C && r[2] <= 2 => r[2] != 0,
        Kind.CloudIIIS when r.Length >= 7 && r[0] == 0x0C && r[5] == 0x48 && r[6] <= 2 => r[6] != 0,
        Kind.CloudIIIS when r.Length >= 6 && r[0] == 0x0D && r[4] == 0x0A && r[5] <= 2 => r[5] != 0,
        // 0B .. BB 03 <state>: 0 not charging, 1 charging, 2 full (on its cable either way).
        Kind.CloudIIKingston when r.Length >= 5 && r[0] == 0x0B && r[2] == 0xBB && r[3] == 0x03 && r[4] <= 2 => r[4] != 0,
        _ => null
    };

    public static string Name(Kind kind) => kind switch
    {
        Kind.Arctis7 or Kind.Arctis7Linked => "SteelSeries Arctis 7", Kind.Arctis9 => "SteelSeries Arctis 9", Kind.Nova7Percent or Kind.Nova7Steps => "SteelSeries Arctis Nova 7",
        Kind.NovaPro => "SteelSeries Arctis Nova Pro Wireless", Kind.CloudAlpha => "HyperX Cloud Alpha Wireless", Kind.CloudII or Kind.CloudIIKingston => "HyperX Cloud II Wireless",
        Kind.CloudFlight => "HyperX Cloud Flight", Kind.CloudIII => "HyperX Cloud III Wireless", Kind.CloudIIIS => "HyperX Cloud III S Wireless",
        Kind.CloudAlpha2 => "HyperX Cloud Alpha 2", _ => ""
    };
}

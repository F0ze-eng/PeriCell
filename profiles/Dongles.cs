// Adapted for PeriCell from MoFeng2223/BrimDeck (Apache-2.0, see Licenses).
// Changed for .NET Framework 4.8, isolated from the original application.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
namespace BrimDeck.Core;
public static class Dongles {
    public const int VgnVendor = 0x320F, VgnWaitMs = 2500;
    public static byte[] VgnRequest() { var frame = new byte[64]; frame[0] = 0x04; frame[3] = 0x1A; frame[4] = 0x06; return frame; }
    public static BatteryRead? VgnBattery(byte[] reply)
    {
        if (KeyboardAsleep(reply)) return new(null, Asleep: true);
        if (reply.Length < 10 || reply[0] != 0x04 || reply[3] != 0x1A || reply[4] != 0x06 || reply[8] > 100 || reply.AsSpan().SequenceEqual(VgnRequest())) return null;
        return new(reply[8], reply[9] != 0);
    }
    private static bool KeyboardAsleep(byte[] reply) => reply.Length >= 10 && reply[0] == 0x04 && reply[1] == 0x00 && reply[2] == 0x00 && reply[3] == 0xFF && reply[4] == 0x06;
    // Evision's keyboards on the same frame (ATK's, below, and Machenike's G7): the percentage at 8, charging when byte 9 is not
    // zero; the asleep frame as above.
    public static BatteryRead? EvisionKeyboardBattery(byte[] reply)
    {
        if (KeyboardAsleep(reply)) return new(null, Asleep: true);
        return reply.Length >= 10 && reply[0] == 0x04 && reply[3] == 0x1A && reply[8] <= 100 ? new(reply[8], reply[9] != 0) : null;
    }

    // ATK's keyboards answer that same frame on the same page: the Z87 Pro's dongle (373B:1012, "ATK Z87 Dongle", usage page
    // 0xFF1C, usage 0x0092, 64-byte reports) answered 04 00 00 1A 06 00 00 00 5C ... to it on a keyboard at 92 %, which is what
    // EvisionKeyboardBattery reads. Measured. ATK HUB (bpcdn.atkgear.com/hub-v3, its "EVISION" keyboards) gives the same frame
    // and page to its other keyboards' receivers, listed after it (not measured by us; the Z87 Pro's 1012 and 1013 serve as
    // both a cable and a receiver in its table), and reads charging as 2 at 9 (AtkKeyboardBattery).
    public static readonly (int Product, string Name)[] AtkKeyboards =
    [
        (0x1012, "ATK Z87 Pro"), (0x1013, "ATK Z87 Pro"), (0x1023, "YOGO Q75"), (0x1029, "VGN S87"), (0x10DA, "ATK TV88"), (0x118D, "ATK S99"),
        (0x118F, "ATK S87"), (0x11FB, "ATK TV99"), (0x305F, "ATK V100"), (0x3060, "ATK V100 Pro"), (0x4288, "ATK TV108"),
    ];
    // The receivers ATK HUB adds (not the measured Z87 Pro's, which keeps EvisionKeyboardBattery): charging only as 2 at 9, and
    // a level of 0 (a keyboard away) is no reading.
    public static BatteryRead? AtkKeyboardBattery(byte[] reply) => EvisionKeyboardBattery(reply) is { Percent: > 0 } read ? read with { Charging = reply[9] == 2 } : null;
    public static string? AtkKeyboard(int product)
    {
        foreach (var (id, name) in AtkKeyboards) if (id == product) return name;
        return null;
    }
    public static readonly ISet<int> MchoseUpdateProducts = new HashSet<int>
        { 0x1017, 0x2024, 0x2026, 0x200F, 0x2010, 0x2019, 0x201F, 0x2022, 0x3009, 0x300B, 0x3014, 0x3027, 0x3029, 0x3034, 0x303D, 0x301F };
    public const int MchoseConfigReceiver = 0x3033;
    public static readonly ISet<int> MchoseConfigProducts = new HashSet<int> { MchoseConfigReceiver, 0x200E, 0x2015, 0x2020, 0x2021 };
    public static byte[] MchoseConfigRequest()
    {
        var frame = new byte[65];
        new byte[] { 0x00, 0x55, 0x05, 0x00, 0x38, 0x38, 0x00, 0x00, 0x00 }.CopyTo(frame, 0);
        return frame;
    }
    // The K99 V3 is read so too: the web driver reads the battery of all four from the configuration (its glw SDK's
    // getFuncConfig, rf_battery = config[32] & 0x7F, charging bit 7). Command 03 is the driver's getInfo, whose first data
    // bytes are the firmware versions, not a level: read as one, it showed a fixed 52 % on a user's K99 V3 (1.4.0).
    public static BatteryRead? MchoseConfig(byte[] r)
    {
        if (r.Length < 41 || r[0] != 0xAA || r[1] != 0x05 || r[5] != 0x00 || r[6] != 0x00) return null;
        int size = r[4];
        if (size is < 33 or > 0x38 || r.Length < 8 + size) return null;
        int sum = 0;
        for (int i = 4; i < 8 + size; i++) sum += r[i];
        if (r[3] != (byte)sum) return null;
        int level = r[40] & 0x7F;
        return level is > 0 and <= 100 ? new(level, (r[40] & 0x80) != 0) : null;
    }

    // The G98 V3 and K87 V3 on their receiver 3837:1015 and cables 2025 and 2023: the web driver's "Qhw" channel (mchose.com.cn/
    // cizhou), output report 0x4D on usage page 0xFF80, usage 1, packets of 31 bytes after the id: version 01, flags 03, the
    // data's length, the command (low byte first), a business code 00, a sequence number, the data, and the XOR of every byte
    // from the flags on. Its getBattery is command 0x0904 with no data: 4D 01 03 00 04 09 00 <sequence> <0E XOR sequence>, the
    // sequence one more on every request (myfinder-device-battery's mchose_qhw_keyboard.py, AGPL; facts only). The answer has
    // the same header with a data length of 2 and the request's sequence (the driver matches version, flags, command, code
    // and sequence), its data at 8: the charge status (0 on battery, 1 charging, 2 full) and the level, 0 to 100 (0 is 0 %).
    // Not measured by us. The same ids in firmware-update mode are named "CH585" and are never sent to; the driver's 1017,
    // 2024 and 2026 are update modes too and not in the list. The 4D frame that enters update mode (AA 55 AA 55 AA 55) is
    // never sent.
    public static readonly ISet<int> MchoseQhwProducts = new HashSet<int> { 0x1015, 0x2025, 0x2023 };
    public static byte[] MchoseQhwRequest(byte sequence) => [0x4D, 0x01, 0x03, 0x00, 0x04, 0x09, 0x00, sequence, (byte)(0x0E ^ sequence)];
    public static BatteryRead? MchoseQhw(byte[] r, byte sequence)
    {
        if (r.Length < 11 || r[0] != 0x4D || r[1] != 0x01 || r[2] != 0x03 || r[3] != 0x02 || r[4] != 0x04 || r[5] != 0x09 || r[6] != 0x00 || r[7] != sequence) return null;
        int level = r[9];
        return level <= 100 && r[8] <= 2 ? new(level, r[8] == 1) : null;
    }

    // The status read on report 0x55: 55 65 01, zeros to 64 bytes, answered by 55 65 <level> <state>, the state 2 on battery,
    // 3 charging, 4 full, 26 asleep; anything else is no answer. M HUB's charge-status listener reads it so (HaloBattery #189,
    // from M HUB's driver), and JoaoKSS/MCHOSE_v9_PRO_Controller asks a V9 headset the same way. On the V9 Turbo+ it gave the
    // level M HUB shows (HaloBattery #193); on its cable that headset answers nothing, so it shows no charging.
    public static byte[] MchoseStatusRequest() { var frame = new byte[64]; frame[0] = 0x55; frame[1] = 0x65; frame[2] = 0x01; return frame; }
    public static BatteryRead? MchoseStatus(byte[] r) => r.Length < 4 || r[0] != 0x55 || r[1] != 0x65 ? null : r[3] switch
    {
        26 => new(null, Asleep: true),
        2 or 3 or 4 when r[2] <= 100 => new(r[2], r[3] == 3),
        _ => null
    };
    // The V9 Turbo+ (600A) and X9 (6045) headsets answer the same frame, read as myfinder-device-battery's mchose_headset.py
    // reads them (AGPL; facts only; upstream-protocols.md's V9 Turbo+ and X9 sections): 2 the level on battery (the Turbo+'s
    // 80 % measured so in a user's capture, #61, and the level M HUB shows, HaloBattery #193); 0 and 3 on outside power, the
    // level then held and not shown; 26 asleep. 4 is neither's: no reading. The request read back (55 65 01 00) is none
    // (vigil-watt's echo rule on the V9 PRO's same frame).
    public static readonly ISet<int> MchoseStatusHeadsets = new HashSet<int> { 0x600A, 0x6045 };
    public static BatteryRead? MchoseHeadsetStatus(byte[] r) => r.Length < 4 || r[0] != 0x55 || r[1] != 0x65 ? null : r[3] switch
    {
        26 => new(null, Asleep: true),
        2 when r[2] <= 100 => new(r[2]),
        0 when r[2] == 0x01 => null,
        0 or 3 => new(null, true),
        _ => null
    };

    // M HUB's framed read for its headsets on report 0x55: AA, version 1, flags (1: checksummed), length (payload + 1), the
    // command type (00 01) and command 0x0B, then the payload and the checksum (flags, length, type, command and payload
    // XORed; 0 when the flags say none). The answer's payload is the sleep state (0 asleep), then the percent with bit 7 set
    // while charging. From HaloBattery's mchose.py (M HUB's senders and parser); tried before the status read, as M HUB does.
    public static byte[] MchoseAudioRequest()
    {
        var frame = new byte[64];
        new byte[] { 0x55, 0xAA, 0x01, 0x00, 0x01, 0x00, 0x01, 0x0B, 0x00 }.CopyTo(frame, 0);
        return frame;
    }
    public static BatteryRead? MchoseAudio(byte[] r)
    {
        if (r.Length < 11 || r[0] != 0x55 || r[1] != 0xAA || r[5] != 0x00 || r[6] != 0x01 || r[7] != 0x0B) return null;
        int flags = r[3], length = r[4];
        if (flags > 1 || length < 3 || r.Length < 8 + length) return null;
        int check = flags ^ length ^ r[5] ^ r[6] ^ r[7];
        for (int i = 8; i < 8 + length - 1; i++) check ^= r[i];
        if (r[8 + length - 1] != (flags == 1 ? check : 0)) return null;
        if (r[8] == 0) return new(null, Asleep: true);
        int level = r[9] & 0x7F;
        return level <= 100 ? new(level, (r[9] & 0x80) != 0) : null;
    }

    // MCHOSE keyboards on the 2.4 GHz receiver 41E4:2001 (a G87 in marsuyone/mchose-battery-tray's notes and
    // kmizmal/mchose-battery's G87Protocol.cs, a K87 in HaloBattery's mchose_kb.py; each measured its own) and the
    // G98 V2 on 41E4:2004 (measured in #387), usage page 0xFF02,
    // the collection that declares report 0x13: the output report 13 4A 01 00, zeros, and at 19 the low byte of the sum of
    // the nineteen bytes before it (5E): getBattery's wireless command as M HUB, the vendor's web driver, sends it
    // (kmizmal/mchose-battery, from M HUB's code and measured on a G87). The answer is the input report 13 4A 01 00 02
    // <percent> <flags>, with the same sum at 19 (HaloBattery's K87 answer: 13 4A 01 00 02 64 01 00 .. C5). Byte 4 (02 in every
    // answer, 00 in the request) tells the answer from the request read back. A keyboard asleep does not answer. The flags are
    // M HUB's fullStatus (low nibble) and chargeStatus (high nibble): 01 on a full keyboard off its cable (HaloBattery,
    // kmizmal), 10 on the cable (kmizmal). On a keyboard whose model is known, each nibble is 0 or 1, or the frame is none, and
    // charging is the high nibble 1 below 100 % (myfinder-device-battery's mchose_by_keyboard.py, AGPL; facts only, from M HUB's
    // parser); on any other keyboard the high nibble set is charging. The model: the 41E4 receiver's answer to 13 05 names it as the 3554:FA09 receiver's does
    // (AulaIdentity); 3837:201B is the G87 V2 1K by M HUB's device table. The receiver's feature report 0x06 on 0xFF04 is not
    // read. Facts only from marsuyone's notes (no license); HaloBattery is MIT, kmizmal/mchose-battery GPL (facts only).
    public const int MchoseKeyboardVendor = 0x41E4, MchoseKeyboardReceiver = 0x2001, MchoseG98V2Receiver = 0x2004;
    // The A5 V2 Ultra on its cable, 41E4:1101: the RealTek exchange on its 0xFF01 collection (WanCixiong/MCHOSE-Tray-Indicator,
    // MIT, measured; its receiver is 3837:100C).
    public const int MchoseA5Cable = 0x1101;
    // MCHOSE's second 4K receiver on 41E4:1102 (the web driver's ryMouseFilters and its "4k_v2_dongle" firmware for 0x1102, the
    // receiver 3837:100C also is): the same RealTek exchange on 0xFF01.
    public const int MchoseRealtekV2Receiver = 0x1102;
    public static byte[] MchoseKeyboardRequest()
    {
        var frame = new byte[20]; frame[0] = 0x13; frame[1] = 0x4A; frame[2] = 0x01;
        frame[19] = MchoseKeyboardSum(frame);
        return frame;
    }
    private static byte MchoseKeyboardSum(byte[] frame) { int sum = 0; for (int i = 0; i < 19; i++) sum += frame[i]; return (byte)sum; }
    // A level of 0 is no reading (a keyboard that answers is not empty), as is a frame whose sum does not hold.
    public static BatteryRead? MchoseKeyboardBattery(byte[] reply, bool modelKnown)
        => reply.Length >= 20 && reply[0] == 0x13 && reply[1] == 0x4A && reply[4] > 0 && reply[5] is > 0 and <= 100 && reply[19] == MchoseKeyboardSum(reply)
            ? modelKnown ? ByFlags(reply[5], reply[6], modelKnown) : new(reply[5], (reply[6] & 0xF0) != 0) : null;
    // M HUB's flags byte of the 13-frame keyboards (above): each nibble 0 or 1, else null.
    public static BatteryRead? ByFlags(int level, byte flags, bool modelKnown)
        => (flags & 0x0F) > 1 || flags >> 4 > 1 ? null : new(level, modelKnown && flags >> 4 == 1 && level < 100);

    // The Gmouse query (MCHOSE G3 V2 on 3837:4245 and G7 on A8A5:2255, collection 0xFF01 usage 0x10): a 65-byte output
    // report 00 55 30 A5 0B 2E 01 01 01, answered by an input report starting AA 30 with the level at 8 and charging at 9. As
    // vigil-watt (G3 V2, measured) and HaloBattery (G7, measured) read it. On 0x3837 it is one of MCHOSE's reads (MchoseReads);
    // ajazz.yjx2012.com's protocol A uses the same query and reply on the cable and receiver (AJ139P V3 MC and other mice).
    public static readonly (int Vendor, int Product) AjazzGmouseReceiver = (0xA8A5, 0x2266);
    private static readonly (int Vendor, int Product) AjazzGmouseCable = (0xA8A4, 0x2266);
    public static readonly (int Vendor, int Product)[] Gmouse = [(0xA8A5, 0x2255), AjazzGmouseReceiver, AjazzGmouseCable];
    public static bool IsAjazzGmouse(int vendor, int product) => (vendor, product) == AjazzGmouseReceiver || (vendor, product) == AjazzGmouseCable;
    // The G7 on its cable, A8A4:2255: the same chip's wired id, which EWEADN's mice share, so only a collection named exactly
    // "MCHOSE G7" or "MCHOSE G7 Pro" (MouseDock's rule for it, MIT; not measured there).
    public static bool GmouseNamed(int vendor, int product, string name)
        => vendor == 0xA8A4 && product == 0x2255 && name.Trim() is var trimmed
        && (trimmed.Equals("MCHOSE G7", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("MCHOSE G7 Pro", StringComparison.OrdinalIgnoreCase));
    public static byte[] GmouseRequest() { var frame = new byte[65]; new byte[] { 0x00, 0x55, 0x30, 0xA5, 0x0B, 0x2E, 0x01, 0x01, 0x01 }.CopyTo(frame, 0); return frame; }
    // The G3 V2's receiver (3837:4245) is asked whether its mouse is online first, as myfinder-device-battery's mchose_g3v2.py
    // asks it (AGPL; facts only; from M HUB's battery page): 00 55 ED, zeros to 65 bytes, answered by an input report starting
    // AA ED with the state at 8. The battery query follows only on 0 or 2; 1 is the wireless link down (the mouse asleep or
    // off); any other state, or no answer, and nothing more is sent.
    public const int MchoseG3V2 = 0x4245;
    public static byte[] G3V2OnlineRequest() => BrandFamilies.Frame(65, 0x00, 0x55, 0xED);
    public static int? G3V2Online(byte[] reply)
    {
        int at = reply.Length > 1 && reply[0] == 0xAA && reply[1] == 0xED ? 0 : reply.Length > 2 && reply[1] == 0xAA && reply[2] == 0xED ? 1 : -1;
        return at < 0 || reply.Length < at + 9 ? null : reply[at + 8];
    }
    // The VGN N87 keyboard on the same receiver A8A5:2255 and on its cable A8A4:2355 (VGN HUB's table: the 0xFF01 / 0x10
    // collection of interface 2, report 0xF0): its "yjx" protocol, a 63-byte output report F0 <command> 02 <check> <length>
    // <address, 2> 00 <data>, the check the low byte of the sum of every byte from the length on (set in answers that carry
    // data). getBattery is command 0x30 with a length of 2: F0 30 02 00 02 00 00 00; the answer F0 30 02 <check> <length> ..
    // <level> <charging 1> from 8. The Gmouse query goes only where the collection declares report 0, the N87's only where it
    // declares 0xF0. Not measured by us.
    public static readonly (int Vendor, int Product) N87Cable = (0xA8A4, 0x2355);
    public static readonly (int Vendor, int Product)[] N87Ids = [(0xA8A5, 0x2255), N87Cable];
    public static byte[] N87Request() => BrandFamilies.Frame(64, 0xF0, 0x30, 0x02, 0x00, 0x02);
    public static BatteryRead? N87Battery(byte[] r)
    {
        if (r.Length < 10 || r[0] != 0xF0 || r[1] != 0x30 || r[2] != 0x02 || r[4] is < 2) return null;
        int sum = 0; for (int i = 4; i < r.Length && i < 64; i++) sum += r[i];
        if (r[3] != (byte)sum) return null;
        return r[8] is > 0 and <= 100 ? new(r[8], r[9] == 1) : null;
    }
    // A level of 0 is the placeholder of an answer not ready yet (vigil-watt's MchoseGmouseCodec.cs), no reading.
    public static BatteryRead? GmouseBattery(byte[] reply)
    {
        int at = reply.Length > 1 && reply[0] == 0xAA && reply[1] == 0x30 ? 0 : reply.Length > 2 && reply[1] == 0xAA && reply[2] == 0x30 ? 1 : -1;
        if (at < 0 || reply.Length < at + 10 || reply[at + 8] is 0 or > 100) return null;
        return new(reply[at + 8], reply[at + 9] != 0);
    }
    public const int AjazzWirelessVendor = 0x249A, AjazzReceiverProduct = 0x5C2F;
    public const int AjazzWiredVendor = 0x248A;
    public static readonly int[] AjazzWiredProducts = [0x5C2E, 0x5D2E, 0x5E2E];
    public const int AjazzReportLength = 32;
    public const byte AjazzCmdInfo = 0x10, AjazzStatus = 0xC0;

    public static bool IsAjazzReceiver(int product) => product == AjazzReceiverProduct;
    public static bool IsAjazzWired(int product) => Array.IndexOf(AjazzWiredProducts, product) >= 0;
    public static bool IsAjazz(int vendor, int product)
        => vendor is AjazzWirelessVendor or AjazzWiredVendor && IsAjazzReceiver(product)
        || vendor == AjazzWiredVendor && IsAjazzWired(product);

    // The config collection: MI_02 (UsagePage 0x0001 / Usage 0x0000), In/Out report length 33 with report-id 0 on Windows.
    public static bool AjazzCollection(int iface, int usagePage, int usage, int inputLength, int outputLength)
    {
        if (outputLength < 32 || inputLength < 32) return false;
        if (iface == 2) return true;
        return usagePage == 0x01 && usage == 0x00 && outputLength >= 33 && inputLength >= 33;
    }

    // Report-id 0 + 32-byte vendor frame: cmd at [1], seq/len 0, checksum = sum(payload bytes [5..31]) & 0xFF at [32].
    public static byte[] AjazzInfoRequest()
    {
        var frame = new byte[AjazzReportLength + 1];
        frame[1] = AjazzCmdInfo;
        int sum = 0;
        for (int i = 5; i < frame.Length - 1; i++) sum += frame[i];
        frame[^1] = (byte)(sum & 0xFF);
        return frame;
    }

    // Parsed 0x10 info. DeviceId is the four ASCII chars at bytes 4..7 (e.g. M041 / M179) when printable.
    public readonly record struct AjazzInfo(int Percent, bool Charging, bool Connected, string DeviceId);

    public static AjazzInfo? AjazzParseInfo(byte[] reply)
    {
        int o = reply.Length > 15 && reply[0] == 0 && reply[1] == AjazzCmdInfo ? 1 : 0;
        if (reply.Length < o + 15 || reply[o] != AjazzCmdInfo) return null;
        int bat = reply[o + 13];
        if (bat > 100) return null;
        bool connected = reply[o + 14] != 0;
        // Asleep + 0 % with no other evidence is not reported as empty — avoids a false zero while the link is down.
        if (!connected && bat == 0) return null;
        return new(bat, reply[o + 12] != 0, connected, AjazzDeviceId(reply, o + 4));
    }

    public static (bool Online, int? Percent, bool Charging)? AjazzParseStatus(byte[] reply)
    {
        int o = reply.Length > 2 && reply[0] == 0 && reply[1] == AjazzStatus ? 1 : 0;
        if (reply.Length < o + 3 || reply[o] != AjazzStatus) return null;
        int bat = reply[o + 2];
        return (reply[o + 1] == 1, bat <= 100 ? bat : null, reply.Length > o + 3 && reply[o + 3] != 0);
    }
    // The name a device id stands for, where it is not the model's own (Inphic's web driver's M910: its IN9 Gaming Mouse).
    public static string? AjazzModel(string deviceId) => deviceId == "M910" ? "Inphic IN9" : null;

    // cable: read on the mouse's own cable. There the mouse answers for itself and has no idle or asleep status (aj179-linux
    // PROTOCOL.md), so it is never asleep, whatever byte 14 says.
    public static BatteryRead? AjazzBattery(AjazzInfo info, bool cable = false)
        => new(info.Percent, info.Charging, Asleep: !cable && !info.Connected);
    private static string AjazzDeviceId(byte[] reply, int at)
    {
        if (reply.Length < at + 4) return "";
        Span<char> chars = stackalloc char[4];
        int n = 0;
        for (int i = 0; i < 4; i++)
        {
            byte b = reply[at + i];
            if (b is < 0x20 or > 0x7E) break;
            chars[n++] = (char)b;
        }
        return n == 0 ? "" : new string(chars.Slice(0,n).ToArray());
    }
}

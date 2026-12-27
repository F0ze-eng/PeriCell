// Adapted for PeriCell from MoFeng2223/BrimDeck (Apache-2.0, see Licenses).
// Changed for .NET Framework 4.8, isolated from the original application.
#nullable enable
using System.Collections.Generic;
namespace BrimDeck.Core;
public enum DeviceKind { Mouse, Keyboard, Headphones, Earbuds, Controller, Pen, Speaker, Other, Phone }
public enum BatteryPart { Left, Right, Case }
public readonly record struct PartBattery(BatteryPart Part, int? Percent, bool Charging);
// How a percentage was come by: the device's own figure (Exact), a level the device reports in a few steps (Steps), or the
// battery's voltage put through a discharge curve (Voltage).
public enum BatteryAccuracy { Exact, Steps, Voltage }

// One battery reading from a protocol: the percentage (null: the device answered without one), whether it charges, how the
// level was come by, and whether the mouse is asleep / not answering (Asleep): the last percent still stands; never invent
// 0 % for that case.
public readonly record struct BatteryRead(int? Percent, bool Charging = false, BatteryAccuracy Accuracy = BatteryAccuracy.Exact, bool Asleep = false)
{
    // Earbuds' own parts (left, right, case) where a read gives them; null for a device of one battery.
    public IReadOnlyList<PartBattery>? Parts { get; init; }
    // The model the read found behind a receiver several models share (BrandWay.Identify, a Converse read's own question);
    // null where it was not asked or not answered: the family's DisplayName then stands.
    public string? Model { get; init; }
}

// Windows reports some vendor pages with their two bytes swapped (a descriptor's 0xFF00 read back as 0x00FF), so a page a
// source gives without saying it was read on Windows is taken in either order. Vendor: any vendor-defined page (0xFF00 and
// up), in either order; never a standard page.
public static class UsagePages
{
    public static int Swapped(int page) => (page & 0xFF) << 8 | page >> 8 & 0xFF;
    public static bool Is(int reported, int page) => reported == page || reported == Swapped(page);
    public static bool Vendor(int reported) => reported >= 0xFF00 || Swapped(reported) >= 0xFF00;
}

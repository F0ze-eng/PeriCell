using System;
using System.Linq;
using System.Collections.Generic;
using BrimDeck.Core;
internal static class ProfileChecks {
    static int failures, checks;
    static void Check(string what, bool ok) { ++checks; if(!ok){ Console.WriteLine("FAIL "+what); ++failures; } }
    public static int Main() {
        try { BrandFamilyTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BrandFamilyTests "+e); }
        try { BrandsControllerTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BrandsControllerTests "+e); }
        try { BrandsHeadsetTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BrandsHeadsetTests "+e); }
        try { BrandsKeyboardTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BrandsKeyboardTests "+e); }
        try { BrandsMouseTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BrandsMouseTests "+e); }
        try { BrandsZhuaudioGravaStarTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BrandsZhuaudioGravaStarTests "+e); }
        try { BudsAdvertTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BudsAdvertTests "+e); }
        try { BudsFastPairTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BudsFastPairTests "+e); }
        try { BudsHuaweiTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BudsHuaweiTests "+e); }
        try { BudsNothingTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BudsNothingTests "+e); }
        try { BudsOppoTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BudsOppoTests "+e); }
        try { BudsSamsungTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BudsSamsungTests "+e); }
        try { BudsSonyTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BudsSonyTests "+e); }
        try { BudsVivoTests.Run(Check); } catch(Exception e){ ++failures;Console.WriteLine("FAIL BudsVivoTests "+e); }
        Console.WriteLine("Profiles, USB audio and earbuds: "+checks+" checks, "+failures+" failures."); return failures==0?0:1;
    }
}

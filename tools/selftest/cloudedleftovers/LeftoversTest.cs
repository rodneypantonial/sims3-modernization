// Offline self-check of mods/ts3fixes/src/CloudedLeftoversCore.cs (docs/2016 part 3).
using System;
using Ts3Fixes;

static class LeftoversTest
{
    const int H = CloudedLeftoversCore.kWhoHousehold, O = CloudedLeftoversCore.kWhoOther, U = CloudedLeftoversCore.kWhoUnknown;
    static int sFail, sPass;
    static void Eq(object want, object got, string what) { if (Equals(want, got)) sPass++; else { sFail++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); } }

    static int Main()
    {
        // (grave, taken, ownerKnown, onOwnLot, ownerHasHousehold, activeKnown, ownerOurs, made, unknownOrigin)
        Eq(H, CloudedLeftoversCore.Who(true, false, false, false, false, false, false, false, false), "a household grave");
        Eq(H, CloudedLeftoversCore.Who(false, false, true, false, true, true, true, false, false), "owner lot is the active home or property");
        Eq(H, CloudedLeftoversCore.Who(false, true, true, true, false, true, false, true, true), "out of the household's inventory, owner = the park");
        Eq(H, CloudedLeftoversCore.Who(false, true, false, false, false, true, false, false, false), "out of the household's inventory, no owner");
        Eq(O, CloudedLeftoversCore.Who(false, false, true, false, true, true, false, false, false), "another family's");
        Eq(O, CloudedLeftoversCore.Who(false, false, true, false, false, true, false, false, false), "an empty or bought home not the household's, or another community lot");
        Eq(O, CloudedLeftoversCore.Who(false, false, true, true, false, true, false, false, false), "the lot's own, origin known");
        Eq(U, CloudedLeftoversCore.Who(false, false, true, false, true, false, false, false, false), "a family's thing, active household unknown");
        Eq(U, CloudedLeftoversCore.Who(false, false, false, false, false, true, false, false, false), "no owner lot");
        Eq(U, CloudedLeftoversCore.Who(false, false, true, true, false, true, false, true, false), "made while a household Sim was there: no proof");
        Eq(U, CloudedLeftoversCore.Who(false, false, true, true, false, true, false, false, true), "no whole record");
        Eq(O, CloudedLeftoversCore.Who(false, false, true, false, false, false, false, false, false), "no family owns the owner lot, active unknown");
        Eq("household,other,unknown", CloudedLeftoversCore.WhoName(H) + "," + CloudedLeftoversCore.WhoName(O) + "," + CloudedLeftoversCore.WhoName(U), "names");
        Console.WriteLine("cloudedleftovers: " + sPass + " pass, " + sFail + " fail");
        return sFail == 0 ? 0 : 1;
    }
}

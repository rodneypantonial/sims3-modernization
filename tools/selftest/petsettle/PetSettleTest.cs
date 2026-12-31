using System;
using System.Collections.Generic;
using Ts3Fixes;
using P = Ts3Fixes.RecloudPetCore.Pet;

static class PetSettleTest
{
    static int fails;
    static void Chk(bool ok, string name) { if (!ok) { fails++; Console.WriteLine("FAIL " + name); } }

    // a fake world: each step clears what it is for
    static string Run(P p, out string did, bool cancelWorks)
    {
        P now = p; string log = "";
        string why = RecloudPetCore.Settle(i => now, a =>
        {
            log += a;
            if (a == RecloudPetCore.kCancel && cancelWorks) now.Users = false;
            if (a == RecloudPetCore.kLand) now.Flying = false;
            if (a == RecloudPetCore.kUnflag) now.LandingZone = false;
            if (a == RecloudPetCore.kFinish) now.Mourned = true;
            if (a == RecloudPetCore.kPlace) now.Limbo = false;
        });
        did = log; return why;
    }

    static void Is(P p, string steps, string why, string name)
    {
        string did; string got = Run(p, out did, true);
        Chk(did == steps && got == why, name + ": did=" + did + " why=" + got);
    }

    static int Main()
    {
        Is(new P { Caged = true }, "", null, "caged at rest");
        Is(new P { Flying = true }, "1", null, "flying parrot");
        Is(new P { LandingZone = true }, "2", null, "landing zone");
        Is(new P { Dead = true, Caged = true }, "3", null, "dying");
        Is(new P { Dead = true, Caged = true, Mourned = true }, "", null, "death done, never twice");
        Is(new P { Limbo = true }, "4", null, "left an inventory");
        Is(new P { Loose = true }, "5", null, "loose");
        Is(new P { Loose = true, Dead = true }, "", null, "dead loose");
        Is(new P { Users = true, Caged = true }, "0", null, "other Sim");
        Is(new P { Users = true, PlayerUser = true, Flying = true }, "", "in use by a household or unknown Sim", "household user");
        Chk(!RecloudPetCore.UseHolds(true, 1, false), "other Sim at a cage goes on to the settle step");
        Chk(RecloudPetCore.UseHolds(true, 1, true), "household user keeps the lot");
        Chk(RecloudPetCore.UseHolds(false, 1, false), "other object in use keeps the lot");
        Chk(RecloudPetCore.UseHolds(true, 0, false), "in use with no user keeps the lot");
        string d; Chk(Run(new P { Users = true }, out d, false) == "still in use", "cancel not done yet keeps the lot");
        // the budget: each item takes 30 us of a 50 us step, so two a call, resumed where it left off, none twice
        long clock = 0; int next = 0; bool more; string seen = "";
        Converter<int, string> one = i => { seen += i; clock += 30; return null; };
        Chk(RecloudPetCore.Slice(5, ref next, one, () => clock, 50, out more) == null && more && seen == "01", "stops at the budget: " + seen);
        RecloudPetCore.Slice(5, ref next, one, () => clock, 50, out more);
        Chk(more && seen == "0123", "resumes: " + seen);
        RecloudPetCore.Slice(5, ref next, one, () => clock, 50, out more);
        Chk(!more && seen == "01234" && next == 5, "finishes: " + seen);
        next = 0;
        Chk(RecloudPetCore.Slice(3, ref next, one, () => clock, 0, out more) == null && more && next == 1, "at least one a call");
        next = 0;
        Chk(RecloudPetCore.Slice(3, ref next, i => "no", () => clock, 50, out more) == "no" && !more && next == 0, "a reason ends it");
        // an item that waits for a step: the walk stops there and takes it again
        next = 0; int asked = 0;
        Converter<int, string> wait = i => i == 1 && asked++ == 0 ? RecloudPetCore.kStepWait : null;
        Chk(RecloudPetCore.Slice(3, ref next, wait, () => 0, 50, out more) == null && more && next == 1, "stops to wait a step: " + next);
        Chk(RecloudPetCore.Slice(3, ref next, wait, () => 0, 50, out more) == null && !more && next == 3 && asked == 2, "takes the item again");
        Console.WriteLine(fails == 0 ? "petsettle OK" : "petsettle " + fails + " FAIL");
        return fails == 0 ? 0 : 1;
    }
}

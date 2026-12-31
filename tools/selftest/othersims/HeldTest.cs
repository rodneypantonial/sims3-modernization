// The other-Sims hold rules that need no game: HeldSimsCore and OsVisitCore.
using System;
using Ts3Fixes;

static class HeldTest
{
    static int bad;
    static void Eq(string name, object got, object want)
    {
        if (!object.Equals(got, want)) { bad++; Console.WriteLine("FAIL " + name + ": " + got + " != " + want); }
    }
    static OsVisitCore.Visit V(bool stuck, bool nudged, bool fought, bool steal)
    {
        OsVisitCore.Visit v = new OsVisitCore.Visit();
        v.Scope = OsVisitCore.kScopeOther; v.Child = OsVisitCore.kStealing;
        v.Stuck = stuck; v.Nudged = nudged; v.Fought = fought; v.StealRunning = steal;
        return v;
    }

    static int Main()
    {
        Eq("theft runs", OsVisitCore.Plan(V(false, false, false, true)), OsVisitCore.kHold);
        Eq("theft stuck: cancel", OsVisitCore.Plan(V(true, false, false, true)), OsVisitCore.kCancel);
        Eq("fight stuck: cancel", OsVisitCore.Plan(V(true, false, true, false)), OsVisitCore.kCancel);
        Eq("cancelled once", OsVisitCore.Plan(V(true, true, false, true)), OsVisitCore.kHold);
        Eq("after the cancel", OsVisitCore.Plan(V(true, true, false, false)), OsVisitCore.kSettle);
        OsVisitCore.Visit own = V(true, false, false, true); own.Scope = OsVisitCore.kScopeOwn;
        Eq("own lot: never cancelled", OsVisitCore.Plan(own), OsVisitCore.kHold);
        OsVisitCore.Visit h = V(true, false, false, false); h.Scope = OsVisitCore.kScopeUnknown;
        Eq("unknown household: hold", OsVisitCore.Plan(h), OsVisitCore.kHold);
        h.Homeless = true;
        Eq("no household, stuck, no goods: exit", OsVisitCore.Plan(h), OsVisitCore.kExitEmpty);
        h.Goods = 1;
        Eq("no household, goods: hold", OsVisitCore.Plan(h), OsVisitCore.kHold);
        h.Goods = 0; h.Stuck = false;
        Eq("no household, not stuck", OsVisitCore.Plan(h), OsVisitCore.kLive);
        h.Stuck = true; h.Repo = true;
        Eq("no household, repo man: hold", OsVisitCore.Plan(h), OsVisitCore.kHold);
        Eq("burglar still burgling", OsVisitCore.PoliceForBurglar(true, true), true);
        Eq("burglar gone", OsVisitCore.PoliceForBurglar(false, false), false);
        Eq("no longer a burglar", OsVisitCore.PoliceForBurglar(true, false), false);
        Eq("teen call with a burglar: the teen plan ends it", HeldSimsCore.Police(true, null, true, "RoundUpTeens", 0, 120), null);
        Eq("teen call with a burglar: the teen plan holds", HeldSimsCore.Police(true, "household teen", true, "RoundUpTeens", 0, 120), "household teen");
        Eq("no teen, burglar", HeldSimsCore.Police(false, null, true, "WaitForBurglar", 0, 120), "burglar");
        Eq("no teen, no burglar", HeldSimsCore.Police(false, null, false, "WaitForBurglar", 0, 120), null);
        Eq("leaving", HeldSimsCore.Police(false, null, false, "Leave", 119, 120), "leaving by itself");
        Eq("leaving past the limit", HeldSimsCore.Police(false, null, false, "Leave", 120, 120), null);
        Eq("leaving past the limit, household teen", HeldSimsCore.Police(true, "household teen", false, "Leave", 120, 120), "household teen");
        // role hours: a Sim who leaves the lot and comes back starts again
        var stays = new System.Collections.Generic.Dictionary<OtherSimsRoleHoursCore.Key, OtherSimsRoleHoursCore.Stay>();
        ulong at = 5;
        OtherSimsRoleHoursCore.Where where = delegate(object who, ulong lot) { return at == lot ? OtherSimsRoleHoursCore.kOnLot : OtherSimsRoleHoursCore.kOffLot; };
        OtherSimsRoleHoursCore.Holds holds = delegate { return false; };
        Eq("first ask", OtherSimsRoleHoursCore.MinutesHere(stays, 1, "s", 5, 10), 0.0);
        OtherSimsRoleHoursCore.DropLeft(stays, where, holds, 1, 1, 2);
        Eq("still there", OtherSimsRoleHoursCore.MinutesHere(stays, 1, "s", 5, 30), 20.0);
        at = 0; OtherSimsRoleHoursCore.DropLeft(stays, where, holds, 1, 1, 2); at = 5;
        Eq("left and back", OtherSimsRoleHoursCore.MinutesHere(stays, 1, "s", 5, 200), 0.0);
        Eq("another lot", OtherSimsRoleHoursCore.MinutesHere(stays, 1, "s", 6, 300), 0.0);
        return bad == 0 ? 0 : 1;
    }
}

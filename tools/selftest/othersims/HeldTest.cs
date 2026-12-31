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
        Eq("teen call with a burglar: the teen plan ends it", HeldSimsCore.Police(true, null, true, "RoundUpTeens"), null);
        Eq("teen call with a burglar: the teen plan holds", HeldSimsCore.Police(true, "household teen", true, "RoundUpTeens"), "household teen");
        Eq("no teen, burglar", HeldSimsCore.Police(false, null, true, "WaitForBurglar"), "burglar");
        Eq("no teen, no burglar", HeldSimsCore.Police(false, null, false, "WaitForBurglar"), null);
        return bad == 0 ? 0 : 1;
    }
}

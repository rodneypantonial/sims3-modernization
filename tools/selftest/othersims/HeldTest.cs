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
        return bad == 0 ? 0 : 1;
    }
}

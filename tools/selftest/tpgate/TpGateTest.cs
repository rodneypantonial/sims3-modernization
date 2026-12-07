using System;
using Ts3Fixes;

// Offline check of the clouded teleport gate rules (mods/ts3fixes/src/CloudedTeleportGateCore.cs, docs/370 §136).
static class TpGateTest
{
    static int fails;
    static void Eq(object want, object got, string what) { if (!Equals(want, got)) { fails++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); } }

    static int Main()
    {
        // four states, mid-drop first, then Loading, then Clouded
        Eq(TpGateCore.kLoaded, TpGateCore.State(false, false, false), "loaded");
        Eq(TpGateCore.kClouded, TpGateCore.State(false, false, true), "clouded");
        Eq(TpGateCore.kLoading, TpGateCore.State(false, true, true), "loading wins over listed clouded");
        Eq(TpGateCore.kUnloading, TpGateCore.State(true, false, true), "unloading wins");
        // holds: Loading and Unloading only
        Eq(true, TpGateCore.Holds(TpGateCore.kLoading), "loading holds");
        Eq(true, TpGateCore.Holds(TpGateCore.kUnloading), "unloading holds");
        Eq(false, TpGateCore.Holds(TpGateCore.kClouded), "clouded never holds");
        Eq(false, TpGateCore.Holds(TpGateCore.kLoaded), "loaded never holds");
        Eq(false, TpGateCore.Ceiling(59999), "ceiling not yet");
        Eq(true, TpGateCore.Ceiling(60000), "ceiling");
        // placement after any hold
        Eq(TpGateCore.kPlace, TpGateCore.Placement(TpGateCore.kLoaded, false), "loaded places");
        Eq(TpGateCore.kPlace, TpGateCore.Placement(TpGateCore.kLoaded, true), "loaded places (far on)");
        Eq(TpGateCore.kRefuse, TpGateCore.Placement(TpGateCore.kClouded, false), "clouded, far off: refuse");
        Eq(TpGateCore.kFarFirst, TpGateCore.Placement(TpGateCore.kClouded, true), "clouded, far on: far first");
        Eq(TpGateCore.kRefuse, TpGateCore.Placement(TpGateCore.kGiveUp, true), "give-up refuses");
        Eq(TpGateCore.kRefuse, TpGateCore.Placement(TpGateCore.kLoading, false), "still loading (no wait context) refuses");
        Eq(TpGateCore.kRefuse, TpGateCore.Placement(TpGateCore.kUnloading, true), "still unloading refuses (never far mid-drop)");
        // trip-start far arm
        Eq(true, TpGateCore.TripTake(true, true, true, false, TpGateCore.kClouded), "unseen npc to clouded: far");
        Eq(false, TpGateCore.TripTake(false, true, true, false, TpGateCore.kClouded), "far off");
        Eq(false, TpGateCore.TripTake(true, false, true, false, TpGateCore.kClouded), "household / unknown never");
        Eq(false, TpGateCore.TripTake(true, true, false, false, TpGateCore.kClouded), "seen never faded");
        Eq(false, TpGateCore.TripTake(true, true, true, true, TpGateCore.kClouded), "same lot");
        Eq(false, TpGateCore.TripTake(true, true, true, false, TpGateCore.kLoading), "loading: sliced rules");
        Eq(false, TpGateCore.TripTake(true, true, true, false, TpGateCore.kLoaded), "loaded: vanilla");
        Eq(1f, TpGateCore.TravelMin(10f), "travel floor");
        Eq(5f, TpGateCore.TravelMin(300f), "travel 300 m");
        Eq(120f, TpGateCore.TravelMin(100000f), "travel cap");
        if (fails == 0) Console.WriteLine("tpgate rules ok");
        return fails == 0 ? 0 : 1;
    }
}

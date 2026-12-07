using System;
using System.Collections.Generic;
using Ts3Fixes;

// Offline check of the preload ring rules (mods/ts3fixes/src/CloudedPreloadCore.cs, docs/384 §4 P4).
static class PreloadTest
{
    static int fails;
    static void Eq(object want, object got, string what) { if (!Equals(want, got)) { fails++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); } }

    static int Main()
    {
        const float F = 250f, X = float.MaxValue;
        const int N = PreloadCore.kNone, R = PreloadCore.kRequested, L = PreloadCore.kLoaded;
        const int S = PreloadCore.kStay, J = PreloadCore.kJoin, C = PreloadCore.kCancel, V = PreloadCore.kLeave;
        Eq(310f, PreloadCore.InM(F, false), "in radius = must radius + 60");
        Eq(330f, PreloadCore.InM(F, true), "camera in radius + 20");
        Eq(370f, PreloadCore.OutM(F), "out radius = must radius + 120");
        // join
        Eq(J, PreloadCore.Verdict(N, 300f, X, F, 0, false), "household anchor inside the ring: join");
        Eq(S, PreloadCore.Verdict(N, 320f, X, F, 0, false), "household anchor outside the ring: no join");
        Eq(J, PreloadCore.Verdict(N, X, 320f, F, 0, false), "camera inside its wider ring: join");
        Eq(S, PreloadCore.Verdict(N, 300f, X, F, 0, true), "memory tight: no new join");
        // hysteresis: between in and out nothing changes
        Eq(S, PreloadCore.Verdict(R, 350f, X, F, 0, false), "requested, between in and out: stays");
        Eq(C, PreloadCore.Verdict(R, 380f, X, F, 0, false), "requested, beyond out: cancel (turned away)");
        Eq(S, PreloadCore.Verdict(R, 300f, X, F, 0, true), "requested + memory tight: finishes");
        Eq(S, PreloadCore.Verdict(L, 380f, X, F, 30, false), "loaded, beyond out, inside dwell: held");
        Eq(V, PreloadCore.Verdict(L, 380f, X, F, 121, false), "loaded, beyond out, dwell over: leaves");
        Eq(S, PreloadCore.Verdict(L, 360f, X, F, 500, false), "loaded, inside out: held past the dwell");
        Eq(S, PreloadCore.Verdict(L, X, 360f, F, 500, false), "loaded, camera inside out: held");
        // ETA
        Eq(0.0, PreloadCore.EtaS(200f, F, 0), "inside the must radius: eta 0");
        Eq(25.0, PreloadCore.EtaS(300f, F, 0), "50 m to the must radius at 2 m/s");
        Eq(35.0, PreloadCore.EtaS(300f, F, 10), "route end adds the Sim's own travel");
        // cap, ETA order
        List<int> a = PreloadCore.Admit(new List<double> { 9, 3, 5, 1 }, 1, 3);
        Eq("3,1", string.Join(",", a.ConvertAll(i => i.ToString()).ToArray()), "cap 3 with 1 member: the 2 earliest ETAs");
        Eq(0, PreloadCore.Admit(new List<double> { 1 }, 30, 30).Count, "cap full: none");
        Eq(0, PreloadCore.Admit(new List<double> { 1 }, 40, 30).Count, "over the cap: none, never negative");
        Eq(0, PreloadCore.Admit(new List<double> { 1 }, 0, 0).Count, "Level=off: none");
        Eq("0,1", string.Join(",", PreloadCore.Admit(new List<double> { 2, 2 }, 0, 5).ConvertAll(i => i.ToString()).ToArray()), "equal ETAs keep scan order");
        // native cap bits
        Eq(30, PreloadCore.CapFromBits(0), "no native answer: 30");
        Eq(15, PreloadCore.CapFromBits(0x100 | 15), "aggressive 15");
        Eq(0, PreloadCore.CapFromBits(0x100), "Level=off: 0");
        if (fails == 0) Console.WriteLine("cloudedpreload rules ok");
        return fails == 0 ? 0 : 1;
    }
}

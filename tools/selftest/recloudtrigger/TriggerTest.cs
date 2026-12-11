using System;
using System.Collections.Generic;
using Ts3Fixes;

// Offline check of the in-play re-cloud trigger rules (mods/ts3fixes/src/RecloudTriggerCore.cs, docs/416).
static class TriggerTest
{
    static int fails;
    static void Eq(object want, object got, string what) { if (!Equals(want, got)) { fails++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); } }

    static int Main()
    {
        const float F = 250f, X = float.MaxValue;
        const int K = RecloudTriggerCore.kSkip, B = RecloudTriggerCore.kBusy, W = RecloudTriggerCore.kWait, R = RecloudTriggerCore.kReady;
        double q = RecloudTriggerCore.kHarnessQuietS;
        // world gate
        Eq(true, RecloudTriggerCore.Runs(true, true, false, false, false, false, true, q), "all clear: runs");
        Eq(false, RecloudTriggerCore.Runs(false, true, false, false, false, false, true, q), "switch off");
        Eq(false, RecloudTriggerCore.Runs(true, false, false, false, false, false, true, q), "not live");
        Eq(false, RecloudTriggerCore.Runs(true, true, true, false, false, false, true, q), "paused");
        Eq(false, RecloudTriggerCore.Runs(true, true, false, true, false, false, true, q), "saving");
        Eq(false, RecloudTriggerCore.Runs(true, true, false, false, true, false, true, q), "job busy");
        Eq(false, RecloudTriggerCore.Runs(true, true, false, false, false, true, true, q), "damaged");
        Eq(false, RecloudTriggerCore.Runs(true, true, false, false, false, false, false, q), "unknown household scope");
        Eq(false, RecloudTriggerCore.Runs(true, true, false, false, false, false, true, q - 1), "harness op within the quiet time");
        // distance: ring release 370 m for anchors, 390 m for camera target and eye
        Eq(true, RecloudTriggerCore.Far(370f, 390f, 390f, F), "exactly at the release radii: far");
        Eq(false, RecloudTriggerCore.Far(369.9f, X, X, F), "anchor inside the release radius");
        Eq(false, RecloudTriggerCore.Far(X, 389.9f, X, F), "camera target inside");
        Eq(false, RecloudTriggerCore.Far(X, X, 389.9f, F), "camera eye inside");
        Eq(true, RecloudTriggerCore.Far(X, X, X, F), "nothing near");
        // verdicts
        double I = RecloudTriggerCore.kIdleS, T = RecloudTriggerCore.kIdleTightS;
        Eq(120.0, I, "idle = preload dwell");
        Eq(30.0, T, "tight idle 30 s");
        Eq(R, RecloudTriggerCore.Verdict(false, false, false, false, false, true, I, false, 0), "idle far unseen: ready");
        Eq(K, RecloudTriggerCore.Verdict(true, false, false, false, false, true, I, false, 0), "exempt (household / selected / unknown): skip");
        Eq(K, RecloudTriggerCore.Verdict(false, true, false, false, false, true, I, false, 0), "NPC home: skip");
        Eq(K, RecloudTriggerCore.Verdict(false, false, true, false, false, true, I, false, 0), "already clouded: skip");
        Eq(B, RecloudTriggerCore.Verdict(false, false, false, true, false, true, I, false, 0), "held by ring / check: busy");
        Eq(B, RecloudTriggerCore.Verdict(false, false, false, false, true, true, I, false, 0), "seen: busy");
        Eq(B, RecloudTriggerCore.Verdict(false, false, false, false, false, false, I, false, 0), "near: busy");
        Eq(W, RecloudTriggerCore.Verdict(false, false, false, false, false, true, I - 1, false, 0), "not idle long enough: wait");
        Eq(W, RecloudTriggerCore.Verdict(false, false, false, false, false, true, I, false, 1), "cooldown: wait");
        Eq(W, RecloudTriggerCore.Verdict(false, false, false, false, false, true, T - 1, true, 0), "tight, under the tight idle: wait");
        Eq(R, RecloudTriggerCore.Verdict(false, false, false, false, false, true, T, true, 0), "tight idle 30 s: ready");
        Eq(W, RecloudTriggerCore.Verdict(false, false, false, false, false, true, T, false, 0), "loose, 30 s idle: wait");
        Eq(K, RecloudTriggerCore.Verdict(true, false, false, true, true, false, 0, true, 9), "exempt wins over everything");
        // cooldown after the job
        Eq(600.0, RecloudTriggerCore.CooldownS(1), "refused: 10 min");
        Eq(30.0, RecloudTriggerCore.CooldownS(2), "retry: 3 scans");
        // pick: the farthest ready lot, ties to the first
        Eq(-1, RecloudTriggerCore.Pick(new int[] { W, B, K }, new float[] { 900f, 800f, 700f }), "no ready lot");
        Eq(2, RecloudTriggerCore.Pick(new int[] { R, W, R }, new float[] { 400f, 999f, 500f }), "farthest ready");
        Eq(0, RecloudTriggerCore.Pick(new int[] { R, R }, new float[] { 500f, 500f }), "tie: first");
        Eq(1, RecloudTriggerCore.Pick(new int[] { W, R }, new float[] { 900f, 400f }), "a waiting farther lot is not picked");
        Eq("ready", RecloudTriggerCore.Name(R), "name");
        if (fails == 0) Console.WriteLine("recloudtrigger rules ok");
        return fails == 0 ? 0 : 1;
    }
}

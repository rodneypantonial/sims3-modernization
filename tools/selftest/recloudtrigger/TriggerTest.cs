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
        // rank: ready lots only, farthest first, ties by index
        Eq("", string.Join(",", RecloudTriggerCore.Rank(new int[] { W, B, K }, new float[] { 900f, 800f, 700f }).ConvertAll(i => i.ToString()).ToArray()), "no ready lot");
        Eq("2,0", string.Join(",", RecloudTriggerCore.Rank(new int[] { R, W, R }, new float[] { 400f, 999f, 500f }).ConvertAll(i => i.ToString()).ToArray()), "farthest ready first, waiting lot left out");
        Eq("0,1,2", string.Join(",", RecloudTriggerCore.Rank(new int[] { R, R, R }, new float[] { 500f, 500f, 500f }).ConvertAll(i => i.ToString()).ToArray()), "ties: index order");
        Eq("1,0,2", string.Join(",", RecloudTriggerCore.Rank(new int[] { R, R, R }, new float[] { 500f, 600f, 500f }).ConvertAll(i => i.ToString()).ToArray()), "tie after a farther lot");
        // tight-early: only a tight, unforced start under the loose idle
        Eq(true, RecloudTriggerCore.TightEarly(true, false, I - 1), "tight, 119 s: early");
        Eq(false, RecloudTriggerCore.TightEarly(true, false, I), "tight, 120 s: not early");
        Eq(false, RecloudTriggerCore.TightEarly(false, false, T), "loose: never early");
        Eq(false, RecloudTriggerCore.TightEarly(true, true, 0), "forced: not early");
        // generation stamp: order-sensitive word mix, every byte counts
        long m0 = RecloudTriggerCore.Mix(0, 5);
        Eq(true, m0 == RecloudTriggerCore.Mix(0, 5), "mix is a function");
        Eq(false, m0 == RecloudTriggerCore.Mix(0, 6), "mix: value low byte");
        Eq(false, RecloudTriggerCore.Mix(0, 1L << 56) == RecloudTriggerCore.Mix(0, 0), "mix: value high byte");
        Eq(false, RecloudTriggerCore.Mix(1, 5) == m0, "mix: seed counts");
        Eq(false, RecloudTriggerCore.Mix(RecloudTriggerCore.Mix(0, 1), 2) == RecloudTriggerCore.Mix(RecloudTriggerCore.Mix(0, 2), 1), "mix: order counts");
        Eq(false, RecloudTriggerCore.Mix(0, 0x0102) == RecloudTriggerCore.Mix(0, 0x0201), "mix: byte order within a word counts");
        // stamp bands (refusal inputs, not positions): anchors flip at 350 m, camera target / eye at 370 m (release radii - 20 m)
        Eq(20f, RecloudTriggerCore.kStampMarginM, "stamp margin 20 m");
        Eq(true, RecloudTriggerCore.Near(349.9f, F), "anchor 349.9 m: near");
        Eq(false, RecloudTriggerCore.Near(350f, F), "anchor 350 m: band edge, far");
        Eq(RecloudTriggerCore.Near(360f, F), RecloudTriggerCore.Near(1000f, F), "walking about between 360 m and 1 km: no flip");
        Eq(true, RecloudTriggerCore.CamNear(369.9f, X, F), "camera target 369.9 m: near");
        Eq(true, RecloudTriggerCore.CamNear(X, 369.9f, F), "camera eye 369.9 m: near");
        Eq(false, RecloudTriggerCore.CamNear(370f, 370f, F), "camera band edge: far");
        long w = RecloudTriggerCore.SimWord(7, false, RecloudTriggerCore.kEndFar, false, false, false);
        Eq(true, w == RecloudTriggerCore.SimWord(7, false, RecloudTriggerCore.kEndFar, false, false, false), "sim word is a function");
        Eq(false, w == RecloudTriggerCore.SimWord(8, false, RecloudTriggerCore.kEndFar, false, false, false), "sim word: Sim id");
        Eq(false, w == RecloudTriggerCore.SimWord(7, true, RecloudTriggerCore.kEndFar, false, false, false), "sim word: distance band");
        Eq(false, w == RecloudTriggerCore.SimWord(7, false, RecloudTriggerCore.kEndNear, false, false, false), "sim word: route end band");
        Eq(false, w == RecloudTriggerCore.SimWord(7, false, RecloudTriggerCore.kEndNone, false, false, false), "sim word: route ended");
        Eq(false, w == RecloudTriggerCore.SimWord(7, false, RecloudTriggerCore.kEndUnknown, false, false, false), "sim word: route end unreadable");
        Eq(false, w == RecloudTriggerCore.SimWord(7, false, RecloudTriggerCore.kEndFar, true, false, false), "sim word: on the lot");
        Eq(false, w == RecloudTriggerCore.SimWord(7, false, RecloudTriggerCore.kEndFar, false, true, false), "sim word: queued target on the lot");
        Eq(false, w == RecloudTriggerCore.SimWord(7, false, RecloudTriggerCore.kEndFar, false, false, true), "sim word: posture container on the lot");
        Eq(false, RecloudTriggerCore.SimWord(7, true, 0, false, false, false) == RecloudTriggerCore.SimWord(7, false, 0, true, false, false), "sim word: flags distinct");
        Eq(false, RecloudTriggerCore.SimWord(7, false, 0, false, true, false) == RecloudTriggerCore.SimWord(7, false, 0, false, false, true), "sim word: target vs posture distinct");
        Eq("ready", RecloudTriggerCore.Name(R), "name");
        if (fails == 0) Console.WriteLine("recloudtrigger rules ok");
        return fails == 0 ? 0 : 1;
    }
}

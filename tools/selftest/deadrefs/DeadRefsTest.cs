using System;
using System.Collections.Generic;
using Ts3Fixes;

// Offline self-check of DeadRefsCore (issue #91): random holders with random gone entries; after a drop no gone entry
// is left, every live entry is kept in order, counts match, and arrays come back null when nothing was gone.
static class DeadRefsTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; if (sFails < 20) Console.WriteLine("FAIL " + what); } }

    static void Main()
    {
        Random rnd = new Random(91);
        for (int round = 0; round < 3000; round++)
        {
            int n = rnd.Next(0, 40);
            HashSet<int> gone = new HashSet<int>();
            List<int> list = new List<int>();
            int[] arr = new int[n];
            Dictionary<int, string> dict = new Dictionary<int, string>();
            for (int i = 0; i < n; i++)
            {
                list.Add(i); arr[i] = i; dict[i] = "v" + i;
                if (rnd.Next(4) == 0) gone.Add(i);
            }
            Predicate<int> isGone = delegate(int v) { return gone.Contains(v); };

            int dl = DeadRefsCore.DropAll(list, isGone);
            Check(dl == gone.Count && list.Count == n - gone.Count, "list count " + round);
            for (int i = 1; i < list.Count; i++) Check(list[i - 1] < list[i], "list order kept " + round);
            foreach (int v in list) Check(!gone.Contains(v), "list has no gone entry " + round);

            int removed;
            int[] copy = DeadRefsCore.Without(arr, isGone, out removed);
            Check(removed == gone.Count, "array count " + round);
            if (gone.Count == 0) Check(copy == null, "nothing gone = null " + round);
            else
            {
                Check(copy != null && copy.Length == n - gone.Count, "array length " + round);
                foreach (int v in copy) Check(!gone.Contains(v), "array has no gone entry " + round);
                Check(arr.Length == n, "old array untouched " + round);
            }

            int dk = DeadRefsCore.DropKeys(dict, isGone);
            Check(dk == gone.Count && dict.Count == n - gone.Count, "dict count " + round);
            foreach (int k in dict.Keys) Check(!gone.Contains(k), "dict has no gone key " + round);
        }
        Check(DeadRefsCore.DropAll<int>(null, delegate { return true; }) == 0, "null list");
        int r0;
        Check(DeadRefsCore.Without<int>(null, delegate { return true; }, out r0) == null && r0 == 0, "null array");
        Check(DeadRefsCore.DropKeys<int, int>(null, delegate { return true; }) == 0, "null dict");
        Check(!DeadRefsCore.LooksLikeLoad(15, 15), "small holder never refused");
        Check(DeadRefsCore.LooksLikeLoad(60, 100), "most gone = load signature");
        Check(!DeadRefsCore.LooksLikeLoad(50, 100), "half gone is still acted on");
        Check(!DeadRefsCore.LooksLikeLoad(7, 103), "real leftovers acted on");
        // conversation-gone-check per-sample verdicts (expectLeft, on, gone, members, removedHere, hostLeft)
        Check(DeadRefsCore.ConvSampleVerdict(true, false, 1, 2, 0, false) == "pass", "left: gone member kept");
        Check(DeadRefsCore.ConvSampleVerdict(true, false, 1, 2, 0, true) == "pass", "left: kept, host threw out (#166)");
        Check(DeadRefsCore.ConvSampleVerdict(true, false, 0, 0, 0, true) == "na", "left: host left before the check = n/a");
        Check(DeadRefsCore.ConvSampleVerdict(true, false, 0, 1, 0, false) == "fail", "left: removed with the host still there");
        Check(DeadRefsCore.ConvSampleVerdict(true, true, 1, 2, 0, false) == "fail", "left: switches on is not the off arm");
        Check(DeadRefsCore.ConvSampleVerdict(false, true, 0, 1, 1, false) == "pass", "cleaned: host still listed");
        Check(DeadRefsCore.ConvSampleVerdict(false, true, 0, 0, 1, true) == "pass", "cleaned: phase removed it, host left afterwards");
        Check(DeadRefsCore.ConvSampleVerdict(false, true, 0, 0, 0, true) == "na", "cleaned: EA's exit ran before the phase = n/a");
        Check(DeadRefsCore.ConvSampleVerdict(false, true, 0, 0, 0, false) == "fail", "cleaned: emptied, host still in it, no phase");
        Check(DeadRefsCore.ConvSampleVerdict(false, true, 1, 2, 0, false) == "fail", "cleaned: dead member never removed fails");
        Check(DeadRefsCore.ConvSampleVerdict(false, true, 1, 1, 1, false) == "fail", "cleaned: gone member still listed after a removal");
        Check(DeadRefsCore.ConvSampleVerdict(false, true, 1, 2, 0, true) == "na", "cleaned: host left with the gone member = n/a");
        Check(DeadRefsCore.ConvSampleVerdict(false, false, 0, 1, 1, false) == "fail", "cleaned: switches off fails");
        Check(DeadRefsCore.ConvSampleVerdict(false, true, 0, 2, 1, false) == "fail", "cleaned: two live members is not this seed");
        Check(DeadRefsCore.ConvSeedCleanGate(true, null) == null, "seed clean: runs with the sweep on and a safe state");
        Check(DeadRefsCore.ConvSeedCleanGate(false, null) == "deadrefsweep off", "seed clean: never with the sweep off");
        Check(DeadRefsCore.ConvSeedCleanGate(true, "saving") == "saving", "seed clean: the pass's unsafe state refuses it too");
        Check(DeadRefsCore.ConvSeedCleanGate(false, "saving") == "deadrefsweep off", "seed clean: switch first");
        Check(DeadRefsCore.ConvArmVerdict(5, 0, 0) == "pass", "arm: all pass");
        Check(DeadRefsCore.ConvArmVerdict(3, 0, 2) == "pass", "arm: 3 conclusive + 2 n/a");
        Check(DeadRefsCore.ConvArmVerdict(2, 0, 3) == "inconclusive", "arm: 2 conclusive");
        Check(DeadRefsCore.ConvArmVerdict(4, 1, 0) == "fail", "arm: one fail fails the arm");
        HolderIndexChecks();
        Console.WriteLine(sFails == 0 ? "deadrefs selftest: PASS" : "deadrefs selftest: FAIL " + sFails);
        Environment.Exit(sFails == 0 ? 0 : 1);
    }

    // docs/336 deadrefdelta, the DeadRefs.cs protocol on a model world: holders added by hooked writers (SetStealActors,
    // SetRewardGiver, GetNewRelationship, AddObjectListeners), by import (ObjectOwnerComponent.ImportContent hook) or by a
    // load from a save (no hook: the first pass seeds), holders removed without a hook (RemoveComponent, unsubscribe),
    // Sims destroyed (held objects get a gone entry), switch toggles, and a mod writer that bypasses every hook.
    // Each pass must remove exactly what the full walk removes; only bypass holders may be missed, and verify finds them.
    class MObj { public bool held, gone, destroyed; }
    static List<MObj> sW;
    static HolderIndex<MObj> sIdx;
    static bool sOn;

    static void MNote(MObj o) { if (!sOn) { sIdx.Seeded = false; return; } sIdx.Add(o); } // DrIdxNote

    // one sweep object pass; returns the objects whose holders were cleaned, counts verify misses
    static List<MObj> MPass(bool byEvent, bool verify, ref int misses)
    {
        List<MObj> got = new List<MObj>();
        if (!sOn) sIdx.Seeded = false;
        bool delta = DeadRefsCore.UseIndex(sOn, sIdx.Seeded, byEvent);
        bool seed = sOn && !delta;
        if (seed) sIdx.BeginSeed();
        foreach (MObj o in sW)
        {
            if (o.destroyed) continue;
            bool inIdx = sIdx.Contains(o);
            if (delta && !inIdx)
            {
                if (!verify || !o.gone) continue;
                misses++; sIdx.Add(o);
            }
            if (o.gone) { got.Add(o); o.gone = false; }
            if (seed && o.held) sIdx.Add(o);
            if (delta && inIdx && !o.held) sIdx.Remove(o);
        }
        if (seed) sIdx.Seeded = true;
        return got;
    }

    static void HolderIndexChecks()
    {
        Check(!DeadRefsCore.UseIndex(false, true, true), "index: switch off walks");
        Check(!DeadRefsCore.UseIndex(true, false, true), "index: unseeded walks");
        Check(!DeadRefsCore.UseIndex(true, true, false), "index: 24 h floor walks");
        Check(DeadRefsCore.UseIndex(true, true, true), "index: event pass on a seeded index");
        HolderIndex<MObj> h = new HolderIndex<MObj>();
        MObj a = new MObj();
        Check(h.Add(a) && !h.Add(a) && h.Count == 1 && h.Contains(a) && !h.Contains(null) && !h.Add(null), "index: add once");
        h.Seeded = true; h.BeginSeed();
        Check(h.Count == 0 && !h.Seeded, "index: seed clears and unseeds");
        Check(!h.Remove(a) && !h.Remove(null), "index: remove absent");

        Random rnd = new Random(336);
        int deltaPasses = 0, bypassRounds = 0;
        for (int round = 0; round < 400; round++)
        {
            bool bypassAllowed = round % 4 == 3;
            sW = new List<MObj>(); sIdx = new HolderIndex<MObj>(); sOn = true;
            // save-load: objects come back held from the save without a hook; the load resets the index (StartDeadRefSweep)
            for (int i = 0; i < 60; i++) { MObj o = new MObj(); o.held = rnd.Next(5) == 0; sW.Add(o); }
            sIdx.BeginSeed();
            bool bypassed = false; int misses = 0;
            for (int step = 0; step < 80; step++)
            {
                int op = rnd.Next(10);
                MObj o = sW[rnd.Next(sW.Count)];
                if (op == 0) { o.held = true; MNote(o); }                                     // hooked writer
                else if (op == 1) { MObj n = new MObj(); n.held = true; sW.Add(n); MNote(n); }  // import of a new object
                else if (op == 2) { o.held = false; o.gone = false; }                          // RemoveComponent / unsubscribe
                else if (op == 3) { foreach (MObj x in sW) if (x.held && rnd.Next(3) == 0) x.gone = true; } // a Sim destroyed
                else if (op == 4) o.destroyed = true;
                else if (op == 5 && rnd.Next(4) == 0) sOn = !sOn;                              // switch toggled
                else if (op == 6 && bypassAllowed && rnd.Next(3) == 0) { o.held = true; o.gone = true; bypassed = true; } // mod writer, no hook
                else if (op == 7 && rnd.Next(6) == 0) { sIdx.BeginSeed(); }                    // world reload (save-load)
                else
                {
                    bool byEvent = rnd.Next(5) != 0;
                    List<MObj> expect = new List<MObj>();
                    foreach (MObj x in sW) if (!x.destroyed && x.gone) expect.Add(x);
                    bool delta = DeadRefsCore.UseIndex(sOn, sIdx.Seeded, byEvent);
                    if (delta) deltaPasses++;
                    int m0 = misses;
                    List<MObj> got = MPass(byEvent, true, ref misses);
                    Check(got.Count == expect.Count, "delta pass removes what the full walk removes, round " + round);
                    foreach (MObj x in expect) Check(got.Contains(x), "delta: no missed holder, round " + round);
                    if (!bypassAllowed) Check(misses == m0, "delta: verify finds no miss without a bypass writer, round " + round);
                }
            }
            if (bypassed) bypassRounds++;
        }
        Check(deltaPasses > 500, "index: delta passes exercised (" + deltaPasses + ")");
        Check(bypassRounds > 10, "index: bypass rounds exercised (" + bypassRounds + ")");
        // without verify a bypass holder is missed until the next full walk (24 h floor): the documented limit
        sW = new List<MObj>(); sIdx = new HolderIndex<MObj>(); sOn = true;
        MObj p = new MObj(), q = new MObj(); p.held = true; sW.Add(p); sW.Add(q);
        int mm = 0;
        MPass(true, false, ref mm);
        Check(sIdx.Seeded && sIdx.Count == 1, "index: first pass seeds");
        q.held = true; q.gone = true; p.gone = true;
        List<MObj> g1 = MPass(true, false, ref mm);
        Check(g1.Count == 1 && g1[0] == p && q.gone, "index: bypass holder missed by a delta pass without verify");
        List<MObj> g2 = MPass(false, false, ref mm);
        Check(g2.Count == 1 && g2[0] == q && sIdx.Contains(q), "index: the 24 h full walk catches and indexes it");
        p.held = false;
        MPass(true, false, ref mm);
        Check(!sIdx.Contains(p), "index: an object holding nothing is pruned");
        sOn = false; MNote(q);
        Check(!sIdx.Seeded, "index: a hook call with the switch off unseeds");
    }
}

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
        DeltaIndexChecks();
        Console.WriteLine(sFails == 0 ? "deadrefs selftest: PASS" : "deadrefs selftest: FAIL " + sFails);
        Environment.Exit(sFails == 0 ? 0 : 1);
    }


    // docs/336 deadrefdelta + deadrefslimuse, the DeadRefsDelta.cs protocol on a model world. Holders: owner / thief Sim
    // (relinked to the description's live Sim when one exists, else dropped), relationship handlers per description (gone
    // when disposed or decayed), cooking handlers (go stale without a hook), use lists (gone Sim entries). Writers: hooked
    // (SetStealActors / SetRewardGiver / import, GetNewRelationship, AddObjectListeners, AddToUseList...), events (Sim
    // destroyed, description disposed), the decay hook, unhooked (a process letting go; bypass use and owner writers),
    // object destruction, load (reset; objects come back from the save with gone entries), switch toggles. After every pass
    // no live object may hold a gone entry (= what the full walk leaves) unless a bypass writer wrote since the last full
    // walk; verify finds exactly those. Leak: after each delta pass no index entry names a dead object, the size stays
    // under the cap, a load leaves it empty.
    class MObj { public ulong id, owner, thief; public List<ulong> rels = new List<ulong>(), decayed = new List<ulong>(); public bool cook, cookStale, dead; public List<ulong> use = new List<ulong>(); }
    static Dictionary<ulong, MObj> sObj;
    static Dictionary<ulong, ulong> sSimDesc;           // Sim id -> desc
    static Dictionary<ulong, bool> sSimDead, sDescDead;
    static Dictionary<ulong, ulong> sLiveSim;           // desc -> live Sim id (0 none)
    static DeltaIndex sX;
    static bool sDeltaOn, sSlimOn;
    static ulong sNextId;
    static int sMiss, sUseMiss;

    static bool MSimGone(ulong s) { return s != 0 && sSimDead[s]; }
    static bool MRelGone(MObj o, int i) { return sDescDead[o.rels[i]] || o.decayed.Contains(o.rels[i]); }
    static int MHolderGone(MObj o)
    {
        int n = (MSimGone(o.owner) ? 1 : 0) + (MSimGone(o.thief) ? 1 : 0) + (o.cook && o.cookStale ? 1 : 0);
        for (int i = 0; i < o.rels.Count; i++) if (MRelGone(o, i)) n++;
        return n;
    }
    static int MUseGone(MObj o) { int n = 0; foreach (ulong s in o.use) if (sSimDead[s]) n++; return n; }
    static ulong MLive(ulong sim) { ulong d = sSimDesc[sim]; ulong l; return !sDescDead[d] && sLiveSim.TryGetValue(d, out l) ? l : 0; }

    // OwnerBody / HandlerBody / CookingBody / UseListBody on the model
    static void MCleanHolders(MObj o)
    {
        bool og = MSimGone(o.owner), tg = MSimGone(o.thief);
        ulong lo = og ? MLive(o.owner) : 0, lt = tg ? MLive(o.thief) : 0;
        if (og && lo == 0 && o.thief == 0) o.owner = 0;
        else { if (og && lo != 0) o.owner = lo; if (tg && lt != 0) o.thief = lt; }
        for (int i = o.rels.Count - 1; i >= 0; i--) if (MRelGone(o, i)) { o.decayed.Remove(o.rels[i]); o.rels.RemoveAt(i); }
        if (o.cook && o.cookStale) o.cook = o.cookStale = false;
    }
    static void MCleanUse(MObj o) { o.use.RemoveAll(delegate(ulong s) { return sSimDead[s]; }); }

    // DrIdxNoteHolders
    static void MNoteOwner(ulong s, ulong id) { if (s == 0) return; if (sSimDead[s]) sX.NoteUnkeyed(id); else sX.NoteSim(s, id); }
    static void MNoteHolders(MObj o)
    {
        MNoteOwner(o.owner, o.id); MNoteOwner(o.thief, o.id);
        for (int i = 0; i < o.rels.Count; i++) { if (MRelGone(o, i)) sX.NoteUnkeyed(o.id); else sX.NoteDesc(o.rels[i], o.id); }
        if (o.cook) sX.NoteUnkeyed(o.id);
    }
    static bool MLiveIdx() { return sX.Seeded || sX.Seeding; }
    static void MHookHolder(MObj o) { if (!MLiveIdx()) return; if (!sDeltaOn) { sX.Reset(); return; } MNoteHolders(o); }
    static void MHookUse(MObj o) { if (!MLiveIdx() || !sX.SeedSlim) return; if (!sDeltaOn || !sSlimOn) { sX.Reset(); return; } sX.NoteUse(o.id); }

    static MObj MClone(MObj o) { MObj c = new MObj(); c.id = o.id; c.owner = o.owner; c.thief = o.thief; c.rels = new List<ulong>(o.rels); c.decayed = new List<ulong>(o.decayed); c.cook = o.cook; c.cookStale = o.cookStale; c.dead = o.dead; c.use = new List<ulong>(o.use); return c; }
    static string MList(List<ulong> l) { return string.Join(",", l.ConvertAll(delegate(ulong v) { return v.ToString(); }).ToArray()); }
    static string MState(MObj o) { return o.owner + "/" + o.thief + "/" + MList(o.rels) + "/" + o.cook + o.cookStale + "/" + MList(o.use); }
    // what the full walk would leave: every live object cleaned (EA's bodies leave some gone entries, e.g. a gone owner
    // with a thief and no live instance)
    static Dictionary<ulong, string> MFullWalkResult()
    {
        Dictionary<ulong, string> r = new Dictionary<ulong, string>();
        foreach (MObj o in sObj.Values) if (!o.dead) { MObj c = MClone(o); MCleanUse(c); MCleanHolders(c); r[o.id] = MState(c); }
        return r;
    }

    static int MLiveCount() { int n = 0; foreach (MObj o in sObj.Values) if (!o.dead) n++; return n; }

    // DeadRefSweepRun phase 10 with DrDeltaBegin / DrDeltaItems / DrDeltaStep / DrDeltaEnd; true when it was a delta pass
    static bool MPass(bool byEvent, bool verify)
    {
        if (!sDeltaOn) { if (MLiveIdx()) sX.Reset(); foreach (MObj o in sObj.Values) if (!o.dead) { MCleanUse(o); MCleanHolders(o); } return false; }
        bool delta = DeadRefsCore.UseIndex(true, sX.Seeded && sX.SeedSlim == sSlimOn, byEvent);
        if (!delta)
        {
            sX.BeginSeed(sSlimOn);
            foreach (MObj o in sObj.Values) if (!o.dead) { MCleanUse(o); MCleanHolders(o); MNoteHolders(o); if (sSlimOn && o.use.Count > 0) sX.NoteUse(o.id); }
            sX.EndSeed();
            return false;
        }
        Predicate<ulong> dead = delegate(ulong id) { MObj o; return !sObj.TryGetValue(id, out o) || o.dead; };
        sX.Prune(dead, false);
        Check(sX.Prune(dead, true) == 0, "leak: no entry names a dead object after the prune");
        int k, u;
        Dictionary<ulong, bool> holders = sX.TakeHolders(out k, out u);
        Dictionary<ulong, bool> use = sSlimOn ? sX.TakeUse() : null;
        List<MObj> items = new List<MObj>();
        if (verify || !sSlimOn) { foreach (MObj o in sObj.Values) items.Add(o); }
        else
        {
            Dictionary<ulong, bool> ids = new Dictionary<ulong, bool>(use);
            foreach (ulong id in holders.Keys) ids[id] = true;
            foreach (ulong id in ids.Keys) { MObj o; if (sObj.TryGetValue(id, out o)) items.Add(o); }
        }
        foreach (MObj o in items)
        {
            if (o.dead) continue;
            bool hold = holders.ContainsKey(o.id), useIt = !sSlimOn || use.ContainsKey(o.id);
            if (verify)
            {
                if (!useIt && MUseGone(o) > 0) { sUseMiss++; useIt = true; }
                if (!hold && MHolderGone(o) > 0) { sMiss++; hold = true; }
            }
            if (useIt) MCleanUse(o);
            if (hold) { MCleanHolders(o); MNoteHolders(o); }
            if (sSlimOn && useIt && o.use.Count > 0) sX.NoteUse(o.id);
        }
        sX.OverCap(MLiveCount());
        return true;
    }

    static ulong MNewSim(ulong desc) { ulong s = ++sNextId; sSimDesc[s] = desc; sSimDead[s] = false; sLiveSim[desc] = s; return s; }
    static void MNewWorld(Random rnd)
    {
        sObj = new Dictionary<ulong, MObj>(); sSimDesc = new Dictionary<ulong, ulong>(); sSimDead = new Dictionary<ulong, bool>();
        sDescDead = new Dictionary<ulong, bool>(); sLiveSim = new Dictionary<ulong, ulong>(); sX = new DeltaIndex(); sNextId = 0;
        for (int d = 0; d < 12; d++) { ulong desc = ++sNextId; sDescDead[desc] = false; MNewSim(desc); }
        for (int i = 0; i < 40; i++) { MObj o = new MObj(); o.id = ++sNextId; sObj[o.id] = o; }
    }
    static ulong MAnySim(Random rnd) { List<ulong> l = new List<ulong>(sSimDead.Keys); return l[rnd.Next(l.Count)]; }
    static ulong MAnyDesc(Random rnd) { List<ulong> l = new List<ulong>(sDescDead.Keys); return l[rnd.Next(l.Count)]; }
    static MObj MAnyObj(Random rnd) { List<MObj> l = new List<MObj>(sObj.Values); return l[rnd.Next(l.Count)]; }

    // one random world op; returns true when it was an unhooked (bypass) write that may leave a gone entry outside the index
    static bool MOp(Random rnd, bool bypassAllowed, ref int destroyedSims)
    {
        MObj o = MAnyObj(rnd);
        switch (rnd.Next(16))
        {
            case 0: o.owner = MAnySim(rnd); o.thief = rnd.Next(3) == 0 ? MAnySim(rnd) : 0; MHookHolder(o); return false; // SetStealActors / SetRewardGiver / relink by a writer
            case 1: { MObj n = new MObj(); n.id = ++sNextId; n.owner = MAnySim(rnd); sObj[n.id] = n; MHookHolder(n); return false; } // import
            case 2: { ulong d = MAnyDesc(rnd); if (!o.rels.Contains(d)) o.rels.Add(d); MHookHolder(o); return false; } // GetNewRelationship
            case 3: if (o.rels.Count > 0) { ulong d = o.rels[rnd.Next(o.rels.Count)]; if (!o.decayed.Contains(d)) o.decayed.Add(d); if (MLiveIdx()) sX.MarkDesc(d); } return false; // decay hook
            case 4: o.cook = true; o.cookStale = false; MHookHolder(o); return false; // AddObjectListeners
            case 5: if (o.cook) o.cookStale = true; return false; // a process lets go, no hook: unkeyed covers it
            case 6: o.use.Add(MAnySim(rnd)); MHookUse(o); return false; // AddToUseList and friends
            case 7: case 8:
                {
                    ulong s = MAnySim(rnd); if (sSimDead[s]) return false;
                    sSimDead[s] = true; destroyedSims++;
                    ulong d = sSimDesc[s]; if (sLiveSim.ContainsKey(d) && sLiveSim[d] == s) sLiveSim.Remove(d);
                    if (rnd.Next(2) == 0 && !sDescDead[d]) MNewSim(d); // a new instance of the same description (relink case)
                    if (MLiveIdx()) sX.MarkSim(s); return false; // kSimDestroyed
                }
            case 9: { ulong d = MAnyDesc(rnd); if (!sDescDead[d]) { sDescDead[d] = true; sLiveSim.Remove(d); if (MLiveIdx()) sX.MarkDesc(d); } return false; } // disposed
            case 10: o.dead = true; return false; // object destroyed
            case 11: { MObj n = new MObj(); n.id = ++sNextId; sObj[n.id] = n; return false; }
            case 12: if (rnd.Next(8) == 0) sSlimOn = !sSlimOn; return false;
            case 13: if (rnd.Next(10) == 0) sDeltaOn = !sDeltaOn; return false;
            case 14:
                if (!bypassAllowed || rnd.Next(2) == 0) return false;
                if (rnd.Next(2) == 0) { o.use.Add(MAnySim(rnd)); return sSlimOn; } // one of EA's direct ActorsUsingMe.Add sites
                o.owner = MAnySim(rnd); return true; // another mod's AddComponent
            default: return false;
        }
    }

    static void DeltaIndexChecks()
    {
        Check(!DeadRefsCore.UseIndex(false, true, true), "index: switch off walks");
        Check(!DeadRefsCore.UseIndex(true, false, true), "index: unseeded walks");
        Check(!DeadRefsCore.UseIndex(true, true, false), "index: 24 h floor walks");
        Check(DeadRefsCore.UseIndex(true, true, true), "index: event pass on a seeded index");

        // unit cases: add, relink, import, save-load seed, a Sim destroyed with 0 / many holders
        DeltaIndex x = new DeltaIndex();
        x.MarkSim(1);
        Check(x.PendingCount == 0, "map: marks ignored while unseeded");
        x.BeginSeed(true); x.NoteSim(1, 100); x.NoteSim(1, 101); x.NoteSim(1, 101); x.NoteDesc(7, 100); x.NoteUnkeyed(102); x.NoteUse(103); x.EndSeed();
        Check(x.Seeded && x.SimEntries == 2 && x.DescEntries == 1 && x.Entries == 5, "map: add, duplicates once");
        x.MarkSim(9); // a Sim with 0 holders
        int k, u; Dictionary<ulong, bool> h = x.TakeHolders(out k, out u);
        Check(k == 0 && u == 1 && h.Count == 1 && h.ContainsKey(102), "map: Sim destroyed with 0 holders steps only the unkeyed set");
        Check(x.UnkeyedCount == 0, "map: unkeyed set consumed");
        x.MarkSim(1); h = x.TakeHolders(out k, out u);
        Check(k == 2 && h.ContainsKey(100) && h.ContainsKey(101) && x.SimEntries == 0, "map: Sim destroyed with many holders steps them and drops its key");
        x.NoteSim(2, 100); // relink: the step notes the live instance's key
        x.MarkSim(2); h = x.TakeHolders(out k, out u);
        Check(k == 1 && h.ContainsKey(100), "map: relinked owner found under the new Sim");
        x.MarkDesc(7); h = x.TakeHolders(out k, out u);
        Check(k == 1 && h.ContainsKey(100) && x.DescEntries == 0, "map: description disposed / decayed steps its handlers");
        x.NoteSim(3, 200); x.NoteUse(201);
        Check(x.Prune(delegate(ulong id) { return id == 200 || id == 201; }, false) == 2 && x.SimEntries == 0 && x.UseCount == 1 && x.Prune(delegate(ulong id) { return true; }, true) == 1, "map: prune drops dead objects in every set");
        x.Reset(); // load: import and save-load start from an empty, unseeded index
        Check(x.Entries == 0 && x.PendingCount == 0 && !x.Seeded, "map: load resets to empty");
        x.BeginSeed(false); x.MarkSim(5); x.EndSeed();
        Check(x.PendingCount == 1, "map: a Sim destroyed during the seed walk stays marked");
        for (ulong i = 0; i < DeltaIndex.kPendingMax + 2; i++) x.MarkSim(1000 + i);
        Check(!x.Seeded && x.Entries == 0 && x.Overflows == 1, "map: too many marks reset (walk next pass)");
        x.BeginSeed(false); for (ulong i = 0; i < 2000; i++) x.NoteSim(i, i); x.EndSeed();
        Check(x.OverCap(100) && x.Entries == 0 && !x.Seeded, "map: entries over 2 x live + 1024 reset");

        // model world
        Random rnd = new Random(336);
        int deltaPasses = 0, slimPasses = 0, bypassRounds = 0, maxEntries = 0, destroyed = 0;
        for (int round = 0; round < 300; round++)
        {
            bool bypassAllowed = round % 4 == 3;
            MNewWorld(rnd); sDeltaOn = true; sSlimOn = rnd.Next(2) == 0;
            // save-load: gone entries come back from the save without a hook
            foreach (MObj o in sObj.Values) if (rnd.Next(4) == 0) { o.owner = MAnySim(rnd); o.use.Add(MAnySim(rnd)); }
            ulong ds = MAnySim(rnd); sSimDead[ds] = true;
            bool bypassSinceWalk = false;
            for (int step = 0; step < 150; step++)
            {
                if (rnd.Next(5) != 0) { if (MOp(rnd, bypassAllowed, ref destroyed)) bypassSinceWalk = true; continue; }
                if (rnd.Next(15) == 0) { sX.Reset(); continue; } // world reload (StartDeadRefSweep)
                bool byEvent = rnd.Next(6) != 0, verify = rnd.Next(2) == 0;
                int m0 = sMiss, um0 = sUseMiss;
                Dictionary<ulong, string> expect = MFullWalkResult();
                bool wasDelta = MPass(byEvent, verify);
                if (!wasDelta) bypassSinceWalk = false;
                if (wasDelta) { deltaPasses++; if (sSlimOn && !verify) slimPasses++; }
                if (!bypassSinceWalk || verify)
                    foreach (MObj o in sObj.Values) if (!o.dead) Check(MState(o) == expect[o.id], "delta pass leaves what the full walk leaves, round " + round);
                if (!bypassAllowed) Check(sMiss == m0 && sUseMiss == um0, "verify: no miss without a bypass writer, round " + round);
                if (wasDelta) Check(sX.Entries <= 2 * MLiveCount() + 1024, "leak: size under the cap");
                if (sX.Entries > maxEntries) maxEntries = sX.Entries;
            }
            if (bypassSinceWalk) bypassRounds++;
            sX.Reset(); // quit / load
            Check(sX.Entries == 0 && sX.PendingCount == 0, "leak: quit / load leaves the index empty");
        }
        Check(deltaPasses > 2000 && slimPasses > 300, "index: delta passes exercised (" + deltaPasses + ", slim " + slimPasses + ")");
        Check(bypassRounds > 5, "index: bypass rounds exercised (" + bypassRounds + ")");

        // churn: destroy-heavy, 20k ops on one world, passes every 10 ops; the index must stay bounded by live objects
        MNewWorld(rnd); sDeltaOn = true; sSlimOn = true; MPass(true, false);
        int churnMax = 0;
        for (int i = 0; i < 20000; i++)
        {
            int dummy = 0;
            if (i % 3 == 0) { MObj n = new MObj(); n.id = ++sNextId; n.owner = MAnySim(rnd); n.use.Add(MAnySim(rnd)); sObj[n.id] = n; MHookHolder(n); MHookUse(n); }
            else if (i % 3 == 1) MAnyObj(rnd).dead = true;
            else MOp(rnd, false, ref dummy);
            sDeltaOn = true;
            if (i % 10 == 9)
            {
                MPass(true, false);
                if (sX.Entries > churnMax) churnMax = sX.Entries;
                Check(sX.Prune(delegate(ulong id) { MObj o; return !sObj.TryGetValue(id, out o) || o.dead; }, true) == 0, "churn: no stale entry after a pass");
            }
        }
        Check(churnMax <= 4 * MLiveCount() + 64, "churn: index bounded by live objects (max " + churnMax + ", live " + MLiveCount() + ")");
        for (int i = 0; i < 50; i++) { sX.Reset(); MPass(true, false); MPass(true, false); }
        sX.Reset();
        Check(sX.Entries == 0, "churn: repeated load / quit leaves 0 entries");
    }
}

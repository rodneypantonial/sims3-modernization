using System;
using System.Collections.Generic;
using Ts3Fixes;

// Offline self-check of EaSpreadCore (docs/147): every item exactly once per pass at any slice size, and the sliced daily
// relationship decay ending with the same relationships as the game's one-tick DecayAll, day after day.
static class EaSpreadTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; if (sFails < 20) Console.WriteLine("FAIL " + what); } }

    static void SlicedPassCoversEachItemOnce(Random rnd)
    {
        for (int size = 0; size < 60; size++)
            for (int maxItems = 1; maxItems < 10; maxItems++)
            {
                List<int> items = new List<int>();
                for (int i = 0; i < size; i++) items.Add(i);
                SlicedPass<int> pass = new SlicedPass<int>(items);
                List<int> seen = new List<int>();
                long clock = 0;
                int slices = 0;
                while (!pass.Done)
                {
                    long start = clock;
                    int n = pass.RunSlice(delegate(int v) { seen.Add(v); clock += rnd.Next(0, 900); }, maxItems, 2000, delegate { return clock - start; });
                    Check(n >= 1 && n <= maxItems, "slice size " + n + " within 1.." + maxItems);
                    if (++slices > size + 1) { Check(false, "pass never ends"); break; }
                }
                Check(seen.Count == size, "size " + size + ": " + seen.Count + " handed out");
                for (int i = 0; i < seen.Count; i++) Check(seen[i] == i, "item " + i + " in order, once");
            }
        // the time budget ends a slice early, but never before its first item
        SlicedPass<int> slow = new SlicedPass<int>(new int[] { 1, 2, 3 });
        long t = 0;
        Check(slow.RunSlice(delegate(int v) { t += 5000; }, 10, 2000, delegate { return t; }) == 1, "over budget after one item");
    }

    // Model of the decay: pairs keyed both ways like Relationship.sAllRelationships; the owner (lower id) steps the pair's
    // liking one unit toward 0; at 0 the first pass notes the day, a pass >= 1 day later drops the pair at the end.
    sealed class Pair { public int Liking; public int ZeroSince = -1; public int Steps; }
    sealed class World
    {
        public Dictionary<ulong, Dictionary<ulong, Pair>> All = new Dictionary<ulong, Dictionary<ulong, Pair>>();
        public List<Pair> Drops = new List<Pair>();
        public Dictionary<Pair, ulong[]> Ends = new Dictionary<Pair, ulong[]>();

        public void Add(ulong a, ulong b, int liking)
        {
            Pair p = new Pair();
            p.Liking = liking;
            Side(a)[b] = p;
            Side(b)[a] = p;
            Ends[p] = new ulong[] { a, b };
        }
        Dictionary<ulong, Pair> Side(ulong id)
        {
            Dictionary<ulong, Pair> d;
            if (!All.TryGetValue(id, out d)) { d = new Dictionary<ulong, Pair>(); All[id] = d; }
            return d;
        }
        public void StepKey(ulong key, int day)
        {
            Dictionary<ulong, Pair> d;
            if (!All.TryGetValue(key, out d)) return;
            foreach (ulong other in new List<ulong>(d.Keys))
            {
                if (!EaSpreadCore.OwnsPair(key, other)) continue;
                Pair p = d[other];
                p.Steps++;
                if (p.Liking > 0) p.Liking--;
                else if (p.Liking < 0) p.Liking++;
                if (p.Liking != 0) { p.ZeroSince = -1; continue; }
                if (p.ZeroSince < 0) p.ZeroSince = day;
                else if (day - p.ZeroSince >= 1) Drops.Add(p);
            }
        }
        public void EndPass()
        {
            foreach (Pair p in Drops) { ulong[] e = Ends[p]; All[e[0]].Remove(e[1]); All[e[1]].Remove(e[0]); }
            Drops.Clear();
        }
        public void DecayAllAtOnce(int day)
        {
            foreach (ulong key in new List<ulong>(All.Keys)) StepKey(key, day);
            EndPass();
        }
        public string State()
        {
            List<string> rows = new List<string>();
            foreach (KeyValuePair<ulong, Dictionary<ulong, Pair>> kv in All)
                foreach (KeyValuePair<ulong, Pair> p in kv.Value)
                    if (kv.Key < p.Key) rows.Add(kv.Key + "-" + p.Key + ":" + p.Value.Liking + "/" + p.Value.ZeroSince + "/" + p.Value.Steps);
            rows.Sort(StringComparer.Ordinal);
            return string.Join(",", rows.ToArray());
        }
    }

    static World MakeWorld(int seed)
    {
        Random r = new Random(seed);
        World w = new World();
        List<ulong> ids = new List<ulong>();
        for (int i = 0; i < 40; i++) ids.Add((ulong)r.Next(1, 1000000) * 7919UL);
        for (int i = 0; i < 300; i++)
        {
            ulong a = ids[r.Next(ids.Count)], b = ids[r.Next(ids.Count)];
            if (a != b && !(w.All.ContainsKey(a) && w.All[a].ContainsKey(b))) w.Add(a, b, r.Next(-6, 7));
        }
        return w;
    }

    // The same world decayed by DailyPass in random slices (sometimes none before the next alarm, so Begin has to finish
    // the old pass) must equal the one-tick reference after every day.
    static void DailyDecayMatchesReference()
    {
        for (int seed = 1; seed <= 200; seed++)
        {
            World reference = MakeWorld(seed), sliced = MakeWorld(seed);
            Random r = new Random(seed * 31);
            DailyPass<ulong> pass = new DailyPass<ulong>();
            int forced = 0;
            for (int day = 0; day < 12; day++)
            {
                reference.DecayAllAtOnce(day);
                int passDay = day; // the alarm time, as EaSpread captures it
                if (pass.Begin(new List<ulong>(sliced.All.Keys), delegate(ulong key) { sliced.StepKey(key, passDay); }, sliced.EndPass)) forced++;
                int slices = r.Next(0, 4);
                for (int s = 0; s < slices && !pass.Slice(r.Next(1, 6), 2000, delegate { return 0; }); s++) { }
                if (!pass.Running) Check(reference.State() == sliced.State(), "seed " + seed + " day " + day + ": sliced pass equals the reference");
            }
            pass.Finish();
            Check(reference.State() == sliced.State(), "seed " + seed + ": equal after the last pass (" + forced + " passes finished by the next alarm)");
        }
    }

    // A Sim removed mid-pass (deleted household) is skipped; no other pair is stepped twice or missed.
    static void RemovedKeyMidPass()
    {
        World w = MakeWorld(7);
        List<ulong> keys = new List<ulong>(w.All.Keys);
        DailyPass<ulong> pass = new DailyPass<ulong>();
        pass.Begin(keys, delegate(ulong key) { w.StepKey(key, 0); }, w.EndPass);
        pass.Slice(3, 2000, delegate { return 0; });
        ulong gone = keys[keys.Count - 1];
        foreach (ulong other in new List<ulong>(w.All[gone].Keys)) w.All[other].Remove(gone);
        w.All.Remove(gone);
        pass.Finish();
        foreach (Dictionary<ulong, Pair> d in w.All.Values)
            foreach (Pair p in d.Values) Check(p.Steps == 1, "every remaining pair stepped once");
        Check(!pass.Running, "pass over");
    }

    // Model of EA's pet pool alarm (one stored handle; the callback clears it, builds, re-arms only when it is clear) with
    // our hook (sync or in a task that starts a tick later and sleeps while building), a mid-period trigger, other code
    // arming the alarm while a build sleeps, and switch flips. Returns the alarm chains alive at the end.
    sealed class PoolModel
    {
        public Dictionary<int, int> Alarms = new Dictionary<int, int>(); // handle -> due minute
        public int Stored, NextId = 1, Dropped;
        public List<int[]> Builds = new List<int[]>(); // { clear minute, end minute }
        public bool Guard;

        public void StartAlarm(int now) { if (Stored == 0) { Stored = NextId++; Alarms[Stored] = now + 30; } }
        float LeftOfStored(int now) { int due; return Alarms.TryGetValue(Stored, out due) && due > now ? due - now : 0f; }
        public void Hook(int now, bool ours, int buildMinutes)
        {
            if (Guard && EaSpreadCore.ExtraPoolFire(LeftOfStored(now))) { Dropped++; return; }
            if (!ours) { Stored = 0; StartAlarm(now); return; }
            Builds.Add(new int[] { now + 1, now + 1 + buildMinutes }); // our task: callback body a tick later
        }
        public void Minute(int now)
        {
            foreach (int[] b in Builds) if (b[0] == now) Stored = 0;
            foreach (int[] b in Builds) if (b[1] == now) StartAlarm(now);
            Builds.RemoveAll(delegate(int[] b) { return b[1] <= now; });
        }
    }

    static int PoolChains(int seed, bool guardAndTriggerFix)
    {
        Random r = new Random(seed);
        PoolModel m = new PoolModel();
        m.Guard = guardAndTriggerFix;
        m.StartAlarm(0);
        bool ours = r.Next(2) == 0;
        for (int now = 0; now < 3000; now++)
        {
            m.Minute(now);
            foreach (KeyValuePair<int, int> a in new List<KeyValuePair<int, int>>(m.Alarms))
                if (a.Value == now) { m.Alarms.Remove(a.Key); m.Hook(now, ours, r.Next(0, 4)); }
            if (r.Next(200) == 0) ours = !ours;                         // switch flip
            if (r.Next(150) == 0) m.StartAlarm(now);                    // other code (e.g. a pet leaving a pool) arms the alarm
            if (r.Next(400) == 0)                                       // EaSpreadNow("pets")
            {
                if (guardAndTriggerFix) m.Alarms.Remove(m.Stored);
                m.Hook(now, ours, r.Next(0, 4));
            }
        }
        return m.Alarms.Count + m.Builds.Count;
    }

    static void PetAlarmStaysOneChain()
    {
        int buggy = 0;
        for (int seed = 1; seed <= 300; seed++)
        {
            Check(PoolChains(seed, true) == 1, "seed " + seed + ": one pet pool alarm chain with the guard and the trigger fix");
            if (PoolChains(seed, false) > 1) buggy++;
        }
        Check(buggy > 0, "the model reproduces the duplicate chain without the fix (" + buggy + " of 300 seeds)");
        Check(!EaSpreadCore.ExtraPoolFire(0f) && EaSpreadCore.ExtraPoolFire(0.5f), "extra fire only while the stored alarm is due later");
    }

    static int Main()
    {
        PetAlarmStaysOneChain();
        SlicedPassCoversEachItemOnce(new Random(1));
        DailyDecayMatchesReference();
        RemovedKeyMidPass();
        Check(EaSpreadCore.OwnsPair(1, 2) && !EaSpreadCore.OwnsPair(2, 1) && !EaSpreadCore.OwnsPair(3, 3), "pair owner = lower id");
        Check(EaSpreadCore.SliceFull(EaSpreadCore.kMaxLots, 0, EaSpreadCore.kMaxLots, EaSpreadCore.kSliceUs) && EaSpreadCore.SliceFull(1, EaSpreadCore.kSliceUs, 99, EaSpreadCore.kSliceUs)
            && !EaSpreadCore.SliceFull(1, 0, 2, EaSpreadCore.kSliceUs), "slice full by count or time");
        Console.WriteLine(sFails == 0 ? "easpread selftest: PASS" : "easpread selftest: " + sFails + " FAIL");
        return sFails == 0 ? 0 : 1;
    }
}

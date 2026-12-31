using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // pure rules, no game types: tested by tools/selftest/othersims-slice
    public static class OsSliceCore
    {
        public const long kLimitUs = 50000;   // work of one tick: stop, keep the position, go on later (no step over 200 ms)

        public delegate long Clock();
        public delegate bool Step(int i);   // false = nothing left to do

        // true = walked to the end; false = not known yet, `next` keeps the position
        public static bool Walk(int count, ref int next, long limitUs, Clock now, Step step)
        {
            long t0 = now();
            while (next < count)
            {
                if (!step(next++)) { next = count; break; }
                if (next < count && now() - t0 >= limitUs) return false;
            }
            return true;
        }

        public const int kAllGiven = 0, kMoreLater = 1, kRefused = 2;
        public delegate bool Item<T>(T one);
        public static string HandOverThrew;   // exception type of the last throw, for the caller to log

        // goods hand-over, one object at a time, off the list only afterwards: the list is the position, and it is in the save.
        // A destroyed object only leaves the list. kRefused = hold, the rest stays for the next pass
        public static int HandOver<T>(IList<T> goods, Item<T> gone, Item<T> give, long limitUs, Clock now)
        {
            HandOverThrew = null;
            bool refused = false;
            int next = 0;
            bool walked = Walk(goods.Count, ref next, limitUs, now, delegate(int n)
            {
                try { if (!gone(goods[0]) && !give(goods[0])) refused = true; }
                catch (Exception x) { HandOverThrew = x.GetType().Name; refused = true; }
                if (!refused) goods.RemoveAt(0);
                return !refused;
            });
            return refused ? kRefused : walked ? kAllGiven : kMoreLater;
        }

        // a lot's holder walk over more steps. Every step walks every Sim again, so all cheap facts are from the step that
        // finishes; only the dear verdicts are kept, each good while what it was read from (sign) is the same. A step asks until
        // its deadline, but at least one verdict and at least kMinUs from the first ask, so no scan or cheap work can starve it.
        // Only steps that asked no Sim for the first time count to kTries (signs that keep changing), so a big town is never
        // given up for its size: with stable signs the walk ends after at most one step per asked Sim
        public sealed class LotWalk<S>
        {
            public const int kTries = 40;
            public const long kMinUs = 10000;   // verdict time a step gets however late it starts
            readonly Dictionary<S, KeyValuePair<string, bool>> mSaid = new Dictionary<S, KeyValuePair<string, bool>>();
            int mStale;
            long mFirst;   // when this step's first verdict was asked, MinValue = none yet
            bool mNew;     // this step asked a Sim it had no verdict of
            public bool Late;   // this step is out of time: not known yet, nothing may be done
            public bool GiveUp { get { return mStale >= kTries; } }

            // one = false: this lot needs no more Sims (or Late). true = walked to the end, the verdicts hold now
            public bool Step(int count, Item<int> one)
            {
                mFirst = long.MinValue; mNew = false; Late = false;
                for (int i = 0; i < count && one(i); i++) { }
                if (Late && !mNew) mStale++;
                return !Late;
            }

            public bool Verdict(S s, string sign, long until, Clock now, Item<S> ask)
            {
                KeyValuePair<string, bool> v;
                bool known = mSaid.TryGetValue(s, out v);
                if (known && v.Key == sign) return v.Value;
                long t = now();
                if (mFirst == long.MinValue) mFirst = t;
                else if (t >= Math.Max(until, mFirst + kMinUs)) { Late = true; return false; }
                if (!known) mNew = true;
                bool a = ask(s);
                mSaid[s] = new KeyValuePair<string, bool>(sign, a);
                return a;
            }
        }

        // act pass: lots wait in a row, each tick asks the head lot's Sims not asked yet until the time is up
        public sealed class ActQueue<L, S>
        {
            public readonly List<L> Lots = new List<L>();
            readonly Dictionary<S, bool> mDone = new Dictionary<S, bool>();
            public void Add(L lot) { if (!Lots.Contains(lot)) Lots.Add(lot); }
            public void Drop() { Lots.RemoveAt(0); mDone.Clear(); }
            public void Clear() { Lots.Clear(); mDone.Clear(); }

            // `on` is this tick's own scan, so Sims that came are asked and Sims that went are not. true = all asked, the head is dropped
            public bool Tick(List<S> on, long limitUs, Clock now, Act<S> act)
            {
                List<S> todo = new List<S>();
                foreach (S s in on) if (!mDone.ContainsKey(s)) todo.Add(s);
                int next = 0;
                if (!Walk(todo.Count, ref next, limitUs, now, delegate(int i) { mDone[todo[i]] = true; act(todo[i]); return true; })) return false;
                Drop();
                return true;
            }
        }
        public delegate void Act<S>(S s);

        // CleanUp of a police call destroys its car and what sits in it
        public static bool InCar(object car, object parent, object container) { return car != null && (parent == car || container == car); }
    }
}
// mutant: ["hand-over has no time limit","bool walked = Walk(goods.Count, ref next, limitUs,","bool walked = Walk(goods.Count, ref next, long.MaxValue,"]
// mutant: ["refused object leaves the list","if (!refused) goods.RemoveAt(0);","goods.RemoveAt(0);"]
// mutant: ["destroyed object handed over","if (!gone(goods[0]) && !give(goods[0]))","if (!give(goods[0]))"]
// mutant: ["throw counts as given","HandOverThrew = x.GetType().Name; refused = true;","HandOverThrew = x.GetType().Name;"]
// mutant: ["unfinished counts as done","walked ? kAllGiven : kMoreLater","kAllGiven"]
// mutant: ["changed sign keeps the old verdict","&& v.Key == sign) return v.Value;",") return v.Value;"]
// mutant: ["verdict not kept","mSaid[s] = new KeyValuePair<string, bool>(sign, a);",""]
// mutant: ["half-finished walk commits","return !Late;","return true;"]
// mutant: ["no guaranteed verdict","if (mFirst == long.MinValue) mFirst = t;\n                else if","if (mFirst == long.MinValue) mFirst = -kMinUs;\n                if"]
// mutant: ["no deadline","t >= Math.Max(until, mFirst + kMinUs)","false"]
// mutant: ["no minimum verdict time","Math.Max(until, mFirst + kMinUs)","until"]
// mutant: ["lot never given up","return mStale >= kTries;","return false;"]
// mutant: ["new verdicts count as stale","if (Late && !mNew) mStale++;","if (Late) mStale++;"]
// mutant: ["lot queued twice","if (!Lots.Contains(lot)) Lots.Add(lot);","Lots.Add(lot);"]
// mutant: ["asked Sim asked again","if (!mDone.ContainsKey(s)) todo.Add(s);","todo.Add(s);"]
// mutant: ["done set kept for the next lot","Lots.RemoveAt(0); mDone.Clear();","Lots.RemoveAt(0);"]
// mutant: ["unfinished head dropped","return false;\n                Drop();","{ Drop(); return false; }\n                Drop();"]
// mutant: ["no time check","if (next < count && now() - t0 >= limitUs) return false;",""]
// mutant: ["position not kept","if (!step(next++))","if (!step(next))"]
// mutant: ["end ignored","{ next = count; break; }","{ }"]
// mutant: ["posture container ignored","(parent == car || container == car)","(parent == car)"]
// mutant: ["parent ignored","(parent == car || container == car)","(container == car)"]
// mutant: ["no car counts","car != null && (","("]

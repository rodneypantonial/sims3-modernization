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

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

        // CleanUp of a police call destroys its car and what sits in it
        public static bool InCar(object car, object parent, object container) { return car != null && (parent == car || container == car); }
    }
}
// mutant: ["no time check","if (next < count && now() - t0 >= limitUs) return false;",""]
// mutant: ["position not kept","if (!step(next++))","if (!step(next))"]
// mutant: ["end ignored","{ next = count; break; }","{ }"]
// mutant: ["posture container ignored","(parent == car || container == car)","(parent == car)"]
// mutant: ["parent ignored","(parent == car || container == car)","(container == car)"]
// mutant: ["no car counts","car != null && (","("]

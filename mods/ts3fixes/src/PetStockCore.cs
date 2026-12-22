// Which look a pet without a usable outfit gets (Rodney 2026-12-23): the order only, no game calls.
// Step 1 own other outfit, 2 travel copy, 3 own breed, 4 a parent's breed (breed only), 5 an EA breed by a fixed seed. No other Sim is borrowed.
using System;
using System.Collections;

namespace Ts3Fixes
{
    public static class PetStockCore
    {
        public const int kSteps = 5, kSeeded = 5;

        public delegate T MakeFn<T>(int step, int index) where T : class;   // null = that candidate is not there
        public delegate bool CleanFn<T>(int step, T made) where T : class;  // false = a part of it is CC
        public delegate void ThrewFn(int step, Exception x);

        // healthy = the pet's visible outfit is valid: then nothing is made. counts[step-1] = candidates of that step.
        // step 0 and null = nothing was usable
        // mutant: ["a healthy pet is rebuilt","if (healthy) return null;",""]
        // mutant: ["a CC part is kept","if (made != null && clean(s, made))","if (made != null)"]
        // mutant: ["the seed is ignored","(int)(seed % (ulong)n)","0"]
        // mutant: ["a throwing candidate ends the search","catch (Exception x) { threw(s, x); }","finally { }"]
        public static T Pick<T>(bool healthy, int[] counts, ulong seed, MakeFn<T> make, CleanFn<T> clean, ThrewFn threw, out int step) where T : class
        {
            step = 0;
            if (healthy) return null;
            for (int s = 1; s <= kSteps; s++)
            {
                int n = counts[s - 1];
                int first = s == kSeeded && n > 0 ? (int)(seed % (ulong)n) : 0;
                for (int i = 0; i < n; i++)
                    try
                    {
                        T made = make(s, (first + i) % n);
                        if (made != null && clean(s, made)) { step = s; return made; }
                    }
                    catch (Exception x) { threw(s, x); }
            }
            return null;
        }

        public delegate bool OkFn(object entry);
        // the readable entries stay; an unreadable one gives way to made (once), else goes; an empty list gets made. null = nothing
        // mutant: ["a readable entry is replaced","if (good) kept.Add(o);","if (good && made == null) kept.Add(o);"]
        // mutant: ["an unreadable entry stays","if (good) kept.Add(o);","kept.Add(o);"]
        public static ArrayList Mend(IList old, object made, OkFn ok)
        {
            ArrayList kept = new ArrayList();
            bool used = made == null;
            if (old != null)
                foreach (object o in old)
                {
                    bool good = false;
                    try { good = ok(o); } catch (Exception) { }
                    if (good) kept.Add(o);
                    else if (!used) { kept.Add(made); used = true; }
                }
            if (kept.Count == 0 && !used) kept.Add(made);
            return kept.Count > 0 ? kept : null;
        }

        // the same pet (id, species, age, gender) always lands on the same number
        public static ulong Seed(ulong id, uint species, uint age, uint gender)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                foreach (ulong v in new ulong[] { id, species, age, gender }) h = (h ^ v) * 1099511628211UL;
                return h ^ (h >> 32);
            }
        }
    }
}

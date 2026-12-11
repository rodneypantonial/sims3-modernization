using System;

namespace Ts3Fixes
{
    // docs/1001 [Clouded] CarrySave (LAZY carry, docs/418 §9-10): at a normal save a save-load deferred (F) lot is not paged in; its
    // records are written from the held .nhd copy through EA's writer with only the per-save index fields patched (native
    // clouded-carry.inl), and its catch-up waits for the next page-in after a load, from its own T0. Pure rules here (selftest
    // tools/selftest/cloudedcarry), no game types.
    public static class CloudedCarryCore
    {
        public const int kCarry = 1, kPageIn = 2;
        public const int kRetries = 2;   // memory save-retry-then-refuse: a fallback page-in is retried this many times in the save's settle

        // why a deferred lot is not carried (log names); 0 = carry
        public const int kWhyOff = 1, kWhyExempt = 2, kWhyNoCache = 3, kWhyTouched = 4, kWhyStacks = 5, kWhyTravel = 6;

        // one deferred lot at a save. exempt = household / selected-Sim / unknown scope (Fixes.HouseholdExempt; F lots are never
        // household by DeferListable, checked again here); cacheOk = native has the lot's record bytes and its patch table;
        // touched = a live change reached the lot while it was held (its records no longer equal the save it came from);
        // stacks = a held object has a task stack (SaveObjectStack gives -1 without a proxy, docs/418 §9.4); travel saves page in.
        public static int Why(bool on, bool exempt, bool cacheOk, bool touched, bool stacks, bool travel)
        {
            if (!on) return kWhyOff;
            if (exempt) return kWhyExempt;
            if (travel) return kWhyTravel;
            if (!cacheOk) return kWhyNoCache;
            if (touched) return kWhyTouched;
            if (stacks) return kWhyStacks;
            return 0;
        }
        public static int Plan(int why) { return why == 0 ? kCarry : kPageIn; }

        // retry-then-refuse: after `tries` fallback page-ins a lot still out means the save must be refused (never written empty)
        public static bool Refuse(int tries, bool stillOut) { return stillOut && tries >= kRetries; }

        // the T0 a carried lot's catch-up counts from: the clock its state froze at. Carried row t0 (> 0, not after the save clock
        // of this load) when present, else the save clock of the load that deferred it (its state is that save's).
        public static long LotT0(long rowT0, long saveClock)
        {
            if (rowT0 > 0 && (saveClock < 0 || rowT0 <= saveClock)) return rowT0;
            return saveClock;
        }

        // the t0 written into the next defer row of a carried lot: its own T0 (unchanged by the carry; it never went live)
        public static long RowT0(bool carried, long lotT0) { return carried && lotT0 > 0 ? lotT0 : 0; }

        // whole sim days of catch-up a page-in will make for a lot of T0 t0 at clock now (ticks per hour tph): the N in "N days, N steps"
        public static int Days(long t0, long now, long tph)
        {
            if (t0 < 0 || now <= t0 || tph <= 0) return 0;
            return (int)((now - t0) / (24 * tph));
        }

        // harness carry-touchcheck (queue d): the placed object is found again when it lies within tol metres of where it was placed
        // carry-t0 read-back (queue c): a carried defer row whose t0 is after the load clock is corrupt (unknown clock: never bad)
        public static bool RowT0Bad(long row, long loadClock) { return loadClock >= 0 && row > loadClock; }
        public static bool Near(float dx, float dy, float dz, float tol) { return tol >= 0 && dx * dx + dy * dy + dz * dz <= tol * tol; }

        public delegate int OldAt(int i, bool group);
        public const int kMaxObjects = 4096;   // = native CL_CARRY_MAXOBJ

        // the old -> held map of a lot, checked before the pick (docs/1001 §7: never inside the save's write): the group index must be
        // a held group, every object index >= 0 a held object (-1 = EA wrote no script object). at(i, false) answers int.MinValue
        // past the last object; more than kMaxObjects or no object at all = not ready.
        public static bool MapOk(Predicate<int> held, Predicate<int> heldGroup, OldAt at)
        {
            int g = at(0, true);
            if (g < 0 || !heldGroup(g)) return false;
            for (int i = 0; i <= kMaxObjects; i++)
            {
                int old = at(i, false);
                if (old == int.MinValue) return i > 0;
                if (old >= 0 && !held(old)) return false;
            }
            return false;
        }

        public static string Name(int why)
        {
            switch (why)
            {
                case 0: return "carry";
                case kWhyOff: return "off";
                case kWhyExempt: return "household";
                case kWhyNoCache: return "no-cache";
                case kWhyTouched: return "touched";
                case kWhyStacks: return "stacks";
                case kWhyTravel: return "travel";
            }
            return "why" + why;
        }
    }
}

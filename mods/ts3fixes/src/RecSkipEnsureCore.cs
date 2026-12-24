using System;

namespace Ts3Fixes
{
    // RecordSkip player path, pure half (tools/selftest/recskipensure): may a player change (buy, build, bulldoze) start now?
    // Fail closed: allowed only when every record of the lot is live and, if anything was paged in, had a tick to join.
    public static class RecSkipEnsureCore
    {
        // the game's mscorlib has no Func or parameterless Action
        public delegate int IntFn();
        public delegate long LongFn();
        public delegate bool BoolFn();
        public delegate void VoidFn();
        public const int Busy = -6;
        public const long TimeoutMs = 5000;
        // check for the mutants: --check "node tools/selftest/recskipensure/run.ts"
        // mutant: ["join wait ignores unjoined","int before = joined != null ? joined() : pagedIn();","int before = pagedIn();"]
        // mutant: ["waiter before-state ignored","bool clean = joined == null || pagedIn() == joined();\n                int rc","bool clean = true;\n                int rc"]
        // mutant: ["busy wait not rechecked","clean = joined == null || pagedIn() == joined();\n                    rc = step();","rc = step();"]
        // mutant: ["waiter total not recorded","sWaitLot = lot; sWaitPaged = clean ? pagedIn() : -1;\n                yield();","sWaitLot = lot;\n                yield();"]
        // mutant: ["second caller needs all joined"," || pagedIn() == sWaitPaged",""]
        // mutant: ["second caller ignores unjoined","(joined == null || pagedIn() == joined() || pagedIn() == sWaitPaged)","true"]
        // mutant: ["waiter lot not refreshed","|| outBefore > 0",""]
        // mutant: ["listed lot not refreshed","listed.Remove(lot) || ",""]
        // mutant: ["failure not flagged","Failed = rc != 0 && rc != Busy;",""]
        static ulong sWaitLot;      // the lot it waits on, 0 = all
        static int sWaitPaged;      // page-in total the waiter owns; -1 = something else was not joined before its step
        static long sWaitAt = -1;   // a wait in progress; a stamp older than twice the timeout belonged to a task that died with its world

        public static bool Waiting(long now) { return sWaitAt >= 0 && now - sWaitAt < 2 * TimeoutMs; }

        // the last Run was refused because the records cannot page in, not because it is busy or still joining
        public static bool Failed;

        // Lots whose cached values an allowed gate refreshes itself: the drain's refresh skips while a gate waits or the drain's
        // own page-ins have not joined, and EA reads the values right after the answer (PurchaseVenue prices the lot).
        // Only after an allow: the gated lot (0 = every listed lot with nothing out) has its objects joined then
        public delegate int LotFn(ulong lot);
        public static System.Collections.Generic.List<ulong> Gated(ulong lot, int outBefore, System.Collections.Generic.List<ulong> listed, LotFn outOf)
        {
            System.Collections.Generic.List<ulong> r = new System.Collections.Generic.List<ulong>();
            if (lot != 0) { if (listed.Remove(lot) || outBefore > 0) r.Add(lot); }
            else for (int i = listed.Count - 1; i >= 0; i--) if (outOf(listed[i]) == 0) { r.Add(listed[i]); listed.RemoveAt(i); }
            return r;
        }

        // joined: page-in total that has had its tick (the drain takes records off before their objects join)
        // step: pages in, returns records still out (0 = complete), Busy or another negative; pagedIn: running total of page-ins
        public static bool Run(IntFn step, IntFn pagedIn, BoolFn canYield, VoidFn yield, LongFn clockMs, BoolFn cancelled, ulong lot = 0, IntFn peek = null, IntFn joined = null)
        {
            Failed = false;
            long start = clockMs();
            if (Waiting(start))   // while one waits: a repeat is blocked, another lot that is complete passes
                return lot != 0 && sWaitLot != 0 && lot != sWaitLot && peek() == 0
                    && (joined == null || pagedIn() == joined() || pagedIn() == sWaitPaged);
            try
            {
                int before = joined != null ? joined() : pagedIn();
                bool clean = joined == null || pagedIn() == joined();
                int rc = step();
                while (rc == Busy && canYield() && clockMs() - start < TimeoutMs)
                {
                    sWaitAt = start; sWaitLot = lot; sWaitPaged = clean ? pagedIn() : -1;
                    yield();
                    if (cancelled()) return false;
                    clean = joined == null || pagedIn() == joined();
                    rc = step();
                }
                Failed = rc != 0 && rc != Busy;
                if (rc != 0) return false;
                if (pagedIn() == before) return true;
                if (!canYield()) return false;   // the created objects join a tick later: the player tries again
                sWaitAt = start; sWaitLot = lot; sWaitPaged = clean ? pagedIn() : -1;
                yield();
                return !cancelled();
            }
            catch (Exception) { Failed = true; return false; }
            finally { sWaitAt = -1; }
        }
    }
}

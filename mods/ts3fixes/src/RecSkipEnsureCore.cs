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
        static ulong sWaitLot;      // the lot it waits on, 0 = all
        static long sWaitAt = -1;   // a wait in progress; a stamp older than twice the timeout belonged to a task that died with its world

        public static bool Waiting(long now) { return sWaitAt >= 0 && now - sWaitAt < 2 * TimeoutMs; }

        // step: pages in, returns records still out (0 = complete), Busy or another negative; pagedIn: running total of page-ins
        public static bool Run(IntFn step, IntFn pagedIn, BoolFn canYield, VoidFn yield, LongFn clockMs, BoolFn cancelled, ulong lot = 0, IntFn peek = null)
        {
            long start = clockMs();
            if (Waiting(start))   // while one waits: a repeat is blocked, another lot that is complete passes
                return lot != 0 && sWaitLot != 0 && lot != sWaitLot && peek() == 0;
            try
            {
                int before = pagedIn(), rc = step();
                while (rc == Busy && canYield() && clockMs() - start < TimeoutMs)
                {
                    sWaitAt = start; sWaitLot = lot;
                    yield();
                    if (cancelled()) return false;
                    rc = step();
                }
                if (rc != 0) return false;
                if (pagedIn() == before) return true;
                if (!canYield()) return false;   // the created objects join a tick later: the player tries again
                sWaitAt = start; sWaitLot = lot;
                yield();
                return !cancelled();
            }
            catch (Exception) { return false; }
            finally { sWaitAt = -1; }
        }
    }
}

// Offline self-check of mods/ts3fixes/src/H4Core.cs (docs/250): the gvattr source class and scope sent to ts3native.
using System;
using Ts3Fixes;

static class H4CoreTest
{
    static int fails;
    static void Check(bool ok, string what) { if (!ok) { fails++; Console.WriteLine("FAIL " + what); } }

    static int Main()
    {
        // gvattr (docs/250 §7.0): watchdog first, then stuck check, other own checks, the Sim's own task, another task, none
        Check(H4Core.SrcClass(true, true, true, true, true) == H4Core.kSrcWatchdog, "watchdog check wins");
        Check(H4Core.SrcClass(false, true, true, true, true) == H4Core.kSrcStuck, "stuck check");
        Check(H4Core.SrcClass(false, false, true, true, true) == H4Core.kSrcOwnCheck, "other own check");
        Check(H4Core.SrcClass(false, false, false, true, true) == H4Core.kSrcOwn, "own task");
        Check(H4Core.SrcClass(false, false, false, false, true) == H4Core.kSrcForeign, "foreign task");
        Check(H4Core.SrcClass(false, false, false, false, false) == H4Core.kSrcNone, "no task");
        // scope: only UfWhy 0 is unseen; seen NPC 1; everything else (household, selected, unknown) 0
        Check(H4Core.Scope(0, false) == 2, "unseen");
        Check(H4Core.Scope(7, true) == 1, "seen NPC");
        Check(H4Core.Scope(1, false) == 0 && H4Core.Scope(-1, false) == 0, "household / unknown = 0");
        Check(H4Core.Message(H4Core.kSrcWatchdog, 2) == 0x201u, "message layout class | scope << 8");
        // docs/250 §7.4 CheckIdle order: cache / no job -> sync; job holds +0x918 -> A1 if on and would start, else skip if on, else sync
        Check(H4Core.WdRoute(true, true, true, true, true, false) == H4Core.kWdSync, "cached verdict: no plan path change");
        Check(H4Core.WdRoute(false, false, true, true, true, false) == H4Core.kWdSync, "no job holds the lock: sync as today");
        Check(H4Core.WdRoute(false, true, true, true, true, false) == H4Core.kWdA1, "lock held, A1 on and accepted: A1");
        Check(H4Core.WdRoute(false, true, true, false, true, false) == H4Core.kWdSkip, "A1 refused: lockskip");
        Check(H4Core.WdRoute(false, true, false, true, true, false) == H4Core.kWdSkip, "A1 off: lockskip");
        Check(H4Core.WdRoute(false, true, true, false, false, false) == H4Core.kWdSync, "A1 refused, lockskip off: sync");
        // household rule (CLAUDE.md, unknown scope counts as household): a household Sim never reaches A1, in any combination
        for (int m = 0; m < 32; m++)
            Check(H4Core.WdRoute((m & 1) != 0, (m & 2) != 0, (m & 4) != 0, (m & 8) != 0, (m & 16) != 0, true) != H4Core.kWdA1,
                "household Sim never reaches A1 (case " + m + ")");
        Check(H4Core.WdRoute(false, true, true, true, false, true) == H4Core.kWdSync, "household, lock held, A1 would: sync (today's wait)");
        Console.WriteLine(fails == 0 ? "h4core selftest: ok" : "h4core selftest: " + fails + " failed");
        return fails == 0 ? 0 : 1;
    }
}

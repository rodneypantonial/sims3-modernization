// Offline self-check of mods/ts3fixes/src/CloudedCarryCore.cs (docs/1001 [Clouded] CarrySave). Built by run.ts.
using System;
using Ts3Fixes;

static class CloudedCarryTest
{
    static int bad;
    static void Eq(long got, long want, string what) { if (got != want) { Console.WriteLine("FAIL " + what + ": " + got + " != " + want); bad++; } }

    static int Main()
    {
        const int C = CloudedCarryCore.kCarry, P = CloudedCarryCore.kPageIn;
        // Why order: off beats everything, exempt (household / unknown scope) beats travel and cache, travel beats a missing cache
        Eq(CloudedCarryCore.Why(false, true, false, true, true, true), CloudedCarryCore.kWhyOff, "off first");
        Eq(CloudedCarryCore.Why(true, true, true, false, false, true), CloudedCarryCore.kWhyExempt, "exempt before travel");
        Eq(CloudedCarryCore.Why(true, true, true, false, false, false), CloudedCarryCore.kWhyExempt, "exempt with a cache");
        Eq(CloudedCarryCore.Why(true, false, false, false, false, true), CloudedCarryCore.kWhyTravel, "travel before no-cache");
        Eq(CloudedCarryCore.Why(true, false, false, true, true, false), CloudedCarryCore.kWhyNoCache, "no-cache before touched");
        Eq(CloudedCarryCore.Why(true, false, true, true, true, false), CloudedCarryCore.kWhyTouched, "touched before stacks");
        Eq(CloudedCarryCore.Why(true, false, true, false, true, false), CloudedCarryCore.kWhyStacks, "stacks");
        Eq(CloudedCarryCore.Why(true, false, true, false, false, false), 0, "carry");
        Eq(CloudedCarryCore.Plan(0), C, "plan carry");
        for (int w = 1; w <= 6; w++) Eq(CloudedCarryCore.Plan(w), P, "plan page-in " + w);
        // retry-then-refuse
        Eq(CloudedCarryCore.Refuse(CloudedCarryCore.kRetries, true) ? 1 : 0, 1, "refuse at kRetries");
        Eq(CloudedCarryCore.Refuse(CloudedCarryCore.kRetries - 1, true) ? 1 : 0, 0, "no refuse below kRetries");
        Eq(CloudedCarryCore.Refuse(9, false) ? 1 : 0, 0, "no refuse once in");
        // LotT0: carried row t0 kept when > 0 and not after the save clock; else the save clock
        Eq(CloudedCarryCore.LotT0(100, 500), 100, "row t0 kept");
        Eq(CloudedCarryCore.LotT0(500, 500), 500, "row t0 equal clock kept");
        Eq(CloudedCarryCore.LotT0(501, 500), 500, "row t0 after clock clamped");
        Eq(CloudedCarryCore.LotT0(0, 500), 500, "no row t0");
        Eq(CloudedCarryCore.LotT0(100, -1), 100, "unknown clock keeps row t0");
        // RowT0
        Eq(CloudedCarryCore.RowT0(true, 77), 77, "carried row t0");
        Eq(CloudedCarryCore.RowT0(false, 77), 0, "not carried");
        Eq(CloudedCarryCore.RowT0(true, 0), 0, "carried, no t0");
        // Days: the N of "save, wait N days, page in, N catch-up steps"
        Eq(CloudedCarryCore.Days(0, 3 * 24 * 10, 10), 3, "3 days");
        Eq(CloudedCarryCore.Days(0, 3 * 24 * 10 - 1, 10), 2, "just under 3 days");
        Eq(CloudedCarryCore.Days(50, 50, 10), 0, "no time");
        if (CloudedCarryCore.Name(CloudedCarryCore.kWhyExempt) != "household" || CloudedCarryCore.Name(0) != "carry") { Console.WriteLine("FAIL names"); bad++; }
        Console.WriteLine(bad == 0 ? "cloudedcarry: PASS" : "cloudedcarry: " + bad + " FAIL");
        return bad == 0 ? 0 : 1;
    }
}

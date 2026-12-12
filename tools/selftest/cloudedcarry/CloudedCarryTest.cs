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
        // MapOk: group held as a group, every object index >= 0 held, -1 allowed, int.MinValue ends the list, no objects = refused
        int[] objs = { 256, -1, 257 };
        int grp = 3;
        System.Predicate<int> held = delegate(int k) { return k == 256 || k == 257; };
        System.Predicate<int> heldG = delegate(int k) { return k == 3; };
        CloudedCarryCore.OldAt at = delegate(int i, bool g) { return g ? grp : i < objs.Length ? objs[i] : int.MinValue; };
        Eq(CloudedCarryCore.MapOk(held, heldG, at) ? 1 : 0, 1, "map ok");
        objs = new int[] { 256, 258 };
        Eq(CloudedCarryCore.MapOk(held, heldG, at) ? 1 : 0, 0, "object not held");
        objs = new int[] { 256 }; grp = 2;
        Eq(CloudedCarryCore.MapOk(held, heldG, at) ? 1 : 0, 0, "group not held");
        grp = -1;
        Eq(CloudedCarryCore.MapOk(held, heldG, at) ? 1 : 0, 0, "no group");
        grp = 3; objs = new int[0];
        Eq(CloudedCarryCore.MapOk(held, heldG, at) ? 1 : 0, 0, "no objects");
        objs = new int[] { -1 };
        Eq(CloudedCarryCore.MapOk(held, heldG, at) ? 1 : 0, 1, "only a no-script object");
        CloudedCarryCore.OldAt endless = delegate(int i, bool g) { return g ? 3 : 256; };
        Eq(CloudedCarryCore.MapOk(held, heldG, endless) ? 1 : 0, 0, "over kMaxObjects refused");
        if (CloudedCarryCore.Name(CloudedCarryCore.kWhyExempt) != "household" || CloudedCarryCore.Name(0) != "carry") { Console.WriteLine("FAIL names"); bad++; }
        // Near (queue d touch check): inside, on the edge, outside on each axis, negative tolerance never near
        Eq(CloudedCarryCore.Near(3f, 0f, 4f, 5f) ? 1 : 0, 1, "near on the edge");
        Eq(CloudedCarryCore.Near(3f, 0f, 4.01f, 5f) ? 1 : 0, 0, "just outside");
        Eq(CloudedCarryCore.Near(0f, 6f, 0f, 5f) ? 1 : 0, 0, "outside on y");
        Eq(CloudedCarryCore.Near(-6f, 0f, 0f, 5f) ? 1 : 0, 0, "outside on -x");
        Eq(CloudedCarryCore.Near(0f, 0f, 0f, -1f) ? 1 : 0, 0, "negative tolerance");
        // RowT0Bad (queue c t0 read-back): no row never bad, row after the clock bad, equal ok, unknown clock never bad
        Eq(CloudedCarryCore.RowT0Bad(0, 500) ? 1 : 0, 0, "no row");
        Eq(CloudedCarryCore.RowT0Bad(501, 500) ? 1 : 0, 1, "row after clock");
        Eq(CloudedCarryCore.RowT0Bad(500, 500) ? 1 : 0, 0, "row at clock");
        Eq(CloudedCarryCore.RowT0Bad(501, -1) ? 1 : 0, 0, "unknown clock");
        Console.WriteLine(bad == 0 ? "cloudedcarry: PASS" : "cloudedcarry: " + bad + " FAIL");
        return bad == 0 ? 0 : 1;
    }
}

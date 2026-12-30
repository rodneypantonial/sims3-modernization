using System;
using System.Collections.Generic;
using Ts3Fixes;

static class ResortGuestTest
{
    static int sFail;
    static void Eq(string name, object got, object want) { if (!Equals(got, want)) { sFail++; Console.WriteLine("FAIL " + name + ": got " + got + " want " + want); } }

    static int Main()
    {
        // A: the door ids of our drop, with the list the staff records already use
        ResortStaffCore c = new ResortStaffCore();
        c.Out(1, new List<ulong> { 10, 11 });
        Eq("door out stays", ResortGuestCore.KeepDoor(true, c.KeepOnDispose(10)), true);
        Eq("live door is removed", ResortGuestCore.KeepDoor(true, c.KeepOnDispose(20)), false);
        Eq("switch off: EA's removal", ResortGuestCore.KeepDoor(false, c.KeepOnDispose(10)), false);
        c.In(1, true, v => true);
        Eq("door sold after the page-in is removed", ResortGuestCore.KeepDoor(true, c.KeepOnDispose(10)), false);
        // B
        Eq("refresh while out", ResortGuestCore.SkipRefresh(true, true), true);
        Eq("refresh while in", ResortGuestCore.SkipRefresh(true, false), false);
        Eq("refresh, switch off", ResortGuestCore.SkipRefresh(false, true), false);
        // C
        List<ulong> d = new List<ulong> { 1, 2, 3 };
        Eq("door remap hit", ResortGuestCore.MoveDoor(d, 2UL, 9UL), true);
        Eq("door keeps its place", string.Join(",", d), "1,9,3");
        Eq("door remap miss", ResortGuestCore.MoveDoor(d, 7UL, 8UL), false);
        Eq("miss changes nothing", string.Join(",", d), "1,9,3");
        Eq("new id already listed", ResortGuestCore.MoveDoor(d, 1UL, 9UL), true);
        Eq("listed once", string.Join(",", d), "9,3");
        Eq("remap", ResortGuestCore.MayMove(true, false), true);
        Eq("old id live at this resort", ResortGuestCore.MayMove(true, true), false);
        Eq("remap, switch off", ResortGuestCore.MayMove(false, false), false);
        Console.WriteLine(sFail == 0 ? "PASS ResortGuestCore" : "FAIL ResortGuestCore " + sFail);
        return sFail == 0 ? 0 : 1;
    }
}

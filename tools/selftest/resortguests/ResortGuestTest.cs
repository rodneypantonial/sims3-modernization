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
        Console.WriteLine(sFail == 0 ? "PASS ResortGuestCore" : "FAIL ResortGuestCore " + sFail);
        return sFail == 0 ? 0 : 1;
    }
}

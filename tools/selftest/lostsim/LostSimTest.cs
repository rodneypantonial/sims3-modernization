using System;
using Ts3Fixes;
using C = Ts3Fixes.LostSimCore;
class T
{
    static int fails, checks, makes;
    static void Eq(object want, object got, string what) { checks++; if (!Equals(want, got)) { fails++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); } }
    static int Step(bool has, bool gone, bool away, bool works) { return C.Step(has, gone, away, delegate { makes++; return works; }); }
    static int Main()
    {
        Eq(C.kFailed, Step(false, false, false, false), "rebuild fails: entry stays");
        Eq(C.kBuilt, Step(false, false, false, true), "rebuild works");
        makes = 0;
        Eq(C.kDrop, Step(true, false, false, true), "Sim already has a body");
        Eq(C.kDrop, Step(false, true, false, true), "Sim died");
        Eq(C.kKept, Step(false, false, true, true), "away or not in this world: stays");
        Eq(0, makes, "no make for body / died / away");
        Eq(false, C.Ready(true, true, true, false), "travelling: not rebuilt");
        Eq(false, C.Ready(false, false, true, false), "not live");
        Eq(false, C.Ready(true, false, false, false), "no active household");
        Eq(false, C.Ready(true, false, true, true), "UdReinstate first");
        Eq(true, C.Ready(true, false, true, false), "ready");
        Eq("lostload 1 k", C.LoadLine(false, true, "k"), "town move keeps the list");
        Eq("lostload 1 k", C.LoadLine(true, false, "k"), "travel keeps the list");
        Eq("lostload 0 k", C.LoadLine(false, false, "k"), "normal load replaces it");
        Eq(true, (C.Notice("Bob", false, true) ?? "").Contains("Bob"), "write fails: told with the name");
        Eq(true, C.Notice("Bob", true, false) != null, "written but never readable: told");
        Eq(null, C.Notice("Bob", true, true), "written: quiet");
        Eq(null, C.Notice("", false, false), "nobody lost: quiet");
        Eq("2,3", string.Join(",", C.Bodiless(new ulong[] { 1, 2, 3 }, delegate (ulong id) { if (id == 3) throw new Exception(); return id == 1; }).ConvertAll(delegate (ulong i) { return i.ToString(); }).ToArray()), "half-done save: bodiless and unreadable noted, one with a body not");
        Console.WriteLine("lostsim: " + checks + " checks, " + fails + " FAIL");
        return fails == 0 ? 0 : 1;
    }
}

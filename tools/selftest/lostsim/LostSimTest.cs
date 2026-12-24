using System;
using Ts3Fixes;
using C = Ts3Fixes.LostSimCore;
class T
{
    static int fails, checks, makes;
    static void Eq(object want, object got, string what) { checks++; if (!Equals(want, got)) { fails++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); } }
    static int Step(bool has, bool gone, bool away, bool works, bool held = false) { return C.Step(has, gone, away, held, delegate { makes++; return works; }); }
    static int Main()
    {
        Eq(C.kFailed, Step(false, false, false, false), "rebuild fails: entry stays");
        Eq(C.kBuilt, Step(false, false, false, true), "rebuild works");
        makes = 0;
        Eq(C.kDrop, Step(true, false, false, true), "Sim already has a body");
        Eq(C.kDrop, Step(false, true, false, true), "Sim died");
        Eq(C.kKept, Step(false, false, true, true), "away or not in this world: stays");
        Eq(C.kKept, Step(false, false, false, true, true), "home clouded or de-sim hold: stays");
        Eq(C.kDrop, Step(true, false, false, true, true), "held but already has a body");
        Eq(0, makes, "no make for body / died / away / held");
        Eq(true, C.Refuses(true, false, 1), "list not written, household Sim at risk: refused");
        Eq(false, C.Refuses(true, false, 0), "list not written, no household Sim: saves");
        Eq(false, C.Refuses(true, true, 1), "list written: saves");
        Eq(false, C.Refuses(false, false, 1), "travel save cannot be refused");
        Eq(true, C.RefuseText("Bob").Contains("Bob"), "refusal names the Sim");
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
        var w = new System.Collections.Generic.Dictionary<ulong, bool>();
        Eq(false, C.GoesOn(w, new ulong[] { 1 }), "not told yet: refused");
        w[1] = true;
        Eq(true, C.GoesOn(w, new ulong[] { 1 }), "told: saved");
        Eq(false, C.GoesOn(w, new ulong[] { 1, 2 }), "another Sim: warned again");
        Eq(false, C.GoesOn(w, new ulong[0]), "nobody lost");
        w[2] = true;
        C.Prune(w, new ulong[] { 2 });
        Eq(false, C.GoesOn(w, new ulong[] { 1 }), "had a body again: warned again");
        Eq(true, C.GoesOn(w, new ulong[] { 2 }), "still lost: stays told");
        Eq(true, C.WarnText("Bob").Contains("Bob") && C.WarnText("Bob").Contains("next save"), "warning names the Sim and the risk");
        C.Has none = delegate (ulong id) { return false; };
        Eq(true, C.NpcGoesOn(true, true, false, new ulong[] { 1 }, none), "no native, NPC only: written");
        Eq(false, C.NpcGoesOn(false, true, false, new ulong[] { 1 }, none), "native loaded: the repair path decides");
        Eq(false, C.NpcGoesOn(true, false, false, new ulong[] { 1 }, none), "travel save: not this path");
        Eq(false, C.NpcGoesOn(true, true, true, new ulong[] { 1 }, none), "a household Sim is lost too");
        Eq(false, C.NpcGoesOn(true, true, false, new ulong[0], none), "nobody lost");
        Eq(false, C.NpcGoesOn(true, true, false, new ulong[] { 1, 2 }, delegate (ulong id) { return id == 2; }), "one of them is household");
        Eq(false, C.NpcGoesOn(true, true, false, new ulong[] { 1 }, delegate (ulong id) { throw new Exception(); }), "unreadable scope counts as household");
        Console.WriteLine("lostsim: " + checks + " checks, " + fails + " FAIL");
        return fails == 0 ? 0 : 1;
    }
}

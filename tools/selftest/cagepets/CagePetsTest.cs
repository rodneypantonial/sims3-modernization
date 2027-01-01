using System;
using System.Collections.Generic;
using Ts3Agent;

static class CagePetsTest
{
    static int sBad;
    static CageRow Row(bool pet)
    {
        CageRow r = new CageRow();
        r.Cage = "10"; r.CageFound = true; r.Tick = 1;
        if (pet) { r.Pet = "20"; r.PetFound = r.InCage = true; r.Inside = r.World = 1; r.State = 2; }
        return r;
    }
    static void Is(string name, string want, Action<CageRow, CageRow> change)
    {
        CageRow full = Row(true), empty = Row(false);
        if (change != null) change(full, empty);
        string got = CagePetsCore.Verdict(new List<CageRow> { full, empty }, true);
        if (got != want) { sBad++; Console.WriteLine("FAIL " + name + ": " + got); }
    }
    static int Main()
    {
        Is("pass", "cagepets: PASS cages 2 pets 1 alive", null);
        Is("terrarium has no script", "cagepets: PASS cages 2 pets 1 alive", (f, e) => f.Tick = -1);
        Is("missing", "cagepets: FAIL missing pet 20", (f, e) => { f.PetFound = f.InCage = false; f.Inside = f.World = 0; });
        Is("new id", "cagepets: FAIL missing pet 20", (f, e) => f.PetFound = false);
        Is("doubled elsewhere", "cagepets: FAIL doubled pet 20 world 2 in cage 1", (f, e) => f.World = 2);
        Is("doubled in the cage", "cagepets: FAIL doubled pet 20 world 1 in cage 2", (f, e) => f.Inside = 2);
        Is("beside the cage", "cagepets: FAIL pet 20 not in its cage 10", (f, e) => { f.InCage = false; f.Inside = 0; });
        Is("dead pet script", "cagepets: FAIL dead script pet 20 state 1", (f, e) => f.State = 1);
        Is("dead cage script", "cagepets: FAIL dead script cage 10", (f, e) => e.Tick = 0);
        Is("cage gone", "cagepets: FAIL missing cage 10", (f, e) => e.CageFound = false);
        Is("pet in the empty cage", "cagepets: FAIL doubled pet in empty cage 10", (f, e) => e.Inside = 1);
        if (CagePetsCore.Verdict(new List<CageRow> { Row(true) }, false) != "cagepets: FAIL no ping before read") { sBad++; Console.WriteLine("FAIL no ping"); }
        if (CagePetsCore.Verdict(new List<CageRow> { Row(false) }, true) != "cagepets: FAIL no pet under test") { sBad++; Console.WriteLine("FAIL no pet"); }
        Console.WriteLine(sBad == 0 ? "cagepets: ok" : "cagepets: " + sBad + " failed");
        return sBad == 0 ? 0 : 1;
    }
}

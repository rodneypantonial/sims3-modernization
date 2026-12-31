// Decisions that protect a Sim or its data in the other-Sims package cores (see run.ts).
using System;
using Ts3Fixes;

static class CoresTest
{
    static int sBad;
    static void Eq(object got, object want, string name)
    {
        if (!object.Equals(got, want)) { sBad++; Console.WriteLine("FAIL " + name + ": got " + (got ?? "null") + ", want " + (want ?? "null")); }
    }

    static int Main()
    {
        Death(); Pregnant(); Mummy(); Role(); Vehicle(); Butler(); Genie(); Visitor(); Ghost();
        Console.WriteLine(sBad == 0 ? "othersims-core ok" : "othersims-core: " + sBad + " FAIL");
        return sBad == 0 ? 0 : 1;
    }

    static OsDeathCore.In Dying() { var i = new OsDeathCore.In(); i.Dying = true; return i; }
    static OsDeathCore.In Reaper() { var i = Dying(); i.Reaper = true; i.Smc = true; return i; }
    static void Plan(OsDeathCore.In i, int act, string why, string name)
    {
        var o = OsDeathCore.Plan(i);
        Eq(OsDeathCore.ActName(o.Act) + "/" + o.Why, OsDeathCore.ActName(act) + "/" + why, "death " + name);
    }
    static string Steps(OsDeathCore.In i) { var s = OsDeathCore.Plan(i).Steps; return s == null ? "" : string.Join(",", s); }

    static void Death()
    {
        var i = Reaper(); i.Exempt = true; Plan(i, 0, "household", "exempt Sim never touched");
        Eq(Steps(i), "", "death exempt has no steps");
        i = Reaper(); i.Dying = false; Plan(i, 0, "not dying", "not dying");
        i = Reaper(); i.Ended = true; Plan(i, 5, "already dead", "never ended twice");
        i = Reaper(); i.PassesSinceAct = 1; Plan(i, 5, "ending", "no second action");
        i = Reaper(); i.PassesSinceAct = 2; Plan(i, 5, "still dying after the action", "stuck");
        i = Reaper(); i.Special = true; Plan(i, 5, "special posture", "special");
        i = Reaper(); i.Reaping = true; i.Style19 = true; i.Progress = 2; Plan(i, 5, "scene has no grave yet", "style, no grave");
        i.Grave = true; Plan(i, 1, "death style", "style cut scene");
        Eq(Steps(i), "nocancel,style5,resetreaper", "death style reset steps");
        i.Progress = 3; Plan(i, 1, "scene running", "EA has decided");
        Eq(Steps(i), "nocancel,resetreaper", "death scene reset steps");
        i = Reaper(); i.ReaperBusy = true; Plan(i, 5, "reaper busy", "reaper busy");
        i = Dying(); i.Pet = true; Plan(i, 5, "pet without reaper", "pet");
        i = Dying(); i.Reaper = true; i.Pet = true; Plan(i, 5, "pet without reaper", "pet, no scene machine");
        i = Dying(); i.Unlucky = true; Plan(i, 4, "unlucky", "unlucky lives");
        i.OldAge = true; Plan(i, 3, "no reaper", "unlucky old age dies");
        i = Reaper(); i.Style19 = true; Plan(i, 4, "death style", "death style lives with a reaper");
        i.Style19Trait = true; Plan(i, 2, "reaper on the lot", "style with the trait dies");
        i = Dying(); i.Flower = true; Plan(i, 4, "death flower", "flower");
        Eq(Steps(i), "useflower,resetsim", "death flower is used up");
        i = Dying(); i.PetSaved = true; Plan(i, 4, "saved by pet", "pet saved");
        Eq(Steps(i), "petflag,resetsim", "death pet flag");
        Eq(Steps(Reaper()), "nocancel,prepare,eacleanup,done8", "death cleanup steps");
        i = Dying(); i.Home = true; Eq(Steps(i), "nocancel,grave,place,school,finalize,counters,petpool,ghostcleanup,destroy", "death home steps");
        Eq(Steps(Dying()), "nocancel,grave,school,finalize,counters,petpool,ghostcleanup,destroy,mausoleum", "death away steps");

        Eq(OsDeathCore.AskPet(Reaper()), true, "ask pet with a reaper");
        Eq(OsDeathCore.AskPet(Dying()), false, "no pet roll without a reaper");
        i = Reaper(); i.Flower = true; Eq(OsDeathCore.AskPet(i), false, "no pet roll with a flower");
        i = Reaper(); i.Unlucky = true; Eq(OsDeathCore.AskPet(i), false, "no pet roll when unlucky saves");
        i = Reaper(); i.Exempt = true; Eq(OsDeathCore.AskPet(i), false, "no pet roll for the household");
        i = Reaper(); i.PetSaved = true; Eq(OsDeathCore.AskPet(i), true, "old pet answer is ignored");
        Eq(OsDeathCore.ActName(-1), "hold", "unknown act"); Eq(OsDeathCore.ActName(6), "hold", "act past the end");

        Eq(OsDeathCore.ReaperMayLeave(true, false, false, false), true, "reaper leaves");
        Eq(OsDeathCore.ReaperMayLeave(false, false, false, false), false, "reaper we never used");
        Eq(OsDeathCore.ReaperMayLeave(true, true, false, false), false, "reaper stays, dying");
        Eq(OsDeathCore.ReaperMayLeave(true, false, true, false), false, "reaper stays, reaping");
        Eq(OsDeathCore.ReaperMayLeave(true, false, false, true), false, "reaper stays, grave fading");
        Eq(OsDeathCore.LotHolds(0, false, false), false, "lot free");
        Eq(OsDeathCore.LotHolds(1, false, false), true, "lot holds, dying");
        Eq(OsDeathCore.LotHolds(0, true, false), true, "lot holds, reaping");
        Eq(OsDeathCore.LotHolds(0, false, true), true, "lot holds, grave fading");
    }

    static string Keeps(bool off, bool unknown, bool player, bool returnable, bool frozen, int hour)
    {
        return OtherSimsPregnantCore.Keeps(off, unknown, player, false, returnable, frozen, hour, 4);
    }

    static void Pregnant()
    {
        Eq(Keeps(false, false, false, true, false, 30), null, "preg may leave");
        Eq(Keeps(true, false, false, true, false, 30), "pregnant:off", "preg off");
        Eq(Keeps(false, true, false, true, false, 30), "pregnant:unknown", "preg unknown");
        Eq(Keeps(false, false, false, true, false, -1), "pregnant:hour", "preg hour -1");
        Eq(Keeps(false, false, false, true, false, 72), "pregnant:hour", "preg hour 72");
        Eq(Keeps(false, false, true, true, false, 30), "pregnant:household", "preg household");
        Eq(Keeps(false, false, false, false, false, 30), "pregnant:no return", "preg no return");
        Eq(Keeps(false, false, false, true, true, 30), "pregnant:frozen", "preg frozen");
        Eq(Keeps(false, false, false, true, false, 65), "pregnant:near", "preg near labour");
        Eq(Keeps(false, false, false, true, false, 64), null, "preg 5 h before labour");
        Eq(Keeps(false, false, false, true, false, 19), "pregnant:near", "preg near show");

        Eq(OtherSimsPregnantCore.Cap(23, false), 23, "cap show");
        Eq(OtherSimsPregnantCore.Cap(24, false), 69, "cap labour");
        Eq(OtherSimsPregnantCore.Cap(24, true), 71, "cap pet birth");
        Eq(OtherSimsPregnantCore.Want(1000, 10, 1350, 100), 13L, "want hours");

        Eq(OtherSimsPregnantCore.AnchorStays(10, 10), true, "anchor same");
        Eq(OtherSimsPregnantCore.AnchorStays(10, 11), true, "anchor one hour");
        Eq(OtherSimsPregnantCore.AnchorStays(10, 12), false, "anchor stopped count");
        Eq(OtherSimsPregnantCore.AnchorStays(11, 10), false, "anchor another pregnancy");

        bool logged = false, log;
        Eq(OtherSimsPregnantCore.Count(false, false, false, 30, 40, ref logged, out log), 40, "count moves");
        Eq(OtherSimsPregnantCore.Count(true, false, false, 30, 40, ref logged, out log), 30, "count never writes the household");
        Eq(OtherSimsPregnantCore.Count(false, false, true, 30, 40, ref logged, out log), 30, "count frozen");
        Eq(OtherSimsPregnantCore.Count(false, false, false, -1, 40, ref logged, out log), -1, "count unreadable");
        Eq(OtherSimsPregnantCore.Count(false, false, false, 30, 20, ref logged, out log), 30, "count never back");
        Eq(OtherSimsPregnantCore.Count(false, false, false, 30, 100, ref logged, out log), 69, "count stops before labour");
        Eq(log, true, "stand-still logged");
        Eq(OtherSimsPregnantCore.Count(false, false, false, 69, 100, ref logged, out log), 69, "count stays at cap");
        Eq(log, false, "stand-still logged once");
        Eq(OtherSimsPregnantCore.Count(false, false, false, 70, 100, ref logged, out log), 70, "count past cap not lowered");

        Eq(OtherSimsPregnantCore.Late(false, false, 65, 4), true, "late");
        Eq(OtherSimsPregnantCore.Late(true, false, 65, 4), false, "household never late");
        Eq(OtherSimsPregnantCore.MayStart(true, false), true, "late starts seen");
        Eq(OtherSimsPregnantCore.MayStart(false, false), false, "seen waits");
        Eq(OtherSimsPregnantCore.LoadsHome(true, false), true, "late loads home");
        Eq(OtherSimsPregnantCore.LoadsHome(false, false), false, "resident rule");
        Eq(OtherSimsPregnantCore.Tries(false, 3, 3), 2, "her tries never reach max");
        Eq(OtherSimsPregnantCore.Tries(true, 3, 3), 3, "household tries untouched");
        Eq(OtherSimsPregnantCore.Tries(false, 1, 3), 1, "tries below max");
    }

    sealed class Take : OtherSimsMummyCore.IMuBody
    {
        public string Calls = "", Throws = ""; public bool PutOk = true, ReadOk = true, Gone = true;
        void C(string s) { Calls += s + " "; if (Throws == s) throw new InvalidOperationException(); }
        public bool Put() { C("put"); return PutOk; }
        public bool ReadBack() { C("read"); return ReadOk; }
        public void Broadcaster() { C("bc"); }
        public void Target() { C("target"); }
        public void Field() { C("field"); }
        public void Destroy() { C("destroy"); }
        public bool Destroyed() { return Gone; }
        public void Restore() { C("restore"); }
        public void RemoveRow() { C("remove"); }
    }

    sealed class Give : OtherSimsMummyCore.IMuGive
    {
        public string Calls = "", Throws = ""; public bool Stored = true, Made = true, Pushed = true;
        void C(string s) { Calls += s + " "; if (Throws == s) throw new InvalidOperationException(); }
        public bool PutTries(int tries) { C("tries" + tries); return Stored; }
        public bool Make() { C("make"); return Made; }
        public void Setup() { C("setup"); }
        public bool Push() { C("push"); return Pushed; }
        public void Undo() { C("undo"); }
        public void End() { C("end"); }
        public void Name() { C("name"); }
        public void RemoveRow() { C("remove"); }
    }

    static void TakeRun(Take t, string result, string calls, string name)
    {
        string got;
        try { got = OtherSimsMummyCore.MuTakeRun(t); } catch (InvalidOperationException) { got = "threw"; }
        Eq(got, result, "mummy take " + name); Eq(t.Calls, calls, "mummy take calls " + name);
    }

    static void GiveRun(int plan, Give g, string result, string calls, string name)
    {
        string got;
        try { got = OtherSimsMummyCore.MuGiveRun(plan, 0, g); } catch (InvalidOperationException) { got = "threw"; }
        Eq(got, result, "mummy give " + name); Eq(g.Calls, calls, "mummy give calls " + name);
    }

    static string TakePlan(bool ready, bool sarc, bool seen, bool slot, bool busy, bool targetNull, double since)
    {
        return OtherSimsMummyCore.MuTakePlan(ready, sarc, seen, slot, busy, targetNull, since, 60);
    }

    // hasRow lotWhole saving sarcFound fieldNull descFound hasBody taken saveGuard
    static int GivePlan(string f, int tries)
    {
        return OtherSimsMummyCore.MuGivePlan(f[0] == '1', f[1] == '1', f[2] == '1', f[3] == '1', f[4] == '1', f[5] == '1', f[6] == '1', f[7] == '1', f[8] == '1', tries);
    }

    static void Mummy()
    {
        Eq(TakePlan(true, true, false, false, false, true, 0), null, "take");
        Eq(TakePlan(false, true, false, false, false, true, 0), "rows not ready", "take, no store");
        Eq(TakePlan(true, false, false, false, false, true, 0), "no sarcophagus", "take, no sarcophagus");
        Eq(TakePlan(true, true, true, false, false, true, 0), "seen", "take seen");
        Eq(TakePlan(true, true, false, true, false, true, 0), "slot", "take slot");
        Eq(TakePlan(true, true, false, false, true, true, 0), "return queued", "take return");
        Eq(TakePlan(true, true, false, false, false, false, 59), "chase", "take chase");
        Eq(TakePlan(true, true, false, false, false, false, 60), null, "take after the limit");

        TakeRun(new Take(), null, "put read bc target field destroy ", "ok");
        var t = new Take(); t.PutOk = false; TakeRun(t, "row not stored", "put ", "not stored");
        t = new Take(); t.ReadOk = false; TakeRun(t, "row read back", "put read remove ", "read back");
        t = new Take(); t.Gone = false; TakeRun(t, "body stays", "put read bc target field destroy restore ", "body stays, row stays");
        t = new Take(); t.Throws = "field"; t.Gone = false; TakeRun(t, "threw", "put read bc target field restore remove ", "throw, restored");
        t = new Take(); t.Throws = "destroy"; TakeRun(t, "threw", "put read bc target field destroy ", "throw with the body gone, row stays");

        GiveRun(0, new Give(), null, "", "none");
        GiveRun(1, new Give(), "wait", "", "wait");
        GiveRun(5, new Give(), null, "name remove ", "name");
        GiveRun(4, new Give(), null, "end remove ", "end");
        GiveRun(2, new Give(), null, "remove ", "drop");
        GiveRun(3, new Give(), null, "tries1 make setup push remove ", "make");
        var g = new Give(); g.Stored = false; GiveRun(3, g, "try not stored", "tries1 ", "try not stored");
        g = new Give(); g.Made = false; GiveRun(3, g, "no body", "tries1 make undo ", "no body");
        g = new Give(); g.Pushed = false; GiveRun(3, g, "push refused", "tries1 make setup push undo ", "push refused");
        g = new Give(); g.Throws = "setup"; GiveRun(3, g, "threw", "tries1 make setup undo ", "throw");
        g = new Give(); g.Throws = "end"; GiveRun(4, g, "threw", "end ", "end throws, row stays");

        Eq(GivePlan("011111000", 0), 0, "plan no row");
        Eq(GivePlan("100111000", 0), 1, "plan lot not whole");
        Eq(GivePlan("111111000", 0), 1, "plan saving");
        Eq(GivePlan("110101000", 0), 2, "plan field taken");
        Eq(GivePlan("110110000", 0), 2, "plan no description");
        Eq(GivePlan("110111100", 0), 5, "plan living body is named");
        Eq(GivePlan("110111110", 0), 2, "plan body named elsewhere");
        Eq(GivePlan("110001001", 0), 1, "plan no sarcophagus under the save guard");
        Eq(GivePlan("110001100", 0), 2, "plan body without sarcophagus never ended");
        Eq(GivePlan("110001000", 0), 4, "plan sarcophagus gone");
        Eq(GivePlan("110111000", 2), 3, "plan make");
        Eq(GivePlan("110111000", 3), 4, "plan tries used up");

        Eq(OtherSimsMummyCore.MuCreateAllowed(true), false, "no second mummy");
        Eq(OtherSimsMummyCore.MuCreateAllowed(false), true, "create without row");
        Eq(OtherSimsMummyCore.MuDamagedOver(119), false, "damaged row kept");
        Eq(OtherSimsMummyCore.MuDamagedOver(120), true, "damaged row goes");

        ulong d, l; int n;
        Eq(OtherSimsMummyCore.MuUnpack(OtherSimsMummyCore.MuPack(7, 9, 2), out d, out l, out n), true, "row round trip");
        Eq(d + "," + l + "," + n, "7,9,2", "row values");
        Eq(OtherSimsMummyCore.MuUnpack(null, out d, out l, out n), false, "row null");
        Eq(OtherSimsMummyCore.MuUnpack(new ulong[] { 7, 9 }, out d, out l, out n), false, "row short");
        Eq(OtherSimsMummyCore.MuUnpack(new ulong[] { 0, 9, 0 }, out d, out l, out n), false, "row no description");
        Eq(OtherSimsMummyCore.MuUnpack(new ulong[] { 7, 9, 0x80000000UL }, out d, out l, out n), false, "row bad tries");
    }

    // roleKept startSafe inHours active giverOk agesOut itemsLost busy birthday
    static string Staff(string f, double startIn)
    {
        return OtherSimsRoleCore.Staff(f[0] == '1', f[1] == '1', f[2] == '1', f[3] == '1', startIn, f[4] == '1', f[5] == '1', f[6] == '1', f[7] == '1', f[8] == '1');
    }

    static string Given(OtherSimsRoleCore.ItemFacts f) { return string.Join(",", Array.ConvertAll(OtherSimsRoleCore.Given(f), x => x.ToString())); }

    static void Role()
    {
        Eq(Staff("110010000", 60), null, "staff may leave");
        Eq(Staff("010010000", 60), "role type", "staff type");
        Eq(Staff("100010000", 60), "role start not hooked", "staff hook");
        Eq(Staff("111010000", 60), "role hours", "staff hours");
        Eq(Staff("110110000", 60), "role still active", "staff active");
        Eq(Staff("110010000", -1), "role start unknown", "staff start unknown");
        Eq(Staff("110010000", 59), "role starts soon", "staff start soon");
        Eq(Staff("110000000", 60), "giver not in world", "staff giver");
        Eq(Staff("110011000", 60), "would age out of the role", "staff age");
        Eq(Staff("110010100", 60), "carries items", "staff items");
        Eq(Staff("110010010", 60), "with the player", "staff busy");
        Eq(Staff("110010001", 60), "birthday running", "staff birthday");
        Eq(OtherSimsRoleCore.Animal(true, true, false, false), null, "animal may end");
        Eq(OtherSimsRoleCore.Animal(false, true, false, false), "role start not hooked", "animal hook");
        Eq(OtherSimsRoleCore.Animal(true, false, false, false), "role not active, body would stay", "animal inactive");
        Eq(OtherSimsRoleCore.Animal(true, true, true, false), "with the player", "animal busy");
        Eq(OtherSimsRoleCore.Animal(true, true, false, true), "birthday running", "animal birthday");

        var given = new int[11]; given[1] = 1; given[5] = 2;
        Eq(OtherSimsRoleCore.GivenAgain(new[] { 1, 5, 5 }, given), true, "items come back");
        Eq(OtherSimsRoleCore.GivenAgain(new[] { 5, 5, 5 }, given), false, "one too many");
        Eq(OtherSimsRoleCore.GivenAgain(new[] { 2 }, given), false, "not given");
        given[0] = 5; Eq(OtherSimsRoleCore.GivenAgain(new[] { 0 }, given), false, "unknown item even when counted");
        Eq(OtherSimsRoleCore.GivenAgain(new[] { 11 }, given), false, "kind past the end");
        Eq(OtherSimsRoleCore.GivenAgain(null, given), false, "items unknown");
        Eq(OtherSimsRoleCore.GivenAgain(new int[0], null), false, "grants unknown");

        var f = new OtherSimsRoleCore.ItemFacts(); f.Pet = true;
        Eq(Given(f), "0,0,0,0,0,0,0,0,0,0,0", "pet gets nothing");
        f = new OtherSimsRoleCore.ItemFacts(); f.FruitCount = 3; f.Vampire = f.Ep3 = f.TeenOrBelow = true;
        f.ChildOrBelow = f.ComputerTrait = f.StereoTrait = f.OutdoorTrait = f.PicnicTrait = true;
        Eq(Given(f), "0,0,0,0,0,0,0,0,0,0,0", "child and teen grants");

        Eq(OtherSimsRoleCore.StartIn(8f, new[] { 9f }, new[] { 17f }), 60.0, "start in");
        Eq(OtherSimsRoleCore.StartIn(10f, new[] { 9f }, new[] { 17f }), 1380.0, "start tomorrow");
        Eq(OtherSimsRoleCore.StartIn(8f, new[] { 12f, 9f }, new[] { 13f, 17f }), 60.0, "nearest start");
        Eq(OtherSimsRoleCore.StartIn(8f, new[] { 9f }, new[] { 9f }), -1.0, "no alarm");
        Eq(OtherSimsRoleCore.StartIn(8f, null, null), -1.0, "start unknown");
    }

    static OtherSimsVehicleCore.Occupant Occ(int role, int scope = 3, bool seen = false)
    {
        var o = new OtherSimsVehicleCore.Occupant(); o.Role = role; o.Scope = scope; o.Seen = seen; return o;
    }

    static OtherSimsVehicleCore.Record Rec() { return new OtherSimsVehicleCore.Record(); }

    static void Veh(int kind, OtherSimsVehicleCore.Occupant[] sims, bool routing, bool safe, bool police, OtherSimsVehicleCore.Record rec, double now, int step, string why, string name)
    {
        string w;
        int got = OtherSimsVehicleCore.Plan(kind, sims, routing, safe, police, rec, now, 10, 5, 30, out w);
        Eq(got + "/" + w, step + "/" + why, "vehicle " + name);
    }

    static void Vehicle()
    {
        var one = new[] { Occ(1) };
        var two = new[] { Occ(1), Occ(0) };
        Veh(1, one, false, false, false, Rec(), 0, 3, null, "get out");
        Veh(1, new[] { Occ(5) }, false, false, false, Rec(), 0, 6, null, "empty");
        for (int scope = 0; scope < 3; scope++)
            Veh(1, new[] { Occ(1), Occ(5, scope) }, false, true, false, Rec(), 0, 0, "vehicle with the household", "scope " + scope);
        Veh(8, one, false, true, false, Rec(), 0, 0, "boat place test not read", "boat");
        Veh(0, one, false, true, false, Rec(), 0, 0, "kind not read", "kind other");
        Veh(9, one, false, true, false, Rec(), 0, 0, "kind not read", "kind past the end");
        Veh(1, new[] { Occ(1, 3, true) }, false, true, false, Rec(), 0, 0, "vehicle seen", "seen");
        Veh(2, new[] { Occ(2) }, false, true, false, Rec(), 0, 0, "only the pool driver in it", "pool driver");
        Veh(1, two, false, false, false, Rec(), 0, 0, "may release at the first get-out", "not one by one");
        foreach (int k in new[] { 4, 5, 7 }) Veh(k, two, false, true, false, Rec(), 0, 0, "may release at the first get-out", "release kind " + k);
        Veh(3, one, false, true, false, Rec(), 0, 0, "police rule does not ask", "police rule");
        var rec = Rec(); rec.FailedAt = 0;
        Veh(1, one, false, true, false, rec, 29, 0, "get-out failed, tried again later", "retry wait");
        Veh(1, one, false, true, false, rec, 30, 3, null, "retry");
        rec = Rec();
        Veh(1, one, true, true, false, rec, 0, 1, "driving", "driving");
        Veh(1, one, true, true, false, rec, 10, 2, null, "kill after grace");
        OtherSimsVehicleCore.Killed(rec, 10);
        Veh(1, one, true, true, false, rec, 14, 1, "route ending", "route ending");
        Veh(1, one, true, true, false, rec, 15, 0, "route end did not come", "no second kill");
        Veh(3, one, true, true, true, Rec(), 0, 2, null, "police no grace");

        Eq(string.Join(",", Array.ConvertAll(OtherSimsVehicleCore.Order(new[] { Occ(1), Occ(2), Occ(3), Occ(5), Occ(4), Occ(0) }), x => x.ToString())), "2,5,0,4", "get-out order");
        Eq(OtherSimsVehicleCore.Out(true, true, true, true), true, "out");
        for (int b = 0; b < 4; b++) Eq(OtherSimsVehicleCore.Out(b != 0, b != 1, b != 2, b != 3), false, "not out " + b);
        string why; rec = Rec();
        Eq(OtherSimsVehicleCore.After(1, false, rec, 7, out why), 0, "failed get-out holds");
        Eq(rec.FailedAt, 7.0, "failure time kept");
        Eq(OtherSimsVehicleCore.After(1, true, rec, 7, out why), 4, "own car parks");
        Eq(OtherSimsVehicleCore.After(3, true, rec, 7, out why), 5, "police exit");
        Eq(OtherSimsVehicleCore.After(2, true, rec, 7, out why), 6, "car done");
        rec = Rec();
        Eq(OtherSimsVehicleCore.Line(rec, 1, "a"), false, "no line for a wait");
        Eq(OtherSimsVehicleCore.Line(rec, 0, "a"), true, "hold line");
        Eq(OtherSimsVehicleCore.Line(rec, 0, "a"), false, "hold line once");
    }

    static void Butler()
    {
        Eq(ButlerCore.LeaveHold(false, false, false, false, true, true), null, "butler may leave");
        Eq(ButlerCore.LeaveHold(true, false, false, false, true, true), "household", "butler household");
        Eq(ButlerCore.LeaveHold(false, true, false, false, true, true), "family on the lot", "butler family");
        Eq(ButlerCore.LeaveHold(false, false, true, false, true, true), "seen", "butler seen");
        Eq(ButlerCore.LeaveHold(false, false, false, true, true, true), "slot", "butler slot");
        Eq(ButlerCore.LeaveHold(false, false, false, false, false, true), "not arrived yet", "butler arriving");
        Eq(ButlerCore.LeaveHold(false, false, false, false, true, false), "row not written", "butler no row");
        Eq(ButlerCore.AddRequest(false, false), true, "request added");
        Eq(ButlerCore.AddRequest(true, false), false, "open request left");
        Eq(ButlerCore.AddRequest(false, true), false, "assigned");
        Eq(ButlerCore.AssignAllowed(false, false, false), true, "assign without row");
        Eq(ButlerCore.AssignAllowed(true, false, false), false, "assign, row, lot away");
        Eq(ButlerCore.AssignAllowed(true, true, false), true, "assign, row, lot loaded");
        Eq(ButlerCore.AssignAllowed(false, true, true), false, "assign while leaving");
        Eq(ButlerCore.Return(false, true, true, true, true, true), 0, "return no row");
        Eq(ButlerCore.Return(true, false, true, false, false, false), 2, "return other family");
        Eq(ButlerCore.Return(true, true, false, false, false, false), 1, "return lot away");
        Eq(ButlerCore.Return(true, true, true, true, false, false), 1, "return not arrived");
        Eq(ButlerCore.Return(true, true, true, true, true, false), 5, "return pair");
        Eq(ButlerCore.Return(true, true, true, false, false, true), 4, "return pass");
        Eq(ButlerCore.Return(true, true, true, false, false, false), 3, "return repair");
        Eq(ButlerCore.OwedDays(10, 7), 3, "owed"); Eq(ButlerCore.OwedDays(5, 7), 0, "owed never negative");
        Eq(ButlerCore.PaidDate(20, 3), 17, "paid date"); Eq(ButlerCore.PaidDate(20, -1), 20, "paid date nothing owed");
        Eq(ButlerCore.NewPaidDate(10, 20, 3), 10, "older EA date kept"); Eq(ButlerCore.NewPaidDate(19, 20, 3), 17, "date moved back");
    }

    static void Genie()
    {
        Eq(OtherSimsGenieCore.Keeps(false, true, false, true, false), null, "genie free");
        Eq(OtherSimsGenieCore.Keeps(true, true, false, true, false), "genie:off", "genie off");
        Eq(OtherSimsGenieCore.Keeps(false, false, false, true, false), "genie:unknown", "genie unknown");
        Eq(OtherSimsGenieCore.Keeps(false, true, true, true, false), "genie:lamp", "genie tied");
        Eq(OtherSimsGenieCore.Keeps(false, true, false, false, false), "genie:no home", "genie homeless");
        Eq(OtherSimsGenieCore.Keeps(false, true, false, true, true), "genie:household", "genie household");
    }

    static void Visitor()
    {
        Eq(OtherSimsVisitorCore.DrawAgain(true, 7), true, "draw again");
        Eq(OtherSimsVisitorCore.DrawAgain(true, 8), false, "draws capped");
        Eq(OtherSimsVisitorCore.DrawAgain(false, 0), false, "no allowed lot");
        Eq(OtherSimsVisitorCore.LotAllowed(false, false, false, false), false, "lot not loaded");
        Eq(OtherSimsVisitorCore.LotAllowed(true, true, true, true), false, "lot about to cloud");
        Eq(OtherSimsVisitorCore.LotAllowed(true, false, true, true), true, "near lot");
        Eq(OtherSimsVisitorCore.LotAllowed(true, true, false, true), true, "seen lot");
        Eq(OtherSimsVisitorCore.LotAllowed(true, true, true, false), true, "lot never clouds");
        Eq(OtherSimsVisitorCore.ExitHold(false, false, false, true, true, false, -1), null, "visitor may exit");
        Eq(OtherSimsVisitorCore.ExitHold(true, false, false, true, true, false, -1), "household", "visitor household");
        Eq(OtherSimsVisitorCore.ExitHold(false, true, false, true, true, false, -1), "seen", "visitor seen");
        Eq(OtherSimsVisitorCore.ExitHold(false, false, true, true, true, false, -1), "slot", "visitor slot");
        Eq(OtherSimsVisitorCore.ExitHold(false, false, false, false, true, false, -1), "lot filter not applied", "visitor filter");
        Eq(OtherSimsVisitorCore.ExitHold(false, false, false, true, false, false, -1), "EA's exit keeps the body", "visitor keeps body");
        Eq(OtherSimsVisitorCore.ExitHold(false, false, false, true, true, true, -1), "exit started, still here", "visitor asked");
        Eq(OtherSimsVisitorCore.ExitHold(false, false, false, true, true, false, 0), "one exit an hour", "visitor just exited");
        Eq(OtherSimsVisitorCore.ExitHold(false, false, false, true, true, false, 60), null, "visitor after an hour");
    }

    static int Decide(string f)
    {
        return GhostReturnCore.Decide(f[0] == '1', f[1] == '1', f[2] == '1', f[3] == '1', f[4] == '1', f[5] == '1', f[6] == '1', f[7] == '1', f[8] == '1', f[9] == '1');
    }

    static void Ghost()
    {
        Eq(GhostReturnCore.IsGhost(true, false, false), true, "dead is a ghost");
        Eq(GhostReturnCore.IsGhost(false, true, false), true, "death style is a ghost");
        Eq(GhostReturnCore.IsGhost(true, true, true), false, "playable ghost stays");
        Eq(GhostReturnCore.IsGhost(false, false, false), false, "living Sim");
        // on ghost own graveFound graveGone graveCarried graveLotLoaded itsGhost angry queue
        Eq(Decide("1101001101"), 0, "ghost returns");
        Eq(Decide("0101001101"), 1, "ghost off");
        Eq(Decide("1001001101"), 2, "not a ghost");
        Eq(Decide("1111001101"), 3, "player grave");
        Eq(Decide("1100001101"), 4, "no grave");
        Eq(Decide("1101101101"), 5, "grave gone");
        Eq(Decide("1101011101"), 6, "grave carried");
        Eq(Decide("1101000101"), 7, "grave not loaded");
        Eq(Decide("1101001001"), 8, "other ghost");
        Eq(Decide("1101001111"), 9, "angry");
        Eq(Decide("1101001100"), 10, "no queue");
        Eq(GhostReturnCore.Name(0), "return", "name go"); Eq(GhostReturnCore.Name(10), "no-queue", "name last");
        Eq(GhostReturnCore.Name(11), "unknown", "name past the end"); Eq(GhostReturnCore.Name(-1), "unknown", "name negative");
    }
}

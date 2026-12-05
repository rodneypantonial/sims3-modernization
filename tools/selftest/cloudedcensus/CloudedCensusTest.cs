using System;
using System.Collections.Generic;
using Ts3Fixes;

// Offline self-check of CloudedCore (docs/370): the must-load rules of clouded progressive world load.
static class CloudedCensusTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    // a community lot that passes every rule
    static CloudedCore.LotFacts Clear()
    {
        CloudedCore.LotFacts f = new CloudedCore.LotFacts();
        f.WorldLot = f.ActiveLot = f.HouseholdHome = f.HouseholdProperty = f.Houseboat = f.SimsOn = f.HouseholdNear = f.CameraNear = 0;
        f.SimRefers = f.ScriptRefers = f.FutureWorld = f.Residential = f.Occupied = f.PurchasableVenue = f.UntaggedVenue = f.TombOrShell = 0;
        f.HouseholdKnown = 1; f.ObjectsScanned = 1; f.Objects = 120;
        return f;
    }

    // docs/370 §41: fixture types per hook (chain most derived first; GameObject and above left out)
    static CloudedCore.HookLevel EA(string n) { return new CloudedCore.HookLevel(n, true, 0, 0, false); }
    static CloudedCore.HookLevel EAi(string n) { return new CloudedCore.HookLevel(n, true, 0, 1, false); }
    static CloudedCore.HookResult C(CloudedCore.HookLevel[] chain, params string[] ifs) { return CloudedCore.ClassifyHooks(chain, ifs, true, true, true); }
    static void Hooks()
    {
        CloudedCore.HookResult h;
        h = C(new[] { EA("RabbitHole") }); Check(h.Pins && h.Hook == "H7", "H7 rabbit hole pins");
        h = C(new[] { EA("StairsModern"), EA("Stairs") }, "IHasWorldBuilderData");
        Check(!h.Pins && CloudedCore.Has(h, CloudedCore.kRuleRec) && CloudedCore.Has(h, CloudedCore.kRuleRp), "H1 stairs with lifted world-builder data: REC, no pin");
        Check(CloudedCore.ClassifyHooks(new[] { EA("Stairs") }, new[] { "IHasWorldBuilderData" }, true, false, true).Pins, "world-builder data not seen at the mark (wbKnown=0): pins");
        Check(CloudedCore.Has(C(new[] { EA("PlatformDeck"), EA("Platform") }), CloudedCore.kRuleRec), "H1 platform is REC (was missing from the class check)");
        h = C(new[] { EA("LotPond") }); Check(!h.Pins && h.Rule == CloudedCore.kRuleEng, "H1 LotPond: ENG");
        h = C(new[] { EA("MailboxColonial"), EA("Mailbox") }, "IMailbox"); Check(!h.Pins && CloudedCore.Has(h, CloudedCore.kRuleEnsure), "H9 mailbox: ENSURE, its H3 fixup replayed");
        h = C(new[] { EA("PostBoxJobBoard"), EA("Mailbox") }, "IPostBox"); Check(!h.Pins && CloudedCore.Has(h, CloudedCore.kRuleEnsure), "gap D: PostBoxJobBoard covered (H9 + replayed Mailbox)");
        h = C(new[] { EA("SeasonalLotMarker") }); Check(h.Pins && CloudedCore.Has(h, CloudedCore.kRuleEnsure), "festival marker: H9 member, H3 not replayed: pins");
        Check(C(new[] { EA("CribModern"), EA("Crib") }).Pins, "H3 subclass of an initializer class pins (no class name needed)");
        Check(C(new[] { EA("GuitarX"), EA("BandInstrument") }).Pins, "H3 BandInstrument (EP3) pins");
        Check(!C(new[] { EA("CounterIsland"), EA("Counter") }).Pins, "H3 replayed Counter: lifted");
        Check(CloudedCore.ClassifyHooks(new[] { EA("Counter") }, new string[0], false, true, true).Pins, "RP outside the mark (no lift): pins");
        Check(!C(new[] { EA("PlantApple"), EA("Plant") }).Pins, "H3 whole-lot orphan prune: no pin");
        Check(C(new[] { EA("TimePortal") }).Pins && C(new[] { EA("TubeElevator") }).Pins && C(new[] { EA("TreasureChestEP10") }).Pins, "EP9-11 initializer classes pin");
        Check(CloudedCore.ClassifyHooks(new[] { EA("ObjectSpawner") }, new string[0], true, true, false).Pins && !C(new[] { EA("FishingSpawner7"), EA("ObjectSpawner") }).Pins, "spawner: pins unless its statics are no-ops");
        Check(C(new[] { EA("Gangway") }).Pins && C(new[] { EA("TombRoomMarker") }).Pins, "H7 identity classes pin");
        h = C(new[] { EAi("FireplaceMantle"), EA("Fireplace") }, "IHasWorldBuilderData"); Check(!h.Pins, "gap D: fireplace (H2 lifted + H4) no pin");
        h = C(new[] { EAi("ChairDining") }); Check(!h.Pins && h.Rule == CloudedCore.kRuleWF && h.Hook == "H4", "EA OnStartup override: WF self-replaying");
        // CC / unknown assemblies fail closed
        h = C(new[] { new CloudedCore.HookLevel("CcChair", false, 0, 1, false), EA("ChairDining") }); Check(h.Pins && h.Hook == "H4" && h.Key == "unknown scope CcChair", "CC OnStartup override: PIN");
        Check(C(new[] { new CloudedCore.HookLevel("CcThing", false, 1, 0, false) }).Pins, "CC world-start static: PIN");
        Check(C(new[] { new CloudedCore.HookLevel("CcThing", false, 0, 0, true) }).Hook == "H5", "CC static constructor (event subscriber): PIN H5");
        Check(!C(new[] { new CloudedCore.HookLevel("CcDecor", false, 0, 0, false), EA("Sculpture") }).Pins, "CC with no hook: WF");
        Check(!C(new[] { EA("PlainThing") }).Pins && C(new[] { EA("PlainThing") }).Hook == "-", "no hook: WF");
        Check(CloudedCore.HookLine("A.B", C(new[] { EA("RabbitHole") })) == "cloudedhooks: type=A.B hook=H7 rule=PIN pin=rabbit hole", "log line keys");
        // §41.3 drop by record
        List<int> d = CloudedCore.DropByRecord(new[] { 10, 11, 12, 13 }, new[] { true, true, true, false }, new[] { 11, 99 });
        Check(d.Count == 2 && d[0] == 0 && d[1] == 2, "drop every REC layer object no record points to; non-REC kept");
        // §41.5 kept spawn counted symmetrically: gapbc SV spawn lot (native 27 = 26 + 1 stone off the query, random 0)
        Check(CloudedCore.CountNow(27, 0, 0, 1, 0, 26) == 26, "kept spawn no longer visible: out of the count (was 27/26)");
        Check(CloudedCore.CountNow(31, 4, 1, 0, 0, 31) == 26, "kept spawn visible: out of the count");
        Check(CloudedCore.CountNow(28, 0, 0, 1, 1, 26) == 26, "hidden object plus off-query kept spawn");
    }

    // docs/370 §54: a fake lot alarm manager for CloudedCore.CatchUpRun (keys are names; fire runs the scripted callback)
    sealed class FakeAlarm { public string Key; public double Left, Period; public bool Allowed; public CloudedCore.CatchUpFire OnFire; }
    static int RunFake(List<FakeAlarm> live, double dt, int cap, Dictionary<object, double> shifts, out bool capped, List<string> order)
    {
        CloudedCore.CatchUpSnapshot snap = delegate
        {
            List<CloudedCore.CatchUpAlarm> l = new List<CloudedCore.CatchUpAlarm>();
            foreach (FakeAlarm f in live) { CloudedCore.CatchUpAlarm a = new CloudedCore.CatchUpAlarm(); a.Key = f.Key; a.LeftH = f.Left; a.PeriodH = f.Period; a.Allowed = f.Allowed; a.Name = f.Key; l.Add(a); }
            return l;
        };
        CloudedCore.CatchUpFire fire = delegate(CloudedCore.CatchUpAlarm a)
        {
            order.Add(a.Key + "@" + a.Next.ToString("F0"));
            FakeAlarm f = live.Find(delegate(FakeAlarm x) { return x.Key == (string)a.Key; });
            if (f == null) return;
            if (f.Period <= 0) live.Remove(f);   // a one-shot is gone once it fired (the game side removes it first)
            if (f.OnFire != null) f.OnFire(a);
        };
        return CloudedCore.CatchUpRun(snap, fire, dt, cap, shifts, out capped);
    }

    static void CatchUp()
    {
        bool capped; Dictionary<object, double> sh = new Dictionary<object, double>(); List<string> order = new List<string>();
        // plant: AddAlarmDay 5:00, born day 0 8:00 (virtual 0), now day 2 12:00 (dt 52): the next 5:00 is 17 h away; vanilla fired day 1 and day 2
        List<FakeAlarm> live = new List<FakeAlarm>();
        live.Add(new FakeAlarm { Key = "plant", Left = 17, Period = 24, Allowed = true });
        Check(RunFake(live, 52, 100, sh, out capped, order) == 2 && string.Join(",", order.ToArray()) == "plant@21,plant@45" && sh.Count == 0 && !capped, "daily alarm: hour kept, two fires, not moved");
        // spoil chain: a one-shot that re-arms itself 8 h later until the 4th step; dt 30: fires at 8, 16, 24; the alarm set at 24 is due at 32 (2 h left, was 8)
        live.Clear(); sh.Clear(); order.Clear();
        int step = 0;
        CloudedCore.CatchUpFire spoil = null;
        spoil = delegate(CloudedCore.CatchUpAlarm a) { step++; if (step < 4) live.Add(new FakeAlarm { Key = "spoil" + step, Left = 8, Period = 0, Allowed = true, OnFire = spoil }); };
        live.Add(new FakeAlarm { Key = "spoil0", Left = 8, Period = 0, Allowed = true, OnFire = spoil });
        Check(RunFake(live, 30, 100, sh, out capped, order) == 3 && step == 3 && sh.Count == 1 && Math.Abs(sh["spoil3"] - -6) < 1e-9, "one-shot chain: three fires, the re-armed alarm moved to its vanilla time");
        // fruit: the daily step at 21 adds a 10 h timeout (fires at 31 < 52, before the next daily at 45), which removes nothing; a not-allowed alarm never fires or moves
        live.Clear(); sh.Clear(); order.Clear();
        bool added = false;
        live.Add(new FakeAlarm { Key = "grow", Left = 17, Period = 24, Allowed = true, OnFire = delegate(CloudedCore.CatchUpAlarm a) { if (!added) { added = true; live.Add(new FakeAlarm { Key = "timeout", Left = 10, Period = 0, Allowed = true }); } } });
        live.Add(new FakeAlarm { Key = "other", Left = 1, Period = 0, Allowed = false });
        Check(RunFake(live, 52, 100, sh, out capped, order) == 3 && string.Join(",", order.ToArray()) == "grow@21,timeout@31,grow@45" && !sh.ContainsKey("other"), "an alarm added by a fire counts from that fire; not-allowed alarms untouched");
        // a fire that removes another allowed alarm: it drops out (no fire, no move)
        live.Clear(); sh.Clear(); order.Clear();
        live.Add(new FakeAlarm { Key = "a", Left = 1, Period = 0, Allowed = true, OnFire = delegate(CloudedCore.CatchUpAlarm a) { live.RemoveAll(delegate(FakeAlarm x) { return x.Key == "b"; }); } });
        live.Add(new FakeAlarm { Key = "b", Left = 5, Period = 0, Allowed = true });
        Check(RunFake(live, 10, 100, sh, out capped, order) == 1 && sh.Count == 0, "an alarm removed by a fire drops out");
        // not yet due: moved earlier by dt (vanilla set it dt ago); repeating non-day alarm counts from when it was set
        live.Clear(); sh.Clear(); order.Clear();
        live.Add(new FakeAlarm { Key = "late", Left = 40, Period = 0, Allowed = true });
        live.Add(new FakeAlarm { Key = "honey", Left = 6, Period = 6, Allowed = true });
        Check(RunFake(live, 13, 100, sh, out capped, order) == 2 && Math.Abs(sh["late"] - -13) < 1e-9 && Math.Abs(sh["honey"] - -1) < 1e-9, "one-shot moved by dt; a 6 h repeat fires at 6 and 12, next at 18 (5 h left)");
        // cap: stops, reports capped, due alarms are not moved
        live.Clear(); sh.Clear(); order.Clear();
        live.Add(new FakeAlarm { Key = "tick", Left = 0.5, Period = 0.5, Allowed = true });
        Check(RunFake(live, 24, 10, sh, out capped, order) == 10 && capped && sh.Count == 0, "capped at 10 fires, nothing moved");
        Check(RunFake(live, 0, 10, sh, out capped, order) == 0 && !capped, "no elapsed time: nothing");
        Check(Math.Abs(CloudedCore.CatchUpFirst(17, 24, 0, 52) - 21) < 1e-9 && Math.Abs(CloudedCore.CatchUpFirst(4, 24, 0, 52) - 8) < 1e-9 && Math.Abs(CloudedCore.CatchUpFirst(20, 24, 0, 52) - 24) < 1e-9 && Math.Abs(CloudedCore.CatchUpFirst(3, 0, 10, 52) - 13) < 1e-9, "first fire: day phase kept, at 24 not 0; one-shot from its set time");
    }

    static void Main()
    {
        Check(CloudedCore.Decide(Clear()) == CloudedCore.kCloudable, "a clear community lot is cloudable");
        // docs/370 §27: replayed pins lift only under their condition; every other pin stays
        Check(CloudedCore.PinLifted("world builder data", true, false) && !CloudedCore.PinLifted("world builder data", false, true), "world builder data lifts only when HasData was seen");
        Check(CloudedCore.PinLifted("Counter", false, false) && CloudedCore.PinLifted("MooringPost", false, false) && CloudedCore.PinLifted("TV", false, false), "fixup replays lift always");
        Check(CloudedCore.PinLifted("ObjectSpawner", false, true) && !CloudedCore.PinLifted("ObjectSpawner", true, false), "spawner lifts only when quiet");
        Check(!CloudedCore.PinLifted("rabbit hole", true, true) && !CloudedCore.PinLifted("Vehicle", true, true) && !CloudedCore.PinLifted("TombRoomMarker", true, true) && !CloudedCore.PinLifted(null, true, true), "other pins stay");
        Check((CloudedCore.kFlagWbData & 6) == 0, "world-builder flag does not overlap vacant/refill");
        Check(CloudedCore.Decide(new CloudedCore.LotFacts()) == CloudedCore.kUnknownFact, "all unknown = must load");
        Check(CloudedCore.Decide(null) == CloudedCore.kUnknownFact, "null facts = must load");

        // every single fact: unknown refuses, yes refuses with its own reason
        string[] names = { "ActiveLot", "HouseholdHome", "HouseholdProperty", "Houseboat", "SimsOn", "HouseholdNear", "CameraNear", "SimRefers",
            "ScriptRefers", "FutureWorld", "Residential", "Occupied", "PurchasableVenue", "UntaggedVenue", "TombOrShell" };
        int[] reasons = { CloudedCore.kActive, CloudedCore.kHome, CloudedCore.kHouseholdProperty, CloudedCore.kHouseboat, CloudedCore.kSimsOn,
            CloudedCore.kHouseholdNear, CloudedCore.kCameraNear, CloudedCore.kSimRefers, CloudedCore.kScriptRefers, CloudedCore.kFutureWorld, CloudedCore.kResidential,
            CloudedCore.kOccupied, CloudedCore.kPurchasable, CloudedCore.kUntaggedVenue, CloudedCore.kTombOrShell };
        for (int i = 0; i < names.Length; i++)
        {
            foreach (int v in new int[] { 1, -1, 2 })
            {
                CloudedCore.LotFacts f = Clear();
                typeof(CloudedCore.LotFacts).GetField(names[i]).SetValue(f, v);
                int want = v == 1 ? reasons[i] : CloudedCore.kUnknownFact;
                Check(CloudedCore.Decide(f) == want, names[i] + "=" + v + " gives " + CloudedCore.Name(CloudedCore.Decide(f)));
            }
        }

        CloudedCore.LotFacts g = Clear(); g.WorldLot = 1; Check(CloudedCore.Decide(g) == CloudedCore.kWorldLot, "world lot");
        g = Clear(); g.WorldLot = -1; Check(CloudedCore.Decide(g) == CloudedCore.kUnknownFact, "world lot unknown");
        g = Clear(); g.HouseholdKnown = 0; Check(CloudedCore.Decide(g) == CloudedCore.kNoHousehold, "no active household = must load");
        g = Clear(); g.HouseholdKnown = -1; Check(CloudedCore.Decide(g) == CloudedCore.kUnknownFact, "household unknown");
        g = Clear(); g.ObjectsScanned = 0; Check(CloudedCore.Decide(g) == CloudedCore.kUnknownFact, "objects not scanned");
        g = Clear(); g.Objects = -1; Check(CloudedCore.Decide(g) == CloudedCore.kUnknownFact, "object count unknown");
        g = Clear(); g.Objects = 0; Check(CloudedCore.Decide(g) == CloudedCore.kNoObjects, "empty lot has nothing to skip");
        g = Clear(); g.PinnedObject = "rabbit hole"; Check(CloudedCore.Decide(g) == CloudedCore.kPinned, "pinned object");
        // household rules win over contents: the active lot with a pin reports the active lot
        g = Clear(); g.ActiveLot = 1; g.PinnedObject = "x"; Check(CloudedCore.Decide(g) == CloudedCore.kActive, "household reason first");

        Check(CloudedCore.PinClass("ParkingSpace") && CloudedCore.PinClass("Counter") && !CloudedCore.PinClass("Chair") && !CloudedCore.PinClass(null), "pin classes");
        Check(!CloudedCore.PinClass("Mailbox"), "Mailbox pin lifted (P6: cloudedborn CbPageIn replays its world-start prune)");
        Check(Math.Abs(CloudedCore.EstimateMs(100) - 85) < 0.001 && CloudedCore.EstimateMs(-1) == 0, "estimate");
        for (int r = 0; r < CloudedCore.kReasonCount; r++) Check(!CloudedCore.Name(r).StartsWith("reason "), "name of reason " + r);
        Check(CloudedCore.Name(CloudedCore.kReasonCount).StartsWith("reason "), "reason count matches the names");

        // lever 1 venues (docs/370 §43): rule 14 lifted only with venues on and a known non-resort; untagged lots never
        g = Clear(); g.PurchasableVenue = 1; g.Resort = 0;
        Check(CloudedCore.Decide(g, false) == CloudedCore.kPurchasable && CloudedCore.Decide(g, false, false) == CloudedCore.kPurchasable, "venue refused with venues off");
        Check(CloudedCore.Decide(g, false, true) == CloudedCore.kCloudable, "tagged venue cloudable with venues on");
        g.Resort = 1; Check(CloudedCore.Decide(g, false, true) == CloudedCore.kPurchasable, "resort stays must-load");
        g.Resort = -1; Check(CloudedCore.Decide(g, false, true) == CloudedCore.kPurchasable, "resort unknown = must load");
        g = Clear(); g.PurchasableVenue = 1; g.Resort = 0; g.PinnedObject = "rabbit hole"; Check(CloudedCore.Decide(g, false, true) == CloudedCore.kPinned, "venue with a rabbit hole stays pinned");
        g = Clear(); g.UntaggedVenue = 1; Check(CloudedCore.Decide(g, true, true) == CloudedCore.kUntaggedVenue, "untagged venue never lifted");
        g = Clear(); g.PurchasableVenue = 1; g.Resort = 0; g.SimsOn = 1; Check(CloudedCore.Decide(g, false, true) == CloudedCore.kSimsOn, "venue lift keeps the Sim rules");
        g = Clear(); g.PurchasableVenue = 1; g.Resort = 0;
        Check(!CloudedCore.AllReasons(g, false, true).Contains(CloudedCore.kPurchasable) && CloudedCore.AllReasons(g, false, false).Contains(CloudedCore.kPurchasable), "AllReasons follows the venue lift");
        Check(CloudedCore.kApiVersion == 12, "api version 12");

        // vacant homes later: only a known-vacant residential lot; occupied or unknown occupancy stays must-load
        g = Clear(); g.Residential = 1;
        Check(CloudedCore.Decide(g) == CloudedCore.kResidential && CloudedCore.Decide(g, true) == CloudedCore.kCloudable, "vacant home later");
        g.Occupied = 1; Check(CloudedCore.Decide(g, true) == CloudedCore.kResidential, "occupied home stays");
        g.Occupied = -1; Check(CloudedCore.Decide(g, true) == CloudedCore.kResidential, "occupancy unknown stays");
        g = Clear(); g.Residential = 1; g.ScriptRefers = 1; Check(CloudedCore.Decide(g, true) == CloudedCore.kScriptRefers, "script ref wins over vacant later");
        g = Clear(); g.Residential = 1; g.HouseholdHome = 1; Check(CloudedCore.Decide(g, true) == CloudedCore.kHome, "household home never later");
        g = Clear(); g.Residential = 1; g.PinnedObject = "x"; Check(CloudedCore.Decide(g, true) == CloudedCore.kPinned, "vacant home with pin stays");

        // O1 (docs/370 12.1): MailCarrier / NewspaperDelivery answer yes by default for every lot; that default must not refuse
        string[] mail = { "MailCarrier", "Service", "Object" }, news = { "NewspaperDelivery", "Service" }, other = { "Repo", "Service" };
        Check(CloudedCore.ServiceDefaultIgnored("MailCarrier") && CloudedCore.ServiceDefaultIgnored("NewspaperDelivery") && !CloudedCore.ServiceDefaultIgnored("Repo") && !CloudedCore.ServiceDefaultIgnored(null), "service defaults ignored: the two");
        Check(!CloudedCore.ServiceCounts(mail, false, true) && !CloudedCore.ServiceCounts(news, false, true), "default yes of MailCarrier / NewspaperDelivery does not count");
        Check(CloudedCore.ServiceCounts(mail, true, true) && CloudedCore.ServiceCounts(news, true, false), "an explicit request of those services still counts");
        Check(CloudedCore.ServiceCounts(other, false, true) && !CloudedCore.ServiceCounts(other, false, false), "other services answer as is");
        // a lot with only the two default services and nothing else: cloudable; fold as CldServiceRefers does
        bool refers = CloudedCore.ServiceCounts(mail, false, true) || CloudedCore.ServiceCounts(news, false, true) || CloudedCore.ServiceCounts(other, false, false);
        g = Clear(); g.ScriptRefers = refers ? 1 : 0;
        Check(CloudedCore.Decide(g) == CloudedCore.kCloudable, "lot with only default services decides cloudable");
        refers = refers || CloudedCore.ServiceCounts(other, true, true);
        g.ScriptRefers = refers ? 1 : 0; Check(CloudedCore.Decide(g) == CloudedCore.kScriptRefers, "a real service request refuses");

        // O2(a): the nine IRoleGiver classes pin their lot
        foreach (string rg in new string[] { "Piano", "ShoppingRegister", "BaristaBar", "ShowStage", "FutureFoodSynthesizer", "StylingStation", "TattooChair", "KissingBooth", "BotShopRegister" })
            Check(CloudedCore.PinClass(rg), "role giver pinned: " + rg);
        Check(!CloudedCore.PinClass("Chair") && !CloudedCore.PinClass("Stereo"), "role-giver pins do not widen");

        // AllReasons: every failing rule, same first answer as Decide
        g = Clear(); g.SimsOn = 1; g.Residential = 1; g.PinnedObject = "x";
        List<int> all = CloudedCore.AllReasons(g, false);
        Check(all.Count == 3 && all[0] == CloudedCore.kSimsOn && all[1] == CloudedCore.kResidential && all[2] == CloudedCore.kPinned, "all reasons listed in rule order");
        Check(all[0] == CloudedCore.Decide(g), "first reason = Decide");
        g = Clear(); g.Residential = 1; Check(CloudedCore.AllReasons(g, true).Count == 0, "vacant home later: no reason left");
        g = Clear(); g.CameraNear = -1; g.Objects = 0; all = CloudedCore.AllReasons(g, false);
        Check(all.Count == 2 && all[0] == CloudedCore.kUnknownFact && all[1] == CloudedCore.kNoObjects && all[0] == CloudedCore.Decide(g), "unknown fact and empty lot both named");
        g = Clear(); g.WorldLot = 1; Check(CloudedCore.AllReasons(g, false).Count == 1, "world lot stops at once");
        Check(CloudedCore.AllReasons(null, false)[0] == CloudedCore.kUnknownFact, "null facts: unknown");
        Check(CloudedCore.AllReasons(Clear(), false).Count == 0, "clear lot: no reasons");

        // lot rectangle distance: inside 0, edge distance, crossed corner order, rotated lot
        float[] xs = { 0, 20, 20, 0 }, zs = { 0, 0, 30, 30 };
        Check(CloudedCore.RectDist(xs, zs, 10, 10) == 0f, "rect inside");
        Check(Math.Abs(CloudedCore.RectDist(xs, zs, 25, 10) - 5) < 1e-4, "rect side");
        Check(Math.Abs(CloudedCore.RectDist(xs, zs, 23, 34) - 5) < 1e-4, "rect corner");
        float[] cx = { 0, 20, 0, 20 }, cz = { 0, 30, 30, 0 };
        Check(Math.Abs(CloudedCore.RectDist(cx, cz, 25, 10) - 5) < 1e-4 && CloudedCore.RectDist(cx, cz, 10, 10) == 0f, "rect crossed order");
        float[] rx = { 0, 10, 0, -10 }, rz = { -10, 0, 10, 0 };   // 45 degree diamond
        Check(CloudedCore.RectDist(rx, rz, 0, 0) == 0f && Math.Abs(CloudedCore.RectDist(rx, rz, 10, 10) - (float)Math.Sqrt(50)) < 1e-3, "rect rotated");
        // the rectangle is never farther than the P1 centre-minus-64 m rule for a 64 m lot
        float[] bx = { 0, 64, 64, 0 }, bz = { 0, 0, 64, 64 };
        Check(CloudedCore.RectDist(bx, bz, 300, 32) <= (float)Math.Sqrt(268 * 268) , "rect never farther than centre distance");

        // reload plan: same world file = born checked; changed or unknown = refill (never empty); lot gone = gone
        Check(CloudedCore.ReloadPlan(100, 7, 100, 7, true) == CloudedCore.kPlanBornChecked, "plan same file");
        Check(CloudedCore.ReloadPlan(100, 7, 101, 7, true) == CloudedCore.kPlanRefill, "plan size changed");
        Check(CloudedCore.ReloadPlan(100, 7, 100, 8, true) == CloudedCore.kPlanRefill, "plan time changed");
        Check(CloudedCore.ReloadPlan(0, 0, 0, 0, true) == CloudedCore.kPlanRefill, "plan unknown facts refill");
        Check(CloudedCore.ReloadPlan(100, 7, 100, 7, false) == CloudedCore.kPlanGone, "plan lot gone");
        // §31: architecture objects (Stairs, Pool) made before the page-in pair with the layer copy of the same class at the same spot
        {
            string St = "Sims3.Gameplay.Core.Stairs", Po = "Sims3.Gameplay.Pools.Pool";
            int[] r = CloudedCore.ArchTwins(new string[] { St, St, Po }, new float[] { 1, 0, 1, 5, 3, 5, 9, 0, 9 }, new int[] { 0, 1, 0 },
                new string[] { Po, St, St }, new float[] { 9, 0, 9.02f, 5, 3, 5, 1, 0, 1 }, new int[] { 0, 1, 0 });
            Check(r[0] == 2 && r[1] == 1 && r[2] == 0, "each layer copy pairs with its own spot");
            r = CloudedCore.ArchTwins(new string[] { St }, new float[] { 1, 0, 1 }, new int[] { 0 }, new string[] { St }, new float[] { 1.1f, 0, 1 }, new int[] { 0 });
            Check(r[0] == -1, "0.1 m away: no pair (differs)");
            r = CloudedCore.ArchTwins(new string[] { St }, new float[] { 1, 0, 1 }, new int[] { 0 }, new string[] { Po }, new float[] { 1, 0, 1 }, new int[] { 0 });
            Check(r[0] == -1, "other class at the spot: no pair");
            r = CloudedCore.ArchTwins(new string[] { St }, new float[] { 1, 0, 1 }, new int[] { 0 }, new string[] { St }, new float[] { 1, 0, 1 }, new int[] { 1 });
            Check(r[0] == -1, "other level: no pair");
            r = CloudedCore.ArchTwins(new string[] { St }, new float[] { 1, 0, 1 }, new int[] { 0 }, new string[] { St, St }, new float[] { 1, 0, 1, 1, 0, 1 }, new int[] { 0, 0 });
            Check(r[0] == 0 && r[1] == -1, "one pre-existing object pairs once (a second copy stays, differs)");
            r = CloudedCore.ArchTwins(new string[0], new float[0], new int[0], new string[] { St }, new float[] { 1, 0, 1 }, new int[] { 0 });
            Check(r[0] == -1, "no architecture object kept: nothing dropped");
        }
        // §38 G1: world-builder data of a dropped layer twin (world-file id) moves to the kept twin's id
        {
            var d = new Dictionary<string, Dictionary<int, string>> { { "Stairs", new Dictionary<int, string> { { 7, "hidden" } } }, { "Pool", new Dictionary<int, string> { { 8, "x" } } } };
            Check(CloudedCore.Rekey(d, 7, 70, false) == 1 && d["Stairs"].ContainsKey(7), "check pass counts, moves nothing");
            Check(CloudedCore.Rekey(d, 7, 70, true) == 1 && d["Stairs"][70] == "hidden" && !d["Stairs"].ContainsKey(7), "apply moves the entry to the kept id");
            Check(d["Pool"].Count == 1 && d["Pool"][8] == "x", "other ids untouched");
            d["Stairs"][9] = "a"; d["Stairs"][90] = "b";
            Check(CloudedCore.Rekey(d, 9, 90, false) == -1 && d["Stairs"][9] == "a", "kept id already has data: conflict, nothing moved");
            Check(CloudedCore.Rekey(d, 5, 50, true) == 0, "no data for the layer copy: nothing to move");
            Check(CloudedCore.Rekey<int, string>(null, 1, 2, true) == 0, "no data dictionary: 0");
        }
        // §30: a dock's houseboat hull and gangway pin (IP rerun3: born docks left houseboat homes without hull or port)
        Check(CloudedCore.PinClass("Houseboat") && CloudedCore.PinClass("Gangway"), "houseboat hull and gangway pin");
        Check(!CloudedCore.PinLifted("Houseboat", true, true) && !CloudedCore.PinLifted("Gangway", true, true), "houseboat pins never lifted");
        Check(CloudedCore.PinLifted("MooringPost", true, true), "mooring post lift stays");
        // §30: the check waits for the replay's destroyed data objects to leave the lot, then a hard cap
        Check(!CloudedCore.CheckAfterReplay(6, 1), "data object still on the lot: wait");
        Check(CloudedCore.CheckAfterReplay(6, 0), "no data object left: check");
        Check(!CloudedCore.CheckAfterReplay(2 * CloudedCore.kCheckMaxPasses, 1), "§41.6: 2x the cap with a data object left: still waiting (gapbc BP differs)");
        Check(CloudedCore.CheckAfterReplay(CloudedCore.kWbdMaxPasses, 1), "ceiling: checked anyway (caller logs wbd-pending)");

        // slack bank (P2 fill): light ticks deposit at most 8 ms, a heavy tick empties the positive bank, debt stays
        double bank = 0;
        Check(!CloudedCore.SlackStep(ref bank, 10, 20) && Math.Abs(bank - 8) < 1e-9, "light tick deposits the 8 ms cap");
        Check(CloudedCore.SlackStep(ref bank, 30, 10) && Math.Abs(bank - 11) < 1e-9, "slack 3 ms, bank covers 10 ms");
        Check(!CloudedCore.SlackStep(ref bank, 40, 1) && bank == 0, "heavy tick: nothing starts, bank emptied");
        bank = -5; Check(!CloudedCore.SlackStep(ref bank, 50, 1) && bank == -5, "heavy tick keeps the debt");
        Check(!CloudedCore.SlackStep(ref bank, 25, 4) && Math.Abs(bank - 3) < 1e-9 && CloudedCore.SlackStep(ref bank, 25, 4), "light ticks repay the debt first");
        bank = CloudedCore.kSlackBankMaxMs; Check(CloudedCore.SlackStep(ref bank, 1, 1e9), "a lot past the bank's top starts once the bank is full");
        bank = 0; Check(!CloudedCore.SlackStep(ref bank, 0, 0), "no tick time = heavy");

        // mark facts: household, camera and active facts decided live; lot facts kept
        g = Clear(); g.HouseholdKnown = 0; g.CameraNear = 1; g.ActiveLot = 1;
        CloudedCore.MarkFacts(g); Check(CloudedCore.Decide(g) == CloudedCore.kCloudable, "mark facts: no household yet, cloudable on lot facts");
        g.SimsOn = 1; Check(CloudedCore.Decide(g) == CloudedCore.kSimsOn, "mark facts keep a Sim on the lot");
        g = Clear(); g.WorldLot = 1; CloudedCore.MarkFacts(g); Check(CloudedCore.Decide(g) == CloudedCore.kWorldLot, "mark facts leave a world lot");

        // class census: order-free, content-sensitive
        uint h1 = CloudedCore.ClassCensus(new List<string> { "A.Chair", "B.Table" }), h2 = CloudedCore.ClassCensus(new List<string> { "B.Table", "A.Chair" });
        Check(h1 == h2 && h1 != CloudedCore.ClassCensus(new List<string> { "A.Chair", "B.Table", "B.Table" }) && h1 != CloudedCore.ClassCensus(new List<string> { "A.ChairB.Table" }), "class census");

        // docs/370 §13: the rerun5 vacant census e0d1208f is Mailbox + TrashcanOutside (EnsureLotObjects' pair)
        Check(CloudedCore.ClassCensus(new List<string> { "Sims3.Gameplay.Core.Mailbox", "Sims3.Gameplay.Objects.Miscellaneous.TrashcanOutside" }) == 0xe0d1208fu, "census e0d1208f = Mailbox + TrashcanOutside");
        Check(CloudedCore.EnsureOnly(2, 2), "a lot of only EnsureLotObjects' objects: no gain");
        Check(!CloudedCore.EnsureOnly(3, 2), "one other object: the lot is worth a mark");
        Check(!CloudedCore.EnsureOnly(0, 0), "an empty lot is not ensure-only");
        // docs/370 §14 rerun6: the check waits for script init (lot queries saw 0 of 2 objects in the page-in call)
        Check(!CloudedCore.CheckReady(1, 2, 2), "the page-in pass itself is never checked (init runs in the next simulate pass)");
        Check(!CloudedCore.CheckReady(2, 0, 2), "objects not visible to lot queries yet: wait");
        Check(CloudedCore.CheckReady(2, 2, 2), "all objects visible after two passes: check");
        Check(CloudedCore.CheckReady(3, 3, 2), "more visible than native (a Sim walked on): check");
        Check(CloudedCore.CheckReady(CloudedCore.kCheckMaxPasses, 0, 2), "never visible: checked at the pass cap (logged as differs)");
        Check(!CloudedCore.CheckReady(CloudedCore.kCheckMaxPasses - 1, 0, 2), "below the cap: still waiting");
        Check(CloudedCore.ClassList(new List<string> { "B.Tv", "A.Bed", "B.Tv" }) == "Bed,Tvx2", "class list sorted, counted, short names");
        // docs/370 §23: rerun5 BP "mark blockers" was 471 chars and lost its sole-blocker tail at DiagLine's 470
        string blk = "cloudedborn: mark blockers world NewDowntownWorld " + new string('x', 400) + "| sole blocker: pinned object world builder data 1, ";
        List<string> pcs = CloudedCore.DiagPieces(blk, CloudedCore.kDiagMax);
        string joined = pcs[0];
        bool fit = pcs[0].Length <= CloudedCore.kDiagMax;
        for (int i = 1; i < pcs.Count; i++) { fit &= pcs[i].Length <= CloudedCore.kDiagMax && pcs[i].StartsWith("+ "); joined += pcs[i].Substring(2); }
        Check(pcs.Count == 2 && fit && joined == blk, "long mark line: every piece fits, the tail (sole blocker) survives");
        Check(CloudedCore.DiagPieces("short", CloudedCore.kDiagMax).Count == 1 && CloudedCore.DiagPieces("short", CloudedCore.kDiagMax)[0] == "short", "short line: one piece, unchanged");
        List<string> exact = CloudedCore.DiagPieces(new string('y', 470), 470);
        Check(exact.Count == 1, "470 chars exactly: one piece");
        List<string> three = CloudedCore.DiagPieces(new string('z', 1000), 470);
        Check(three.Count == 3 && three[1].Length == 470 && three[2] == "+ " + new string('z', 1000 - 470 - 468), "1000 chars: three pieces, nothing lost");
        // docs/370 §16: terrain ponds (LotPond) on a born lot are lot content, not foreign (rerun8 -7 on 3 pond lots)
        Check(CloudedCore.WorldContentOnly(1, 0, 1), "one pond only: world content");
        Check(CloudedCore.WorldContentOnly(4, 2, 2), "placeholders plus ponds: world content");
        Check(!CloudedCore.WorldContentOnly(3, 0, 2), "one object besides the ponds: foreign");
        Check(!CloudedCore.WorldContentOnly(0, 0, 0), "an empty lot is not world-content-only");
        Check(CloudedCore.WorldContentOnly(2, 2, 0) == CloudedCore.EnsureOnly(2, 2), "no ponds: same answer as EnsureOnly");
        // docs/370 §17: script spawns (rerun9: WeatherStone on 0xF57B0023FE0B9190) stay beside the layer when script sees them all
        Check(CloudedCore.KeepBeside(1, 0, 0, 1, false), "one WeatherStone (rerun9 game 1): kept, page in");
        Check(!CloudedCore.KeepBeside(2, 0, 0, 1, false), "a native object script does not see yet (rerun9 game 2): stays born on the first try");
        Check(CloudedCore.KeepBeside(5, 2, 2, 1, false), "placeholders, ponds and a spawn");
        Check(!CloudedCore.KeepBeside(0, 0, 0, 0, false), "an empty lot needs no keep");
        Check(CloudedCore.KeepBeside(3, 1, 2, 0, false) == CloudedCore.WorldContentOnly(3, 1, 2), "no spawns: same answer as WorldContentOnly");
        // docs/370 §22: rerun14 lot 0x0908001F397A8970 native 2 / script 1 (WeatherStone) for 20 min; 0x0908001D2809F2B0 native 3 / stone + pond
        Check(CloudedCore.KeepBeside(2, 0, 0, 1, true), "retry: a native-only object stays beside the layer (rerun14 stone lot)");
        Check(CloudedCore.KeepBeside(3, 0, 1, 1, true), "retry: stone, pond and a native-only object");
        Check(CloudedCore.KeepBeside(2, 0, 0, 2, true), "retry: all seen still pages in");
        Check(!CloudedCore.KeepBeside(1, 0, 0, 2, true), "retry: script sees more than native: stays born");
        Check(!CloudedCore.KeepBeside(0, 0, 0, 0, true), "retry: empty lot needs no keep");
        // §33: hidden objects as the lot holds them now, capped at the page-in count
        Check(CloudedCore.HiddenNow(2, 1 + 1 + 6 + 16, 1 + 6 + 16) == 1, "rerun19 stone lot: hidden 2 at the page-in, 1 now: counts 1 (objects 16/16, not 15)");
        Check(CloudedCore.HiddenNow(1, 1 + 26, 26) == 1, "hidden still there: unchanged");
        Check(CloudedCore.HiddenNow(1, 2 + 26, 26) == 1, "a new native-only object after the page-in: not hidden, the count differs");
        Check(CloudedCore.HiddenNow(0, 1 + 26, 26) == 0, "nothing kept hidden: none subtracted");
        Check(CloudedCore.HiddenNow(2, 25, 26) == 0, "script sees more than native: none subtracted");
        Check(CloudedCore.HiddenNow(2, -1, 26) == 0, "unreadable native count: none subtracted");
        List<string> kept = new List<string> { "G.WeatherStone" };
        Check(CloudedCore.SpawnTwins(new List<string> { "G.PlantBoxwood", "G.TreePalmDate", "G.WeatherStone" }, kept) == 0, "stone of no layer class: no twin");
        Check(CloudedCore.SpawnTwins(new List<string> { "G.WeatherStone", "G.PlantBoxwood", "G.WeatherStone" }, kept) == 1, "the layer brought the spawn's class too: twin");
        Check(CloudedCore.SpawnTwins(new List<string> { "G.Chair" }, new List<string>()) == 0, "nothing kept: no twin");
        // class diff of a differing page-in (rerun8 -21: one Ingredient fewer)
        List<string> mk = new List<string> { "G.Ingredient", "G.Ingredient", "G.PlantBoxwood", "G.LotPond" };
        Check(CloudedCore.ClassDiff(mk, new List<string> { "G.Ingredient", "G.PlantBoxwood", "G.LotPond" }) == "missing Ingredient", "diff names the missing class");
        Check(CloudedCore.ClassDiff(mk, new List<string> { "G.Ingredient", "G.Ingredient", "G.PlantBoxwood", "G.LotPond", "G.Chair" }) == "extra Chair", "diff names an extra class");
        Check(CloudedCore.ClassDiff(mk, new List<string> { "G.PlantBoxwood", "G.Chair", "G.LotPond" }) == "missing Ingredientx2; extra Chair", "diff both ways, counted");
        Check(CloudedCore.ClassDiff(mk, new List<string>(mk)) == "", "equal lists: empty diff");

        // docs/370 §37: level diff, session top classes, the end summary line
        List<string> lm = new List<string> { "G.Stairs@L0", "G.Stairs@L1", "G.Mailbox@L0" };
        Check(CloudedCore.LevelDiff(lm, new List<string> { "G.Stairs@L0", "G.Stairs@L1", "G.Stairs@L1", "G.Stairs@L1", "G.Mailbox@L0" }) == "+Stairs@L1 x2", "level diff: two extra Stairs on level 1");
        Check(CloudedCore.LevelDiff(lm, new List<string> { "G.Stairs@L0", "G.Chair@L2", "G.Mailbox@L0" }) == "+Chair@L2,-Stairs@L1", "level diff both ways, signed, sorted");
        Check(CloudedCore.LevelDiff(lm, new List<string>(lm)) == "", "level diff equal: empty");
        Dictionary<string, int> top = new Dictionary<string, int>(); top["+Stairs@L1"] = 3; top["-Mailbox@L0"] = 1; top["+Chair@L2"] = 3;
        Check(CloudedCore.TopTokens(top, 2) == "+Chair@L2 x3,+Stairs@L1 x3", "top classes: most frequent first, ties by name, capped");
        Check(CloudedCore.TopTokens(new Dictionary<string, int>(), 5) == "none", "no diff classes: none");
        Check(CloudedCore.Summary("IslaParadiso", 24, 22, 2, 0, 1, 2, 0, 3, "+Stairs@L1 x2") == "clouded summary: world=IslaParadiso lots=24 equal=22 differs=2 pending=0 kept=1 hidden=2 twins=0 unpaired=3 classes=+Stairs@L1 x2", "summary line keys");
        // docs/370 §43.6 G6: daily 3:00 cleanup runs missed while born (tph 100 ticks per hour, tick 0 = day start)
        Check(CloudedCore.DailyRunsBetween(800, 2600, 100, 3.0) == 0, "day 0 8:00 to day 1 2:00: no 3:00 passed");
        Check(CloudedCore.DailyRunsBetween(800, 2700, 100, 3.0) == 1, "3:00 exactly at t1 counts (alarm fired)");
        Check(CloudedCore.DailyRunsBetween(300, 2600, 100, 3.0) == 0, "3:00 exactly at t0 does not count");
        Check(CloudedCore.DailyRunsBetween(800, 800 + 2400 * 5, 100, 3.0) == 5, "five days: five runs");
        Check(CloudedCore.DailyRunsBetween(2600, 800, 100, 3.0) == 0 && CloudedCore.DailyRunsBetween(0, 5000, 0, 3.0) == 0, "backwards clock / no tick rate: none");
        CatchUp();
        Hooks();
        Console.WriteLine(sFails == 0 ? "cloudedcensus selftest: PASS" : "cloudedcensus selftest: " + sFails + " FAIL");
        Environment.Exit(sFails == 0 ? 0 : 1);
    }
}

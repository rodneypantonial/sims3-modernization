using System;
using System.Collections.Generic;
using Ts3Fixes;

// Offline check of the Sim-blocked unload rules (mods/ts3fixes/src/UnloadDesimCore.cs, docs/370 §42).
static class UnloadDesimTest
{
    static int fails;
    static void Eq(object want, object got, string what) { if (!Equals(want, got)) { fails++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); } }

    static CloudedCore.LotFacts NpcHome()
    {
        CloudedCore.LotFacts f = new CloudedCore.LotFacts();
        f.WorldLot = f.ActiveLot = f.HouseholdHome = f.HouseholdProperty = f.Houseboat = f.HouseholdNear = f.CameraNear = CloudedCore.kNo;
        f.ScriptRefers = f.FutureWorld = f.PurchasableVenue = f.UntaggedVenue = f.TombOrShell = CloudedCore.kNo;
        f.HouseholdKnown = CloudedCore.kYes;
        f.SimsOn = f.SimRefers = f.Residential = f.Occupied = CloudedCore.kYes;   // NPC residents at home (docs/370 §23)
        f.Objects = 40; f.ObjectsScanned = CloudedCore.kYes;
        return f;
    }

    static int Main()
    {
        // mark / live rules: the four NPC-home rules lift only with DesimClear = yes
        CloudedCore.LotFacts f = NpcHome();
        Eq(CloudedCore.kSimsOn, CloudedCore.Decide(f, true), "stub off: Sim on lot refuses");
        f.DesimClear = CloudedCore.kYes;
        Eq(CloudedCore.kCloudable, CloudedCore.Decide(f, true), "stub clear: NPC home cloudable");
        Eq(0, CloudedCore.AllReasons(f, true).Count, "AllReasons agrees");
        f.CameraNear = CloudedCore.kYes;
        Eq(CloudedCore.kCameraNear, CloudedCore.Decide(f, true), "other rules still hold");
        f = NpcHome(); f.DesimClear = CloudedCore.kYes; f.HouseholdHome = CloudedCore.kYes;
        Eq(CloudedCore.kHome, CloudedCore.Decide(f, true), "household home never lifted");
        f = NpcHome(); f.DesimClear = CloudedCore.kYes; f.ScriptRefers = CloudedCore.kYes;
        Eq(CloudedCore.kScriptRefers, CloudedCore.Decide(f, true), "role/situation not lifted");
        f = NpcHome(); f.DesimClear = CloudedCore.kUnknown;
        Eq(CloudedCore.kSimsOn, CloudedCore.Decide(f, true), "unknown clear = not lifted");

        // per-Sim: household / selected never touched, unknown scope = household
        Eq(UnloadDesimCore.kKeep, UnloadDesimCore.Classify(true, true, true, false, false, false, false), "household Sim on lot keeps the lot");
        Eq(UnloadDesimCore.kKeep, UnloadDesimCore.Classify(false, false, true, false, false, false, false), "unknown scope counts as household");
        Eq(UnloadDesimCore.kKeep, UnloadDesimCore.Classify(true, true, false, true, false, false, false), "household resident elsewhere keeps the lot");
        Eq(UnloadDesimCore.kDestroy, UnloadDesimCore.Classify(false, true, true, true, false, false, false), "unseen NPC on lot: destroy");
        Eq(UnloadDesimCore.kWalkOff, UnloadDesimCore.Classify(false, true, true, true, false, true, false), "seen NPC on lot: walk off (no wait)");
        Eq(UnloadDesimCore.kWalkOff, UnloadDesimCore.Classify(false, true, false, false, true, true, false), "seen NPC heading, before clouding: walk off");
        Eq(UnloadDesimCore.kPageIn, UnloadDesimCore.Classify(false, true, false, false, true, false, true), "heading to a clouded lot: page in");
        Eq(UnloadDesimCore.kIgnore, UnloadDesimCore.Classify(false, true, false, true, false, false, true), "NPC resident away: LotHome alone loads nothing");
        Eq(UnloadDesimCore.kIgnore, UnloadDesimCore.Classify(false, true, false, false, false, true, true), "unrelated Sim");

        List<int> a = new List<int>(new int[] { UnloadDesimCore.kDestroy, UnloadDesimCore.kWalkOff });
        Eq(true, UnloadDesimCore.LotClear(a), "walk-offs do not hold the lot");
        a.Add(UnloadDesimCore.kKeep);
        Eq(false, UnloadDesimCore.LotClear(a), "a kept Sim holds the lot");
        Eq(false, UnloadDesimCore.LotClear(new List<int>(new int[] { UnloadDesimCore.kPageIn })), "a page-in holds the lot");

        // cancel -> walk off -> de-instantiate, with the 2 s ceiling
        Eq(UnloadDesimCore.kWait, UnloadDesimCore.WalkStep(500, true, false, false, false), "seen, under ceiling: wait");
        Eq(UnloadDesimCore.kDoneDestroy, UnloadDesimCore.WalkStep(800, true, false, true, false), "unseen: destroy");
        Eq(UnloadDesimCore.kDoneFade, UnloadDesimCore.WalkStep(2000, true, false, false, false), "ceiling: EA fade");
        Eq(UnloadDesimCore.kDoneFade, UnloadDesimCore.WalkStep(10, true, false, false, true), "walk failed: EA fade");
        Eq(UnloadDesimCore.kDoneHousehold, UnloadDesimCore.WalkStep(3000, true, true, true, false), "became household: hands off");
        Eq(UnloadDesimCore.kDoneGone, UnloadDesimCore.WalkStep(100, false, false, false, false), "already gone");

        // docs/385 far hand-off: scope first, never both, exclusions, T4 age / career, seen -> stub
        Eq(UnloadDesimCore.kRefScope, UnloadDesimCore.TakeRule(false, false, 0, true, true, false, false), "household / selected / unknown scope never taken");
        Eq(UnloadDesimCore.kRefScope, UnloadDesimCore.TakeRule(false, true, 3, false, false, true, false), "scope wins over every other reason");
        Eq(UnloadDesimCore.kRefBoth, UnloadDesimCore.TakeRule(true, true, 0, true, true, false, false), "stub owns it: never both");
        Eq(UnloadDesimCore.kRefExcl, UnloadDesimCore.TakeRule(true, false, 8, true, true, false, false), "far exclusion (pregnant): stub");
        Eq(UnloadDesimCore.kRefAgeCareer, UnloadDesimCore.TakeRule(true, false, 0, false, true, false, false), "elder / teen: stub");
        Eq(UnloadDesimCore.kRefAgeCareer, UnloadDesimCore.TakeRule(true, false, 0, true, false, false, false), "Medical / LawEnforcement: stub");
        Eq(UnloadDesimCore.kRefSeen, UnloadDesimCore.TakeRule(true, false, 0, true, true, true, false), "seen: stub walks it off");
        Eq(UnloadDesimCore.kTakeOk, UnloadDesimCore.TakeRule(true, false, 0, true, true, false, false), "unseen eligible NPC: far takes it");
        // 1208n loop: an unseen NPC inside R_far + gap is FS-16's at once again (MustWake KNear) -> the stub takes it
        Eq(UnloadDesimCore.kRefSeen, UnloadDesimCore.TakeRule(true, false, 0, true, true, false, true), "unseen but near (inside R_far + gap): stub");
        Eq(UnloadDesimCore.kRefScope, UnloadDesimCore.TakeRule(false, false, 0, true, true, false, true), "near never lifts scope");
        Eq(UnloadDesimCore.kRefExcl, UnloadDesimCore.TakeRule(true, false, 8, true, true, false, true), "near after the exclusions");
        Eq(true, UnloadDesimCore.HoldStays(50001, 45000, 5000), "hold stays past R_far + gap");
        Eq(false, UnloadDesimCore.HoldStays(50000, 45000, 5000), "exactly R_far + gap: near");
        Eq(false, UnloadDesimCore.HoldStays(45000, 45000, 5000), "at R_far (MustWake wakes): near");
        Eq(false, UnloadDesimCore.HoldStays(47000, 45000, 5000), "inside the gap: near");
        Eq(UnloadDesimCore.kPendWait, UnloadDesimCore.PendStep(1, true), "fading: wait");
        Eq(UnloadDesimCore.kPendHeld, UnloadDesimCore.PendStep(0.5, false), "gone: held far");
        Eq(UnloadDesimCore.kPendHeld, UnloadDesimCore.PendStep(9, false), "gone late: still held far");
        Eq(UnloadDesimCore.kPendStub, UnloadDesimCore.PendStep(3, true), "take window over: stub");
        // docs/370 §42.4 reinstate at load
        Eq(UnloadDesimCore.kRsYes, UnloadDesimCore.Reinstate(false, false, false, false, false, false), "NPC resident, loaded home, no Sim: reinstate");
        Eq(UnloadDesimCore.kRsHasSim, UnloadDesimCore.Reinstate(true, true, true, true, true, true), "has a Sim: nothing to do");
        for (int lr = UnloadDesimCore.kRsYes; lr <= UnloadDesimCore.kRsOdd; lr++)
            Eq(lr == 3 || lr == 4 ? 0 : 1, UnloadDesimCore.LaterEnds(lr) ? 1 : 0, "later reinstate waits only for a clouded home or an away resident: " + lr);
        Eq(UnloadDesimCore.kRsScope, UnloadDesimCore.Reinstate(false, true, false, false, false, false), "household / selected / unknown scope: EA's");
        Eq(UnloadDesimCore.kRsScope, UnloadDesimCore.Reinstate(false, true, true, true, true, true), "scope wins over every other reason");
        Eq(UnloadDesimCore.kRsClouded, UnloadDesimCore.Reinstate(false, false, true, false, false, false), "clouded home: stays de-simmed");
        Eq(UnloadDesimCore.kRsAway, UnloadDesimCore.Reinstate(false, false, false, true, false, false), "away (boarding school / vacation / passport / placeholder)");
        Eq(UnloadDesimCore.kRsDead, UnloadDesimCore.Reinstate(false, false, false, false, true, false), "dead or invalid");
        Eq(UnloadDesimCore.kRsOdd, UnloadDesimCore.Reinstate(false, false, false, false, false, true), "role / genie / imaginary friend");
        Eq("clouded", UnloadDesimCore.RsName(UnloadDesimCore.kRsClouded), "reinstate reason name");
        Eq(true, UnloadDesimCore.ArmOn(true, false, false), "arm: save load in the home world (travel return included)");
        Eq(false, UnloadDesimCore.ArmOn(false, false, false), "arm: stub off");
        Eq(false, UnloadDesimCore.ArmOn(true, true, false), "arm: new game has no de-sims");
        Eq(false, UnloadDesimCore.ArmOn(true, false, true), "arm: never in a vacation / university / future world");
        Eq(UnloadDesimCore.kRtDone, UnloadDesimCore.AfterTry(true, 1), "made at the pass: done");
        Eq(UnloadDesimCore.kRtRetry, UnloadDesimCore.AfterTry(false, 1), "failed at the pass: retry next frame");
        Eq(UnloadDesimCore.kRtGiveUp, UnloadDesimCore.AfterTry(false, 2), "failed at the retry: give up (bounded)");
        Eq(UnloadDesimCore.kRtDone, UnloadDesimCore.AfterTry(true, 2), "made at the retry: done");
        Eq(" failed (retry next frame)", UnloadDesimCore.TryTail(UnloadDesimCore.kRtRetry), "retry tail");
        Eq(" failed (after retry)", UnloadDesimCore.TryTail(UnloadDesimCore.kRtGiveUp), "give-up tail");
        Eq("", UnloadDesimCore.TryTail(UnloadDesimCore.kRtDone), "done tail");
        Eq("rs 9", UnloadDesimCore.RsName(9), "reinstate unknown name");
        Eq(2, UnloadDesimCore.ReasonCode("recloud"), "reason code recloud");
        Eq(0, UnloadDesimCore.ReasonCode("x"), "unknown reason 0");

        // rerun-open-1209: NRaas RecoverMissingSimTask.Allowed refused only for a de-simmed NPC whose home is clouded or far-held
        Eq(true, UnloadDesimCore.RecoverRefused(true, false, false, true, false), "recover: clouded home refused");
        Eq(true, UnloadDesimCore.RecoverRefused(true, false, false, false, true), "recover: far-held refused");
        Eq(false, UnloadDesimCore.RecoverRefused(true, false, false, false, false), "recover: loaded home, NRaas decides");
        Eq(false, UnloadDesimCore.RecoverRefused(false, false, false, true, true), "recover: stub off, NRaas decides");
        Eq(false, UnloadDesimCore.RecoverRefused(true, true, false, true, true), "recover: has a Sim, NRaas decides");
        Eq(false, UnloadDesimCore.RecoverRefused(true, false, true, true, true), "recover: household / unknown scope, NRaas decides");
        // desimhome forcing: re-cloud a gone NPC's loaded home
        Eq(UnloadDesimCore.kHfYes, UnloadDesimCore.HomeForce(false, false, true, false, false), "homeforce: yes");
        Eq(UnloadDesimCore.kHfHasSim, UnloadDesimCore.HomeForce(true, true, false, true, true), "homeforce: has Sim first");
        Eq(UnloadDesimCore.kHfScope, UnloadDesimCore.HomeForce(false, true, true, false, false), "homeforce: scope");
        Eq(UnloadDesimCore.kHfNoHome, UnloadDesimCore.HomeForce(false, false, false, false, false), "homeforce: no home");
        Eq(UnloadDesimCore.kHfOut, UnloadDesimCore.HomeForce(false, false, true, true, false), "homeforce: home already out");
        Eq(UnloadDesimCore.kHfTried, UnloadDesimCore.HomeForce(false, false, true, false, true), "homeforce: tried once");

        // pre-save make (docs/handoff/desimsave-1211.md): 1 far, 2 stub-faded, 3 household, 4 both lists, 5 both lists and cannot be made
        System.Collections.Generic.Dictionary<ulong, bool> has = new System.Collections.Generic.Dictionary<ulong, bool>();
        List<ulong> tried = new List<ulong>(); int tries5 = 0;
        UnloadDesimCore.SaveCount n = UnloadDesimCore.SaveMake(new ulong[] { 1, 3, 4, 5 }, new ulong[] { 2, 4, 5 },
            delegate (ulong id) { return UnloadDesimCore.SaveDecide(has.ContainsKey(id), id == 3, false, false, false); },
            delegate (ulong id, int t) { tried.Add(id); if (id == 5) { tries5++; return false; } if (id == 2 && t == 1) return false; has[id] = true; return true; });
        Eq(4, n.Held, "save: held (4 once, household not)"); Eq(3, n.Made, "save: made"); Eq(1, n.Refused, "save: refused"); Eq(1, n.Left, "save: read back");
        Eq(true, has.ContainsKey(2), "save: second group made, on the retry"); Eq(false, tried.Contains(3), "save: household never touched"); Eq(3, tries5, "save: three tries");
        Eq(1, n.Skip[UnloadDesimCore.kRsScope], "save: household counted as scope");
        Eq(UnloadDesimCore.kRsAway, UnloadDesimCore.SaveDecide(false, false, true, false, false), "save: boarding school is EA's");
        Eq(UnloadDesimCore.kRsDead, UnloadDesimCore.SaveDecide(false, false, false, true, false), "save: dead is EA's");
        Eq(UnloadDesimCore.kRsOdd, UnloadDesimCore.SaveDecide(false, false, false, false, true), "save: pool / role is EA's");
        Eq(true, UnloadDesimCore.SaveRefuses(false, true), "save: game save refused"); Eq(false, UnloadDesimCore.SaveRefuses(false, false), "save: fine"); Eq(false, UnloadDesimCore.SaveRefuses(true, true), "save: travel never refused");
        Eq(true, UnloadDesimCore.SaveResume(true, false, false, true, false), "resume: far"); Eq(true, UnloadDesimCore.SaveResume(true, false, false, false, true), "resume: home out");
        Eq(false, UnloadDesimCore.SaveResume(true, false, false, false, false), "resume: home in"); Eq(false, UnloadDesimCore.SaveResume(true, true, false, true, true), "resume: household");
        Eq(false, UnloadDesimCore.SaveResume(true, false, true, true, true), "resume: seen"); Eq(false, UnloadDesimCore.SaveResume(false, false, false, true, true), "resume: not our Sim");
        Eq(true, UnloadDesimCore.LaterReady(true, false, false), "later: ready"); Eq(false, UnloadDesimCore.LaterReady(false, false, false), "later: no native answer");
        Eq(false, UnloadDesimCore.LaterReady(true, true, false), "later: sliced page-in"); Eq(false, UnloadDesimCore.LaterReady(true, false, true), "later: checks pending");

        // an NPC's items: never through EA's NPC purge, never dropped past the cap
        Eq(false, UnloadDesimCore.ItemBack(true, false), "item back: NPC, purgeable"); Eq(true, UnloadDesimCore.ItemBack(true, true), "item back: NPC, non-purgeable");
        Eq(true, UnloadDesimCore.ItemBack(false, false), "item back: not an NPC"); Eq(true, UnloadDesimCore.StashNoted(511), "stash: 512th noted"); Eq(false, UnloadDesimCore.StashNoted(512), "stash: full");

        Console.WriteLine(fails == 0 ? "unloaddesim: all cases pass" : "unloaddesim: " + fails + " FAIL");
        return fails == 0 ? 0 : 1;
    }
}

// docs/12387: when visitors are the only thing holding a far, unseen lot, the far take removes them first; the lot clouds in a
// LATER round, empty. Switch cloudedvisitorclear (off). Townies leave by the far take; strays, wild horses and off-duty service
// Sims by EA's cancel and fade (UdStart).
using Sims3.Gameplay.Objects.Beds;
using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Core = Ts3Fixes.CloudedVisitorClearCore;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        // EXTENSION POINT: another file adds a method for a type we block (sVcMethods.Add at apply time). Asked only for a Sim that is
        // NOT household / selected / unknown scope and that our own rules block. Default: nobody answers = blocks.
        public abstract class VcMethod
        {
            public abstract bool May(Sim s, Lot lot, Dictionary<Sim, bool> carriers);   // read only; a throw = block
            public abstract bool Remove(Sim s, Lot lot);   // true = the body is gone or going
        }
        static readonly List<VcMethod> sVcMethods = new List<VcMethod>();

        sealed class VcFarTake : VcMethod
        {
            public override bool May(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return VcOwn(s, lot, carriers) == Core.kMay; }
            public override bool Remove(Sim s, Lot lot)
            {
                // not UdHandOff: it falls back to EA cancel and fade when far refuses
                int refuse;
                FarTake t = FarSurface.TakeForUnload(s, lot.LotId, UnloadDesimCore.ReasonCode("visitor"), out refuse);
                return t == FarTake.Taken || t == FarTake.Pending;
            }
        }
        static readonly VcFarTake sVcFar = new VcFarTake();

        sealed class VcFadeTake : VcMethod
        {
            public override bool May(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return VcOwn(s, lot, carriers) == Core.kFade; }
            public override bool Remove(Sim s, Lot lot)
            {
                if (!sCbSaveHooked) return false;
                UdStart(s, lot);
                return s.HasBeenDestroyed || sUdFading.ContainsKey(s);   // the lot waits until the body is gone
            }
        }
        static readonly VcFadeTake sVcFade = new VcFadeTake();

        // a Sim without a household: our fade, with CqHousehold's answer (UdPlayer answers household for it)
        sealed class VcNoHhFade : VcMethod
        {
            public override bool May(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return s.SimDescription.Household == null && VcOwn(s, lot, carriers) == Core.kFade; }
            public override bool Remove(Sim s, Lot lot)
            {
                if (!sCbSaveHooked || s.SimDescription.Household != null) return false;
                UdFade(s, VcPlayer(s));
                return s.HasBeenDestroyed || sUdFading.ContainsKey(s);
            }
        }
        static readonly VcNoHhFade sVcNoHh = new VcNoHhFade();

        // the other Sim types leave by EA's own exit (docs/12392). Asked again: the state can have changed
        sealed class VcOtherType : VcMethod
        {
            public override bool May(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return OsAsk(s, lot, carriers).Act == OtherSimsCore.kLeave; }
            public override bool Remove(Sim s, Lot lot)
            {
                OsAnswer a = OsAsk(s, lot, OsCarriers(Sims3.Gameplay.Queries.GetObjects<Sim>()));
                return a.Act == OtherSimsCore.kLeave && OsLeave(s, lot, a);
            }
        }
        static readonly VcOtherType sVcOs = new VcOtherType();

        static int sVcSwitch = -1;
        static bool sVcSet;   // its own switch was on once in this process (never reset): "switch-lost" marks an off that is wrong for a queue
        static bool VcOn()
        {
            bool own = ShortcutOn("cloudedvisitorclear"), on = own && RtOn() && UhOn() && DrOn() && UdOn();
            if (own) sVcSet = true;
            int state = on ? 1 : sVcSet ? 2 : 0;
            if (sVcSwitch != state) { sVcSwitch = state; DiagLine("visitor-clear: switch=" + on); if (state == 2) DiagLine("visitor-clear: switch-lost"); }
            return on;
        }

        static readonly Dictionary<ulong, long> sVcCleared = new Dictionary<ulong, long>();   // SimDescriptionId -> us; Core.Stamp bounds it
        static readonly Dictionary<ulong, long> sVcTried = new Dictionary<ulong, long>();     // lot -> us of its last clear; dropped at lot-out
        static readonly Dictionary<ulong, int> sVcLot = new Dictionary<ulong, int>();        // lot -> Sims we removed there; dropped at lot-out
        static readonly Dictionary<ulong, int> sVcBlocked = new Dictionary<ulong, int>();    // lot -> last reason, so a line is printed once
        static readonly int[] sVcKept = new int[Core.kN];
        static int sVcLines, sVcKeyLines, sVcTaken, sVcLotsCleared, sVcLotsOut, sVcCapHits, sVcRefused;
        // Sims we removed, until they have a body again (the log's proof of the way back); dropped with sVcCleared
        static readonly Dictionary<ulong, KeyValuePair<SimDescription, Sim>> sVcGone = new Dictionary<ulong, KeyValuePair<SimDescription, Sim>>();
        static void VcReset() { sVcLoads++; sVcWhy.Clear(); sVcNoHhSince.Clear(); sVcGone.Clear(); sVcSwitch = -1; sVcCleared.Clear(); sVcTried.Clear(); sVcWatches = 0; sVcMade = 0; sVcBody = null; sDrWindowOld = false; sVcLot.Clear(); sVcBlocked.Clear(); Array.Clear(sVcKept, 0, sVcKept.Length); sVcLines = sVcKeyLines = sVcTaken = sVcLotsCleared = sVcLotsOut = sVcCapHits = sVcRefused = 0; }
        static void VcLog(string s) { if (sVcLines++ < 200) DiagLine("visitor-clear: " + s); }
        // leave and lot-out: the queues require them, so blocked / back lines must not use up their room
        static void VcKey(string s) { if (sVcKeyLines++ < 400) DiagLine("visitor-clear: " + s); }
        // animals never pick a clouded lot (BEp4WhHook.FindHook, ScGateHook.StrayHook). No redraw. A throw keeps EA's pick.
        static bool VcRefusePick(Lot lot, string who)
        {
            try
            {
                if (lot == null || !ShortcutOn("cloudedvisitorclear") || !HpClouded(lot.LotId)) return false;
                if (sVcRefused++ < 20) DiagLine("visitor-clear: pick-refused " + who + " lot=0x" + lot.LotId.ToString("X16"));   // own cap: never eats VcLog's
                return true;
            }
            catch (Exception) { return false; }
        }
        static string VcCounts()
        {
            string s = " taken=" + sVcTaken + " lots-cleared=" + sVcLotsCleared + " lots-out=" + sVcLotsOut + " cap=" + sVcCapHits + " nohh=" + sVcNoHhSince.Count + " kept";
            for (int i = 1; i < Core.kN; i++) if (sVcKept[i] > 0) s += " " + Core.Name(i) + "=" + sVcKept[i];
            return s;
        }

        static int VcOwn(Sim s, Lot lot, Dictionary<Sim, bool> carriers)
        {
            SimDescription d = s.SimDescription;
            Household hh = Household.ActiveHousehold;
            bool tied = false, situation = false, with = false, act = false, other = false;
            tied = OsTiedAsk(s, lot).Act != OtherSimsCore.kPass;   // docs/12392 section 6: a relationship alone does not hold
            List<Sim> players = new List<Sim>(hh.AllActors);
            VcActs(s, players, ref with, ref act);
            RtNcSituations(s, players, ref situation, ref with, ref other);
            if (RtNcShares(s, players)) with = true;
            long at; bool cleared = sVcCleared.TryGetValue(d.SimDescriptionId, out at);
            if (d.Household == null)
                return Core.AskNoHh(VcOdd(s, carriers) || other, tied || with || act, VcPlayer(s) || !TownieUnseenCut(s), VcHolds(s), VcNeeded(s, d),
                    Core.Again(cleared, (CbNowUs() - at) / 1e6));
            bool service = d.IsServicePerson || d.CreatedByService != null, horse = Sims3.Gameplay.PetSystems.WildHorses.IsWildHorse(d);
            bool pool = service || horse || d.IsStray, poolOk = false, holds = false, known = false;
            if (pool)
            {
                poolOk = service ? VcService(d) : d.IsStray || !GameUtils.IsOnVacation();
                if (poolOk) { holds = VcHolds(s); known = RvTied(d); }
            }
            bool far = !pool && TgFarRule(s) == UnloadDesimCore.kTakeOk, fade = !pool && !far && VcFadeable(s, d);
            if (fade) holds = VcCarries(s) || VcItemsLost(s);
            return Core.Ask(VcOdd(s, carriers) || other, tied || with || act, !TownieUnseen(s, null), d.IsDeer || d.IsRaccoon || d.IsUnicorn,
                pool, poolOk, holds, known, !pool && DrReturnable(d), far, fade,
                Core.Again(cleared, (CbNowUs() - at) / 1e6));
        }

        // something still holds the description. EA's Instantiate throws for a description without a household (it reads
        // Household.IsAlienHousehold after it made the body), so no holder of such a Sim can rebuild it: it stays
        static bool VcNeeded(Sim s, SimDescription d)
        {
            if (s.Service != null || d.AssignedRole != null || d.IsDead || d.IsGhost || d.DeathStyle != SimDescription.DeathType.None
                || (d.AgingState != null && d.AgingState.IsAgingInProgress())) return true;
            foreach (Service v in Sims3.Gameplay.Services.Services.AllServices)
                if (v.IsServiceAssigned(d) || v.IsSimDescriptionInPool(d)) return true;
            foreach (Sims3.Gameplay.PetSystems.PetPoolType t in Enum.GetValues(typeof(Sims3.Gameplay.PetSystems.PetPoolType)))
            {
                Sims3.Gameplay.PetSystems.PetPool p;
                if (Sims3.Gameplay.PetSystems.PetPoolManager.TryGetPetPool(t, out p, false) && p.SimDescriptionIds.Contains(d.SimDescriptionId)) return true;
            }
            return false;
        }

        // UdOdd without its ties (OsTiedAsk has those)
        static bool VcOdd(Sim s, Dictionary<Sim, bool> carriers)
        {
            return s.Parent != null || carriers.ContainsKey(s) || UdNoReturn(s)
                || Sim.SculptingTemporarySimDescriptionIDs.Contains(s.SimDescription.SimDescriptionId) || DhKeeps(s);
        }

        // off duty, no home, in an allowed pool and no other, assigned in no service
        static bool VcService(SimDescription d)
        {
            if (DsHome(d) != null) return false;
            bool found = false;
            foreach (Service v in Sims3.Gameplay.Services.Services.AllServices)
            {
                if (v.IsServiceAssigned(d)) return false;
                if (!v.IsSimDescriptionInPool(d)) continue;
                if (!Core.Allowed(v.ServiceType.ToString())) return false;
                found = true;
            }
            return found;
        }

        static bool VcHolds(Sim s) { return s.Inventory.FindAll<IGameObject>(false).Count > 0 || VcCarries(s); }
        static bool VcCarries(Sim s) { return s.GetObjectInRightHand() != null || s.CarryStateMachine != null; }
        // UdKeepState moves items to the family inventory; with none they would go with the body
        static bool VcItemsLost(Sim s)
        {
            return s.Inventory.FindAll<IGameObject>(false).Count > 0 && (s.Household == null || s.Household.SharedFamilyInventory == null || s.Household.SharedFamilyInventory.Inventory == null);
        }

        // A townie the far rule refuses (age, occult, pet, timed buff, near) may fade. Not: unknown scope, role or on-duty service,
        // a situation (or free will off for all), growing up, dead or ghost, a medical / law career the far record would refuse (pager alarm).
        // Asked one by one: FsExcl names only the first exclusion, so a pet's or a child's answer would hide the rest.
        static bool VcFadeable(Sim s, SimDescription d)
        {
            return FxDescScope(d) == FarScope.Other && s.Service == null && !d.HasActiveRole
                && !FarBuffCore.Refuse(FbClass(s), true)   // a moodlet that cannot be put back keeps the lot
                && s.Autonomy != null && s.Autonomy.SituationComponent != null
                && !FarSimOwnCore.SituationFact(AutonomyRestrictions.IsTotallyOffForAllSims, s.Autonomy.SituationComponent.Situations.Count)
                && (d.AgingState == null || !d.AgingState.IsAgingInProgress()) && !d.IsDead && !d.IsGhost && Ft4CareerOk(d);
        }

        // ---- beds of Sims without their body whose home lot is out at save time: kept in the per-save file (played.cpp) ----
        static bool sDsBedsRead, sDsBedsWhole;   // whole: the stored list is in sDsBeds, so a send may replace it

        // every switch whose path removes a body (DsBedsOff): unload de-sim and its far take, farsimt4, far scene and group, visitor clear
        static bool DsBedsOn() { return UdOn() || Ft4On() || ScnOn() || ShortcutOn("cloudedvisitorclear"); }

        // after a successful save, before HmSave ("ownend" uses the save mark up)
        static void DsBedSave()
        {
            try
            {
                if (!DsBedsOn() && sDsBeds.Count == 0) return;
                HmLoad();
                DsBedsRead();   // a save before the first tick must not drop the stored list
                if (!sDsBedsWhole) return;   // not read (no household yet, or the read threw): the stored list stays
                DiagLine("played: bedbegin");
                int n = 0;
                foreach (DsBedRec r in sDsBeds.Values)
                {
                    if (!Core.BedKeep(DsPlayer(r.D))) continue;
                    foreach (KeyValuePair<ObjectGuid, int> e in r.Parts) { DiagLine("played: bedput " + r.D.SimDescriptionId + " " + e.Key.Value + " " + (e.Value + 1)); n++; }
                }
                DiagLine("played: bedend");
                if (n > 0) VcLog("beds saved=" + n);
            }
            catch (Exception x) { ShortcutLog("desimsave: beds save threw " + x.GetType().Name); }
        }

        static ulong DsBedWord(int row, int word)
        {
            ulong v = 0;
            for (int bit = 0; bit < 64; bit++) if (DiagLine("played: bedbit " + row + " " + word + " " + bit) && DiagSend(6, 0)) v |= 1UL << bit;
            return v;
        }

        // once per load, when the household is known: the records go back to sDsBeds; DsBedsGive's rules decide the rest
        static void DsBedsRead()
        {
            if (sDsBedsRead || Household.ActiveHousehold == null || !DsBedsOn()) return;
            sDsBedsRead = true;
            try
            {
                HmLoad();
                if (!DiagLine("played: bedsame") || !DiagSend(6, 0)) { sDsBedsWhole = true; return; }   // nothing stored for this save
                if (DiagLine("played: bedbit 4096") && DiagSend(6, 0)) { sDsBedsWhole = true; return; }   // an older ts3native leaves the last answer
                Dictionary<ulong, DsBedRec> read = new Dictionary<ulong, DsBedRec>();
                for (int row = 0; row < 512 && DiagLine("played: bedbit " + row) && DiagSend(6, 0); row++)
                {
                    ulong id = DsBedWord(row, 0);
                    DsBedRec r;
                    if (!read.TryGetValue(id, out r))
                    {
                        SimDescription d = SimDescription.Find(id);
                        if (d == null || !Core.BedKeep(DsPlayer(d)) || d.Household == null || d.Household.LotHome == null) continue;
                        r = new DsBedRec(); r.D = d; r.Lot = d.Household.LotHome.LotId; r.Back = d.CreatedSim != null;
                        read[id] = r;
                    }
                    r.Parts.Add(new KeyValuePair<ObjectGuid, int>(new ObjectGuid(DsBedWord(row, 1)), (int)DsBedWord(row, 2) - 1));
                }
                foreach (KeyValuePair<ulong, DsBedRec> e in read) if (!sDsBeds.ContainsKey(e.Key)) sDsBeds[e.Key] = e.Value;
                sDsBedsWhole = true;
                if (read.Count > 0) VcLog("beds read sims=" + read.Count);
            }
            catch (Exception x) { ShortcutLog("desimsave: beds read threw " + x.GetType().Name); }
        }

        // ---- test op "visitorclear put <townie|child|horse|stray|role|nohh>": one NPC of that kind onto a loaded far lot (queues only) ----
        // No "hh": the harness never moves a household, selectable or unknown-scope Sim.
        static readonly Dictionary<ulong, bool> sVcPut = new Dictionary<ulong, bool>();   // lots used; another world has other lot ids

        static bool VcKindIs(Sim s, string kind)
        {
            SimDescription d = s.SimDescription;
            bool horse = Sims3.Gameplay.PetSystems.WildHorses.IsWildHorse(d), plain = s.Service == null && !d.HasActiveRole;
            switch (kind)
            {
                case "townie": return plain && d.IsHuman && d.TeenOrAbove;
                case "child": return plain && d.Child;
                case "horse": return horse;
                case "stray": return d.IsStray && !horse;
                case "role": return d.HasActiveRole;
                default: return false;
            }
        }

        // the first filters of "put" in order: -1 = a candidate, else which one dropped it (counted in the refusal)
        static readonly string[] sVcDropNames = { "destroyed", "on-far-lot", "household", "kind", "odd" };
        static int VcDrop(Sim s, Lot far, string kind, Dictionary<Sim, bool> carriers)
        {
            if (s == null || s.HasBeenDestroyed || s.SimDescription == null) return 0;
            if (far != null && s.LotCurrent == far) return 1;
            if (VcPlayer(s) || !Core.BedKeep(DsPlayer(s.SimDescription))) return 2;
            if (!VcKindIs(s, kind)) return 3;
            return kind != "role" && UdOdd(s, carriers) ? 4 : -1;
        }

        // ---- test op "visitorclear make <First Last>" (queues only, game running): the harness makes its own state instead of
        // picking whoever exists. The named NPC's home is the only lot the born second pass still re-clouds (the others stay
        // loaded), then it is paged in and desim-return makes him: the product's own paths. "put" then takes only this Sim.
        // Household, selected and unknown scope Sims are refused.
        static ulong sVcMade;       // the Sim "make" asked for: "put" takes no other
        static bool sVcMadeGone;    // it was seen without a body: clouding took it
        static int sVcPages;
        static string sVcBody;      // the made Sim's body watch: null running, "same", "gone", "replaced"
        // "townie" / "child": nothing in a new game clouds an NPC home on its own (the born second pass feeds vacant lots only),
        // so "make" picks a loaded NPC home with a free or own bed and clouds it itself with the product's re-cloud op.
        static SimDescription sVcForced;   // the Sim whose home "make" is clouding
        static ulong sVcForceLot;
        static string sVcForceLast = "none";
        static readonly Dictionary<ulong, bool> sVcForceNo = new Dictionary<ulong, bool>();   // homes the re-cloud did not take (at most 8)

        static bool VcHasBed(SimDescription d, Lot home)
        {
            foreach (Bed b in home.GetObjects<Bed>())
                foreach (BedData p in b.PartComp.PartDataList.Values) if (p.Owner == null || p.Owner == d.CreatedSim) return true;
            return false;
        }

        static SimDescription VcPick(bool child, out string counts)
        {
            SimDescription best = null;
            int npc = 0, loaded = 0, bed = 0;
            bool bestIn = false;
            foreach (Household h in Household.sHouseholdList)
                if (h != Household.ActiveHousehold) foreach (SimDescription x in h.AllSimDescriptions)
                {
                    if (x == null || !x.IsHuman || x.HasActiveRole || !(child ? x.Child : x.TeenOrAbove)) continue;
                    if (!Core.BedKeep(DsPlayer(x)) || VcRelsOf(x).Count == 0) continue;
                    npc++;
                    Lot home = DsHome(x);
                    if (home == null || home == LotManager.ActiveLot || sVcForceNo.ContainsKey(home.LotId) || VcLotOutNow(home.LotId)) continue;
                    // a body is needed: a resident already taken far has no desim record, so desim-return never makes him (rerun8, Agnes)
                    Sim b = x.CreatedSim;
                    if (b == null || b.HasBeenDestroyed || VcPlayer(b)) continue;
                    if (RcHomeRefusal(home, Household.ActiveHousehold) != null) continue;
                    loaded++;
                    if (!VcHasBed(x, home)) continue;
                    bed++;
                    bool atHome = b.LotCurrent == home;   // at home first; else VcForce brings him home
                    if (best == null || (atHome != bestIn ? atHome : string.CompareOrdinal(x.FullName, best.FullName) < 0)) { best = x; bestIn = atHome; }
                }
            counts = "npcs=" + npc + " home-loaded-and-takable=" + loaded + " with-bed=" + bed + " tried=" + sVcForceNo.Count + " last=" + sVcForceLast;
            return best;
        }

        // clouds the picked home, then gives the Sim once it is out and has no body; else answer says waiting or REFUSED
        static SimDescription VcForce(bool child, out string answer)
        {
            answer = null;
            string op = "recloud:0x" + sVcForceLot.ToString("X16");
            if (sVcForced != null)
            {
                if (sRcJob == op || RcSlicing(sVcForceLot)) { answer = "visitorclear make: waiting clouding home sim=" + sVcForced.FullName; return null; }
                if (VcLotOutNow(sVcForceLot) && sVcForced.CreatedSim == null) return sVcForced;
                sVcForceLast = VcLotOutNow(sVcForceLot) ? "body-kept" : RcAnswerOf(op) ?? "no-answer";
                sVcForceNo[sVcForceLot] = true;
                VcSay("visitorclear make: home not taken sim=" + sVcForced.FullName + " lot=0x" + sVcForceLot.ToString("X16") + " why=" + sVcForceLast);
                sVcForced = null;
            }
            if (sRcJob != null) { answer = "visitorclear make: waiting re-cloud busy"; return null; }
            string counts;
            SimDescription d = VcPick(child, out counts);
            if (d == null || sVcForceNo.Count >= 8) { answer = "visitorclear make: REFUSED no NPC home can be clouded " + counts; return null; }
            Lot home = DsHome(d);
            Sim body = d.CreatedSim;
            if (body.LotCurrent != home)
            {   // make the state, do not wait for him to walk home (NPC: VcPick dropped household and unknown scope)
                if (body.InteractionQueue != null) body.InteractionQueue.CancelAllInteractions();
                body.SetPosition(home.EntryPoint());
            }
            string r = RcHarness("recloud:0x" + home.LotId.ToString("X16"));
            if (r == null || !r.StartsWith("recloud: begun")) { answer = "visitorclear make: REFUSED re-cloud not begun: " + r; return null; }
            sVcForced = d; sVcForceLot = home.LotId;
            answer = "visitorclear make: waiting clouding home sim=" + d.FullName + " lot=0x" + home.LotId.ToString("X16");
            return null;
        }

        static string VcMake(string name)
        {
            try
            {
                SimDescription d = null;
                bool pick = name == "townie" || name == "child";
                foreach (Household h in Household.sHouseholdList)
                    foreach (SimDescription x in h.AllSimDescriptions) if (x != null && (pick ? x.SimDescriptionId == sVcMade : x.FullName == name)) d = x;
                foreach (DsRec r in sDs.Values) if (pick ? r.D.SimDescriptionId == sVcMade : r.D.FullName == name) d = r.D;
                if (pick && sVcMade == 0)
                {
                    if (sCb2Pending || sCb2Feed.Count > 0 || sCb2FeedLot != 0) return VcSay("visitorclear make: waiting second pass kind=" + name);
                    string answer;
                    d = VcForce(name == "child", out answer);
                    if (d == null) return VcSay(answer);
                }
                if (pick && d != null) name = d.FullName;
                if (d == null) return VcSay("visitorclear make: REFUSED no Sim named " + name);
                if (!Core.BedKeep(DsPlayer(d)) || (d.CreatedSim != null && VcPlayer(d.CreatedSim))) return VcSay("visitorclear make: REFUSED household scope sim=" + name);
                if (sVcMade != d.SimDescriptionId) { sVcMade = d.SimDescriptionId; sVcMadeGone = false; sVcPages = 0; sVcBody = null; }
                if (sVcBody == "gone" && d.CreatedSim == null) return VcSay("visitorclear make: REFUSED body gone sim=" + name);
                if (d.CreatedSim == null) sVcMadeGone = true;
                Lot home = DsHome(d);
                if (home == null) return VcSay("visitorclear make: REFUSED no home lot sim=" + name);
                if (sCb2Pending) return VcSay("visitorclear make: waiting second pass not run sim=" + name);
                int cut = sCb2Feed.RemoveAll(id => id != home.LotId);   // forced end of the second pass: the rest stay loaded
                if (cut > 0) VcSay("visitorclear make: second pass cut lots=" + cut);
                if (sCb2Feed.Count > 0 || sCb2FeedLot != 0) return VcSay("visitorclear make: waiting clouding sim=" + name);
                if (d.CreatedSim != null)
                {
                    if (!sVcMadeGone) return VcSay("visitorclear make: REFUSED clouding never took the body sim=" + name);
                    return VcSay("visitorclear make: ready sim=" + name);
                }
                if (VcLotOutNow(home.LotId))
                {
                    if (sVcPages >= 3) return VcSay("visitorclear make: REFUSED no body after page-ins sim=" + name);
                    if (CbPageIn(home.LotId, "harness make")) sVcPages++;
                    return VcSay("visitorclear make: waiting paged sim=" + name + " lot=0x" + home.LotId.ToString("X16"));
                }
                return VcSay("visitorclear make: waiting desim-return sim=" + name);
            }
            catch (Exception x) { return VcSay("visitorclear make: REFUSED threw " + x.GetType().Name); }
        }

        static string VcPut(string kind)
        {
            try
            {
                bool noHh = kind == "nohh";   // picked as a townie, then taken out of its household (harness saves only)
                if (noHh) kind = "townie";
                Sim[] all = Sims3.Gameplay.Queries.GetObjects<Sim>();
                Dictionary<Sim, bool> carriers = VcCarriers(all);
                Dictionary<ulong, bool> used = new Dictionary<ulong, bool>();
                foreach (Sim s in all) if (s != null && s.LotCurrent != null && VcPlayer(s)) used[s.LotCurrent.LotId] = true;
                Vector3 cam = CameraController.GetTarget();
                Lot far = null; float best = 0f;
                foreach (Lot l in LotManager.AllLots)
                {
                    if (l == null || l.IsWorldLot || l == LotManager.ActiveLot || HpClouded(l.LotId) || used.ContainsKey(l.LotId) || sVcPut.ContainsKey(l.LotId)) continue;
                    if (l.Household != null && l.Household == Household.ActiveHousehold) continue;
                    if (l.GetSimsCount() > 0) continue;   // a Sim already there may not be able to leave: the lot would never go out
                    float dist = (l.EntryPoint() - cam).LengthSqr();
                    if (dist > best) { best = dist; far = l; }
                }
                if (far == null) return "visitorclear put: REFUSED no loaded far lot";
                Sim spare = null;   // a pet with no relationship: taken only if no pet has one
                SortedDictionary<string, int> skips = new SortedDictionary<string, int>(StringComparer.Ordinal);
                int[] drop = new int[sVcDropNames.Length];
                foreach (Sim s in all)
                {
                    if (sVcMade != 0 && (s == null || s.SimDescription == null || s.SimDescription.SimDescriptionId != sVcMade)) continue;
                    int first = VcDrop(s, far, kind, carriers);
                    if (first >= 0) { drop[first]++; continue; }
                    string skip = VcPutSkip(s, far);
                    if (skip == CloudedVisitorCheckCore.kIdentityOnly) { if (spare == null) spare = s; continue; }
                    if (skip != null)
                    {
                        int had; skips.TryGetValue(skip, out had); skips[skip] = had + 1;
                        if (had < 10) DiagLine("visitorclear put: skip sim=" + RcSimName(s) + " why=" + skip);
                        continue;
                    }
                    return VcMove(s, far, kind, "", noHh);
                }
                if (spare != null) return VcMove(spare, far, kind, " " + CloudedVisitorCheckCore.kIdentityOnly, noHh);
                string left = "";
                foreach (KeyValuePair<string, int> k in skips) left += " " + k.Key + "=" + k.Value;
                if (left.Length == 0) left = " none";
                left += " bodies=" + all.Length;
                for (int i = 0; i < drop.Length; i++) left += " " + sVcDropNames[i] + "=" + drop[i];
                return VcSay("visitorclear put: REFUSED no NPC of kind " + kind + " skipped" + left + (sVcMade != 0 ? " only-made=True" : ""));
            }
            catch (Exception x) { return "visitorclear put: REFUSED threw " + x.GetType().Name; }
        }

        static string VcMove(Sim s, Lot far, string kind, string note, bool noHh)
        {
            if (s.InteractionQueue != null) s.InteractionQueue.CancelAllInteractions();
            s.SetPosition(far.EntryPoint());
            if (s.LotCurrent != far) return "visitorclear put: REFUSED the Sim did not arrive lot=0x" + far.LotId.ToString("X16");
            if (s.Posture != s.Standing) s.Posture = s.Standing;   // setup: a seated Sim counts as seen
            if (noHh && s.SimDescription.Household != null) s.SimDescription.Household.Remove(s.SimDescription);
            sVcPut[far.LotId] = true; sVcPutSim = s.SimDescription.SimDescriptionId; VcWatchLoad();
            return VcSay("visitorclear put: " + (noHh ? "nohh" : kind) + " sim=" + RcSimName(s) + " lot=0x" + far.LotId.ToString("X16") + note);
        }

        // The household test of this feature: CqHousehold (CloudedScope.cs, docs/12392 1.2).
        static bool VcPlayer(Sim s) { bool fresh = VcHhFresh(s); string why; return CqHousehold(s, out why) || fresh; }

        // A household that is only now null (a move between households) still counts as household until it has stayed null
        // for Core.kNoHhMin game minutes. Game time: a pause does not count. Unreadable = fresh.
        // shortcut: a household gained and lost again within Core.kNoHhAskUs without an ask is not seen; reset from a household-change hook if one is added
        static readonly Dictionary<ulong, KeyValuePair<float, long>> sVcNoHhSince = new Dictionary<ulong, KeyValuePair<float, long>>();   // since (game min), last ask (us)
        static bool VcHhFresh(Sim s)
        {
            try
            {
                SimDescription d = s.SimDescription;
                if (d.Household != null) { sVcNoHhSince.Remove(d.SimDescriptionId); return false; }
                float now = SimClock.ElapsedTime(TimeUnit.Minutes);
                long nowUs = CbNowUs();
                KeyValuePair<float, long> e;
                bool known = sVcNoHhSince.TryGetValue(d.SimDescriptionId, out e);
                float since = Core.NoHhSince(known, e.Key, e.Value, now, nowUs);
                if (!known && sVcNoHhSince.Count >= 256) sVcNoHhSince.Clear();   // forgetting only makes them wait again
                sVcNoHhSince[d.SimDescriptionId] = new KeyValuePair<float, long>(since, nowUs);
                return Core.NoHhFresh(since, now);
            }
            catch (Exception) { return true; }
        }

        // null = the lot stays; why says why. Household, selected and unknown scope never reach a method.
        static VcMethod VcAsk(Sim s, Lot lot, Dictionary<Sim, bool> carriers, out int why)
        {
            why = Core.kHh;
            try
            {
                if (VcPlayer(s) || s.SimRoutingComponent == null || s.InteractionQueue == null) return null;
                if (OsLeavingHolds(lot) != null) { why = Core.kLeaving; return null; }
                OsAnswer os = OsAsk(s, lot, carriers);
                if (os.Act == OtherSimsCore.kLeave) { why = Core.kMay; return sVcOs; }
                // tied, or the ask threw: no other method may take it, household or not
                if (os.Type == OtherSimsCore.kTied) { why = Core.kTied; return null; }
                // no household and not tied to ours: not household. EA disposes such a description at the next load anyway
                if (s.SimDescription.Household == null)
                {
                    why = VcOwn(s, lot, carriers);
                    if (why != Core.kFade) return null;
                    why = Core.kMay; return sVcNoHh;
                }
                if (os.Type != OtherSimsCore.kNotMine) { why = os.Type == OtherSimsCore.kTied ? Core.kTied : Core.kNotReady; return null; }
                why = UdPlayer(s) ? Core.kNoHh : VcOwn(s, lot, carriers);
                if (why == Core.kMay) return sVcFar;
                if (why == Core.kFade) { why = Core.kMay; return sVcFade; }
                foreach (VcMethod m in sVcMethods) if (m.May(s, lot, carriers)) { why = Core.kMay; return m; }
                return null;
            }
            catch (Exception) { why = Core.kOdd; return null; }
        }

        static Dictionary<Sim, bool> VcCarriers(Sim[] all)
        {
            Dictionary<Sim, bool> c = new Dictionary<Sim, bool>();
            foreach (Sim s in all) { try { Sim p = s == null ? null : s.Parent as Sim; if (p != null) c[p] = true; } catch (Exception) { } }
            return c;
        }

        static void VcKept(Lot lot, Sim s, int why)
        {
            sVcScanWhy = why;   // census only
            int last;
            if (sVcBlocked.TryGetValue(lot.LotId, out last) && last == why) return;
            sVcBlocked[lot.LotId] = why; sVcKept[why]++;
            VcLog("blocked lot=0x" + lot.LotId.ToString("X16") + " sim=" + RcSimName(s) + " why=" + Core.Name(why) + VcCounts());
        }

        // visitors were sent away and the lot is still in: no new ones for kAgainS (empty by itself it still clouds)
        static bool VcLotTried(Lot lot)
        {
            if (!Core.Blocked(sVcTried, lot.LotId, CbNowUs())) return false;
            int last;
            if (!sVcBlocked.TryGetValue(lot.LotId, out last) || last != -1) { sVcBlocked[lot.LotId] = -1; VcLog("skip lot=0x" + lot.LotId.ToString("X16") + " why=lot-cleared-before"); }
            return true;
        }

        // the scan: an occupied lot goes on to the pre-check when every Sim on it may leave
        static bool VcOnlyLeavers(Lot lot)
        {
            sVcScanWhy = -1;
            if (!VcOn() || RcFestivalRefusal(lot) != null) return false;
            if (VcLotTried(lot)) { sVcScanWhy = Core.kAgain; return false; }
            try
            {
                Sim[] all = RtSliceSims();   // one read a scan slice
                Dictionary<Sim, bool> carriers = sSliceCar.Get(delegate { return VcCarriers(all); });
                int n = 0;
                foreach (Sim s in all)
                {
                    if (s == null || s.HasBeenDestroyed || s.LotCurrent != lot || RkStays(lot.LotId, s)) continue;
                    int why;
                    if (VcAsk(s, lot, carriers, out why) == null) { VcKept(lot, s, why); return false; }
                    n++;
                }
                return n > 0 && n <= Core.kMaxSims;
            }
            catch (Exception) { return false; }
        }

        // The pre-check passed every other gate with the leavers left out. Scan and rules again, whole and in this step: all or nobody.
        // Never pages out in this round: the answer is always a refusal.
        static string VcClearNow(Lot lot, RtRound p)
        {
            if (DrHeld()) return "visitors: held (retry)";
            if (VcLotTried(lot)) return "visitors: cleared before (retry)";
            long t0 = CbNowUs();
            Sim[] all = Sims3.Gameplay.Queries.GetObjects<Sim>();
            RtMovers m = RtScan(all);
            m.Cancel = RtNcOn(); m.Clear = true;
            string hold = RtCheckWhole("visitorclear", lot, m, t0);
            if (hold != null) return hold;
            if (m.Nc.Count > 0) return RtNcCancel(lot.LotId, m.Nc, p);   // cancel first, remove in a later round
            Dictionary<Sim, bool> carriers = VcCarriers(all);
            List<VcMethod> ways = new List<VcMethod>();
            int[] whys = new int[m.Vc.Count];
            for (int i = 0; i < m.Vc.Count; i++) ways.Add(VcAsk(m.Vc[i], lot, carriers, out whys[i]));
            if (!Core.All(whys, whys.Length)) return "visitors: not all may leave (retry)";
            int n = 0;
            for (int i = 0; i < ways.Count; i++)
            {
                Sim s = m.Vc[i]; ulong sim = s.SimDescription.SimDescriptionId;
                SimDescription d = s.SimDescription;
                bool gone;
                try { gone = ways[i].Remove(s, lot); }
                catch (Exception x) { gone = false; VcLog("remove threw " + x.GetType().Name + " sim=" + RcSimName(s)); }   // the ones removed before stay counted below
                if (!gone) { VcKept(lot, s, Core.kExt); break; }
                sVcGone.Remove(Core.Stamp(sVcCleared, sim, CbNowUs())); sVcGone[sim] = new KeyValuePair<SimDescription, Sim>(d, s); n++; sVcTaken++;
                VcKey("leave lot=0x" + lot.LotId.ToString("X16") + " sim=" + RcSimName(s) + " via=" + (ways[i] == sVcFar ? "far" : ways[i] == sVcFade ? "fade" : ways[i] == sVcNoHh ? "nohh-fade" : ways[i] == sVcOs ? "exit" : "other"));
            }
            if (n > 0) { Core.Stamp(sVcTried, lot.LotId, CbNowUs()); p.Cancelled = true; sVcLot[lot.LotId] = n; sVcLotsCleared++; }   // one lot per round
            return "visitors leaving n=" + n + " (retry)";
        }

        // looked at when a lot goes out, so the line can be late; no tick of its own
        static void VcBack()
        {
            List<ulong> back = null;
            foreach (KeyValuePair<ulong, KeyValuePair<SimDescription, Sim>> g in sVcGone)
            {
                try
                {
                    Sim now = g.Value.Key.CreatedSim;
                    if (now == null || now == g.Value.Value) continue;
                    if (back == null) back = new List<ulong>();
                    back.Add(g.Key);
                    VcLog("back sim=" + RcSimName(now));
                }
                catch (Exception) { }
            }
            if (back != null) foreach (ulong k in back) sVcGone.Remove(k);
        }

        static void VcLotOut(ulong id)
        {
            if (RcIsOut(id)) sVcTried.Remove(id);
            VcBack();
            int n;
            if (!Core.LotOut(sVcLot.TryGetValue(id, out n), RcIsOut(id))) return;
            sVcLot.Remove(id); sVcLotsOut++;
            VcKey("lot-out lot=0x" + id.ToString("X16") + " sims=" + n + VcCounts());
        }
    }
}

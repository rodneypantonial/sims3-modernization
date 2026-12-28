// docs/12387: when visitors are the only thing holding a far, unseen lot, the far take removes them first; the lot clouds in a
// LATER round, empty. Switch cloudedvisitorclear (off). Townies leave by the far take; strays, wild horses and off-duty service
// Sims by EA's cancel and fade (UdStart).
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
            public override bool May(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return VcOwn(s, carriers) == Core.kMay; }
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
            public override bool May(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return VcOwn(s, carriers) == Core.kFade; }
            public override bool Remove(Sim s, Lot lot)
            {
                if (!sCbSaveHooked) return false;
                UdStart(s, lot);
                return s.HasBeenDestroyed || sUdFading.ContainsKey(s);   // the lot waits until the body is gone
            }
        }
        static readonly VcFadeTake sVcFade = new VcFadeTake();

        static int sVcSwitch = -1;
        static bool VcOn()
        {
            bool on = RtOn() && UhOn() && DrOn() && UdOn() && ShortcutOn("cloudedvisitorclear");
            if (sVcSwitch != (on ? 1 : 0)) { sVcSwitch = on ? 1 : 0; DiagLine("visitor-clear: switch=" + on); }
            return on;
        }

        static readonly Dictionary<ulong, long> sVcCleared = new Dictionary<ulong, long>();   // SimDescriptionId -> us; pruned past 256
        static readonly Dictionary<ulong, int> sVcLot = new Dictionary<ulong, int>();        // lot -> Sims we removed there; dropped at lot-out
        static readonly Dictionary<ulong, int> sVcBlocked = new Dictionary<ulong, int>();    // lot -> last reason, so a line is printed once
        static readonly int[] sVcKept = new int[Core.kN];
        static int sVcLines, sVcTaken, sVcLotsCleared, sVcLotsOut, sVcCapHits, sVcRefused;
        // Sims we removed, until they have a body again (the log's proof of the way back); dropped with sVcCleared
        static readonly Dictionary<ulong, KeyValuePair<SimDescription, Sim>> sVcGone = new Dictionary<ulong, KeyValuePair<SimDescription, Sim>>();
        static void VcReset() { sVcGone.Clear(); sVcSwitch = -1; sVcCleared.Clear(); sVcLot.Clear(); sVcBlocked.Clear(); Array.Clear(sVcKept, 0, sVcKept.Length); sVcLines = sVcTaken = sVcLotsCleared = sVcLotsOut = sVcCapHits = sVcRefused = 0; }
        static void VcLog(string s) { if (sVcLines++ < 200) DiagLine("visitor-clear: " + s); }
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
            string s = " taken=" + sVcTaken + " lots-cleared=" + sVcLotsCleared + " lots-out=" + sVcLotsOut + " cap=" + sVcCapHits + " kept";
            for (int i = 1; i < Core.kN; i++) if (sVcKept[i] > 0) s += " " + Core.Name(i) + "=" + sVcKept[i];
            return s;
        }

        static int VcOwn(Sim s, Dictionary<Sim, bool> carriers)
        {
            SimDescription d = s.SimDescription;
            Household hh = Household.ActiveHousehold;
            bool tied = false, situation = false, with = false, act = false, other = false;
            tied = d.IsPregnant || TieGuest(s, d, hh) || TiePhone(hh) || TieRomance(d);
            List<Sim> players = new List<Sim>(hh.AllActors);
            VcActs(s, players, ref with, ref act);
            RtNcSituations(s, players, ref situation, ref with, ref other);
            if (RtNcShares(s, players)) with = true;
            long at; bool cleared = sVcCleared.TryGetValue(d.SimDescriptionId, out at);
            bool service = d.IsServicePerson || d.CreatedByService != null, horse = Sims3.Gameplay.PetSystems.WildHorses.IsWildHorse(d);
            bool pool = service || horse || d.IsStray, poolOk = false, holds = false, known = false;
            if (pool)
            {
                poolOk = service ? VcService(d) : d.IsStray || !GameUtils.IsOnVacation();
                if (poolOk) { holds = VcHolds(s); known = RvTied(d); }
            }
            bool far = !pool && TgFarRule(s) == UnloadDesimCore.kTakeOk, fade = !pool && !far && VcFadeable(s, d);
            if (fade) { holds = VcCarries(s) || VcItemsLost(s); known = RvTied(d); }
            return Core.Ask(UdOdd(s, carriers) || other, tied || with || act, !TownieUnseen(s, null), d.IsDeer || d.IsRaccoon || d.IsUnicorn,
                pool, poolOk, holds, known, !pool && DrReturnable(d), far, fade,
                Core.Again(cleared, (CbNowUs() - at) / 1e6));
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

        // The ONLY household test of this feature: swap it here when the narrower clouding predicate lands. IsPlayerSim today.
        static bool VcPlayer(Sim s) { return UdPlayer(s) || Household.ActiveHousehold == null; }

        // null = the lot stays; why says why. Household, selected and unknown scope never reach a method.
        static VcMethod VcAsk(Sim s, Lot lot, Dictionary<Sim, bool> carriers, out int why)
        {
            why = Core.kHh;
            try
            {
                if (VcPlayer(s) || s.SimRoutingComponent == null || s.InteractionQueue == null) return null;
                why = VcOwn(s, carriers);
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
            int last;
            if (sVcBlocked.TryGetValue(lot.LotId, out last) && last == why) return;
            sVcBlocked[lot.LotId] = why; sVcKept[why]++;
            VcLog("blocked lot=0x" + lot.LotId.ToString("X16") + " sim=" + RcSimName(s) + " why=" + Core.Name(why) + VcCounts());
        }

        // the scan: an occupied lot goes on to the pre-check when every Sim on it may leave
        static bool VcOnlyLeavers(Lot lot)
        {
            if (!VcOn() || RcFestivalRefusal(lot) != null) return false;
            try
            {
                Sim[] all = Sims3.Gameplay.Queries.GetObjects<Sim>();
                Dictionary<Sim, bool> carriers = VcCarriers(all);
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
            long t0 = CbNowUs();
            Sim[] all = Sims3.Gameplay.Queries.GetObjects<Sim>();
            RtMovers m = RtScan(all);
            m.Cancel = RtNcOn(); m.Clear = true;
            string hold = RtNpcHold(lot, m, t0 + (long)(CloudedSlicedCore.kMaxMs * 1000), "the Sim check ran out of time (retry)");
            if (hold != null) return hold;
            if (m.Nc.Count > 0) return RtNcCancel(lot.LotId, m.Nc, p);   // cancel first, remove in a later round
            Dictionary<Sim, bool> carriers = VcCarriers(all);
            List<VcMethod> ways = new List<VcMethod>();
            int[] whys = new int[m.Vc.Count];
            for (int i = 0; i < m.Vc.Count; i++) ways.Add(VcAsk(m.Vc[i], lot, carriers, out whys[i]));
            if (!Core.All(whys, whys.Length)) return "visitors: not all may leave (retry)";
            if (sVcCleared.Count > 256) { sVcCleared.Clear(); sVcGone.Clear(); }   // shortcut: forgets the 60 min block early, prune by age if a town gets there
            int n = 0;
            for (int i = 0; i < ways.Count; i++)
            {
                Sim s = m.Vc[i]; ulong sim = s.SimDescription.SimDescriptionId;
                SimDescription d = s.SimDescription;
                if (!ways[i].Remove(s, lot)) { VcKept(lot, s, Core.kExt); break; }
                sVcCleared[sim] = CbNowUs(); sVcGone[sim] = new KeyValuePair<SimDescription, Sim>(d, s); n++; sVcTaken++;
                VcLog("leave lot=0x" + lot.LotId.ToString("X16") + " sim=" + RcSimName(s) + " via=" + (ways[i] == sVcFar ? "far" : ways[i] == sVcFade ? "fade" : "other"));
            }
            if (n > 0) { p.Cancelled = true; sVcLot[lot.LotId] = n; sVcLotsCleared++; }   // one lot per round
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
            VcBack();
            int n;
            if (!Core.LotOut(sVcLot.TryGetValue(id, out n), RcIsOut(id))) return;
            sVcLot.Remove(id); sVcLotsOut++;
            VcLog("lot-out lot=0x" + id.ToString("X16") + " sims=" + n + VcCounts());
        }
    }
}

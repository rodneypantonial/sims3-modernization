using System;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Objects.HobbiesSkills;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // cloudedownedhold (docs/2016, default on): an object whose EA owner lot (GameObject.GetOwnerLot, persisted, set at its first lot)
    // is another lot of the active household is a household thing, wherever it stands: a lot holding one is never re-clouded, and a
    // born lot holding one loads with the world. Before, RcObjectsRefusal had no owner test and the census counted such objects in
    // (CloudedCore.ForeignOwnedOut: household-owned = counted, strict), so a household guitar, tent or book left on a park went out
    // with the park: destroyed and made again. CldHeld held only household vehicles. Team rule: household Sims, selected Sims and
    // their things are never touched; unknown counts as household, so while the active household is unknown any household's object
    // standing off its own lot holds. It only narrows clouding (more lots stay in); nothing is saved.
    public static partial class Fixes
    {
        static bool OhOn() { return ShortcutOn("cloudedownedhold"); }

        // g stands on lot and is a thing of household ah (null = unknown: any household's). A field read for nearly every object: it belongs to its lot
        static bool OhHousehold(GameObject g, Lot lot, Household ah)
        {
            Urnstone u = g as Urnstone;
            if (u != null && CloudedCore.GraveHold(ah != null, u.mOriginalHouseholdId, ah == null ? 0 : ah.HouseholdId)) return true;
            Lot o = g.GetOwnerLot();
            if (o == lot) return false;
            Household h = o == null ? null : o.Household;
            return CloudedCore.OwnedHold(o != null, false, h != null, ah != null, h == ah, o != null && o.IsResidentialLot, o != null && h == null && HhDeedHolds(ah, o.LotId));
        }

        // test only (repro cloudedownedhold-guitar): a guitar bought at home is put on a park that may go out, then the take-out is asked for real
        static ulong sOhLot, sOhObj;
        static string OhPark()
        {
            Household ah = Household.ActiveHousehold;
            Lot home = ah != null ? ah.LotHome : null;
            if (home == null) return "ownedhold: REFUSED no active household home";
            GameObject guitar = null;
            foreach (Guitar x in home.GetObjects<Guitar>()) if (x != null && !x.InUse && x.GetOwnerLot() == home) guitar = x;
            if (guitar == null) return "ownedhold: REFUSED no guitar of the household at home";
            foreach (ulong id in new System.Collections.Generic.List<ulong>(sRcBorn.Keys))
            {
                Lot lot = LotManager.GetLot(id);
                int d; string why;
                if (lot == null || lot.Household != null || lot.IsResidentialLot || CbIndex(id) >= 0 || RcIsOut(id) || !RcPickOk(lot, out d, out why)) continue;
                foreach (GameObject g in lot.GetObjects<GameObject>())
                {
                    if (g == null || g is Sims3.Gameplay.Actors.Sim || g.Parent != null || g.LotCurrent != lot) continue;
                    try { if (!GlobalFunctions.PlaceAtGoodLocation(guitar, new World.FindGoodLocationParams(g.Position), false)) continue; } catch (Exception) { continue; }
                    if (guitar.LotCurrent != lot) continue;
                    sOhLot = id; sOhObj = guitar.ObjectId.Value;
                    return OhState();
                }
            }
            return "ownedhold: none placed";
        }
        static string OhState()
        {
            IScriptProxy p = Simulator.GetProxy(new ObjectGuid(sOhObj));
            GameObject g = p == null ? null : p.Target as GameObject;
            Lot o = g == null ? null : g.GetOwnerLot();
            Household ah = Household.ActiveHousehold;
            string who = g == null ? "-" : o == null ? "none" : o.LotId == sOhLot ? "park" : ah != null && o == ah.LotHome ? "household" : o.Household != null ? "family" : "other";
            string r = "ownedhold: on=" + (OhOn() ? 1 : 0) + " lot=0x" + sOhLot.ToString("X16") + " object=" + sOhObj.ToString("X16") + " out=" + (RcIsOut(sOhLot) ? 1 : 0) + " live=" + (g != null ? 1 : 0)
                + " there=" + (g != null && g.LotCurrent != null && g.LotCurrent.LotId == sOhLot ? 1 : 0) + " owner=" + who;
            DiagLine(r);
            return r;
        }
        static string OhFamily()
        {
            IScriptProxy p = Simulator.GetProxy(new ObjectGuid(sOhObj));
            GameObject g = p == null ? null : p.Target as GameObject;
            if (g == null) return "ownedhold: REFUSED the guitar is not live";
            foreach (Lot l in LotManager.AllLots)
                if (l != null && l.Household != null && l.Household != Household.ActiveHousehold && l.LotId != sOhLot) { g.SetOwnerLot(l); return OhState(); }
            return "ownedhold: REFUSED no other family";
        }

        // test only (repro cloudedownedhold-check): reflect_call Ts3Fixes.Fixes.CloudedOwnedHoldCheck("probe"). Finds a loaded lot a
        // re-cloud would accept (RcPickOk) and a free object on it, gives the object the household home as owner lot, asks RcPickOk
        // again, then puts the owner lot back and asks once more. Nothing is re-clouded.
        public static string CloudedOwnedHoldCheck(string op)
        {
            if (op == "park") return OhPark();
            if (op == "state") return OhState();
            if (op == "family") return OhFamily();
            if (op == "out") return CloudedBornCheck("recloud:" + sOhLot.ToString("X16"));
            if (op != "probe") return "ownedhold: unknown op " + op;
            Household ah = Household.ActiveHousehold;
            Lot home = ah != null ? ah.LotHome : null;
            if (home == null) return "ownedhold: REFUSED no active household home";
            foreach (Lot lot in LotManager.AllLots)
            {
                if (lot == null || lot.IsWorldLot || lot == home || lot.Household != null || lot == LotManager.ActiveLot) continue;
                if (CbNotDone(lot.LotId)) continue;
                int d;
                string obj;
                if (!RcPickOk(lot, out d, out obj)) continue;
                GameObject pick = null;
                foreach (GameObject g in lot.GetObjects<GameObject>())
                    if (g != null && !(g is Sims3.Gameplay.Actors.Sim) && !g.HasBeenDestroyed && g.Parent == null && !g.InUse && g.Inventory == null
                        && g.LotCurrent == lot && g.GetOwnerLot() != home && Simulator.GetProxy(g.ObjectId) != null) { pick = g; break; }
                if (pick == null) continue;
                Lot was = pick.GetOwnerLot();
                string after;
                try
                {
                    pick.SetOwnerLot(home);
                    bool ok = RcPickOk(lot, out d, out obj);
                    after = ok ? "ok" : (obj ?? "lot-refused " + d);
                }
                finally { pick.SetOwnerLot(was); }
                int d2;
                string o2;
                bool back = RcPickOk(lot, out d2, out o2);
                return "ownedhold: on=" + (OhOn() ? 1 : 0) + " lot=0x" + lot.LotId.ToString("X16") + " obj=" + pick.GetType().Name + " before=ok after=" + after + " restored=" + (back ? "ok" : "refused");
            }
            return "ownedhold: REFUSED no cloudable lot with a free object";
        }
    }
}

using System;
using System.Collections.Generic;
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

        // Who owns g, standing on lot (CloudedLeftoversCore.Who). The reason it holds the lot (CloudedCore.kOwn*) when the household does,
        // else kOwnNone. From what the game has: the owner lot, the deed, what left a household inventory, what was on the lot when the
        // first household Sim came, spawner finds. A field read for nearly every object: it belongs to its lot
        static int OhHousehold(GameObject g, Lot lot, Household ah, ref Dictionary<ulong, bool> spawned, out int who)
        {
            Urnstone u = g as Urnstone;
            bool grave = u != null && CloudedCore.GraveHold(ah != null, u.mOriginalHouseholdId, ah == null ? 0 : ah.HouseholdId);
            bool taken = HmRecorded(g.ObjectId.Value);
            Lot o = g.GetOwnerLot();
            Household h = o == null ? null : o.Household;
            bool ours = o != null && o != lot && ah != null && (h == ah || HhDeedHolds(ah, o.LotId));
            bool onOwn = o == lot;
            who = CloudedLeftoversCore.Who(grave, taken, o != null, onOwn, h != null, ah != null, ours,
                onOwn && sHmMade.ContainsKey(g.ObjectId.Value), onOwn && HmUnknown(g, lot, ref spawned));
            if (who != CloudedLeftoversCore.kWhoHousehold) return CloudedCore.kOwnNone;
            return grave ? CloudedCore.kOwnGrave : ours ? CloudedCore.kOwnHouseholdOwner : CloudedCore.kOwnRecorded;
        }

        // one take-out attempt's owner answer: the objects already found to be no household thing, and the record they were asked against
        sealed class OhSeen { public long Gen = -1; public ulong Household; public bool Write; public Dictionary<ulong, bool> Ids = new Dictionary<ulong, bool>(); }

        // The owner test of a take-out: null = nothing of the household among ids and what they hold. It runs after every other test of its
        // step; a second call with the same seen asks only what is new since (an object placed, everything after a household switch, or once a household Sim put
        // anything down: sHmGen). The last call stands in the step that writes, so nothing can be placed after it.
        static string OhRefusal(Lot lot, List<ulong> ids, List<RcKept> slotted, OhSeen seen)
        {
            if (!OhOn()) return null;
            try
            {
                HmLoad();
                if (sHmBase.ContainsKey(lot.LotId)) HmSettle(lot);
                Household ah = Household.ActiveHousehold;
                ulong hh = ah == null ? 0 : ah.HouseholdId;
                bool switched = seen.Gen >= 0 && seen.Household != hh;   // a later ask of the same take-out, under another household
                bool genMoved = seen.Gen != sHmGen;
                int before = seen.Ids.Count, asked = 0;
                if (CloudedCore.OhStale(seen.Gen, sHmGen, seen.Household, hh)) { seen.Ids.Clear(); seen.Gen = sHmGen; seen.Household = hh; }
                int kept = seen.Ids.Count;   // answers that survived the stale test
                Dictionary<ulong, bool> spawned = null;
                List<GameObject> ask = new List<GameObject>();
                foreach (ulong id in ids) { GameObject g = RcObj(id); if (g != null) ask.Add(g); }
                if (slotted != null) foreach (RcKept k in slotted) if (k.Kind == RecloudCore.kKeptSlotted && k.Item is GameObject) ask.Add((GameObject)k.Item);
                Dictionary<ulong, GameObject> held = new Dictionary<ulong, GameObject>();   // cloudedleftovers: each thing once
                string first = null;
                for (int i = 0; i < ask.Count && i < 20000; i++)
                {
                    GameObject g = ask[i];
                    HmContents(g, ask);
                    ulong id = g.ObjectId.Value;
                    if (g is Sims3.Gameplay.Actors.Sim || seen.Ids.ContainsKey(id)) continue;
                    int who;
                    if (OhHousehold(g, lot, ah, ref spawned, out who) != CloudedCore.kOwnNone)
                    {
                        string no = "object " + id.ToString("X16") + ": the household's (" + g.GetType().Name + ")";
                        if (!CoOn()) return no;
                        if (first == null) first = no;
                        held[id] = g;
                        continue;
                    }
                    seen.Ids[id] = true;
                    asked++;
                }
                if (switched) DiagLine("recloud: owner re-ask lot=0x" + lot.LotId.ToString("X16") + " household-switch asked=" + asked + " before=" + before + " kept=" + kept + " gen-moved=" + (genMoved ? 1 : 0));   // repro clouded-pageout-hhswitch-sv requires it
                if (held.Count > 0) return CoResolve(lot, ah, new List<GameObject>(held.Values), first, seen.Write);
                return null;
            }
            catch (Exception x) { return "owner check threw " + x.GetType().Name + " (unknown scope)"; }
        }

        // test only (repro cloudedownedhold-guitar): a guitar bought at home is put on a park that may go out, then the take-out is asked for real
        static ulong sOhLot, sOhObj, sOhGuitar;
        static string OhPark()
        {
            Household ah = Household.ActiveHousehold;
            Lot home = ah != null ? ah.LotHome : null;
            if (home == null) return "ownedhold: REFUSED no active household home";
            GameObject guitar = null;
            foreach (Guitar x in home.GetObjects<Guitar>()) if (x != null && !x.InUse && x.GetOwnerLot() == home) guitar = x;
            if (guitar == null) return "ownedhold: REFUSED no guitar of the household at home";
            foreach (ulong id in new List<ulong>(sRcBorn.Keys))
            {
                Lot lot = LotManager.GetLot(id);
                int d; string why;
                if (lot == null || lot.Household != null || lot.IsResidentialLot || CbIndex(id) >= 0 || RcIsOut(id) || !RcPickOk(lot, out d, out why)) continue;
                foreach (GameObject g in lot.GetObjects<GameObject>())
                {
                    if (g == null || g is Sims3.Gameplay.Actors.Sim || g.Parent != null || g.LotCurrent != lot) continue;
                    try { if (!GlobalFunctions.PlaceAtGoodLocation(guitar, new World.FindGoodLocationParams(g.Position), false)) continue; } catch (Exception) { continue; }
                    if (guitar.LotCurrent != lot) continue;
                    sOhLot = id; sOhObj = sOhGuitar = guitar.ObjectId.Value;
                    return OhState();
                }
            }
            return "ownedhold: none placed";
        }
        // test only (repro cloudedleftovers-sv): is the parked guitar in the family inventory
        static string OhFam()
        {
            Household ah = Household.ActiveHousehold;
            IScriptProxy p = Simulator.GetProxy(new ObjectGuid(sOhGuitar));
            GameObject g = p == null ? null : p.Target as GameObject;
            bool family = g != null && ah != null && ah.SharedFamilyInventory != null && ah.SharedFamilyInventory.Inventory != null && ah.SharedFamilyInventory.Inventory.Contains(g);
            string r = "ownedhold: guitar=" + sOhGuitar.ToString("X16") + " family=" + (family ? 1 : 0);
            DiagLine(r);
            return r;
        }
        // test only (repro cloudedleftovers-sv): a thing of unknown owner on a lot that may go out, followed by "out" and "state"
        static string OhPickUnknown()
        {
            Household ah = Household.ActiveHousehold;
            foreach (ulong id in new List<ulong>(sRcBorn.Keys))
            {
                Lot lot = LotManager.GetLot(id);
                int d; string why;
                if (lot == null || lot.Household != null || lot.IsResidentialLot || CbIndex(id) >= 0 || RcIsOut(id) || !RcPickOk(lot, out d, out why)) continue;
                Dictionary<ulong, bool> spawned = null;
                foreach (GameObject g in lot.GetObjects<GameObject>())
                {
                    if (g == null || g is Sims3.Gameplay.Actors.Sim || g.Parent != null || g.LotCurrent != lot || g.GetOwnerLot() != lot) continue;
                    int who;
                    OhHousehold(g, lot, ah, ref spawned, out who);
                    if (who != CloudedLeftoversCore.kWhoUnknown) continue;
                    sOhLot = id; sOhObj = g.ObjectId.Value;
                    return OhState();
                }
            }
            return "ownedhold: none unknown";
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

        // test only, op "census": what holds the lots of this world, by the take-out's own owner test (OhRefusal: every thing on the lot
        // and inside things, Sims aside). Reads only; a visited lot is settled first, as the take-out does. One line each, no object ids [not compiled]
        static string OhCensus()
        {
            HmLoad();
            Household ah = Household.ActiveHousehold;
            int lots = 0, community = 0, lotsOut = 0, held = 0, heldCommunity = 0, whole = 0, failed = 0;
            int[] things = new int[CloudedLeftoversCore.kWhos];
            int[] per = new int[CloudedCore.kOwnReasons];
            int[] lotsBy = new int[CloudedLeftoversCore.kWhos];   // lots with at least one thing of that owner
            foreach (Lot lot in LotManager.AllLots)
            {
                if (!HmForeign(lot)) continue;
                lots++;
                if (lot.IsCommunityLot) community++;
                if (HpClouded(lot.LotId)) { lotsOut++; continue; }
                try
                {
                    if (sHmBase.ContainsKey(lot.LotId)) HmSettle(lot);
                    Dictionary<ulong, bool> spawned = null;
                    bool[] has = new bool[CloudedCore.kOwnReasons];
                    bool any = false;
                    bool[] by = new bool[CloudedLeftoversCore.kWhos];
                    foreach (GameObject g in HmThings(lot))
                    {
                        int who;
                        int r = OhHousehold(g, lot, ah, ref spawned, out who);
                        things[who]++;
                        by[who] = true;
                        if (r != CloudedCore.kOwnNone) { has[r] = true; any = true; }
                    }
                    for (int w = 0; w < by.Length; w++) if (by[w]) lotsBy[w]++;
                    if (!any) { whole++; continue; }
                    held++;
                    if (lot.IsCommunityLot) heldCommunity++;
                    for (int r = 0; r < has.Length; r++) if (has[r]) per[r]++;
                }
                catch (Exception) { failed++; }
            }
            List<string> lines = CloudedCore.OwnCensusLines(GameUtils.GetCurrentWorld().ToString(), lots, community, lotsOut, held, heldCommunity, whole, per);
            for (int w = 0; w < things.Length; w++) lines.Add("ownedhold census things " + CloudedLeftoversCore.WhoName(w) + "=" + things[w]);
            for (int w = 0; w < lotsBy.Length; w++) lines.Add("ownedhold census lots with " + CloudedLeftoversCore.WhoName(w) + " things=" + lotsBy[w]);
            lines.Insert(0, "ownedhold census on=" + (OhOn() ? 1 : 0) + " record whole=" + (sHmWhole ? 1 : 0) + " stored=" + (sHmStored ? 1 : 0) + " failed=" + failed);
            foreach (string l in lines) DiagLine(l);
            return string.Join("\n", lines.ToArray());
        }

        // test only (repro cloudedownedhold-check): reflect_call Ts3Fixes.Fixes.CloudedOwnedHoldCheck("probe"). Finds a loaded lot a
        // re-cloud would accept (RcPickOk) and a free object on it, gives the object the household home as owner lot, asks RcPickOk
        // again, then puts the owner lot back and asks once more. Nothing is re-clouded.
        public static string CloudedOwnedHoldCheck(string op)
        {
            if (op == "park") return OhPark();
            if (op == "state") return OhState();
            if (op == "fam") return OhFam();
            if (op == "unknown") return OhPickUnknown();
            if (op == "family") return OhFamily();
            if (op == "out") return CloudedBornCheck("recloud:" + sOhLot.ToString("X16"));
            if (op == "census") return OhCensus();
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

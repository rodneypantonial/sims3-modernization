using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Island;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // Clouded lever 2 (docs/370 §44, tuning kCloudedHouseboats, default off; needs cloudedborn): a port lot (dock), the Houseboat hull
    // moored at its Gangway and the hull's houseboat lot are one unit. The hull is a product of the dock's mooring-post block (§40),
    // bound to its houseboat lot and the gangway by world-builder data (HouseboatLotId, PortGangwayId), and the houseboat lot is parented
    // to the hull (Lot.ParentToHouseboat), so a dock born alone leaves a houseboat lot without its hull (§30). Here the members are
    // marked only whole (unit number in the row flags, CloudedHouseboatsCore), paged in whole (dock first, so the §27 replay binds the
    // fresh hull to the lot and gangway before the houseboat lot's layer loads), and a unit split at load (one member refused by native)
    // pages its born members in at once.
    // Household: a houseboat of the household or of unknown scope, or driven, never clouds; while the household lives on or stands on
    // any houseboat every port unit stays loaded or pages in (EA's port pickers list loaded gangways only). NPC houseboat households
    // go through UnloadDesim (docs/370 §42) when that lane is merged; without it they stay loaded (the call below is a stub).
    public static partial class Fixes
    {
        static bool HbOn() { return ShortcutOn("cloudedborn") && Instantiator.kCloudedHouseboats; }

        // mark-time only: lot id -> unit number; hull and gangway ids whose pins the unit lifts (CldFacts skips them). Cleared after the mark.
        static readonly Dictionary<ulong, int> sHbUnit = new Dictionary<ulong, int>();
        static readonly Dictionary<ObjectGuid, bool> sHbObj = new Dictionary<ObjectGuid, bool>();
        static readonly Dictionary<int, int> sHbMembers = new Dictionary<int, int>();
        static readonly Dictionary<int, ulong> sHbHull = new Dictionary<int, ulong>();   // unit -> hull id (docs/394 §14 visual capture)
        static readonly List<HbRow> sHbRows = new List<HbRow>();
        sealed class HbRow { public int Unit; public Lot Lot; public CbLotState St; public uint Flags, Ext; }
        static bool sHbPaging;
        static int sHbSplitEpoch = -1, sHbLines;

        static void HbLog(string s) { if (sHbLines++ < 120) { ShortcutLog(s); CbDiag(s); } }

        // household on any houseboat (home or standing on one), or unknown: every port must stay loaded
        static bool HbHouseholdSails()
        {
            try
            {
                Household hh = Household.ActiveHousehold;
                if (hh == null) return true;   // unknown scope counts as household
                if (hh.LotHome != null && hh.LotHome.IsHouseboatLot()) return true;
                foreach (Sim s in hh.Sims) if (s == null || (s.LotCurrent != null && s.LotCurrent.IsHouseboatLot())) return true;
                return false;
            }
            catch (Exception) { return true; }
        }

        // before the mark loop: number the candidate units, lift their hull and gangway pins for the mark
        static void HbBuildUnits()
        {
            sHbUnit.Clear(); sHbObj.Clear(); sHbMembers.Clear(); sHbRows.Clear(); sHbHull.Clear(); sHbLines = 0;
            if (!HbOn()) return;
            bool sails = HbHouseholdSails();
            int units = 0, refused = 0;
            Houseboat[] hulls = HbLiveHulls();
            foreach (Lot dock in LotManager.AllLots)
            {
                if (dock == null || dock.IsWorldLot) continue;
                try
                {
                    if (!dock.IsPortLot()) continue;
                    Gangway g = dock.GetGangway();
                    bool twoHulls;
                    Houseboat hull = HbHullAt(g, hulls, out twoHulls);   // docs/394 I-725-12: paired from the live hull's own port
                    Lot hbLot = hull == null ? null : hull.GetHouseboatLot();
                    bool hullHh = hull != null && HbHullHousehold(hull);   // unknown scope counts as household (sails already refuses it)
                    bool busy = hull != null && (hull.InUse || hull.GetDriver() != null);
                    int w = CloudedHouseboatsCore.Candidate(sails, g != null, hull != null, hullHh, hull != null && hull.IsDocked,
                        hull != null && hull.LotCurrent == dock, hbLot != null && hbLot.GetHouseboat() == hull, busy, units, twoHulls);
                    if (w != CloudedHouseboatsCore.kCandidate)
                    {
                        refused++;
                        HbLog("cloudedhouseboats: port lot=0x" + dock.LotId.ToString("X16") + " stays loaded: " + CloudedHouseboatsCore.Why(w));
                        continue;
                    }
                    int u = ++units;
                    sHbUnit[dock.LotId] = u; sHbObj[g.ObjectId] = true; sHbMembers[u] = 1;
                    if (hull != null) { sHbUnit[hbLot.LotId] = u; sHbObj[hull.ObjectId] = true; sHbMembers[u] = 2; sHbHull[u] = hull.ObjectId.Value; }
                }
                catch (Exception x) { refused++; HbLog("cloudedhouseboats: port lot=0x" + dock.LotId.ToString("X16") + " threw " + x.GetType().Name + " (stays loaded)"); }
            }
            HbLog("cloudedhouseboats: candidates units=" + units + " ports refused=" + refused + " household sails " + sails);
        }

        // the hull's houseboat lot belongs to the player's household, or the scope is unknown
        static bool HbHullHousehold(Houseboat hull)
        {
            Household hh = Household.ActiveHousehold;
            Lot l = hull.GetHouseboatLot();
            Household owner = l == null ? null : l.Household;
            return CloudedHouseboatsCore.HullHousehold(hh == null, owner == null, owner != null && (owner == hh || owner.IsActive));
        }

        static Houseboat[] HbLiveHulls() { return Instantiator.kCloudedHouseboats ? Sims3.Gameplay.Queries.GetObjects<Houseboat>() : null; }

        // docs/394 I-725-12: the hull docked at gangway g, paired from the live hulls' own port (mPortGangwayId, the save state)
        // rather than the gangway's back-reference, which can still name the world-file hull after a vanilla port move and a
        // reload. No live hull claims g: the back-reference, only when its hull names no other port. Switch off or no hull list:
        // the back-reference as before. twoHulls: more than one live hull claims g (vanilla double booking): the port stays loaded.
        static Houseboat HbHullAt(Gangway g, Houseboat[] hulls, out bool twoHulls)
        {
            twoHulls = false;
            if (g == null) return null;
            Houseboat back = g.GetHouseboat();
            if (!Instantiator.kCloudedHouseboats || hulls == null) return back;
            Houseboat claim = null;
            int claims = 0;
            foreach (Houseboat h in hulls)
            {
                if (h == null || h.HasBeenDestroyed || h.GetPortGangway() != g) continue;
                claims++;
                if (claim == null || HbHullHousehold(h)) claim = h;   // a household claimer is the one the household rule sees
            }
            bool backLive = back != null && !back.HasBeenDestroyed;
            Gangway backPort = backLive ? back.GetPortGangway() : null;
            int p = CloudedHouseboatsCore.PairHull(claims, backLive, backPort != null && backPort != g);
            twoHulls = p == CloudedHouseboatsCore.kPairConflict;
            if (p != CloudedHouseboatsCore.kPairBackRef && back != claim)
                HbLog("cloudedhouseboats: pairing gangway=0x" + g.ObjectId.Value.ToString("X16") + " hull=" + (claim == null ? "none" : "0x" + claim.ObjectId.Value.ToString("X16"))
                    + " from the live hull's port (back-ref " + (back == null ? "none" : "0x" + back.ObjectId.Value.ToString("X16")) + ", claims " + claims + ")");
            return p == CloudedHouseboatsCore.kPairBackRef ? back : claim;
        }

        static int HbUnitAtMark(ulong id) { int u; return sHbUnit.TryGetValue(id, out u) ? u : 0; }

        // a unit member's decision: the houseboat-lot rule is the unit's (lifted), NPC homes go through UnloadDesim
        static int HbMember(Lot lot, CloudedCore.LotFacts f, bool vacantOn, int r)
        {
            if (lot.IsHouseboatLot()) { f.Houseboat = CloudedCore.kNo; r = CloudedCore.Decide(f, vacantOn, VnOn()); }
            return r == CloudedCore.kCloudable ? r : HbDesim(lot, f, vacantOn, r);
        }

        // UnloadDesim (docs/370 §42, branch gaps/f-desim-stub-1205): UdLive(lot, facts, vacant, r) clears the non-household Sims aboard
        // or heading there and lifts the NPC-home rules. shortcut: found by reflection until that lane merges; absent = stays refused.
        static System.Reflection.MethodInfo sHbUdOn, sHbUdLive;
        static bool sHbUdLooked;
        static int HbDesim(Lot lot, CloudedCore.LotFacts f, bool vacant, int r)
        {
            if (!sHbUdLooked)
            {
                sHbUdLooked = true;
                const System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
                sHbUdOn = typeof(Fixes).GetMethod("UdOn", bf); sHbUdLive = typeof(Fixes).GetMethod("UdLive", bf);
            }
            if (sHbUdOn == null || sHbUdLive == null) return r;
            try { return (bool)sHbUdOn.Invoke(null, null) ? (int)sHbUdLive.Invoke(null, new object[] { lot, f, vacant, r }) : r; }
            catch (Exception) { return r; }
        }

        static void HbDefer(int unit, Lot lot, CbLotState st, uint flags, uint ext) { sHbRows.Add(new HbRow { Unit = unit, Lot = lot, St = st, Flags = flags, Ext = ext }); }

        // after the mark loop: mark whole units only (every member deferred), with the unit number in the row ext word (docs/370 §55)
        static int HbMarkUnits(Dictionary<ulong, bool> markSp)
        {
            int added = 0, whole = 0, part = 0;
            Dictionary<int, int> got = new Dictionary<int, int>();
            foreach (HbRow r in sHbRows) { int k; got.TryGetValue(r.Unit, out k); got[r.Unit] = k + 1; }
            foreach (KeyValuePair<int, int> m in sHbMembers)
            {
                int k; got.TryGetValue(m.Key, out k);
                if (CloudedHouseboatsCore.Whole(m.Value, k)) whole++;
                else { part++; if (k > 0) HbLog("cloudedhouseboats: unit=" + m.Key + " not whole (" + k + " of " + m.Value + " markable): stays loaded"); }
            }
            foreach (HbRow r in sHbRows)
            {
                int k; got.TryGetValue(r.Unit, out k);
                if (!CloudedHouseboatsCore.Whole(sHbMembers[r.Unit], k)) continue;
                ulong id = r.Lot.LotId;
                if (CloudedIc.Mark(1, Lo(id), Hi(id), (uint)r.St.Count, r.St.Census, r.St.Worth, r.Flags) > 0)
                {
                    CloudedIc.MarkExt(Lo(id), Hi(id), r.Ext | CloudedHouseboatsCore.UnitBits(r.Unit));
                    CiMark(id, r.St.Ids);   // docs/370 sec. 65
                    added++;
                    sCbMarkClasses[id] = r.St.Classes; sCbMarkLv[id] = r.St.Lv; sCbMarkOut[id] = r.St.Outside; sCbMarkNoScript[id] = r.St.NoScript;
                    FpMark(r.Lot, id, markSp);   // docs/370 §145.7: unit rows get the identity basis too (kCloudedBornIdentity; nothing when off)
                    // docs/394 §14: native captures the docked hull's model key and pose for [Clouded] HouseboatVisual (off: -1, nothing kept)
                    ulong hullId;
                    if (r.Lot.IsHouseboatLot() && sHbHull.TryGetValue(r.Unit, out hullId))
                        HbLog("cloudedhouseboats: visual capture unit=" + r.Unit + " lot=0x" + id.ToString("X16") + " rc=" + CloudedIc.Mark(10, Lo(id), Hi(id), (uint)hullId, (uint)(hullId >> 32), 0, 0));
                    HbLog("cloudedhouseboats: marked unit=" + r.Unit + " lot=0x" + id.ToString("X16") + " objects=" + r.St.Count + " classes " + CloudedCore.ClassList(r.St.Classes));
                }
            }
            HbLog("cloudedhouseboats: mark units whole=" + whole + " not whole=" + part + " lots=" + added);
            sHbUnit.Clear(); sHbObj.Clear(); sHbMembers.Clear(); sHbRows.Clear(); sHbHull.Clear();
            return added;
        }

        static int HbUnitBorn(ulong id) { return CloudedHouseboatsCore.UnitOf(CloudedIc.Expect(Lo(id), Hi(id), 5)); }

        // live scan of a born unit member: household on a houseboat pages every unit in; else the unit's houseboat-lot lift
        static int HbLive(Lot lot, CloudedCore.LotFacts f, bool vacant, int r)
        {
            if (!HbOn() || HbHouseholdSails()) return CloudedCore.kHouseboat;
            return r == CloudedCore.kCloudable && !lot.IsHouseboatLot() ? r : HbMember(lot, f, vacant, r);
        }

        // page a whole unit in (any trigger: fill, must-load, move dialog, destination): port lot first
        static bool HbPageUnit(ulong id, int unit, string why)
        {
            List<ulong> ids = new List<ulong>();
            for (int i = 0; i < CloudedIc.Count(); i++) { ulong x = CloudedIc.Id(i); if (HbUnitBorn(x) == unit) ids.Add(x); }
            if (ids.IndexOf(id) < 0) ids.Add(id);
            bool[] port = new bool[ids.Count];
            for (int i = 0; i < ids.Count; i++) { Lot l = LotManager.GetLot(ids[i]); port[i] = l != null && l.IsPortLot(); }
            bool ok = true;
            sHbPaging = true;
            try { foreach (int i in CloudedHouseboatsCore.PageOrder(port)) ok &= CbPageIn(ids[i], why + " (unit " + unit + ")"); }
            finally { sHbPaging = false; }
            HbLog("cloudedhouseboats: pagein unit=" + unit + " lots=" + ids.Count + " why=" + why + " ok=" + ok);
            return ok;
        }

        // once per world session in live mode: a unit with born and loaded members (native refused one at load) pages its born ones in
        static void HbSplitCheck()
        {
            if (sHbSplitEpoch == sCbEpoch) return;
            sHbSplitEpoch = sCbEpoch;
            Dictionary<int, int> listed = new Dictionary<int, int>(), born = new Dictionary<int, int>();
            Dictionary<int, ulong> anyBorn = new Dictionary<int, ulong>();
            foreach (Lot l in LotManager.AllLots)
            {
                if (l == null || l.IsWorldLot) continue;
                int u = CloudedHouseboatsCore.UnitOf(CloudedIc.ListRow(Lo(l.LotId), Hi(l.LotId), 5));
                if (u == 0) continue;
                int k; listed.TryGetValue(u, out k); listed[u] = k + 1;
                if (CbIndex(l.LotId) >= 0) { born.TryGetValue(u, out k); born[u] = k + 1; anyBorn[u] = l.LotId; }
            }
            foreach (KeyValuePair<int, int> m in listed)
            {
                int b; born.TryGetValue(m.Key, out b);
                if (CloudedHouseboatsCore.Split(m.Value, b)) { HbLog("cloudedhouseboats: unit=" + m.Key + " split at load (born " + b + " of " + m.Value + ")"); HbPageUnit(anyBorn[m.Key], m.Key, "unit split"); }
            }
        }
    }
}

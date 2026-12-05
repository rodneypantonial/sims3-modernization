using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // Clouded objects keep stable ids, one central reattach list (docs/370 §58, switch kCloudedStableIds, default off; rules in
    // CloudedIdentityCore.cs). Ids come back by themselves through EA's stream create; this file
    //  - records every marked lot's object ids (CiMark) and checks them at each page-in and round trip (CiPageIn) and on the
    //    harness op "ids" / "idsrefs" (CiCheckOp);
    //  - is the one page-out entry for outside holders (CiRelease): every holder the reference walk names must be in the catalogue,
    //    kRelease holders are released to an id and reattached by id at page-in, an unknown holder refuses the page-out.
    // Household, selected and unknown-scope Sims: their holders are never released (IsPlayerDesc), so a lot they hold refuses.
    public static partial class Fixes
    {
        static bool CiOn() { return ShortcutOn("cloudedborn") && Instantiator.kCloudedStableIds; }

        // ids per marked lot, kept for the process session like sCbMarkClasses (the reload after the mark reads them), cleared at
        // the next mark; bounded by one world's marked lots
        static readonly Dictionary<ulong, List<ulong>> sCiMark = new Dictionary<ulong, List<ulong>>();
        // released refs per lot until its page-in; bounded by the holders of paged-out lots
        // ids of each lot at its first page-in this process session: every later page-in, round trip and reload must equal them
        static readonly Dictionary<ulong, List<ulong>> sCiRef = new Dictionary<ulong, List<ulong>>();
        static readonly Dictionary<ulong, List<CloudedIdentityCore.Ref>> sCiOut = new Dictionary<ulong, List<CloudedIdentityCore.Ref>>();
        static int sCiChecks, sCiEqual, sCiDiffer, sCiAttached, sCiDangling, sCiRefused;
        static int sCiVehBase = -1;   // preferred-vehicle ids naming no object at the first "idsrefs" (vanilla: the mark game, all lots in)

        static void CiMarkClear() { sCiMark.Clear(); sCiRef.Clear(); sCiUrns.Clear(); sCiHeld.Clear(); sCiChecks = sCiEqual = sCiDiffer = sCiAttached = sCiDangling = sCiRefused = 0; sCiVehBase = -1; }

        static void CiMark(ulong lot, List<ulong> ids)
        {
            if (!CiOn() || ids == null) return;
            sCiMark[lot] = new List<ulong>(ids);
            CbDiag("clouded-ids: mark lot=0x" + lot.ToString("X16") + " ids=" + ids.Count + " hash=0x" + CloudedIdentityCore.IdHash(ids).ToString("X8"));
        }

        // after a page-in's check (when = pagein) or in the round trip: ids against the mark, then the released holders back
        static void CiPageIn(Lot lot, ulong id, List<ulong> ids, List<string> classes, string when)
        {
            if (!CiOn()) return;
            if (ids != null && CiCompare(id, ids, classes, when)) sCiChecks++;
            CiReattach(id);
        }

        // true when the lot has a reference. With a first-page-in reference: exact. Else against the mark game (world-file ids
        // kept; EA's per-load script creates count as remade), then this page-in becomes the reference.
        static bool CiCompare(ulong id, List<ulong> ids, List<string> classes, string when)
        {
            List<ulong> want; List<string> markCls;
            if (sCiRef.TryGetValue(id, out want))
            {
                string d = CloudedIdentityCore.IdDiff(want, ids, 4);
                if (d.Length == 0) sCiEqual++;
                else { sCiDiffer++; CbDiag("clouded-ids: differs lot=0x" + id.ToString("X16") + " when=" + when + " " + d); }
                return true;
            }
            if (!sCiMark.TryGetValue(id, out want) || !sCbMarkClasses.TryGetValue(id, out markCls) || markCls.Count != want.Count || classes == null || classes.Count != ids.Count) return false;
            int kept, remade; List<string> rc = new List<string>();
            int un = CloudedIdentityCore.Pair(want, markCls, ids, classes, out kept, out remade, rc);
            if (un == 0) sCiEqual++; else sCiDiffer++;
            CbDiag("clouded-ids: first lot=0x" + id.ToString("X16") + " when=" + when + " kept=" + kept + " remade=" + remade + " unpaired=" + un + (rc.Count > 0 ? " remade-classes " + string.Join(",", rc.ToArray()) : ""));
            sCiRef[id] = new List<ulong>(ids);
            return true;
        }

        // ---- page-out entry (called by every page-out path before its objects go; recloud at the merge) ----
        // walkHits: "Type.member" of every outside reference to an object of the lot (the recloud Dangling walk). Returns null
        // when the lot may go (kRelease holders now hold ids), else the refusal; nothing is released on a refusal.
        public static string CiRelease(Lot lot, List<string> walkHits)
        {
            if (!CiOn()) return null;   // off: the page-out keeps its own checks, nothing changes
            if (lot == null) return "no lot";
            List<string> unknown = new List<string>();
            string why = CloudedIdentityCore.Refuse(walkHits, CiLiveCustom(), unknown);
            List<CloudedIdentityCore.Ref> refs = new List<CloudedIdentityCore.Ref>();
            List<Career> careers = new List<Career>();
            if (why == null) why = CiCareersOf(lot, refs, careers);
            List<CiUrn> urns = new List<CiUrn>();
            if (why == null) why = CiUrnsOf(lot, urns);
            if (why != null)
            {
                sCiRefused++;
                CbDiag("clouded-ids: refused lot=0x" + lot.LotId.ToString("X16") + " " + why + (unknown.Count > 1 ? " (+" + (unknown.Count - 1) + " more)" : ""));
                return why;
            }
            // only now, all-or-nothing: drop the direct references, EA's id field stays (the field write skips the setter)
            foreach (Career c in careers) sCiCareerLoc.SetValue(c, null);
            CiUrnsRelease(lot.LotId, urns);
            List<CloudedIdentityCore.Ref> have;
            if (!sCiOut.TryGetValue(lot.LotId, out have)) sCiOut[lot.LotId] = have = new List<CloudedIdentityCore.Ref>();
            have.AddRange(refs);
            CbDiag("clouded-ids: released lot=0x" + lot.LotId.ToString("X16") + " refs=" + refs.Count + " urns=" + urns.Count);
            return null;
        }

        // re-cloud page-out gate (docs/370 §58.1): walk every description for outside references to the lot's objects, then
        // CiRelease. Null = go (released refs reattach at this lot's page-in); else the refusal. Off: null, no walk.
        static string CiOutGate(Lot lot)
        {
            if (!CiOn()) return null;
            string refuse;
            List<string> hits = CiWalkHits(lot, out refuse);
            if (refuse != null) { sCiRefused++; CbDiag("clouded-ids: refused lot=0x" + lot.LotId.ToString("X16") + " " + refuse); return refuse; }
            return CiRelease(lot, hits);
        }

        // "Type.field" of every reference from a description (depth 4, BCL collections keep their holder's key) to a non-Sim
        // object on the lot or to a CareerLocation of one. A household / selected / unknown-scope description holding one refuses
        // (household untouched); past the node cap refuses (incomplete = never a silent accept).
        static List<string> CiWalkHits(Lot lot, out string refuse)
        {
            refuse = null;
            List<string> hits = new List<string>();
            Dictionary<object, bool> seen = new Dictionary<object, bool>(new RcByRef());
            List<object> kids = new List<object>();
            int nodes = 0;
            foreach (SimDescription d in SimDescription.GetSimDescriptionsInWorld())
            {
                if (d == null) continue;
                bool player = CiPlayer(d);
                Queue<object[]> q = new Queue<object[]>();
                q.Enqueue(new object[] { d, 0, "SimDescription" });
                while (q.Count > 0)
                {
                    if (++nodes > 200000) { refuse = "reference walk incomplete (node cap)"; return hits; }
                    object[] e = q.Dequeue();
                    object o = e[0]; int depth = (int)e[1]; string via = (string)e[2];
                    if (depth >= 4 || RecloudCore.Leaf(o)) continue;
                    bool bcl = o is Array || o.GetType().Namespace != null && o.GetType().Namespace.StartsWith("System");
                    if (o is Array) { if (!RecloudCore.Children(o, kids, 100000)) { refuse = "reference walk incomplete (array)"; return hits; } foreach (object v in kids) CiStep(lot, v, depth, via, player, hits, seen, q, ref refuse); }
                    else
                        foreach (FieldInfo f in RecloudCore.Fields(o.GetType()))
                        {
                            object v = null;
                            try { v = f.GetValue(o); } catch (Exception) { }
                            CiStep(lot, v, depth, bcl ? via : f.DeclaringType.Name + "." + f.Name, player, hits, seen, q, ref refuse);
                        }
                    if (refuse != null) return hits;
                }
            }
            return hits;
        }

        static void CiStep(Lot lot, object v, int depth, string key, bool player, List<string> hits, Dictionary<object, bool> seen, Queue<object[]> q, ref string refuse)
        {
            if (RecloudCore.Leaf(v) || refuse != null) return;
            bool on = false;
            GameObject g = v as GameObject;
            CareerLocation cl = v as CareerLocation;
            try
            {
                if (g != null) on = !(g is Sim) && !g.HasBeenDestroyed && g.LotCurrent == lot;
                else if (cl != null) on = cl.Owner != null && cl.Owner.LotCurrent == lot;
            }
            catch (Exception) { on = true; key += " (threw)"; }   // unknown = treated as a holder: refuses unless catalogued
            if (on)
            {
                if (player) { refuse = "household or unknown Sim holds " + key; return; }
                if (!hits.Contains(key)) hits.Add(key);
                return;
            }
            if (g != null || v is Lot || v is SimDescription || v is Household || seen.ContainsKey(v)) return;   // other roots walk themselves
            if (!v.GetType().IsValueType) seen[v] = true;
            q.Enqueue(new object[] { v, depth + 1, key });
        }

        static ICollection<string> CiLiveCustom()
        {
            // custom holders whose module is live in this build (the others arrive with their branches, docs/370 §58.4)
            List<string> l = new List<string>();
            l.Add("TombObject.replay");
            return l;
        }

        static readonly FieldInfo sCiCareerLoc = typeof(Career).GetField("mCareerLoc", BindingFlags.Instance | BindingFlags.NonPublic);
        const string kCiCareer = "Career.mCareerLoc";

        // descriptor Career.mCareerLoc: every job / school whose building is on the lot. A player description or a live Sim holds
        // the lot (refuse): household untouched, and a live Sim may read CareerLoc on any frame.
        static string CiCareersOf(Lot lot, List<CloudedIdentityCore.Ref> refs, List<Career> careers)
        {
            if (sCiCareerLoc == null) return "Career.mCareerLoc field not found";
            foreach (SimDescription d in SimDescription.GetSimDescriptionsInWorld())
            {
                if (d == null || d.CareerManager == null) continue;
                foreach (Career c in new Career[] { d.CareerManager.Occupation as Career, d.CareerManager.School })
                {
                    if (c == null || c.CareerLoc == null || c.CareerLoc.Owner == null || c.CareerLoc.Owner.LotCurrent != lot) continue;
                    if (IsPlayerDesc(d)) return "household or unknown Sim works here";
                    if (d.CreatedSim != null) return "a live Sim works here";
                    refs.Add(new CloudedIdentityCore.Ref(kCiCareer, d.SimDescriptionId, c.CareerLoc.Owner.ObjectId.Value));
                    careers.Add(c);
                }
            }
            return null;
        }

        static void CiReattach(ulong lot)
        {
            CiUrnsReattach(lot);
            List<CloudedIdentityCore.Ref> refs;
            if (!sCiOut.TryGetValue(lot, out refs) || refs.Count == 0) return;
            List<CloudedIdentityCore.Ref> dangling = new List<CloudedIdentityCore.Ref>();
            int done = CloudedIdentityCore.Reattach(refs, id => GameObject.GetObject<GameObject>(new ObjectGuid(id)) != null, CiAttach, dangling);
            sCiAttached += done; sCiDangling += dangling.Count;
            foreach (CloudedIdentityCore.Ref r in dangling)
                CbDiag("clouded-ids: dangling lot=0x" + lot.ToString("X16") + " holder=" + r.Key + " desc=0x" + r.Holder.ToString("X16") + " id=0x" + r.Id.ToString("X16"));
            if (refs.Count == 0) sCiOut.Remove(lot);
            CbDiag("clouded-ids: reattached lot=0x" + lot.ToString("X16") + " refs=" + done + " dangling=" + dangling.Count + " left=" + refs.Count);
        }

        // the same binding EA's Career.OnLoadFixup makes from mCareerLocOwnerGuid: the building's location for this career, worker added
        static bool CiAttach(CloudedIdentityCore.Ref r)
        {
            if (r.Key != kCiCareer) return false;
            try
            {
                SimDescription d = SimDescription.Find(r.Holder);
                RabbitHole rh = GameObject.GetObject<RabbitHole>(new ObjectGuid(r.Id));
                if (d == null || d.CareerManager == null || rh == null || rh.CareerLocations == null) return false;
                foreach (Career c in new Career[] { d.CareerManager.Occupation as Career, d.CareerManager.School })
                {
                    CareerLocation loc;
                    if (c == null || c.CareerLoc != null || !rh.CareerLocations.TryGetValue((ulong)c.Guid, out loc)) continue;
                    c.CareerLoc = loc;
                    if (!loc.Workers.Contains(d)) loc.Workers.Add(d);
                    return true;
                }
            }
            catch (Exception x) { DiagLine("clouded-ids: attach threw " + x.GetType().Name); }
            return false;
        }

        // harness "ids": every marked lot that is in now, ids against the mark; "idsrefs" also counts career and preferred-vehicle ids
        // that name no object while no born lot is left (a stable id must always resolve once everything is in)
        static string CiCheckOp(bool refs)
        {
            if (!CiOn()) return "clouded-ids: off";
            int lots = 0, equal = 0, pending = 0, careerBad = 0, vehBad = 0;
            foreach (Lot lot in LotManager.AllLots)
            {
                List<ulong> mark;
                if (lot == null || !sCiMark.TryGetValue(lot.LotId, out mark)) continue;
                if (CbIndex(lot.LotId) >= 0) { pending++; continue; }
                lots++;
                CbLotState st = CbState(lot, lot.LotId);
                int before = sCiDiffer;
                if (CiCompare(lot.LotId, st.Ids, st.Classes, "op") && sCiDiffer == before) equal++;
            }
            if (refs && pending == 0)
                foreach (SimDescription d in SimDescription.GetSimDescriptionsInWorld())
                {
                    if (d == null) continue;
                    if (d.CareerManager != null)
                        foreach (Career c in new Career[] { d.CareerManager.Occupation as Career, d.CareerManager.School })
                            if (c != null && c.CareerLoc != null && (c.CareerLoc.Owner == null || c.CareerLoc.Owner.HasBeenDestroyed)) careerBad++;
                    if (d.GetPreferredVehicle() == null && CiPreferredSet(d)) vehBad++;
                }
            if (refs && pending == 0 && sCiVehBase < 0) sCiVehBase = vehBad;
            string r = "clouded-ids: check lots " + lots + " equal " + equal + " differs " + (lots - equal) + " pending " + pending + " marked " + sCiMark.Count
                + " pageins " + sCiChecks + "/" + sCiEqual + "/" + sCiDiffer + " attached " + sCiAttached + " dangling " + sCiDangling + " refused " + sCiRefused
                + " out " + sCiOut.Count + " urns " + sCiUrnOut + "/" + sCiUrnIn + "/" + sCiUrnDangling + " held " + sCiHeld.Count + (refs ? " career-unresolved " + careerBad + " vehicle-unresolved " + vehBad + " vehicle-new " + Math.Max(0, vehBad - Math.Max(0, sCiVehBase)) : "");
            DiagLine(r);
            return r;
        }

        static readonly FieldInfo sCiPrefVeh = typeof(SimDescription).GetField("mPreferredVehicleGuid", BindingFlags.Instance | BindingFlags.NonPublic);
        static bool CiPreferredSet(SimDescription d)
        {
            try { return sCiPrefVeh != null && ((ObjectGuid)sCiPrefVeh.GetValue(d)) != ObjectGuid.InvalidObjectGuid; } catch (Exception) { return false; }
        }
    }
}

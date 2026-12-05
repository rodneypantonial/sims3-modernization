using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI.CAS;

namespace Ts3Fixes
{
    // Urnstones on a re-clouded lot (docs/370 §58.7, switch kCloudedStableIds, default off). EA's Urnstone.Dispose disposes the
    // dead Sim's description (relationships, family tree, outfits) when DeadSimsDescription is set, so page-out first assigns the
    // field null (a plain field write: SetDeadSimDescription would also clear the household id and the plaque) and holds the
    // description here keyed by the urn's id. Page-in assigns it back and runs what EA's OnLoad / startup run for it. While the
    // urn is out, SimDescription.Find, GetHomelessSimDescriptionsFromUrnstones and the daily genealogy purge see the held
    // descriptions as if the urn were in (hooks below). Links from outside: BuffInstanceHaunted.mUrnStone (a haunted non-player
    // Sim) is a stub (id) resolved at page-in; the grim reaper situation and travel lists refuse (a Sim on the lot / travel
    // already refuses the re-cloud); ScienceLab only touches urns in a Sim's inventory, which never page.
    public static partial class Fixes
    {
        sealed class CiUrn
        {
            public ulong UrnId; public SimDescription Desc; public bool HadAlarm; public List<ulong> Haunted = new List<ulong>();
        }

        // per lot until its page-in; bounded by the urns of paged-out lots
        static readonly Dictionary<ulong, List<CiUrn>> sCiUrns = new Dictionary<ulong, List<CiUrn>>();
        // held descriptions by SimDescriptionId (the lookups read this)
        static readonly Dictionary<ulong, SimDescription> sCiHeld = new Dictionary<ulong, SimDescription>();
        static int sCiUrnOut, sCiUrnIn, sCiUrnDangling;

        static readonly FieldInfo sCiGhostAlarm = typeof(Urnstone).GetField("mGhostAlarm", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly MethodInfo sCiUrnMaterial = typeof(Urnstone).GetMethod("UpdateMaterialState", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);

        static bool CiPlayer(SimDescription d)
        {
            try
            {
                if (d == null) return true;
                return CloudedIdentityCore.DeadDescPlayer(Household.ActiveHousehold != null, d.IsDead, d.Household != null, d.CreatedSim != null, IsPlayerDesc(d));
            }
            catch (Exception) { return true; }
        }

        // every urn of the lot's object vector: refusal or the release list (nothing changes here)
        static string CiUrnsOf(Lot lot, List<CiUrn> urns)
        {
            if (sCiGhostAlarm == null || sCiUrnMaterial == null) return "urnstone: Urnstone fields not found";
            Urnstone[] here = lot.GetObjects<Urnstone>();
            if (here == null || here.Length == 0) return null;
            Sim[] sims = Sims3.Gameplay.Queries.GetObjects<Sim>();
            foreach (Urnstone u in here)
            {
                if (u == null || u.HasBeenDestroyed) continue;
                SimDescription d = u.DeadSimsDescription;
                bool claimed = false, hauntsPlayer = false;
                CiUrn e = new CiUrn();
                foreach (Sim s in sims)
                {
                    if (s == null || s.HasBeenDestroyed) continue;
                    WorldBuilderDeathComponent wb = s.WorldBuilderDeath;
                    if (wb != null && wb.ClaimedGrave == u.ObjectId) claimed = true;
                    BuffHaunted.BuffInstanceHaunted h = s.BuffManager == null ? null : s.BuffManager.GetElement(BuffNames.Haunted) as BuffHaunted.BuffInstanceHaunted;
                    if (h == null || h.mUrnStone != u) continue;
                    if (CiPlayer(s.SimDescription)) hauntsPlayer = true; else e.Haunted.Add(s.SimDescription.SimDescriptionId);
                }
                string why = CloudedIdentityCore.UrnDecide(u.InInventory, d != null, u.MyGhost != null, claimed, d != null && CiPlayer(d), Sims3.Gameplay.GameStates.IsTravelling, hauntsPlayer);
                if (why == CloudedIdentityCore.kUrnSkip) continue;
                if (why != null) return why + " urn=0x" + u.ObjectId.Value.ToString("X16");
                if (d == null) continue;
                e.UrnId = u.ObjectId.Value; e.Desc = d;
                e.HadAlarm = ((AlarmHandle)sCiGhostAlarm.GetValue(u)) != AlarmHandle.kInvalidHandle;
                urns.Add(e);
            }
            return null;
        }

        // all-or-nothing caller: every check passed
        static void CiUrnsRelease(ulong lot, List<CiUrn> urns)
        {
            if (urns.Count == 0) return;
            List<CiUrn> have;
            if (!sCiUrns.TryGetValue(lot, out have)) sCiUrns[lot] = have = new List<CiUrn>();
            foreach (CiUrn e in urns)
            {
                Urnstone u = GameObject.GetObject<Urnstone>(new ObjectGuid(e.UrnId));
                foreach (ulong sd in e.Haunted) { BuffHaunted.BuffInstanceHaunted h = CiHaunt(sd); if (h != null && h.mUrnStone == u) h.mUrnStone = null; }
                u.DeadSimsDescription = null;   // Dispose now skips SimDescription.Dispose
                sCiHeld[e.Desc.SimDescriptionId] = e.Desc;
                have.Add(e);
                sCiUrnOut++;
                CbDiag("clouded-ids: urn out lot=0x" + lot.ToString("X16") + " urn=0x" + e.UrnId.ToString("X16") + " desc=0x" + e.Desc.SimDescriptionId.ToString("X16") + " alarm=" + (e.HadAlarm ? 1 : 0) + " haunted=" + e.Haunted.Count);
            }
        }

        static BuffHaunted.BuffInstanceHaunted CiHaunt(ulong descId)
        {
            SimDescription d = SimDescription.Find(descId);
            Sim s = d == null ? null : d.CreatedSim;
            return s == null || s.BuffManager == null ? null : s.BuffManager.GetElement(BuffNames.Haunted) as BuffHaunted.BuffInstanceHaunted;
        }

        // page-in (and every "lot untouched" failure): an urn that is back gets its description, EA's load steps and its stubs
        static void CiUrnsReattach(ulong lot)
        {
            List<CiUrn> have;
            if (!sCiUrns.TryGetValue(lot, out have)) return;
            for (int i = have.Count - 1; i >= 0; i--)
            {
                CiUrn e = have[i];
                Urnstone u = GameObject.GetObject<Urnstone>(new ObjectGuid(e.UrnId));
                if (u == null) continue;   // not back yet: stays held, the lookups keep serving it
                have.RemoveAt(i);
                sCiHeld.Remove(e.Desc.SimDescriptionId);
                if (u.DeadSimsDescription != null && u.DeadSimsDescription != e.Desc)
                {
                    sCiUrnDangling++;
                    CbDiag("clouded-ids: dangling urn=0x" + e.UrnId.ToString("X16") + " holds another description");
                    continue;
                }
                try
                {
                    u.DeadSimsDescription = e.Desc;
                    if (e.Desc.CreatedSim == null) e.Desc.Fixup();          // Urnstone.OnLoad
                    if (e.HadAlarm) u.CreateAlarmSpawnGhost();              // startup path with no ghost out (spawn hour re-rolled 0-3 h, as EA's own re-create)
                    sCiUrnMaterial.Invoke(u, null);
                    foreach (ulong sd in e.Haunted) { BuffHaunted.BuffInstanceHaunted h = CiHaunt(sd); if (h != null && h.mUrnStone == null) h.mUrnStone = u; }
                    sCiUrnIn++;
                    CbDiag("clouded-ids: urn in lot=0x" + lot.ToString("X16") + " urn=0x" + e.UrnId.ToString("X16") + " desc=0x" + e.Desc.SimDescriptionId.ToString("X16"));
                }
                catch (Exception x) { sCiUrnDangling++; DiagLine("clouded-ids: urn attach threw " + x.GetType().Name); }
            }
            if (have.Count == 0) sCiUrns.Remove(lot);
        }

        // ---- harness "deadrel[:<hex desc id>]" (read-only): every dead Sim in a lot urn (live) or held, its relationships + family
        // tree hashed (RelHash); the first answer per id is the reference, later answers count equal / differs. "disposed" =
        // IsValidDescription false (EA's Dispose ran), "lost" = a reference id no urn or held set has now, ghost alarms live
        // urns with an alarm (reference = the first answer). Process-session reference: survives save + reload.
        static readonly Dictionary<ulong, uint> sCiRelRef = new Dictionary<ulong, uint>();
        static int sCiGhostRef = -1;

        static string CiDeadRelOp(string op)
        {
            ulong only = 0;
            if (op.StartsWith("deadrel:") && !RcParse(op.Substring(8), out only)) return "clouded-ids: deadrel REFUSED bad id";
            Dictionary<ulong, SimDescription> dead = new Dictionary<ulong, SimDescription>();
            int ghosts = 0, urns = 0;
            foreach (Urnstone u in Sims3.Gameplay.Queries.GetObjects<Urnstone>())
            {
                if (u == null || u.HasBeenDestroyed || u.LotCurrent == null || u.LotCurrent.IsWorldLot) continue;
                SimDescription d = u.DeadSimsDescription;
                if (d == null) continue;
                urns++;
                try { if (sCiGhostAlarm != null && ((AlarmHandle)sCiGhostAlarm.GetValue(u)) != AlarmHandle.kInvalidHandle) ghosts++; } catch (Exception) { }
                dead[d.SimDescriptionId] = d;
            }
            foreach (KeyValuePair<ulong, SimDescription> e in sCiHeld) if (e.Value != null) dead[e.Key] = e.Value;
            int fresh = 0, equal = 0, differs = 0, disposed = 0, lost = 0;
            uint all = 0;
            foreach (KeyValuePair<ulong, SimDescription> e in dead)
            {
                if (only != 0 && e.Key != only) continue;
                if (!e.Value.IsValidDescription) disposed++;
                uint h = CloudedIdentityCore.RelHash(CiRelLines(e.Value));
                all += h;
                uint r;
                if (!sCiRelRef.TryGetValue(e.Key, out r)) { sCiRelRef[e.Key] = h; fresh++; }
                else if (r == h) equal++;
                else { differs++; CbDiag("clouded-ids: deadrel differs desc=0x" + e.Key.ToString("X16")); }
            }
            foreach (ulong id in sCiRelRef.Keys) if ((only == 0 || id == only) && !dead.ContainsKey(id)) lost++;
            if (sCiGhostRef < 0 && only == 0) sCiGhostRef = ghosts;
            string res = "clouded-ids: deadrel dead " + (only != 0 ? (dead.ContainsKey(only) ? 1 : 0) : dead.Count) + " new " + fresh + " equal " + equal + " differs " + differs
                + " disposed " + disposed + " lost " + lost + " urns " + urns + " ghost " + ghosts + " ghost-lost " + Math.Max(0, sCiGhostRef - ghosts) + " hash " + all.ToString("X8");
            DiagLine(res);
            return res;
        }

        static List<string> CiRelLines(SimDescription d)
        {
            List<string> l = new List<string>();
            try
            {
                Relationship[] rs = Relationship.GetRelationships(d);
                if (rs != null) foreach (Relationship r in rs) if (r != null) l.Add("rel " + r.GetOtherSimDescriptionId(d).ToString("X16") + " " + r.CurrentLTR);
                Genealogy g = d.Genealogy;
                if (g == null) { l.Add("no-genealogy"); return l; }
                if (g.Spouse != null) l.Add("spouse " + CiGenId(g.Spouse));
                if (g.Parents != null) foreach (Genealogy p in g.Parents) l.Add("parent " + CiGenId(p));
                if (g.Children != null) foreach (Genealogy c in g.Children) l.Add("child " + CiGenId(c));
                if (g.GetSiblings() != null) foreach (Genealogy s in g.GetSiblings()) l.Add("sibling " + CiGenId(s));
            }
            catch (Exception x) { l.Add("threw " + x.GetType().Name); }
            return l;
        }

        static string CiGenId(Genealogy g)
        {
            IMiniSimDescription m = g == null ? null : g.IMiniSimDescription;
            return m == null ? "none" : m.SimDescriptionId.ToString("X16");
        }

        // ---- lookups that read urns: answered for held descriptions as if the urn were in (installed only with kCloudedStableIds) ----
        static void ApplyCloudedIdentity()
        {
            if (!Instantiator.kCloudedStableIds) return;
            Patch(typeof(SimDescription), "Find", new Type[] { typeof(ulong) }, typeof(CiFindHook), "FindHook", "FindOrig");
            Patch(typeof(SimDescription), "GetHomelessSimDescriptionsFromUrnstones", Type.EmptyTypes, typeof(CiFindHook), "HomelessHook", "HomelessOrig");
            Patch(typeof(Genealogy), "PurgeDistantGenealogyRelations", new Type[] { typeof(List<Pair<Genealogy, int>>) }, typeof(CiFindHook), "PurgeHook", "PurgeOrig");
        }

        static readonly FieldInfo sCiDeadLinks = typeof(SimDescription).GetField("kPreservedGenealogyLinksForDeadSims", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        public static class CiFindHook
        {
            public static SimDescription FindHook(ulong id)
            {
                SimDescription d = FindOrig(id);
                SimDescription h;
                return d != null || sCiHeld.Count == 0 || !sCiHeld.TryGetValue(id, out h) ? d : h;
            }
            public static SimDescription FindOrig(ulong id) { return null; }

            public static List<SimDescription> HomelessHook()
            {
                List<SimDescription> l = HomelessOrig();
                if (sCiHeld.Count > 0 && l != null) foreach (SimDescription d in sCiHeld.Values) if (d != null && d.Household == null && !l.Contains(d)) l.Add(d);
                return l;
            }
            public static List<SimDescription> HomelessOrig() { return null; }

            // EA's caller adds every urn's dead Sim with the current home world as a root; held ones get the same root
            public static void PurgeHook(List<Pair<Genealogy, int>> roots)
            {
                if (sCiHeld.Count > 0 && roots != null && sCiDeadLinks != null)
                {
                    int links = (int)sCiDeadLinks.GetValue(null);
                    WorldName w = GameUtils.GetCurrentWorld();
                    foreach (SimDescription d in sCiHeld.Values)
                        if (d != null && d.HomeWorld == w && d.Genealogy != null) roots.Add(new Pair<Genealogy, int>(d.Genealogy, links));
                }
                PurgeOrig(roots);
            }
            public static void PurgeOrig(List<Pair<Genealogy, int>> roots) { }
        }
    }
}

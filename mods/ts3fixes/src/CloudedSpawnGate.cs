using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Objects.Gardening;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/370 §106 kCloudedSpawnGate (default off, needs cloudedborn; Rodney 2026-12-07): a clouded lot is terrain only, so the
    // spawns EA makes for it are invisible and only make the round trip differ (OL InsectJig, §104). Rule: §105 class A = set
    // membership (every ObjectSpawner set member and every object a spawner placed, CbSpawned: sets to depth 3 + §104 R2b ids),
    // minus the exact class C list in CloudedSpawnGateCore.kExclude.
    //   Clear: on every cloud path (born mark CbMark, re-cloud / page-out RcOut), before the mark or census, position inside the
    //   lot. Cause-effect spawners standing on the lot clear through EA's own ClearSpawnedObjects (§105 table), only when every
    //   member passes EA's test (its InUse branch resets the users, so such a spawner is kept whole); the rest is destroyed one by
    //   one: Destroy fires ObjectDisposed -> RemoveObjectFromSpawner -> UpdateSpawnAlarm, EA's DeleteOldestUntakenObject path.
    //   A crystal-plant soil goes with its plant (EA's own failure path destroys both, CrystalPlantSpawner.cs:140-157).
    //   Gate: ObjectSpawner.TryPlaceSpawnedObjectInWorld (SpkPlaceHook, every spawner, ForceSpawnInsects too) destroys a placed
    //   spawn whose position is inside a clouded lot and hands the caller null, EA's own failure ending (its zero-diameter
    //   cause-effect branch does the same); every caller checks null [verified, decompile].
    //   Page-in: kCloudedSpawnerCatchUp replays the lot's spawner alarms (ObjectSpawner.TriggerSpawn) and spawns fresh.
    // Household: household lots never cloud (no clear, no gate there). A spawn in an inventory, with a parent (held, carried,
    // slotted), InUse, or with a Fixes.HouseholdExempt Sim on its reference list is never touched (kept=, hh=). Counters [6020]
    // spawns cleared, [6021] spawns blocked, [6022] errors (EA's result kept).
    public static partial class Fixes
    {
        static bool SgOn() { return ShortcutOn("cloudedborn") && Instantiator.kCloudedSpawnGate; }

        static readonly Dictionary<ulong, int> sSgBlocked = new Dictionary<ulong, int>();   // per clouded lot, until its page-in line
        static FieldInfo sSgSet;

        static bool SgExcluded(GameObject g)
        {
            List<string> chain = new List<string>();
            for (Type t = g.GetType(); t != null && t != typeof(object); t = t.BaseType) chain.Add(t.Name);
            return CloudedSpawnGateCore.Excluded(chain);
        }

        static ulong SgLotAt(Vector3 p)
        {
            LotLocation loc = LotLocation.Invalid;
            Lot lot = LotManager.GetLot(World.GetLotLocation(p, ref loc));
            return lot == null || lot.IsWorldLot ? 0 : lot.LotId;
        }

        // EA's delete test plus ours (CloudedSpawnGateCore.Clearable); hh = a household-exempt Sim is on its reference list
        static bool SgClearable(GameObject g, out bool hh)
        {
            SgRefHh(g, out hh);
            return CloudedSpawnGateCore.Clearable(g.InInventory, g.Parent != null, g.InUse, hh);
        }

        // before the mark / census of a lot that is about to cloud: destroy its spawns. spawned = CbSpawned() of this pass or null.
        static int SgClear(Lot lot, Dictionary<ulong, bool> spawned, string via)
        {
            if (!SgOn() || lot == null) return 0;
            uint lo = Lo(lot.LotId), hi = Hi(lot.LotId);
            int n = 0, kept = 0, keptHh = 0, nat0 = CloudedNative.LotCount(lo, hi);
            bool hh = false;
            try
            {
                if (sSgSet == null) sSgSet = typeof(ObjectSpawner).GetField("mObjectSet", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                foreach (ICauseEffectSpawner c in Sims3.Gameplay.Queries.GetObjects<ICauseEffectSpawner>())
                {
                    ObjectSpawner s = c as ObjectSpawner;
                    if (s == null || s.HasBeenDestroyed || SgLotAt(s.Position) != lot.LotId) continue;
                    IDictionary set = sSgSet == null ? null : sSgSet.GetValue(s) as IDictionary;
                    if (set == null || set.Count == 0) continue;
                    int m = 0, mh = 0;
                    bool all = true;
                    foreach (object k in set.Keys)
                    {
                        GameObject g = k as GameObject;
                        if (g == null) continue;
                        m++;
                        if (SgExcluded(g) || !SgClearable(g, out hh)) { all = false; if (hh) mh++; }
                    }
                    MethodInfo clear = s.GetType().GetMethod("ClearSpawnedObjects", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                    if (!all || clear == null) { kept += m; keptHh += mh; continue; }
                    clear.Invoke(s, null);
                    n += m;
                }
                // fresh after an EA clear: the spawns of the child spawners it destroyed stay in no set, R2b still lists them
                if (n > 0 || spawned == null) spawned = CbSpawned();
                List<GameObject> drop = new List<GameObject>();
                foreach (ulong id in spawned.Keys)
                {
                    GameObject g = RcObj(id);
                    if (g == null || SgExcluded(g) || SgLotAt(g.Position) != lot.LotId) continue;
                    Plant plant = g is Soil ? ((Soil)g).GetPlant() : null;   // crystal plant on its spawned soil
                    bool hhPlant = false;
                    if (!SgClearable(g, out hh) || (plant != null && !CloudedSpawnGateCore.Clearable(plant.InInventory, false, plant.InUse, SgRefHh(plant, out hhPlant))))
                    {
                        kept++; if (hh || hhPlant) keptHh++;
                        continue;
                    }
                    if (plant != null) drop.Add(plant);
                    drop.Add(g);
                }
                foreach (GameObject g in drop)
                {
                    try { if (!g.HasBeenDestroyed) { g.Destroy(); n++; } } catch (Exception) { PatchCounters()[6022]++; }
                }
            }
            catch (Exception) { PatchCounters()[6022]++; }   // what was destroyed stays destroyed; the mark reads the lot as it is
            PatchCounters()[6020] += n;
            // native-drop = the native lot list shrank by that many at once [inferred: Destroy -> World.RemoveObjectFromObjectManager is
            // synchronous, docs/76]; a drop below n means the mark / census below still counted a destroyed spawn
            CbDiag(CloudedSpawnGateCore.ClearedLine(lot.LotId, n, via, kept, keptHh, nat0 - CloudedNative.LotCount(lo, hi)));
            return n;
        }

        static bool SgRefHh(GameObject g, out bool hh)
        {
            hh = false;
            List<Sim> refs = g.ReferenceList;
            if (refs != null) foreach (Sim s in refs) if (HouseholdExempt(s)) hh = true;
            return hh;
        }

        // SpkPlaceHook, after EA's placement (or the spawnerskip ending): a spawn placed inside a clouded lot is destroyed.
        // Not while a page-in or its check passes run (sCdOwn): those spawns belong to the paging lot and R2b leaves them out.
        static void SgGate(ref IGameObject retObj)
        {
            if (retObj == null || sCdOwn > 0 || !SgOn()) return;
            try
            {
                GameObject g = retObj as GameObject;
                if (g == null || g.HasBeenDestroyed || SgExcluded(g)) return;
                ulong lot = SgLotAt(g.Position);
                if (lot == 0 || !HpClouded(lot)) return;
                g.Destroy();
                retObj = null;
                int k; sSgBlocked.TryGetValue(lot, out k); sSgBlocked[lot] = k + 1;
                PatchCounters()[6021]++;
            }
            catch (Exception) { PatchCounters()[6022]++; }
        }

        // CbPageIn, the lot is in: how many spawns the gate blocked while it was clouded (one line per lot, also 0)
        static void SgPagedIn(ulong id)
        {
            if (!SgOn()) return;
            int k; sSgBlocked.TryGetValue(id, out k); sSgBlocked.Remove(id);
            CbDiag(CloudedSpawnGateCore.BlockedLine(id, k));
        }
    }
}

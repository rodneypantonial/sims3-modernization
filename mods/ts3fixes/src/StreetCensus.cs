using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // streetcensus (docs/372 SC0, log only, default off): one pass, one sim-minute after every world load, over the world lot's
    // objects (LotManager.GetWorldLot().GetObjects, i.e. the global object layer). Reads only: GetFootprintNameHashes,
    // IsFootprintEnabled, GetFootprintExtents, Route.IsPointRoutable at each footprint's extent centre. Changes no object, Sim or
    // route. The routable probe uses one route of a Sim that is neither household nor selected (unknown scope = household =
    // no probe, counted "noprobe"); the route is disposed at once and never planned. Sim objects on the world lot are only counted.
    // "blocked centre" = IsPointRoutable false there: the routing grid and any live footprint together (the grid alone is not
    // separable without toggling footprints, which the census never does) [inferred].
    // Counters [1994] world-lot objects seen, [1995] of them with an enabled footprint.
    // Lines (ts3native.log): "streetcensus: world ..." (totals), "streetcensus: class <type> ..." (largest 80 classes).
    public static partial class Fixes
    {
        sealed class ScClass { public int N, Fp, En, Ext, Rt, Blk; }
        static AlarmHandle sScAlarm = AlarmHandle.kInvalidHandle;

        // Instantiator / UfTpCleanupWorldLoad: every world load
        static void StreetCensusWorldLoad()
        {
            if (AlarmManager.Global == null) return;
            if (sScAlarm != AlarmHandle.kInvalidHandle) AlarmManager.Global.RemoveAlarm(sScAlarm);
            sScAlarm = AlarmManager.Global.AddAlarm(1f, TimeUnit.Minutes, delegate { try { StreetCensusPass(); } catch (Exception e) { DiagLine("streetcensus: error " + e.GetType().Name); } }, "Ts3Fixes.StreetCensus", AlarmType.NeverPersisted, null);
        }

        static void StreetCensusPass()
        {
            if (!ShortcutOn("streetcensus")) return;
            Lot wl = LotManager.GetWorldLot();
            if (wl == null) { DiagLine("streetcensus: no world lot"); return; }
            int t0 = System.Environment.TickCount;
            Dictionary<string, ScClass> byClass = new Dictionary<string, ScClass>();
            GameObject[] all = wl.GetObjects<GameObject>();
            Route route = null;
            int sims = 0, noProbe = 0;
            try
            {
                Sim probe = null;
                foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
                {
                    if (s == null || s.SimDescription == null || HouseholdExempt(s) || IsPlayerSim(s)) continue;
                    probe = s; break;
                }
                if (probe != null) route = probe.CreateRoute();
                int[] c = PatchCounters();
                for (int i = 0; i < all.Length; i++)
                {
                    GameObject o = all[i];
                    if (o == null) continue;
                    if (o is Sim) { sims++; continue; }
                    c[1994]++;
                    string key = o.GetType().FullName;
                    ScClass k;
                    if (!byClass.TryGetValue(key, out k)) byClass[key] = k = new ScClass();
                    k.N++;
                    uint[] hs = null;
                    try { hs = o.GetFootprintNameHashes(); } catch (Exception) { }
                    if (hs == null || hs.Length == 0) continue;
                    k.Fp++;
                    bool enabled = false, ext = false;
                    float cx = 0f, cz = 0f;
                    for (int j = 0; j < hs.Length; j++)
                    {
                        if (!o.IsFootprintEnabled(hs[j])) continue;
                        enabled = true;
                        Vector2 v0, v1; sbyte lvl;
                        if (!ext && o.GetFootprintExtents(hs[j], out v0, out v1, out lvl)) { ext = true; cx = (v0.x + v1.x) * 0.5f; cz = (v0.y + v1.y) * 0.5f; }
                    }
                    if (!enabled) continue;
                    k.En++; c[1995]++;
                    if (!ext) continue;
                    k.Ext++;
                    if (route == null) { noProbe++; continue; }
                    if (route.IsPointRoutable(new Vector3(cx, o.Position.y, cz))) k.Rt++; else k.Blk++;
                }
            }
            finally { if (route != null) route.Dispose(); }
            int n = 0, fp = 0, en = 0, ext2 = 0, rt = 0, blk = 0;
            List<KeyValuePair<string, ScClass>> top = new List<KeyValuePair<string, ScClass>>(byClass);
            foreach (KeyValuePair<string, ScClass> kv in top) { n += kv.Value.N; fp += kv.Value.Fp; en += kv.Value.En; ext2 += kv.Value.Ext; rt += kv.Value.Rt; blk += kv.Value.Blk; }
            top.Sort(delegate (KeyValuePair<string, ScClass> a, KeyValuePair<string, ScClass> b) { return b.Value.N.CompareTo(a.Value.N); });
            DiagLine("streetcensus: world " + World.GetWorldFileName() + " objects " + n + " sims " + sims + " classes " + byClass.Count + " footprint " + fp + " enabled " + en
                + " extents " + ext2 + " centreRoutable " + rt + " centreBlocked " + blk + " noprobe " + noProbe + " ms " + (System.Environment.TickCount - t0));
            for (int i = 0; i < top.Count && i < 80; i++)
            {
                ScClass k = top[i].Value;
                DiagLine("streetcensus: class " + top[i].Key + " n " + k.N + " footprint " + k.Fp + " enabled " + k.En + " extents " + k.Ext + " routable " + k.Rt + " blocked " + k.Blk);
            }
        }
    }
}

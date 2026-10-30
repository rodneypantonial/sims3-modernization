using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Socializing;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // Saved with the game: ids of every household that was ever the active one (docs/14 §8.6). EA keeps no such flag (only
    // SimDescription.IsNeverSelectable). Static persistence the way EA's own AcademicCareer.sAcademicSims (List<ulong>) is
    // saved: [PersistableStatic] on the field plus [assembly: PersistableStatic] (AssemblyInfo.cs); only EA types are stored.
    public class PlayedStore
    {
        [PersistableStatic] public static List<ulong> sPlayedHouseholds;
    }

    // Played households and the lighter cleanup tier (docs/14 §8.6). Every household that becomes the active one
    // (world load, Edit Town household switch, return from travel, selecting a Sim of another household: all send
    // EventTypeId.kHouseholdSelected from PlumbBob.CheckForChangeInActiveHousehold) is added to PlayedStore. Sims of a played
    // household and their genealogy relatives within kPlayedGenerations parent/child steps of a living member get the
    // lighter tier: kSaveCleanup rules, a larger picture cap (kPlayedSnapshotKeep), dead outfits like everyone's dead; no
    // history trim, no quiet-friend rule, no cleanse. Active-household members keep full protection (no rule touches them).
    // Counters: [423] played households in the set, [424] ids added this session, [425] pictures removed under the lighter
    // tier, [426] aggressive actions skipped for played Sims. Every cleanup action on a Sim logs one ts3native.log line
    // "savecleanup: <part> tier=<basic|light|aggr|dead|cap> hh=<id> played=<0|1> gen=<steps or -1> near=<0|1> sim=<id>".
    public static partial class Fixes
    {
        static EventListener sPlayedListener;
        static EventHandler sPlayedQuit;
        static Dictionary<ulong, int> sPlayedNear; // description id -> genealogy steps to a living played member, built per pass

        // World load (StartSaveCleanup). A save without the set starts an empty one; the world-quit reset keeps one world's
        // set out of the next load.
        static void PlayedWorldLoad()
        {
            if (sPlayedQuit == null) sPlayedQuit = delegate { PlayedStore.sPlayedHouseholds = null; sPlayedNear = null; };
            World.OnWorldQuitEventHandler -= sPlayedQuit;
            World.OnWorldQuitEventHandler += sPlayedQuit;
            if (PlayedStore.sPlayedHouseholds == null) PlayedStore.sPlayedHouseholds = new List<ulong>();
            if (sPlayedListener != null) EventTracker.RemoveListener(sPlayedListener);
            sPlayedListener = EventTracker.AddListener(EventTypeId.kHouseholdSelected, delegate(Event e) { MarkPlayed(Household.ActiveHousehold); return ListenerAction.Keep; });
            MarkPlayed(Household.ActiveHousehold);
            PatchCounters()[423] = PlayedStore.sPlayedHouseholds.Count;
            DiagLine("savecleanup: played households " + PlayedStore.sPlayedHouseholds.Count + " at load");
        }

        static void MarkPlayed(Household h)
        {
            List<ulong> set = PlayedStore.sPlayedHouseholds;
            if (h == null || set == null || set.Contains(h.HouseholdId)) return;
            set.Add(h.HouseholdId);
            int[] c = PatchCounters();
            c[423] = set.Count;
            c[424]++;
            DiagLine("savecleanup: played household added hh=" + h.HouseholdId + " (" + set.Count + " played)");
        }

        static bool HouseholdPlayed(Household h)
        {
            return h != null && PlayedStore.sPlayedHouseholds != null && PlayedStore.sPlayedHouseholds.Contains(h.HouseholdId);
        }

        // Genealogy steps (parent or child links) from the nearest living member of a played household, up to
        // kPlayedGenerations; every member of a played household is 0. Breadth-first, so each Sim gets its shortest distance.
        static Dictionary<ulong, int> BuildPlayedNear()
        {
            Dictionary<ulong, int> near = new Dictionary<ulong, int>();
            Dictionary<Genealogy, int> seen = new Dictionary<Genealogy, int>();
            Queue<Genealogy> queue = new Queue<Genealogy>();
            int max = Math.Max(0, Instantiator.kPlayedGenerations);
            foreach (Household h in Household.sHouseholdList)
            {
                if (!HouseholdPlayed(h)) continue;
                foreach (SimDescription d in h.AllSimDescriptions)
                {
                    if (d == null) continue;
                    near[d.SimDescriptionId] = 0;
                    if (!d.IsDead && d.Genealogy != null && !seen.ContainsKey(d.Genealogy)) { seen[d.Genealogy] = 0; queue.Enqueue(d.Genealogy); }
                }
            }
            while (queue.Count > 0)
            {
                Genealogy g = queue.Dequeue();
                int dist = seen[g];
                ulong id = GenealogyId(g);
                int had;
                if (id != 0 && (!near.TryGetValue(id, out had) || had > dist)) near[id] = dist;
                if (dist >= max) continue;
                List<Genealogy> next = new List<Genealogy>(g.Parents);
                next.AddRange(g.Children);
                foreach (Genealogy r in next)
                    if (r != null && !seen.ContainsKey(r)) { seen[r] = dist + 1; queue.Enqueue(r); }
            }
            return near;
        }

        static ulong GenealogyId(Genealogy g)
        {
            if (g.SimDescription != null) return g.SimDescription.SimDescriptionId;
            return g.IMiniSimDescription != null ? g.IMiniSimDescription.SimDescriptionId : 0;
        }

        // Steps to a living played member (<= kPlayedGenerations), or -1: the lighter tier applies when >= 0.
        static int PlayedGen(SimDescription d)
        {
            int g;
            return d != null && sPlayedNear != null && sPlayedNear.TryGetValue(d.SimDescriptionId, out g) ? g : -1;
        }

        static string ActFields(SimDescription d)
        {
            ulong hh = d != null && d.Household != null ? d.Household.HouseholdId : 0;
            int gen = PlayedGen(d);
            return " hh=" + hh + " played=" + (hh != 0 && HouseholdPlayed(d.Household) ? 1 : 0) + " gen=" + gen + " near=" + (gen >= 0 ? 1 : 0)
                + " sim=" + (d != null ? d.SimDescriptionId : 0);
        }

        // One ts3native.log line per cleanup action (the queue fails any "tier=aggr" line with near=1).
        static void CleanupAct(string part, string tier, SimDescription d)
        {
            DiagLine("savecleanup: " + part + " tier=" + tier + ActFields(d));
        }

        static void CleanupAct(string part, string tier, SimDescription a, SimDescription b)
        {
            DiagLine("savecleanup: " + part + " tier=" + tier + " a:" + ActFields(a) + " b:" + ActFields(b));
        }
    }
}

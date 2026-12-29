using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // The rules of the fixed Household.Cleanup (docs/588 B10 §13), free of game types so they can be tested offline.
    // A household with Sims in it is never disposed (Rodney 2026-12-29): damage is repaired and the household kept.
    // Disposed are only empty normal households and, without World Adventures, the tourist one (as EA).
    internal interface IHhTown<H, S> where H : class where S : class
    {
        bool Special(H h);
        List<S> Members(H h);                   // the live member list
        bool HasLink(H h);                      // the ScriptObject proxy
        void MakeLink(H h);
        bool Played(H h);                       // active or ever played; false when unknown
        H HomeOf(S s);                          // the household the Sim points to
        void SetHome(S s, H h);
        void Move(S s, H from, H to);           // must leave the Sim in one of the two, whatever throws
        void Dispose(H h, H heir);              // heir: took the Sims of a household emptied here, else null
        void Note(H h, string what);
        void Error(H h, Exception e);
    }

    internal static class HhCleanupCore
    {
        // Which of two households keeps a Sim listed in both: played, then normal, then more members, then the one the
        // Sim points to, then the first. Returns true when b beats a.
        internal static bool Beats(bool bPlayed, bool bSpecial, int bCount, bool bHome, bool aPlayed, bool aSpecial, int aCount, bool aHome)
        {
            if (bPlayed != aPlayed) return bPlayed;
            if (bSpecial != aSpecial) return aSpecial;
            if (bCount != aCount) return bCount > aCount;
            return bHome && !aHome;
        }

        // tourist: the household to drop (no World Adventures), else null
        internal static void Run<H, S>(List<H> all, H tourist, IHhTown<H, S> town) where H : class where S : class
        {
            List<H> hh = new List<H>();
            Dictionary<H, bool> broken = new Dictionary<H, bool>();   // threw once: never disposed
            Dictionary<H, int> size = new Dictionary<H, int>();
            Dictionary<S, H> keeper = new Dictionary<S, H>();
            Dictionary<H, H> heir = new Dictionary<H, H>();
            foreach (H h in all)
            {
                if (h == null) continue;
                hh.Add(h);
                try
                {
                    List<S> m = town.Members(h);
                    if (m.RemoveAll(delegate (S s) { return s == null; }) > 0) town.Note(h, "removed null member entries");
                    Dictionary<S, bool> seen = new Dictionary<S, bool>();
                    for (int i = 0; i < m.Count; i++)
                    {
                        if (!seen.ContainsKey(m[i])) { seen[m[i]] = true; continue; }
                        m.RemoveAt(i--);
                        town.Note(h, "removed a duplicate member entry");
                    }
                    size[h] = m.Count;
                }
                catch (Exception e) { broken[h] = true; town.Error(h, e); }
            }
            // one household per Sim: who keeps each
            foreach (H h in hh)
            {
                if (broken.ContainsKey(h)) continue;
                try
                {
                    foreach (S s in town.Members(h))
                    {
                        H a;
                        if (!keeper.TryGetValue(s, out a)) { keeper[s] = h; continue; }
                        H home = town.HomeOf(s);
                        if (Beats(town.Played(h), town.Special(h), size[h], home == h, town.Played(a), town.Special(a), size[a], home == a)) keeper[s] = h;
                    }
                }
                catch (Exception e) { broken[h] = true; town.Error(h, e); }
            }
            foreach (H h in hh)
            {
                if (broken.ContainsKey(h)) continue;
                try
                {
                    List<S> m = town.Members(h);
                    for (int i = 0; i < m.Count; i++)
                    {
                        S s = m[i];
                        H k;
                        if (!keeper.TryGetValue(s, out k) || k == h) continue;
                        m.RemoveAt(i--);
                        heir[h] = k;
                        town.Note(h, "removed a member also listed in another household, which keeps it");
                        town.SetHome(s, k);
                    }
                }
                catch (Exception e) { broken[h] = true; town.Error(h, e); }
            }
            // EA's re-home pass: a Sim that points elsewhere
            Dictionary<H, bool> known = new Dictionary<H, bool>();
            foreach (H h in hh) known[h] = true;
            foreach (H h in hh)
            {
                if (broken.ContainsKey(h)) continue;
                try
                {
                    if (town.Special(h)) continue;
                    List<S> m = town.Members(h);
                    for (int i = 0; i < m.Count; )
                    {
                        S s = m[i];
                        H other = town.HomeOf(s);
                        if (other == null || (other != h && (!known.ContainsKey(other) || broken.ContainsKey(other) || other == tourist))) town.SetHome(s, h);
                        else if (other != h)
                        {
                            int before = m.Count;
                            town.Move(s, h, other);
                            if (m.Count < before) continue;
                        }
                        i++;
                    }
                }
                catch (Exception e) { broken[h] = true; town.Error(h, e); }
            }
            foreach (H h in hh)
            {
                if (broken.ContainsKey(h)) continue;
                try
                {
                    bool drop = h == tourist;
                    if (!drop)
                    {
                        if (town.Special(h)) continue;
                        if (town.Members(h).Count > 0)     // the last guard: never dispose a household with Sims
                        {
                            if (!town.HasLink(h)) { town.MakeLink(h); town.Note(h, "made its missing link object again"); }
                            continue;
                        }
                    }
                    H k;
                    heir.TryGetValue(h, out k);
                    town.Note(h, drop ? "disposed: tourist household without World Adventures" : "disposed: no members");
                    town.Dispose(h, k);
                }
                catch (Exception e) { town.Error(h, e); }
            }
        }
    }
}

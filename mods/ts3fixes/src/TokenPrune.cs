using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/370 §242 (docs/1056 H15: MEM-M2 token maps, MEM-M5 world-quit leaks, MEM-M6 seen sets; lane T4, 2026-12-22).
    // Switch cloudedtokenprune (Instantiator.kCloudedTokenPrune, default OFF). Off: every entry point returns after one bool,
    // nothing is recorded, nothing is cleared that was not cleared before. Memory only, never saved.
    // 1. Epoch prune of dead re-cloud tokens (TokenPruneCore holds the rule and why it is exact): RcOutBody numbers each seed
    //    (TkpSeedLot), TkpTick runs one capped step a sim step during a pass, one pass a minute, only while no re-cloud op, drop,
    //    frozen page-out or save runs and the re-cloud state is not damaged. Maps: sRcTokObject, sRcTokSim, sRcTokLot,
    //    sRcTokPruned (objects whose HasBeenDestroyed never turns back). sRcTokDesc / sRcTokHh are left (keyed by description /
    //    household id, bounded by the town; "dead" there is not permanent). The six maps are already dropped at world quit and
    //    at world load (RcWorldQuit / RcWorldLoaded call RcDropTokens), switch or not.
    // 2. World quit (switch on): sRhHhTrips (keyed by SimDescription), sSvcDone (keyed by InteractionInstance), sRhHhCommutes
    //    unless a harness commute-base baseline is armed (the commute op compares across worlds then), sMgCreator and sCdSeen
    //    (both ids of the world that ends). Our own sightings (they hold object references) and seed numbers end at every quit.
    // 3. Seen sets (switch on): once sCdSeen or sMgCreator holds TokenPruneCore.kSeenFrom ids, or right after one refused an add
    //    at its 32768 cap (counted), each pass drops the ids whose object is gone or destroyed (an object still being made answers
    //    through its pre-init proxy and is kept); never while one of our own creates runs (sCdOwn).
    // Household, selected and unknown-scope Sims: nothing here reads or changes a Sim; see TokenPruneCore.
    public static partial class Fixes
    {
        static readonly TokenPruneCore sTkp = new TokenPruneCore();
        static readonly List<ObjectGuid> sTkpCdDrop = new List<ObjectGuid>();
        static readonly List<ulong> sTkpMgDrop = new List<ulong>();
        static long sTkpLineAt;

        static bool TkpOn() { return ShortcutOn("cloudedtokenprune"); }

        static readonly Predicate<object> sTkpDead = delegate (object o) { GameObject g = o as GameObject; return g != null && g.HasBeenDestroyed; };
        static readonly Predicate<ObjectGuid> sTkpGuidDead = delegate (ObjectGuid g) { return TkpIdDead(g.Value); };
        static readonly Predicate<ulong> sTkpIdDead = delegate (ulong id) { return TkpIdDead(id); };

        // gone (no proxy, none being made) or destroyed; unreadable = kept
        static bool TkpIdDead(ulong id)
        {
            try
            {
                ObjectGuid og = new ObjectGuid(id);
                IScriptProxy p = CloudedHouseboatsCore.Fallback(Simulator.GetProxy(og), Simulator.GetProxyPreInit(og));
                if (p == null) return true;
                GameObject g = p.Target as GameObject;
                return g != null && g.HasBeenDestroyed;
            }
            catch (Exception) { return false; }
        }

        // RcOutBody, right before RcSeed: this seed's number for the lot (switch off: nothing)
        static void TkpSeedLot(ulong lot) { if (TkpOn()) sTkp.SeedLot(lot); }

        // sCdSeen / sMgCreator refused an add at their cap: counted, and the next pass prunes that set whatever its size
        static void TkpSeenFull()
        {
            if (!TkpOn()) return;
            sTkp.SeenFull++;
            sTkp.AskSeen();
        }

        static Dictionary<ulong, object> TkpMap(int phase)
        {
            switch (phase) { case 0: return sRcTokObject; case 1: return sRcTokSim; case 2: return sRcTokLot; case 3: return sRcTokPruned; }
            return null;
        }

        // RtStep (every CbStep): one capped step of the running pass
        static void TkpTick()
        {
            if (!TkpOn()) return;
            try
            {
                long now = CbNowUs();
                TokenPruneCore c = sTkp;
                if (!c.Due(now)) return;
                if (sRcJob != null || sRcSlice != null || sFpoIt != null || sFpoId != 0 || sRcDamaged || sSaveBarrier || SaveInProgress()) return;   // the next idle step goes on
                int phase = c.Phase;
                if (phase < TokenPruneCore.kMaps) { c.StepMap(TkpMap(phase), sTkpDead, c.MinOut(sRcLots.Keys), TokenPruneCore.kCap, now); }
                else if (sCdOwn > 0) return;
                else if (phase == TokenPruneCore.kMaps) { if (Instantiator.kCloudedCreateDetect) c.StepSeen(sCdSeen, sTkpGuidDead, sTkpCdDrop, TokenPruneCore.kCap, now); else c.Skip(now); }
                else { if (MgLogOn()) c.StepSeen(sMgCreator, sTkpIdDead, sTkpMgDrop, TokenPruneCore.kCap, now); else c.Skip(now); }
                if (!c.Active && now >= sTkpLineAt) { sTkpLineAt = now + 600000000; DiagLine(c.Line("10min", TkpTokens())); }   // a pass ended: at most one line in 10 min
            }
            catch (Exception x) { sTkp.Skip(CbNowUs()); DiagLine("tokenprune: step threw " + x.GetType().Name); }
        }

        static int TkpTokens()
        {
            int n = 0;
            for (int i = 0; i < TokenPruneCore.kMaps; i++) { Dictionary<ulong, object> m = TkpMap(i); if (m != null) n += m.Count; }
            return n;
        }

        // CbWorldQuit (after RcWorldQuit, before CdQuit)
        static void TkpWorldQuit()
        {
            bool on = TkpOn();
            if (on)
            {
                try
                {
                    long n = sRhHhTrips.Count + sSvcDone.Count + sMgCreator.Count + sCdSeen.Count;
                    sRhHhTrips.Clear();   // keyed by SimDescription of the world that ends (log only: one commute line per shift)
                    sSvcDone.Clear();     // keyed by InteractionInstance; a load finds none (SaveStackHooks.cs, unseenservice)
                    if (sRhHhCommuteBase == null) { n += sRhHhCommutes.Count; sRhHhCommutes.Clear(); }   // armed baseline: the commute op still compares
                    sMgCreator.Clear(); sCdSeen.Clear();   // ids of the world that ends (MgReset / CdReset clear them again at the next load)
                    sTkp.QuitCleared += n;
                    DiagLine(sTkp.Line("quit", TkpTokens()));
                }
                catch (Exception x) { DiagLine("tokenprune: quit threw " + x.GetType().Name); }
            }
            sTkp.Quit();
            sTkpCdDrop.Clear(); sTkpMgDrop.Clear(); sTkpLineAt = 0;
        }
    }
}

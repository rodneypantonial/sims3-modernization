using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Services;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/370 §42 Sim-blocked unload (all paths). Switch kCloudedDesimStub (shortcut "unloaddesim"), default off. One module
    // for every unload path: born clouding and re-cloud call it now; street cloud and Atlas tile page-out / paging later.
    // Swappable: far-Sims replace ClearArea / BeforeEnter with a far-state hand-off (same two calls).
    //   ClearArea(area): non-household Sims on the area (or heading to it before it unloads) are de-instantiated with EA's own
    //     fade-out-and-destroy (GameObject.FadeOut destroyObject -> Sim.Destroy -> Dispose clears SimDescription.CreatedSim; the
    //     SimDescription and household stay). Unseen: queue cancelled, then destroyed. Seen: queue cancelled, EA Go Here to a
    //     point off the area, destroyed once unseen; the 2 s seen-NPC ceiling falls back to the same EA fade (never a pop).
    //     The area unloads at once (walks in flight do not hold it). A household, selected or unknown-scope Sim refuses.
    //   BeforeEnter(lot): an instantiation for a lot (SimDescription.Instantiate / InstantiateOffScreen) or a go-home pages the
    //     lot in first, synchronously, before EA's body.
    // Counters: none (log lines "clouded-desim: ..." through DiagLine, capped).
    public static partial class Fixes
    {
        static bool UdOn() { return ShortcutOn("unloaddesim") && ShortcutOn("cloudedborn"); }

        sealed class UdWalk { public Sim S; public long T0; public string Area; public bool Failed; }
        static readonly List<UdWalk> sUdWalks = new List<UdWalk>();
        static int sUdLines;

        static void UdLog(string s) { if (sUdLines++ < 200) { ShortcutLog(s); CbDiag(s); } }

        static bool UdPlayer(Sim s) { try { return s == null || s.SimDescription == null || IsPlayerSim(s); } catch (Exception) { return true; } }

        // a queued interaction of s targets an object on the lot
        static bool UdHeading(Sim s, Lot lot)
        {
            try
            {
                if (s.InteractionQueue == null) return false;
                foreach (InteractionInstance ii in s.InteractionQueue.InteractionList)
                {
                    GameObject t = ii == null ? null : ii.Target as GameObject;
                    if (t != null && t.LotCurrent == lot && s.LotCurrent != lot) return true;
                }
            }
            catch (Exception) { return true; }   // unreadable queue: treat as heading (pages in, the safe side)
            return false;
        }

        // Clear one lot's Sims for an unload. clouded = the lot is already out (born, re-clouded): a Sim heading to it then
        // needs a page-in. Returns true = the lot may stay / go out now; false = keep it loaded (refs says why).
        static bool ClearArea(Lot lot, string reason, bool clouded, out string refs)
        {
            refs = "";
            if (lot == null) { refs = "no lot"; return false; }
            List<int> acts = new List<int>();
            List<Sim> touch = new List<Sim>();
            int keep = 0, pin = 0;
            foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
            {
                if (s == null || s.HasBeenDestroyed) continue;
                bool onLot, resident, heading, player;
                try { onLot = s.LotCurrent == lot; resident = s.LotHome == lot; heading = !onLot && UdHeading(s, lot); player = UdPlayer(s); }
                catch (Exception) { onLot = true; resident = heading = false; player = true; }
                bool seen = onLot || heading ? !TownieUnseen(s, null) : false;
                int a = UnloadDesimCore.Classify(player, true, onLot, resident, heading, seen, clouded);
                if (a == UnloadDesimCore.kIgnore) continue;
                acts.Add(a);
                if (a == UnloadDesimCore.kKeep) { keep++; if (keep <= 3) refs += "keep " + s.FullName + "; "; }
                else if (a == UnloadDesimCore.kPageIn) { pin++; UdLog("clouded-desim: pagein-for sim=" + s.FullName + " lot=0x" + lot.LotId.ToString("X16") + " why=heading (" + reason + ")"); }
                else touch.Add(s);
            }
            if (!UnloadDesimCore.LotClear(acts)) { if (pin > 0) refs += "heading " + pin; return false; }
            int walk = 0;
            foreach (Sim s in touch)
            {
                if (UdStart(s, lot)) walk++;
            }
            if (touch.Count > 0)
                UdLog("clouded-desim: lot=0x" + lot.LotId.ToString("X16") + " sims=" + touch.Count + " walkoff=" + walk + " refs=" + reason);
            return true;
        }

        // cancel (EA's own CancelAllInteractions), then unseen: EA fade-and-destroy; seen: EA Go Here off the lot, polled by UdTick
        static bool UdStart(Sim s, Lot lot)
        {
            foreach (UdWalk x in sUdWalks) if (x.S == s) return true;   // already walking off (the scan repeats each second)
            try { if (s.InteractionQueue != null) s.InteractionQueue.CancelAllInteractions(); } catch (Exception) { }
            if (TownieUnseen(s, null)) { UdFade(s); return false; }
            UdWalk w = new UdWalk(); w.S = s; w.T0 = CbNowUs(); w.Area = "0x" + lot.LotId.ToString("X16");
            try
            {
                // [verified, decompiled Service.GetPositionInRandomLot] EA: a footpath or sidewalk off screen near the lot entry (30 m, then 200 m)
                Vector3 p = Service.GetPositionInRandomLot(lot);
                Terrain.GoHere go = Terrain.GoHere.GetSingleton(s, p).CreateInstance(Terrain.Singleton, s, new InteractionPriority(InteractionPriorityLevel.High), false, true) as Terrain.GoHere;
                if (go == null) w.Failed = true;
                else { go.SetDestination(p, Terrain.GoHere.DestinationType.OnTerrain); w.Failed = !s.InteractionQueue.Add(go); }
            }
            catch (Exception) { w.Failed = true; }
            sUdWalks.Add(w);
            return true;
        }

        static readonly List<SimDescription> sUdGone = new List<SimDescription>();   // de-instantiated this world (harness check only)
        static void UdFade(Sim s)
        {
            if (UdPlayer(s)) { CbDiag("clouded-desim: household-touched sim=" + (s == null ? "?" : s.FullName) + " (refused)"); return; }   // never: queue logForbid
            try { if (!s.HasBeenDestroyed) { SimDescription d = s.SimDescription; s.FadeOut(false, true); if (d != null && sUdGone.Count < 64) sUdGone.Add(d); } } catch (Exception) { }
        }

        // harness "cloudedborn desimhome": a de-instantiated NPC whose home is still out is made for its home lot through EA's
        // SimDescription.Instantiate(Lot) (the destination hook pages the lot in first), then sent home with EA's MakeSimGoHome
        static string UdHomeCheck()
        {
            foreach (SimDescription d in sUdGone)
            {
                Lot home = d == null ? null : d.LotHome;
                if (home == null || d.CreatedSim != null || CbIndex(home.LotId) < 0) continue;
                Sim s = d.Instantiate(home);
                bool paged = CbIndex(home.LotId) < 0;
                bool sent = s != null && Sim.MakeSimGoHome(s, false);
                string r = "clouded-desim: gohome-check sim=" + d.FullName + " lot=0x" + home.LotId.ToString("X16") + " paged=" + paged + " instantiated=" + (s != null) + " gohome=" + sent;
                CbDiag(r);
                return r;
            }
            string n = "clouded-desim: gohome-check none (gone " + sUdGone.Count + ")";
            CbDiag(n);
            return n;
        }

        // once a frame (CbStep): walks that turned unseen are destroyed; the ceiling or a failed walk fades (EA's path)
        static void UdTick()
        {
            if (sUdWalks.Count == 0) return;
            long now = CbNowUs();
            for (int i = sUdWalks.Count - 1; i >= 0; i--)
            {
                UdWalk w = sUdWalks[i];
                bool alive = w.S != null && !w.S.HasBeenDestroyed;
                bool player = alive && UdPlayer(w.S);
                int r = UnloadDesimCore.WalkStep((now - w.T0) / 1000.0, alive, player, alive && !player && TownieUnseen(w.S, null), w.Failed);
                if (r == UnloadDesimCore.kWait) continue;
                if (r == UnloadDesimCore.kDoneDestroy || r == UnloadDesimCore.kDoneFade) UdFade(w.S);
                UdLog("clouded-desim: walkoff sim=" + (alive ? w.S.FullName : "?") + " lot=" + w.Area + " ms=" + (now - w.T0) / 1000 + " result=" + UnloadDesimCore.StepName(r));
                sUdWalks.RemoveAt(i);
            }
        }

        // live scan of a born lot whose first refusal is an NPC-home rule: lift them when every Sim behind them clears
        static int UdLive(Lot lot, CloudedCore.LotFacts f, bool vacant, int r)
        {
            f.DesimClear = CloudedCore.kYes;
            int r2 = CloudedCore.Decide(f, vacant, VnOn());
            if (r2 != CloudedCore.kCloudable) return r2;
            string refs;
            return ClearArea(lot, "born", true, out refs) ? CloudedCore.kCloudable : r;
        }

        static void UdReset() { sUdWalks.Clear(); sUdGone.Clear(); sUdLines = 0; }

        // destination rule: a lot that is out pages in before a Sim is made for it or sent home to it
        static void BeforeEnter(Lot lot, string why, string who)
        {
            if (lot == null || !UdOn() || CbCount() <= 0 || CbIndex(lot.LotId) < 0) return;
            UdLog("clouded-desim: pagein-for sim=" + who + " lot=0x" + lot.LotId.ToString("X16") + " why=" + why);
            CbFirst(lot, "desim " + why);
        }

        static void ApplyUnloadDesim()
        {
            Patch(typeof(SimDescription), "Instantiate", new Type[] { typeof(Lot), typeof(ResourceKey) }, typeof(UdDescHook), "InstHook", "InstOrig");
            Patch(typeof(SimDescription), "InstantiateOffScreen", new Type[] { typeof(Lot), typeof(ResourceKey) }, typeof(UdDescHook), "OffHook", "OffOrig");
            Patch(typeof(Sim), "MakeSimGoHome", new Type[] { typeof(Sim), typeof(bool), typeof(InteractionPriority), typeof(Sim.WalkStyle), typeof(Sims3.Gameplay.Autonomy.Callback), typeof(Sims3.Gameplay.Autonomy.Callback), typeof(Sims3.Gameplay.Autonomy.Callback) }, typeof(UdHooks), "GoHomeHook", "GoHomeOrig");   // the overload the shorter two call
        }

        public class UdDescHook
        {
            public Sim InstHook(Lot lot, ResourceKey outfitKey)
            {
                try { BeforeEnter(lot, "instantiate", ((SimDescription)(object)this).FullName); } catch (Exception) { }
                return InstOrig(lot, outfitKey);
            }
            public Sim InstOrig(Lot lot, ResourceKey outfitKey) { return null; } // receives SimDescription.Instantiate(Lot,ResourceKey)
            public Sim OffHook(Lot lot, ResourceKey outfitKey)
            {
                try { BeforeEnter(lot, "instantiate offscreen", ((SimDescription)(object)this).FullName); } catch (Exception) { }
                return OffOrig(lot, outfitKey);
            }
            public Sim OffOrig(Lot lot, ResourceKey outfitKey) { return null; } // receives SimDescription.InstantiateOffScreen(Lot,ResourceKey)
        }

        public class UdHooks
        {
            public static bool GoHomeHook(Sim sim, bool driven, InteractionPriority pri, Sim.WalkStyle ws, Sims3.Gameplay.Autonomy.Callback a, Sims3.Gameplay.Autonomy.Callback b, Sims3.Gameplay.Autonomy.Callback c)
            {
                try { if (sim != null) BeforeEnter(sim.LotHome, "go home", sim.FullName); } catch (Exception) { }
                return GoHomeOrig(sim, driven, pri, ws, a, b, c);
            }
            public static bool GoHomeOrig(Sim sim, bool driven, InteractionPriority pri, Sim.WalkStyle ws, Sims3.Gameplay.Autonomy.Callback a, Sims3.Gameplay.Autonomy.Callback b, Sims3.Gameplay.Autonomy.Callback c) { return false; } // receives Sim.MakeSimGoHome (7 args)
        }
    }
}

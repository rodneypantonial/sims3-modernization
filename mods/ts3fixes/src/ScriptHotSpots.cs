using System;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // Script hot spots of docs/74 (PLAN gap 8): small caches and early-outs on game methods that the managed samples show
    // hot, each behind its own tuning (default off) and test switch. Game-independent pieces live in TickMemo.cs.
    public static partial class Fixes
    {
        // Verify switches (detailprioverify, hoursmemoverify) check one call in kVerifyEvery against the game's own method,
        // so an A/B half with verify on still shows most of the saving. A checked call returns the game's answer.
        const int kVerifyEvery = 8;
        static int sVerifyCalls;
        static bool VerifyNow(string name) { return (++sVerifyCalls % kVerifyEvery) == 0 && ShortcutOn(name); }

        static bool Paused() { return Sims3.Gameplay.Gameflow.CurrentGameSpeed == Sims3.Gameplay.Gameflow.GameSpeed.Pause; }

        static bool sDetailPrioReady;
        static readonly TickStamp sDetailStamp = new TickStamp();
        static readonly RefSet sDetailLots = new RefSet();

        static void ApplyScriptHotSpots()
        {
            sDetailPrioReady = Patch(typeof(Lot), "CalculateDetailPriority", Type.EmptyTypes, typeof(DetailPriorityHook), "CalcHook", "CalcOrig");
        }

        // docs/74 §6.1, switch detailprio (tuning kDetailPriorityCache). Every lot's Simulate pass hands the native world a
        // detail priority: Home for the active household's home lot, PlayerSim when an active-household Sim stands on the
        // lot outside a rabbit hole, else None. The game finds PlayerSim by building the household's actor list for every
        // lot on every tick. Here the Home test stays live and the actor walk is done once per sim tick into a set of lots
        // (TickStamp rules; household change rebuilds; nothing kept while paused). World.LotSetDetailPriority is still
        // called on every pass by the game's UpdateDetailPriority. Only difference: a household Sim changing lot in the
        // middle of a tick is seen by lots simulated later in that tick one tick late; detailprioverify counts that.
        // Counters: [80] answers from the tick set, [81] tick sets built, [82] verify mismatches.
        public class DetailPriorityHook
        {
            public LotDetailPriority CalcHook()
            {
                if (!sDetailPrioReady || Paused() || !ShortcutOn("detailprio")) { sDetailStamp.Reset(); return CalcOrig(); }
                Lot lot = (Lot)(object)this;
                Household hh = Household.ActiveHousehold;
                if (hh == null) return LotDetailPriority.None;
                if (hh.LotHome == lot) return LotDetailPriority.Home;
                int[] c = PatchCounters();
                if (sDetailStamp.Renew(Simulator.TicksElapsed(), hh, System.Environment.TickCount))
                {
                    sDetailLots.Clear();
                    foreach (Sim s in hh.AllActors)
                        if (s != null && s.RabbitHoleCurrent == null) sDetailLots.Add(s.LotCurrent);
                    c[81]++;
                }
                c[80]++;
                LotDetailPriority p = sDetailLots.Contains(lot) ? LotDetailPriority.PlayerSim : LotDetailPriority.None;
                if (VerifyNow("detailprioverify"))
                {
                    LotDetailPriority g = CalcOrig();
                    if (g != p) c[82]++;
                    return g;
                }
                return p;
            }
            public LotDetailPriority CalcOrig() { return LotDetailPriority.None; } // receives Lot.CalculateDetailPriority's original header
        }
    }
}

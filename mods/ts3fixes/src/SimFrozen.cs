using System;
using Sims3.Gameplay;
using Sims3.Gameplay.Utilities;

namespace Ts3Fixes
{
    // Rodney 2026-11-23: nothing of ours does sim-state work while the game is paused, in CAS, Buy/Build, Edit Town or menus.
    // Per-frame tasks (LoopTask + Simulator.Sleep(0)) keep running in all of these: ScriptTick and TaskObjects run while the
    // sim runs 0 steps (docs/85 I-85-2), so each such task asks this before acting. True = do not act this frame.
    // [verified, decompiled GameStates.cs] IsLiveState = in-world substate LiveMode, so Buy, Build, CAS and Edit Town are not live.
    // A minimized window stops the clock through GameClock pause bit 2 without touching CurrentGameSpeed (docs/85 I-85-1,
    // clock-minimize-pause PASS 2026-10-17; docs/162 §7): the clock check covers it. Offline part: SimFrozenCore.
    public static partial class Fixes
    {
        static long sSfTicks;
        static int sSfMovedMs;

        public static bool SimFrozenOrNotLive()
        {
            if (SimFrozenCore.FrozenOrNotLive(GameStates.IsLiveState,
                    GameStates.IsTravelling || GameStates.IsGameShuttingDown || GameStates.IsWorldShuttingDown,
                    Gameflow.CurrentGameSpeed == Sims3.SimIFace.Gameflow.GameSpeed.Pause, false)) return true;
            return SimFrozenCore.ClockStill(SimClock.CurrentTicks, Environment.TickCount, ref sSfTicks, ref sSfMovedMs);
        }

        // The wait every spread pass runs before a slice (docs/205 §2.3c): while SimFrozenOrNotLive, a frame at a time with the
        // caller's place kept, so the pass finishes after unpause. -1 = stop() said stop (the caller's existing end), 0 = act
        // now, 1 = act after waiting. c[slot] counts frames waited. Callers inside a task only (Simulator.Sleep).
        static int WaitWhileFrozen(int slot, Gate stop)
        {
            int[] c = PatchCounters();
            for (int waited = 0; ; waited = 1)
            {
                if (stop()) return -1;
                if (!SimFrozenOrNotLive()) return waited;
                c[slot]++;
                Sims3.SimIFace.Simulator.Sleep(0);
            }
        }

        // stop() for a yield inside another mod's or EA's code (Overwatch's StuckCheck, ErrorTrap's load-up chain): wait only
        // while paused or the clock stopped in live mode; out of live mode (loading, CAS, Buy/Build, Edit Town, travel) act as
        // before, so a load-time caller never waits for a live mode that only comes after it returns.
        static bool NotLiveOrGone() { return !GameStates.IsLiveState || GameStates.IsTravelling || WorldGone(); }
    }
}

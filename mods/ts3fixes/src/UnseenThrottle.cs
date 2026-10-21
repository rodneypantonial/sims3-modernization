using System;
using System.Reflection;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // Unseen script throttle (docs/144): per-Sim script updates that only high-LOD Sims run (SimUpdate.Simulate) run
    // less often for Sims the player cannot see. EA's own autonomy LOD already keeps most far Sims out of this path;
    // what is left are high-LOD Sims outside the view (active lot while the household is away, hosted guests, resort
    // workers, daycare children, the 60-tick LOD cache after a Sim walks off screen).
    //   unseenenv     : SimUpdate.CalculateSimEnvironmentScore runs one call in N for an unseen Sim (every 2N sim-minutes
    //                   instead of 2); a forced update (Sim.UpdateEnvironment) always runs.
    //   unseenmotives : Autonomy.Update (motives, buffs, mood, skills, careers, relationships, all integrators of the
    //                   sim-minutes since the last update) waits until N sim-minutes have passed, then integrates the
    //                   whole gap in one call. Only the SimUpdate (high-LOD) call; RunAutonomy's refresh always runs.
    //   unseenprobe   : classify and count only (no skips), for the A/B and the share measurement.
    // Unseen = not selectable, not in the active household, out of the camera's reach and 80 m from every
    // active-household Sim (FarFromViewers, as the trip shortcuts), and not on screen. A seen Sim always runs.
    // Counters: [146-148] environment calls classified / unseen / skipped, [149-151] motive updates classified / unseen /
    // skipped, [154] unseen motive updates run that left a Sim at <= -95 hunger, energy, bladder or hygiene,
    // [155] gate tables restarted (full). [152-153] belong to the broadcaster rule in BroadcasterPulseHook (Fixes.cs).
    public static partial class Fixes
    {
        static readonly EveryN sEnvGate = new EveryN(), sBroadcastGate = new EveryN();
        static FieldInfo sSimUpdateSim, sAutonomyLastTime;
        const float kMotiveCapMin = 30f; // well under Motive.kMaxUpdateHoursBeforeAutoSatisfy (60 sim-minutes)

        static void ApplyUnseenThrottle()
        {
            const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
            sSimUpdateSim = typeof(SimUpdate).GetField("mSim", f);
            sAutonomyLastTime = typeof(Autonomy).GetField("mLastTime", f);
            if (sSimUpdateSim != null) Patch(typeof(SimUpdate), "CalculateSimEnvironmentScore", typeof(EnvScoreHook), "ScoreHook", "ScoreOrig");
            else AppliedLog().Add("SimUpdate.CalculateSimEnvironmentScore: no mSim field");
            if (sAutonomyLastTime != null) Patch(typeof(Autonomy), "Update", typeof(AutonomyUpdateHook), "UpdateHook", "UpdateOrig");
            else AppliedLog().Add("Autonomy.Update: no mLastTime field");
        }

        static int UnseenEvery() { return Math.Max(1, Instantiator.kUnseenThrottleEvery); }

        // The trip shortcuts' rule (TownieUnseen) without its posture and follower tests, which only matter for moving a Sim.
        static bool SimUnseen(Sim s)
        {
            if (s == null || s.IsSelectable || s.Household == Household.ActiveHousehold) return false;
            if (!FarFromViewers(s.Position)) return false;
            return !World.IsObjectOnScreen(s);
        }

        static void NoteGateClears(int[] c) { c[155] = sEnvGate.Clears + sBroadcastGate.Clears; }

        // SimUpdate has no parameterless constructor, so the hook is a plain class (as BroadcasterPulseHook).
        public class EnvScoreHook
        {
            public void ScoreHook()
            {
                bool on = ShortcutOn("unseenenv");
                if (!on && !ShortcutOn("unseenprobe")) { ScoreOrig(); return; }
                Sim s = sSimUpdateSim.GetValue((SimUpdate)(object)this) as Sim;
                int[] c = PatchCounters();
                c[146]++;
                if (s == null) { ScoreOrig(); return; }
                int key = UnseenMath.Key(s.ObjectId.Value);
                if (s.UpdateEnvironment || !SimUnseen(s)) { sEnvGate.Seen(key); ScoreOrig(); return; }
                c[147]++;
                if (on)
                {
                    bool run = sEnvGate.Unseen(key, UnseenEvery());
                    NoteGateClears(c);
                    if (!run) { c[148]++; return; } // score, environment buffs and events stay as the last run left them
                }
                ScoreOrig();
            }
            public void ScoreOrig() { } // receives SimUpdate.CalculateSimEnvironmentScore's original header
        }

        // Autonomy has no parameterless constructor either.
        public class AutonomyUpdateHook
        {
            public void UpdateHook()
            {
                bool on = ShortcutOn("unseenmotives");
                if (!on && !ShortcutOn("unseenprobe")) { UpdateOrig(); return; }
                Autonomy a = (Autonomy)(object)this;
                Sim s = a.Actor;
                // RunAutonomy calls Update only for low-LOD Sims, to refresh motives before it scores: never skipped
                if (s == null || !a.GetCachedHighLODValue) { UpdateOrig(); return; }
                int[] c = PatchCounters();
                c[149]++;
                if (!SimUnseen(s)) { UpdateOrig(); return; }
                c[150]++;
                if (on)
                {
                    float last = (float)sAutonomyLastTime.GetValue(a);
                    // the game's own Update leaves mLastTime alone below 1 sim-minute; we do the same below N
                    if (last != 0f && !UnseenMath.Due(SimClock.ElapsedTime(TimeUnit.Minutes) - last, UnseenEvery(), 1f, kMotiveCapMin))
                    {
                        c[151]++;
                        return;
                    }
                }
                UpdateOrig();
                if (!s.HasBeenDestroyed && Critical(s)) c[154]++;
            }
            public void UpdateOrig() { } // receives Autonomy.Update's original header

            static bool Critical(Sim s)
            {
                Motives m = s.Motives;
                if (m == null) return false;
                return m.GetMotiveValue(CommodityKind.Hunger) <= -95f || m.GetMotiveValue(CommodityKind.Energy) <= -95f
                    || m.GetMotiveValue(CommodityKind.Bladder) <= -95f || m.GetMotiveValue(CommodityKind.Hygiene) <= -95f;
            }
        }
    }
}

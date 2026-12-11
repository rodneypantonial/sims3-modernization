using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // docs/416 (kCloudedRecloudAuto, default on in the clouding line, needs kCloudedRecloud): pure rules of the in-play re-cloud
    // trigger, no game types, so tools/selftest/recloudtrigger runs them offline. CloudedRecloudTrigger.cs applies them live and hands
    // the chosen lot to the existing re-cloud job ("recloud:<id>", the frozen sliced page-out of docs/399 + docs/370 §114), which
    // still applies every never-re-cloud rule (CloudedCore.RecloudDecide, RcObjectsRefusal, the unit / festival / pin refusals).
    //   Distance: a lot is a candidate only beyond the preload ring's release radius (PreloadCore.OutM = farM + 120 m) of every
    //   household-scope anchor (Sim or planned route end) and beyond OutM + the camera margin of the camera target and eye, so the
    //   trigger never fights the preload ring or the must-load radius (hysteresis 310 m in, 370 m out).
    //   Seen: a lot in view (UfLotSeen) is busy.
    //   Idle: real seconds since the lot was last busy (near, seen, held by the ring or a page-in check). A lot first observed counts
    //   from that scan, so nothing re-clouds in the first kIdleS after a world load or a page-in.
    //   Memory tight (native op 7, HpTight): the idle time drops to kIdleTightS; distance and every other rule stay.
    //   Refused / failed: the lot waits kCooldownS before it is asked again (each ask walks the Sims' references on the sim thread).
    public static class RecloudTriggerCore
    {
        public const double kScanS = 10;            // one scan, and at most one start, per 10 s real time
        public const double kIdleS = PreloadCore.kDwellS;   // 120 s: the preload ring's release hold
        public const double kIdleTightS = 30;       // memory tight: relief sooner [inferred, no measurement yet]
        public const double kCooldownS = 600;       // a refused lot is asked again after 10 min
        public const double kHarnessQuietS = 120;   // a harness re-cloud op in the last 2 min: the trigger waits (repros own the job)
        public const int kSkip = 0, kBusy = 1, kWait = 2, kReady = 3;
        static readonly string[] sNames = { "skip", "busy", "wait", "ready" };
        public static string Name(int v) { return v >= 0 && v < sNames.Length ? sNames[v] : "verdict " + v; }

        // world gate: hhKnown false = no active household or no selected Sim (unknown scope counts as household: nothing re-clouds)
        public static bool Runs(bool on, bool live, bool paused, bool saving, bool jobBusy, bool damaged, bool hhKnown, double harnessAgoS)
        {
            return on && live && !paused && !saving && !jobBusy && !damaged && hhKnown && harnessAgoS >= kHarnessQuietS;
        }

        // dAnchor: nearest household-scope anchor, dCam / dEye: camera target / eye, all to the lot rectangle
        public static bool Far(float dAnchor, float dCam, float dEye, float farM)
        {
            float cam = PreloadCore.OutM(farM) + PreloadCore.kCamExtraM;
            return dAnchor >= PreloadCore.OutM(farM) && dCam >= cam && dEye >= cam;
        }

        // exempt: FarLotExempt (household home, active lot, selected Sim's lot, a household-scope Sim on it, unknown scope);
        // npcHome: a non-active household lives there (refused until far-Sim takeover, docs/410 S6); clouded: already out or born
        public static int Verdict(bool exempt, bool npcHome, bool clouded, bool held, bool seen, bool far, double idleS, bool tight, double cooldownLeftS)
        {
            if (exempt || npcHome || clouded) return kSkip;
            if (held || seen || !far) return kBusy;
            if (cooldownLeftS > 0) return kWait;
            return idleS >= (tight ? kIdleTightS : kIdleS) ? kReady : kWait;
        }

        // after = SaveAllCore.After of the job's answer (1 stays in, 2 "(retry)"): how long the lot waits before it is asked again
        public static double CooldownS(int after) { return after == 2 ? 3 * kScanS : kCooldownS; }

        // the ready lot farthest from every anchor first (least likely to be wanted back); ties: lower index. -1 = none
        public static int Pick(IList<int> verdicts, IList<float> dAnchor)
        {
            int best = -1;
            for (int i = 0; i < verdicts.Count; i++)
                if (verdicts[i] == kReady && (best < 0 || dAnchor[i] > dAnchor[best])) best = i;
            return best;
        }
    }
}

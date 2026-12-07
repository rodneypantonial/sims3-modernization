using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // docs/384 §4 stage P4, kCloudedPreload (default off, needs cloudedborn): pure rules of the predictive preload ring, no game types,
    // so tools/selftest/cloudedpreload runs them offline. CloudedPreload.cs applies them live.
    //   Ring: a clouded lot pages in ahead of need when it comes within InM of an anchor (a household-scope Sim, its planned route end,
    //   or the camera target). The radii sit outside the must-load radius farM (kCldFarM, where the born scan's household / camera near
    //   rules page a lot in at once), so the ring starts first and the must-load finds the lot already in.
    //   Hysteresis: a member leaves only when it is beyond OutM of every anchor AND (once loaded) it has been in for kDwellS.
    //   A requested lot that falls beyond OutM before it is in is cancelled (the household turned away).
    //   Cap: members (requested + loaded and held) never exceed the docs/381 cap; new joins go by ETA, earliest first.
    //   Memory tight: no new joins; members already requested finish.
    public static class PreloadCore
    {
        public const float kMarginInM = 60f, kMarginOutM = 120f, kCamExtraM = 20f;   // docs/384 §4: 60 m in (camera 80 m), 120 m out
        public const double kDwellS = 120, kWalkMps = 2.0;   // walk speed only orders requests [inferred]
        public const int kNone = 0, kRequested = 1, kLoaded = 2;                 // member state
        public const int kStay = 0, kJoin = 1, kCancel = 2, kLeave = 3;         // verdicts
        static readonly string[] sNames = { "stay", "join", "cancel", "leave" };
        public static string Name(int v) { return v >= 0 && v < sNames.Length ? sNames[v] : "verdict " + v; }

        public static float InM(float farM, bool camera) { return farM + kMarginInM + (camera ? kCamExtraM : 0f); }
        public static float OutM(float farM) { return farM + kMarginOutM; }

        // one lot per scan. dAnchor: nearest household-scope anchor (Sim or planned route end), dCam: camera target; loadedS: real
        // seconds since the lot came in (members in kLoaded only)
        public static int Verdict(int state, float dAnchor, float dCam, float farM, double loadedS, bool memTight)
        {
            bool inRing = dAnchor < InM(farM, false) || dCam < InM(farM, true);
            bool inOut = dAnchor < OutM(farM) || dCam < OutM(farM);
            if (state == kNone) return inRing && !memTight ? kJoin : kStay;
            if (state == kRequested) return inOut ? kStay : kCancel;
            return inOut || loadedS < kDwellS ? kStay : kLeave;
        }

        // seconds until the must-load radius would be reached; extraS = the anchor's own travel time (a route end)
        public static double EtaS(float d, float farM, double extraS) { return Math.Max(0.0, d - farM) / kWalkMps + Math.Max(0.0, extraS); }

        // docs/381 cap: which candidates join this scan. Returns the indices of etas admitted, earliest first; the rest are capped.
        public static List<int> Admit(IList<double> etas, int members, int cap)
        {
            List<int> order = new List<int>();
            for (int i = 0; i < etas.Count; i++) order.Add(i);
            order.Sort(delegate (int a, int b) { int c = etas[a].CompareTo(etas[b]); return c != 0 ? c : a.CompareTo(b); });
            int room = Math.Max(0, cap - members);
            if (order.Count > room) order.RemoveRange(room, order.Count - room);
            return order;
        }

        // [Clouded] Level / PreloadCap as native answers it (bit 8 = native answered); no answer = docs/381 normal
        public const int kDefaultCap = 30;
        public static int CapFromBits(int bits) { return (bits & 0x100) == 0 ? kDefaultCap : bits & 0xFF; }
    }
}

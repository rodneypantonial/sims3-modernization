using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/416: in-play re-cloud trigger, kCloudedRecloudAuto (default on in the clouding line, needs kCloudedRecloud). Every
    // RecloudTriggerCore.kScanS one scan of the loaded lots; the idle, far, unseen lot farthest from the household is handed to the
    // re-cloud job as "recloud:<id>" (CloudedRecloud.cs RcStep), the same op the harness and the save-complete path use: the frozen
    // sliced page-out (docs/399, docs/370 §114) with every never-re-cloud rule (RecloudDecide, object refusals, ClearArea de-sim of
    // non-household Sims). Household lots, the active lot, the selected Sim's lot, a lot with a household-scope Sim on it and unknown
    // scope (FarLotExempt) are never candidates; household-scope Sims and their route ends are the distance anchors.
    // Counters 6265-6270: scans, starts, outs, refused, cooldown waits, starts under memory pressure.
    public static partial class Fixes
    {
        const int kRt = 6265;
        static bool sRtHarnessOff, sRtNow;
        static long sRtNextScan, sRtFirst, sRtHarnessAt = long.MinValue;
        static ulong sRtPending;
        static string sRtLast = "none";
        static readonly Dictionary<ulong, long> sRtBusyAt = new Dictionary<ulong, long>();     // lot -> last scan it was busy / skipped (us)
        static readonly Dictionary<ulong, long> sRtCoolUntil = new Dictionary<ulong, long>();  // lot -> not asked again before (us)

        static bool RtOn() { return Instantiator.kCloudedRecloudAuto && !sRtHarnessOff && RecloudOn(); }

        // RcWorldLoaded: a new world forgets every clock (a re-entered lot starts idle from its first scan)
        static void RtReset() { sRtBusyAt.Clear(); sRtCoolUntil.Clear(); sRtPending = 0; sRtNextScan = 0; sRtNow = false; sRtLast = "none"; }

        // CbStep, right after RcStep (so a job of ours that ended this step is read before anything else can start one)
        static void RtStep()
        {
            if (sRtPending != 0) { if (sRcJob != null) return; RtAfter(); }
            if (!RtOn()) return;
            long now = CbNowUs();
            if (now < sRtNextScan && !sRtNow) return;
            sRtNextScan = now + (long)(RecloudTriggerCore.kScanS * 1e6);
            bool force = sRtNow; sRtNow = false;
            bool live = GameStates.IsLiveState && !GameStates.IsCasState && !GameStates.IsBuildBuyLikeState && !GameStates.IsEditTownState;
            bool busy = sRcJob != null || sRcSlice != null || sFpoIt != null || sFpoId != 0;
            double ago = force || sRtHarnessAt == long.MinValue ? double.MaxValue : (now - sRtHarnessAt) / 1e6;
            bool known = Household.ActiveHousehold != null && Sim.ActiveActor != null;
            if (!RecloudTriggerCore.Runs(true, live, RcPaused(), sRcSaving || sCbSaving || SaveInProgress(), busy, sRcDamaged, known, ago)) return;
            int[] c = PatchCounters();
            c[kRt]++;
            List<Vector3> anchors = RtAnchors();
            if (anchors == null) return;   // a household-scope Sim without a readable position: unknown, nothing re-clouds
            Vector3 cam = CameraController.GetTarget(), eye = CameraController.GetPosition();
            bool tight = HpTight();
            List<ulong> ids = new List<ulong>(); List<int> vs = new List<int>(); List<float> ds = new List<float>(); List<double> idles = new List<double>();
            foreach (Lot lot in LotManager.AllLots)
            {
                if (lot == null || lot.IsWorldLot) continue;
                ulong id = lot.LotId;
                int v; float dA = float.MaxValue; double idle = 0;
                try
                {
                    bool clouded = CbIndex(id) >= 0 || RcIsOut(id);
                    bool exempt = FarLotExempt(lot);
                    bool npcHome = lot.Household != null;   // NPC homes wait for far-Sim takeover (docs/410 S6); the active home is exempt
                    foreach (Vector3 a in anchors) dA = Math.Min(dA, CldDist(a, lot));
                    bool held = PlHeld(id) || sCbChecks.Exists(ck => ck.Id == id);
                    bool far = RecloudTriggerCore.Far(dA, CldDist(cam, lot), CldDist(eye, lot), kCldFarM);
                    bool seen = far && !exempt && !npcHome && !clouded && !held && RtSeen(lot);   // the camera is asked only for the rest
                    long at; if (!sRtBusyAt.TryGetValue(id, out at)) { at = now; sRtBusyAt[id] = now; }
                    long cool; sRtCoolUntil.TryGetValue(id, out cool);
                    idle = force ? double.MaxValue : (now - at) / 1e6;
                    v = RecloudTriggerCore.Verdict(exempt, npcHome, clouded, held, seen, far, idle, tight, (cool - now) / 1e6);
                    if (v == RecloudTriggerCore.kWait && cool > now) c[kRt + 4]++;
                }
                catch (Exception) { v = RecloudTriggerCore.kSkip; }   // an unreadable lot is never a candidate
                if (v == RecloudTriggerCore.kBusy || v == RecloudTriggerCore.kSkip) sRtBusyAt[id] = now;
                ids.Add(id); vs.Add(v); ds.Add(dA); idles.Add(idle);
            }
            int i = RecloudTriggerCore.Pick(vs, ds);
            if (i < 0) return;
            ulong pick = ids[i];
            sRtPending = pick; sRtFirst = now;
            c[kRt + 1]++; if (tight) c[kRt + 5]++;
            // the harness begin's own state (RcHarnessOp "recloud:"), without the harness answer: RcStep runs it from the next step
            sRcNpcT0 = now; sRcNpcPick = 0; sRcRetryAt = 0; sRcRetries = 0; sRcRouteCancel.Clear(); sRcRouteFaded.Clear();
            sRcJob = "recloud:0x" + pick.ToString("X16"); sRcJobAnswer = null;
            sRtLast = "start lot=0x" + pick.ToString("X16") + " d-m=" + (ds[i] == float.MaxValue ? -1 : (int)ds[i]) + " idle-s=" + (force ? "now" : ((int)idles[i]).ToString()) + " tight=" + (tight ? 1 : 0);
            DiagLine("recloud-auto: " + sRtLast);
        }

        // our job ended: out = forget the lot; anything else waits RecloudTriggerCore.CooldownS before it is asked again
        static void RtAfter()
        {
            ulong id = sRtPending; sRtPending = 0;
            long now = CbNowUs();
            int a = SaveAllCore.After(sRcJobAnswer, sRtFirst, now);
            int[] c = PatchCounters();
            if (a == 0) { c[kRt + 2]++; sRtBusyAt.Remove(id); sRtCoolUntil.Remove(id); }
            else { c[kRt + 3]++; sRtCoolUntil[id] = now + (long)(RecloudTriggerCore.CooldownS(a) * 1e6); }
            string ans = sRcJobAnswer ?? "none";
            sRtLast = "lot=0x" + id.ToString("X16") + " " + (a == 0 ? "out" : a == 2 ? "retry" : "stays") + " answer=" + (ans.Length > 160 ? ans.Substring(0, 160) : ans);
            DiagLine("recloud-auto: " + sRtLast);
        }

        // household-scope Sims (IsPlayerSim: household, selectable or unknown scope) and their planned route ends; null = one unreadable
        static List<Vector3> RtAnchors()
        {
            List<Vector3> l = new List<Vector3>();
            foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
            {
                if (s == null || s.HasBeenDestroyed || !IsPlayerSim(s)) continue;
                try
                {
                    l.Add(s.Position);
                    SimRoutingComponent rc = s.SimRoutingComponent;
                    if (rc == null || !rc.IsRouting) continue;
                    Route r = rc.GetCurrentRoute();
                    uint n = r == null ? 0 : r.GetNumSegments();
                    Vector3 end;
                    if (n == 0 || !r.GetSegmentEndPoint(n - 1, out end)) return null;   // routing, end unreadable: unknown
                    l.Add(end);
                }
                catch (Exception) { return null; }
            }
            return l.Count > 0 ? l : null;
        }

        static bool RtSeen(Lot lot) { try { return UfLotSeen(lot); } catch (Exception) { return true; } }

        // harness (CloudedBornCheck "recloud-auto:<op>", test only): off / on (this process), now (one scan on the next step with the
        // idle time and the harness quiet time waived; every other rule stays), status
        static string RtHarness(string op)
        {
            if (op == "off" || op == "on") { sRtHarnessOff = op == "off"; return "recloud-auto: " + op; }
            if (op == "now") { sRtNow = true; return "recloud-auto: now asked"; }
            if (op == "status")
            {
                int[] c = PatchCounters();
                return "recloud-auto: on=" + (RtOn() ? 1 : 0) + " scans=" + c[kRt] + " starts=" + c[kRt + 1] + " outs=" + c[kRt + 2] + " refused=" + c[kRt + 3]
                    + " cool=" + c[kRt + 4] + " tight=" + c[kRt + 5] + " pending=0x" + sRtPending.ToString("X16") + " last " + sRtLast;
            }
            return "recloud-auto: REFUSED unknown op " + op;
        }
    }
}

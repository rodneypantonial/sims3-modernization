// tools/selftest/othersimsbehave: stand-ins for our own code that the compiled files call but that is not compiled here.
// Each one answers the plainest way (hold, nothing to do) unless a case sets the fact it reads. Where the real one decides
// something the cases rely on, its comment names the real one.
using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Vehicles;
using Sims3.Gameplay.Services;
using Sims3.SimIFace;
using Core = Ts3Fixes.CloudedVisitorClearCore;

namespace Ts3Fixes
{
    public class Instantiator
    {
        // set by the cases (Fixes.TestReset puts the test values back); Shipped (made by run.ts) holds the shipped hold lists
        public static bool kCloudedOtherSims, kCloudedOtherSimsOwnPass, kCloudedOsVisitors, kCloudedScopeLog;
        public static string kCloudedOtherSimsHold = "", kCloudedOtherSimsHeldKinds = "";
        public static int kCloudedOtherSimsPerRound = 4;
        public static float kCloudedOtherSimsLeaveMin = 30f, kCloudedOtherSimsServiceLimitMin = 120f, kCloudedOtherSimsRideMin = 120f;
    }

    // RecloudTriggerCore.cs pulls in the preload and household cores: only what the compiled code names. Far and BlindHolds serve OsPass
    // and a lot box, neither of which a case reaches (HpBox answers no box)
    public static class RecloudTriggerCore
    {
        public const long kSliceUs = 1000;
        public sealed class Sampled { }
        public const int kSkip = 0, kBusy = 1, kWait = 2, kReady = 3;
        public static bool Far(float dAnchor, float dCam, float dEye, float outM, float camM) { return true; }
        public static bool BlindHolds(float px, float pz, float[] box, bool household, float nearM) { return true; }
    }

    public static partial class Fixes
    {
        internal static readonly List<string> sDiag = new List<string>();
        static void DiagLine(string s) { sDiag.Add(s); }
        internal static long sTestUs = 1000000000000L;
        static long CbNowUs() { return sTestUs; }
        static int CsBegin() { return CloudedStepCore.Begin(sTestUs, false); }
        static void CsEnd(int token, int path, ulong lot, int objects) { CloudedStepCore.End(token, path, lot, objects, sTestUs); }

        // the gates of the act step (DesimReturn.cs DrHeld: save, pause, trip, not live; CloudedRecloudTrigger.cs RtGate: page job)
        internal static bool sTestHeld, sTestGateShut, sTestVcOff; internal static string sTestFestival;
        static bool DrHeld() { return sTestHeld; }
        static bool RtGate(long now, bool force) { return !sTestGateShut; }
        static string RcFestivalRefusal(Lot lot) { return sTestFestival; }
        static bool VcOn() { return !sTestVcOff; }
        static bool RkStays(ulong id, Sim s) { return false; }
        static bool RtOccupied(Lot lot) { return lot.GetSimsCount() > 0; }

        // CloudedScope.cs CqHousehold: the scope code is the Sim's test fact; CloudScopeCore (compiled) names and judges it
        internal static bool CqHousehold(Sim s, out string why)
        {
            int code = s == null || s.HasBeenDestroyed ? CloudScopeCore.kGone : s.ScopeCode;
            why = CloudScopeCore.Name(code);
            return CloudScopeCore.Household(code);
        }
        internal static bool CqHouseholdDesc(SimDescription d, out string why)
        {
            if (d == null || d.CreatedSim == null) { why = CloudScopeCore.Name(CloudScopeCore.kNoDesc); return true; }
            return CqHousehold(d.CreatedSim, out why);
        }
        static int CqCode(SimDescription d, Sim s) { Sim b = s ?? (d == null ? null : d.CreatedSim); return b == null ? CloudScopeCore.kNoHh : b.ScopeCode; }
        internal static void CqReset() { }
        const int kCqMemoMax = 4096;

        // Fixes.cs TownieUnseen: the household line (IsPlayerSim), the standing test and the camera. QUESTION: a Sim in a vehicle seat or a
        // slot has a posture other than Standing (the handoff says an officer in his car counts as seen); here any Parent counts as not standing
        static bool TownieUnseen(Sim sim, List<Sim> followers)
        {
            if (sim == null || sim.HasBeenDestroyed || sim.PlayerSim) return false;
            if (followers != null && followers.Count > 0) return false;
            if (sim.Parent != null) return false;
            return !sim.InSight;
        }

        // other packages of the lane: not one of their types, nothing to do
        internal static OsAnswer OsTiedAsk(Sim s, Lot lot) { if (s.AskThrows) throw new InvalidOperationException(); if (s.Tie != null) return OsHold(OtherSimsCore.kTied, s.Tie); OsAnswer a = new OsAnswer(); a.Type = OtherSimsCore.kNotMine; a.Act = OtherSimsCore.kPass; a.Why = "no tie"; return a; }
        internal static bool OsTiedLeave(Sim s, Lot lot) { return false; }
        internal static bool OsIsGhost(SimDescription d) { return false; }
        static OsAnswer OsMummyAsk() { return OsHold(OtherSimsCore.kMummy, "stub"); }
        internal static OsAnswer OsGhostAsk(Sim s, Lot lot, int type) { return OsHold(type, "stub"); }
        internal static bool OsGhostLeave(Sim s, Lot lot) { return false; }
        internal static OsAnswer OsMoverAsk(Sim s, Lot lot, int type, Dictionary<Sim, bool> carriers) { return OsHold(type, "stub"); }
        internal static bool OsMoverLeave(Sim s, Lot lot, int type) { return false; }
        static OsAnswer OsGenieAsk(Sim s) { return OsHold(OtherSimsCore.kGenie, "stub"); }
        // CloudedOtherSimsRole.cs OsRoleAsk with OsRhRole true and the start hook in (sOsRoleHooked): the role-hours rule answers
        internal static OsAnswer OsRoleAsk(Sim s, Lot lot, int type) { return OsRhAsk(s, lot, type, true); }
        internal static bool OsRoleLeave(Sim s, Lot lot, int type) { return false; }
        static bool MuTake(Sim s, Lot lot, out string why) { why = "stub"; return false; }
        static void MuReset() { }
        static void OsBuStep() { }
        static void OsBuReset() { }
        internal static bool OsBuIs(Sim s) { return false; }
        internal static OsAnswer OsBuAsk(Sim s, Lot lot) { return OsHold(OtherSimsCore.kService, "stub"); }
        internal static bool OsBuLeave(Sim s, Lot lot) { return false; }
        internal static bool OsFvIs(ServiceSituation ss) { return false; }
        internal static OsAnswer OsFvAsk(Sim s, Lot lot) { return OsHold(OtherSimsCore.kService, "stub"); }
        internal static bool OsFvLeave(Sim s, Lot lot) { return false; }
        static void OsFvReset() { }
        static void OsDeathReset() { }
        internal static bool OsDeathPass(Lot lot) { return false; }
        // CloudedOtherSimsService.cs OsServiceFacts: no kind of the service package (it holds "service type")
        static OtherServiceFacts OsServiceFacts(Sim s, Lot lot, ServiceSituation ss) { return new OtherServiceFacts(); }
        static readonly Dictionary<ulong, object> sOsVhCars = new Dictionary<ulong, object>(), sOsVhDrivers = new Dictionary<ulong, object>();
        static readonly Dictionary<object, double> sOsVhAsked = new Dictionary<object, double>();
        static Vehicle OsVhOf(Sim s) { return s.Parent as Vehicle; }
        static void OsVhPush(Vehicle v, Lot lot) { EaLog.Add("vehicle push"); }
        static bool ScPlayerBusy(Sim a) { return false; }
        static bool OsOnlyInitialItems(Sim s) { return true; }
        internal static Delegate Bind(Type delegateType, object target, MethodInfo m) { return Delegate.CreateDelegate(delegateType, target, m); }
        internal static MethodInfo BodyOn(Type t, MethodInfo m) { return m; }
        static int CbIndex(ulong id) { return -1; }
        static bool RcIsOut(ulong id) { return false; }

        // the trigger's scan, as much of it as OsMayClear and OsPass read
        sealed class RtMover { public Sim S; public bool Hh, Routing; public Vehicle V; public Vector3 At; }
        sealed class RtMovers { public List<RtMover> L = new List<RtMover>(); }
        static RtMovers RtScan(Sim[] sims) { sTriggerScans++; return RtMovers0(sims); }
        static RtMovers RtMoversOf(Sim[] sims) { sOwnScans++; sRtWalkUs += 7; foreach (Sim s in sims) if (s == sBadScan) throw new System.InvalidOperationException(); return RtMovers0(sims); }
        static RtMovers RtMovers0(Sim[] sims)
        {
            RtMovers m = new RtMovers();
            foreach (Sim s in sims) { if (s == null) continue; RtMover x = new RtMover(); x.S = s; string w; x.Hh = CqHousehold(s, out w); m.L.Add(x); }
            return m;
        }
        public static bool sNoAnchors;
        static List<Vector3> RtAnchors() { return sNoAnchors ? null : new List<Vector3>(); }
        static bool PlHeld(ulong id) { return false; }
        public static bool FarLotExempt(Lot lot) { return false; }
        static bool RtSeen(Lot lot) { return false; }
        const float kCldFarM = 250f;
        static float CldDist(Vector3 p, Lot lot) { return 1000f; }
        static float RtOutM() { return 300f; }
        static float RtCamM() { return 300f; }
        static bool HpBox(Lot lot, out float x0, out float z0, out float x1, out float z1) { x0 = z0 = x1 = z1 = 0; return false; }
        static Dictionary<Sim, ulong> sRkScan;
        static bool sOsQueuedKeep;
        static Dictionary<Sim, bool> sOsQueued;
        static void RkScanBegin() { }
        static bool RkHiddenOn(Sim s, Lot lot) { return false; }
        public static Sim sUser; public static Lot sUsed;   // a case's off-lot holder
        static string RcSimUses(Sim s, Lot lot) { return s == sUser && lot == sUsed ? "queued interaction" : null; }
        static bool sRtNoCount;
        static long sRtWalkUs;
        static Dictionary<object, RecloudTriggerCore.Sampled> sRtOwnSamples;
        sealed class RcByRef : IEqualityComparer<object> { bool IEqualityComparer<object>.Equals(object a, object b) { return a == b; } public int GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); } }
        public static Sim sRouter, sCrosser, sBadScan; public static bool sAllRoute, sCross; public static int sTriggerScans, sOwnScans;
        static string OsRouteSign(RtMover x) { return ""; }
        static bool RtRouteTo(RtMover x, Lot lot, long until) { return sAllRoute || x.S == sRouter; }
        static bool RtCrossOn() { return sCross; }
        static bool RtCrosses(RtMover x, float[] box) { return x.S == sCrosser; }

        // the visitor clear's own ways and its census (CloudedVisitorClear.cs, not compiled)
        sealed class StubWay : VcMethod
        {
            public string Name; public StubWay(string n) { Name = n; }
            public override bool May(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return false; }
            public override bool Remove(Sim s, Lot lot) { EaLog.Add("vc " + Name + " " + s.Name); return false; }
        }
        static readonly VcMethod sVcFar = new StubWay("far"), sVcFade = new StubWay("fade"), sVcNoHh = new StubWay("nohh");
        static int sVcScanWhy = -1;
        // the scan's slice cache and cleared-lot memory (ScanOnce.cs is real; no lot was cleared before here)
        static bool VcLotTried(Lot lot) { return false; }
        static Sim[] RtSliceSims() { return Sims3.Gameplay.Queries.GetObjects<Sim>(); }
        static readonly ScanOnce<Dictionary<Sim, bool>> sSliceCar = new ScanOnce<Dictionary<Sim, bool>>();
        static void VcKept(Lot lot, Sim s, int why) { sVcScanWhy = why; }
        static int VcOwn(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return s.VcOwnMay ? Core.kMay : Core.kKind; }
        static bool UdPlayer(Sim s) { return s == null || s.SimDescription == null || s.PlayerSim; }
    }
}

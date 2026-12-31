// Behaviour test of the gap cancel: gap.ts pastes the real RcGapCancel .. RcSliceDetach, RcSliceTick and RcSliceFlush into P
using System;
using System.Collections.Generic;
using System.Text;
using Ts3Fixes;

class GameObject { public bool HasBeenDestroyed; public object Parent; public void Destroy() { P.Destroys++; } }
class Houseboat : GameObject { }
class Lot { public ulong LotId; }
class Inventory { }
class RcKept { public GameObject Item; public int Kind; public ulong Container; }
class ObjectGuid { public ObjectGuid(ulong v) { } }
static class World { public static void RemoveObjectFromObjectManager(ObjectGuid g) { P.Destroys++; } }
static class Simulator { public static void DestroyObject(ObjectGuid g) { P.Destroys++; } }
namespace Sims3.Gameplay.Objects { class SeasonalLotMarker : GameObject { } class EventLotMarker : GameObject { } }
namespace Sims3.Gameplay.Utilities { static class SimClock { public static long CurrentTicks; } }
static class FrozenPageOutCore { public static bool PreNote(bool a, int b, int c) { return false; } }
static class CloudedLimits { public static bool DeferEndScan(bool b, string w) { return false; } }
static class CloudedIc
{
    public static int LotCount(uint lo, uint hi) { return P.Ids.Count; }
    public static ulong LotObject(uint lo, uint hi, int i) { return P.Ids[i]; }
    public static void DestroyRec(int a, int b) { }
    public static int Done(uint lo, uint hi, int rc, int ok) { P.Done++; if (rc == 0 && ok == 1) P.Row = P.RowStays; return 0; }
}
class RcSlice
{
    public ulong Id = 7; public Lot Lot = new Lot(); public List<ulong> Vector = new List<ulong>(new ulong[] { 1, 2 }), NativeOnly = new List<ulong>(new ulong[] { 3 }), OrphanFx = new List<ulong>(), Drop, GapIds;
    public List<RcKept> Kept = new List<RcKept>(); public List<string> GapKept = new List<string>(); public bool Stepped, GapIn, RingOn, Cancelled; public string GapEnd, Cancel;
    public int Detached, Next, Destroyed, Gone, NativeDropped, Ticks; public long BusyUs, MaxTickUs, MaxSliceUs, MaxAbsorbUs, AbsorbUs;
    public object OutsideDead, Refs; public List<object> Live; public int OwnNext; 
}
static partial class P
{
    public static List<ulong> Ids = new List<ulong>();
    public static int Destroys, Done, DanglingAdd, Ends, Books; public static bool Row = true, RowStays, sRcDamaged, sEvrRaceTest;
    static int sCiDangling, sCiUrnDangling, sMgOwn; static string sRcJob, Answer;
    static RcSlice sRcSlice;
    static Dictionary<ulong, long> sRcFlushedAt = new Dictionary<ulong, long>();
    static Dictionary<ulong, object> sSgDue = new Dictionary<ulong, object>(), sCbEnsureBase = new Dictionary<ulong, object>(), sAcCarry = new Dictionary<ulong, object>(), sAcLeft = new Dictionary<ulong, object>(), sRcRouteCancel = new Dictionary<ulong, object>(), sRcRouteFaded = new Dictionary<ulong, object>();
    static List<string> Order = new List<string>();
    static void CiUrnsBack(ulong id, bool isIn) { Order.Add("urns"); }
    static void CiReattach(ulong id) { sCiDangling += DanglingAdd; Order.Add("reattach"); }
    static int CbIndex(ulong id) { return Row ? 0 : -1; }
    static uint Lo(ulong v) { return (uint)v; } static uint Hi(ulong v) { return (uint)(v >> 32); }
    static void RcDropThrew(RcSlice s, Exception x) { Books++; NoteBooked(s.Id); }
    static void NoteBooked(ulong id) { sRcFlushedAt[id] = CbNowUs(); }
    static void RcDropTokensIdle() { } static void FpoRelease(ulong id) { Order.Add("release"); }
    static void DiagLine(string s) { } static void RcStageDone() { } static void RcAnswer(string job, string r) { Answer = r; }
    static long CbNowUs() { return 5000000; }
    static List<ulong> RcLotIds(ulong id) { return new List<ulong>(Ids); }
    static List<string> RcLayout(List<RcKept> k) { return new List<string>(); }
    static GameObject RcObj(ulong o) { return new GameObject(); }
    static void RcStage(string s) { } static List<GameObject> nothing;
    static int RcDetach(List<RcKept> k, List<Inventory> e) { Order.Add("detach"); return 0; }
    static void RcSliceTimers(RcSlice s) { } static void CphNote(Lot l, ulong id, List<ulong> d) { } static void MrpMark(Lot l, ulong id, bool b) { } static void FlCapture(Lot l, ulong id) { }
    static object RcDeadOutside() { return null; } static void RcFxDiag(ulong id, object r, string s) { } static void RcSliceIndex(RcSlice s) { } static void RcRingStart(RcSlice s) { } static void RcEmpty(List<Inventory> e) { }
    static void RcSliceAbsorb(RcSlice s) { } static bool FpoFrozen(ulong id) { return false; } static bool FpoOwnNoteSlice(RcSlice s, long t, long b) { return false; } static void FpoOwnNote(GameObject g) { } static void FpoLotSnap(ulong id, long t) { }
    static string CbDestroyEnter() { return null; } static void CbDestroyLeave(string s) { }
    static int RcMarkerPurge(GameObject g, RcSlice s) { return 0; } static bool ShortcutOn(string s) { return false; } static void RcFxDispose(ulong o) { }
    static string RcSliceEnd(RcSlice s, bool defer) { Ends++; return "ended"; }
    static bool RcSlicing(ulong id) { return sRcSlice != null && sRcSlice.Id == id; }

//METHODS

    static int bad;
    static void Chk(bool ok, string what) { if (!ok) { Console.WriteLine("FAIL gap: " + what); bad++; } }
    static RcSlice New(bool differs)
    {
        Ids = new List<ulong>(new ulong[] { 1, 2, 3 }); Destroys = Done = DanglingAdd = Ends = Books = 0; Row = true; RowStays = sRcDamaged = false; Answer = null; Order.Clear(); sRcFlushedAt.Clear();
        RcSlice s = new RcSlice(); s.GapIds = new List<ulong>(Ids); s.Drop = s.Vector; if (differs) Ids.Add(4);
        sRcSlice = s; sRcJob = "job"; return s;
    }
    static bool SaveGoesOn(bool flushed) { return RecloudCore.PageInAfterFlush(flushed, RecloudCore.SinceFlushUs(7, sRcFlushedAt, CbNowUs())); }
    static int Main()
    {
        RcSlice s = New(false);
        bool f = RcSliceFlush(7, "save");
        Chk(f && s.Destroyed == 2 && Destroys == 4 && Done == 0 && Ends == 1 && Answer == "ended", "same lot: the save flush drops as before");

        s = New(true); f = RcSliceFlush(7, "save");
        Chk(Destroys == 0 && !Order.Contains("detach") && Ends == 0, "save in the gap, lot differs: nothing detached or destroyed");
        Chk(Done == 1 && !Row && Books == 0 && string.Join(",", Order.ToArray()) == "urns,reattach,release", "cancel: ids back, row done, timers released");
        Chk(!f && SaveGoesOn(f), "the save goes on at once");
        Chk(!sRcDamaged, "no sRcDamaged");
        Chk(Answer != null && Answer.StartsWith("recloud refused lot=0x") && Answer.EndsWith("(retry)") && sRcSlice == null && sRcJob == null, "answer is a retry, job ended");

        s = New(true); RcSliceGapStep(s);
        Chk(sRcSlice == null && Destroys == 0 && sRcJob == null && Answer.EndsWith("(retry)"), "own step: cancel ends the job with no slice left");
        s = New(false); RcSliceGapStep(s);
        Chk(sRcSlice == s && s.GapIds == null && Destroys == 0 && sRcJob == "job", "own step: same lot keeps the slice for the destroys");

        s = New(true); RowStays = true; f = RcSliceFlush(7, "save");
        Chk(f && Books == 1 && Destroys == 0 && !sRcDamaged && Answer.StartsWith("recloud: FAIL gap cancel, row stays") && !SaveGoesOn(f), "row stays: booked out, no destroy, the page-in waits");
        s = New(true); DanglingAdd = 1; RcSliceFlush(7, "save");
        Chk(Answer.StartsWith("recloud: FAIL gap cancel, ids dangling=1"), "a lost reattach is a FAIL");
        Console.WriteLine(bad == 0 ? "gap ok" : "gap FAIL " + bad);
        return bad == 0 ? 0 : 1;
    }
}

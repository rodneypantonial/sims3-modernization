// Behaviour test of the gap cancel: gap.ts pastes the real RcGapCancel .. RcSliceDetach, RcSliceTick and RcSliceFlush into P
using System;
using System.Collections;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using Ts3Fixes;

struct OId { public ulong Value; }
class GameObject { public OId ObjectId; public void Fire() { } public bool HasBeenDestroyed; public object Parent; public void Destroy() { P.Destroys++; } }
class Houseboat : GameObject { }
class Sim : GameObject { }
class Household { public static Household ActiveHousehold = new Household(); }
struct DateAndTime { public long Ticks; }
class Timer { public object Owner; public byte Data = 8; public Action Cb; public DateAndTime Due; }
class AlarmManager { public static AlarmManager Global; public Dictionary<int, List<Timer>> Timers = new Dictionary<int, List<Timer>>(); public void Add(int h, Timer t) { Timers[h] = new List<Timer>(new Timer[] { t }); } }
class AcRec { }
class Lot { public ulong LotId; public Household Household; public AlarmManager AlarmManager = new AlarmManager(); }
class Inventory { }
class RcKept { public GameObject Item; public int Kind; public ulong Container; }
class ObjectGuid { public ObjectGuid(ulong v) { } }
static class World { public static void RemoveObjectFromObjectManager(ObjectGuid g) { P.Destroys++; } }
static class Simulator { public static void DestroyObject(ObjectGuid g) { P.Destroys++; } }
namespace Sims3.Gameplay.Objects { class SeasonalLotMarker : GameObject { } class EventLotMarker : GameObject { } }
namespace Sims3.Gameplay.Utilities { static class SimClock { public static long CurrentTicks; } }
static class FrozenPageOutCore { public static bool PreNote(bool a, int b, int c) { return false; } }
namespace Sims3.Gameplay { static class GameStates { public static bool IsEditTownState, IsTravelling; } static class Queries { public static T[] GetObjects<T>() where T : class { return P.Urns.ToArray() as T[]; } } }
class SimDescription { public ulong SimDescriptionId; public object CreatedSim; public bool Player, Rel; public int Disposed; public void Dispose(bool a, bool b, bool c) { if (a && !b && !c) Disposed++; } }
class Urnstone : GameObject { public SimDescription DeadSimsDescription; }
class CiUrn { public ulong UrnId; public SimDescription Desc; }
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
    public List<RcKept> Kept = new List<RcKept>(); public List<string> GapKept = new List<string>(); public bool Stepped, GapIn, RingOn, Cancelled; public string GapEnd, Cancel; public List<KeyValuePair<object, long>> GapTimers = new List<KeyValuePair<object, long>>();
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
    static void CiReattach(ulong id) { if (IdsThrow) throw new Exception("ids"); sCiDangling += DanglingAdd; Order.Add("reattach"); }
    static int CbIndex(ulong id) { return Row ? 0 : -1; }
    static uint Lo(ulong v) { return (uint)v; } static uint Hi(ulong v) { return (uint)(v >> 32); }
    static void RcDropThrew(RcSlice s, Exception x) { Books++; NoteBooked(s.Id); }
    static void NoteBooked(ulong id) { sRcFlushedAt[id] = CbNowUs(); }
    static bool IdleThrows, IdsThrow, Exempt; static int ReleaseThrows, Captured;
    static void RcDropTokensIdle() { if (IdleThrows) throw new Exception("idle"); } static void FpoRelease(ulong id) { if (ReleaseThrows-- > 0) throw new Exception("release"); Order.Add("release"); }
    static FieldInfo sCxTimers = typeof(AlarmManager).GetField("Timers"), sCxOwner = typeof(Timer).GetField("Owner"), sCxData = typeof(Timer).GetField("Data"), sCxCb = typeof(Timer).GetField("Cb"), sCxTicks = typeof(Timer).GetField("Due");
    static bool AcOn() { return true; } static bool AcAll() { return true; } static bool AcReflect() { return true; } static bool AcAllReflect() { return true; }
    static GameObject AcAnchor(object target) { return target as GameObject; } static bool FarLotExempt(Lot l) { return Exempt; }
    static int AcScan(AlarmManager m, bool g, bool all, Dictionary<ulong, bool> paged, List<AcRec> l, ref int removed, ref int left, List<KeyValuePair<ulong, object>> kept) { Captured++; return 0; }
    const int kAcCaptured = 0; static int[] sCtr = new int[1]; static int[] PatchCounters() { return sCtr; }
    static GameObject Obj(ulong id) { GameObject g = new GameObject(); g.ObjectId.Value = id; return g; }
    static Timer Tm(object owner, GameObject target, long due) { Timer t = new Timer(); t.Owner = owner; t.Cb = target.Fire; t.Due.Ticks = due; return t; }
    static void DiagLine(string s) { } static void RcStageDone() { } static void RcAnswer(string job, string r) { Answer = r; }
    static long CbNowUs() { return 5000000; }
    static List<ulong> RcLotIds(ulong id) { return new List<ulong>(Ids); }
    static List<string> RcLayout(List<RcKept> k) { return new List<string>(); }
    static ulong DeadId; static Dictionary<ulong, GameObject> Objs = new Dictionary<ulong, GameObject>(); static GameObject RcObj(ulong o) { GameObject g; return o == DeadId ? null : Objs.TryGetValue(o, out g) ? g : new GameObject(); }
    public static List<Urnstone> Urns = new List<Urnstone>(); static ulong LiveUrn;
    static Dictionary<ulong, List<CiUrn>> sCiUrns = new Dictionary<ulong, List<CiUrn>>(); static Dictionary<ulong, SimDescription> sCiHeld = new Dictionary<ulong, SimDescription>(); static Dictionary<ulong, object> sBuParked = new Dictionary<ulong, object>();
    static bool CiPlayer(SimDescription d) { return d.Player; } static bool CiRelPlayer(SimDescription d) { return d.Rel; } static Urnstone CiUrnLive(ulong id) { return id == LiveUrn ? new Urnstone() : null; } static void CbDiag(string s) { }
    // urn 2 is held and gone from the lot after the commit
    static SimDescription Urn(ulong id)
    {
        SimDescription d = new SimDescription(); d.SimDescriptionId = 90 + id; CiUrn e = new CiUrn(); e.UrnId = id; e.Desc = d;
        Urns.Clear(); LiveUrn = 0; sBuParked.Clear(); sCiUrns.Clear(); sCiHeld.Clear(); sCiUrns[7] = new List<CiUrn>(new CiUrn[] { e }); sCiHeld[d.SimDescriptionId] = d;
        Sims3.Gameplay.GameStates.IsEditTownState = Sims3.Gameplay.GameStates.IsTravelling = false; return d;
    }
    static bool Freed(SimDescription d, int disposed) { return !sCiUrns.ContainsKey(7) && sCiHeld.Count == 0 && d.Disposed == disposed; }
    static bool Held(SimDescription d) { return sCiUrns.ContainsKey(7) && sCiUrns[7].Count == 1 && sCiHeld.ContainsKey(d.SimDescriptionId) && d.Disposed == 0; }
    static void RcStage(string s) { } static List<GameObject> nothing;
    static int RcDetach(List<RcKept> k, List<Inventory> e) { Order.Add("detach"); return 0; }
    static void RcSliceTimers(RcSlice s) { Order.Add("timers"); AcCapture(s.Lot, s.Id, s.Drop); } static void CphNote(Lot l, ulong id, List<ulong> d) { } static void MrpMark(Lot l, ulong id, bool b) { } static void FlCapture(Lot l, ulong id) { }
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
        Ids = new List<ulong>(new ulong[] { 1, 2, 3 }); Destroys = Done = DanglingAdd = Ends = Books = 0; Row = true; RowStays = sRcDamaged = false; Answer = null; Order.Clear(); sRcFlushedAt.Clear(); DeadId = 0;
        IdleThrows = IdsThrow = Exempt = false; ReleaseThrows = Captured = 0; Household.ActiveHousehold = new Household(); AlarmManager.Global = new AlarmManager();
        RcSlice s = new RcSlice(); s.GapIds = new List<ulong>(Ids); s.Drop = s.Vector; if (differs) Ids.Add(4);
        sRcSlice = s; sRcJob = "job"; return s;
    }
    static bool SaveGoesOn(bool flushed) { return RecloudCore.PageInAfterFlush(flushed, RecloudCore.SinceFlushUs(7, sRcFlushedAt, CbNowUs())); }
    static void Go(RcSlice s, int via) { if (via == 0) RcSliceGapStep(s); else RcSliceFlush(7, "save"); }
    static bool Kept(RcSlice s) { return Done == 1 && !Row && s.GapIn && Books == 0 && Destroys == 0 && Captured == 0 && !Order.Contains("detach") && !sRcDamaged && Order.Contains("release") && sRcSlice == null; }
    static void RcSliceDrop(RcSlice s) { try { RcSliceDetach(s); RcSliceTick(s, long.MaxValue); } catch (InvalidOperationException) { } }   // as the commit without a gap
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
        s = New(false); DeadId = 2; f = RcSliceFlush(7, "save");
        Chk(!f && Destroys == 0 && Done == 1, "destroyed in the gap, id still in the native list: cancel");

        SimDescription d = Urn(2); s = New(false); Ids.Remove(2); RcSliceFlush(7, "save");
        Chk(Freed(d, 1) && Answer.EndsWith("(retry)"), "urn destroyed in the gap: hold ends as EA's Dispose does");
        d = Urn(2); s = New(false); Ids.Remove(2); RowStays = true; RcSliceFlush(7, "save");
        Chk(Held(d), "row stays: the page has the urn, still held");
        d = Urn(9); s = New(true); RcSliceFlush(7, "save");
        Chk(Held(d), "an urn missing since before the commit stays held");
        for (int k = 0; k < 6; k++)
        {
            d = Urn(2); s = New(false); Ids.Remove(2);
            if (k == 0) d.Player = true; if (k == 1) d.Rel = true; if (k == 2) sBuParked[2] = null; if (k == 3) LiveUrn = 2;
            if (k == 4) Sims3.Gameplay.GameStates.IsEditTownState = true; if (k == 5) Sims3.Gameplay.GameStates.IsTravelling = true;
            RcSliceFlush(7, "save");
            Chk(Held(d), "urn stays held, case " + k + " (household, related, born, live, edit town, travel)");
        }
        d = Urn(2); s = New(false); Ids.Remove(2); Urnstone other = new Urnstone(); other.DeadSimsDescription = d; Urns.Add(other); RcSliceFlush(7, "save");
        Chk(Freed(d, 0), "another urn has the Sim: hold ends, no dispose");
        d = Urn(2); s = New(false); Ids.Remove(2); d.CreatedSim = d; RcSliceFlush(7, "save");
        Chk(Freed(d, 0), "the Sim is out: hold ends, no dispose");
        DeadId = 0;
        s = New(false); Ids.Remove(1); RcSliceFlush(7, "save");
        Chk(Destroys == 0 && Done == 1 && Answer.Contains("gone=1"), "alive but moved off the lot (not destroyed): cancel, the object is left alone");
        for (int k = 0; k < 2; k++)
        {
            s = New(false); Objs.Clear(); GameObject box = new GameObject(), other2 = new GameObject(); Objs[5] = box;
            RcKept kept = new RcKept(); kept.Item = new GameObject(); kept.Item.Parent = k == 0 ? box : other2; kept.Kind = RecloudCore.kKeptSlotted; kept.Container = 5; s.Kept.Add(kept);
            RcSliceFlush(7, "save");
            Chk(k == 0 ? Done == 0 && Ends == 1 : Done == 1 && Destroys == 0, k == 0 ? "a kept item still in its slot: no cancel" : "a kept item moved in the gap: cancel");
        }
        Objs.Clear();
        s = New(false); RcSliceFlush(7, "save");
        Chk(Order.IndexOf("timers") >= 0 && Order.LastIndexOf("timers") == Order.IndexOf("timers"), "after a gap the detach captures the timers, once");
        s = New(false); s.GapIds = null; RcSliceDetach(s);
        Chk(Order.Contains("timers"), "no gap: the detach captures the timers");
        s = New(true); RcSliceFlush(7, "save");
        RcSlice next = new RcSlice(); next.GapIds = new List<ulong>(Ids); next.Drop = next.Vector; sRcSlice = next; sRcJob = "job2"; Answer = null;
        bool flushed = RcSliceFlush(7, "save");
        Chk(flushed && Ends == 1 && Answer == "ended" && sRcJob == null, "the next try on the same lot after a cancel goes out");
        // via the slice's own step (0) and via a flush (1)
        for (int v = 0; v < 2; v++)
        {
            string by = v == 0 ? " (step)" : " (flush)";
            for (int k = 0; k < 3; k++)
            {
                s = New(false);
                if (k == 0) Exempt = true; else if (k == 1) Household.ActiveHousehold = null; else s.Lot.Household = Household.ActiveHousehold;
                Go(s, v);
                Chk(Kept(s) && Answer.EndsWith("(retry)"), "scope flip in the gap keeps the lot, case " + k + by);
            }
            for (int k = 0; k < 8; k++)
            {
                s = New(false);
                GameObject o = Obj(1); AlarmManager g = AlarmManager.Global;
                Timer own = Tm(o, o, 50), free = Tm(null, o, 60), far = Tm(Obj(99), Obj(99), 70), old = Tm(o, o, 80); old.Data |= 0x20;
                g.Add(1, own); g.Add(2, free); g.Add(3, far); g.Add(4, old); s.Lot.AlarmManager.Add(1, Tm(o, o, 90));
                s.GapTimers = AcStamp(s.Lot, s.Drop);
                Chk(s.GapTimers != null && s.GapTimers.Count == 3, "stamp: the lot's, the owned and the owner-less global timer");
                if (k == 1) g.Timers.Remove(1); if (k == 2) g.Timers.Remove(2); if (k == 3) g.Add(5, Tm(o, o, 95)); if (k == 4) own.Due.Ticks = 51;
                if (k == 5) s.Lot.AlarmManager.Timers.Clear(); if (k == 6) g.Timers.Remove(3); if (k == 7) g.Timers.Remove(4);
                Go(s, v);
                if (k == 0 || k > 5) Chk(Done == 0 && Captured == 2 && Books == 0, "no timer of the lot changed: goes out, case " + k + by);
                else Chk(Kept(s) && Answer.EndsWith("(retry)"), "timer fired, owner-less fired, added, moved, lot timer gone: cancel, case " + k + by);
            }
            s = New(false); s.GapTimers = null; Go(s, v);
            Chk(Kept(s) && Captured == 0 && Answer.EndsWith("(retry)"), "ids but no timer stamp: cancel, nothing captured" + by);
            s = New(true); IdleThrows = true; Go(s, v);
            Chk(Kept(s) && Answer.StartsWith("recloud: FAIL gap cancel threw"), "throw after the row's end: the lot stays in, not booked out" + by);
            s = New(true); IdsThrow = true; Go(s, v);
            Chk(Kept(s) && Answer.StartsWith("recloud: FAIL gap cancel threw"), "throw in the reattach: the row still ends" + by);
        }
        s = New(true); ReleaseThrows = 1; RcSliceFlush(7, "save");
        Chk(Done == 1 && Books == 0 && Destroys == 0 && !sRcDamaged && Order.Contains("release"), "throw in the release: not booked out");
        s = New(false); s.GapIds = null; Exempt = false; Household.ActiveHousehold = null; RcSliceDrop(s);
        Chk(Destroys == 0 && Captured == 0, "no gap, capture refused: no destroy");
        s = New(false); s.GapIds = null; RcSliceDrop(s);
        Chk(Destroys > 0 && Captured == 2, "no gap, no timers at all: goes out");
        Console.WriteLine(bad == 0 ? "gap ok" : "gap FAIL " + bad);
        return bad == 0 ? 0 : 1;
    }
}

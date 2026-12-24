// Offline self-check of the save fixes from the 12-22 design audit: each case cuts the shipped method, throws or races at
// the point the audit row names, and its mutants (the old code) must fail.   node tools/selftest/saveaudit/run.ts
import { behaviour, check, failures, fix, method, src, swap, wiring } from './lib.ts';

// ---- A3: a throw during the re-cloud detach never leaves a container emptied, and the lot is booked as out ----
const rc = fix('CloudedRecloud.cs');
const a3 = method(rc, 'static int RcDetach(') + '\n' + method(rc, 'static void RcEmpty(');
behaviour('a3-detach', (body) => `using System; using System.Collections.Generic; using System.Reflection;
class InventoryStack {} class Inventory { Dictionary<uint, InventoryStack> mItems = new Dictionary<uint, InventoryStack>(); public object CommodityInteractionMap = new object();
  public Inventory() { mItems[1] = new InventoryStack(); } public bool Full { get { return mItems.Count == 1 && CommodityInteractionMap != null; } } public bool Empty { get { return mItems.Count == 0 && CommodityInteractionMap == null; } } }
class Obj { public bool Throws, Out; public void UnParent() { if (Throws) throw new Exception("slot"); Out = true; } }
class RcKept { public int Kind; public Obj Item = new Obj(); public ulong Container; }
static class RecloudCore { public const int kKeptSlotted = 1; }
static class T {
  static FieldInfo sRcItemsField; static Dictionary<ulong, Inventory> sInv = new Dictionary<ulong, Inventory>();
  static Inventory RcContainerInventory(ulong id) { Inventory i; sInv.TryGetValue(id, out i); return i; }
  ${body}
  static RcKept K(ulong c) { RcKept k = new RcKept(); k.Container = c; return k; }
  static RcKept S(bool throws) { RcKept k = new RcKept(); k.Kind = 1; k.Item.Throws = throws; return k; }
  static bool Detach(List<RcKept> l, List<Inventory> e) { try { RcDetach(l, e); return true; } catch (Exception) { return false; } }
  static int Main() {
    sInv[1] = new Inventory(); sInv[2] = new Inventory();
    List<Inventory> e = new List<Inventory>();
    if (Detach(new List<RcKept> { K(1), K(9) }, e) || !sInv[1].Full) return 1;          // second container gone
    if (Detach(new List<RcKept> { K(1), S(false), S(true) }, e) || !sInv[1].Full) return 2;   // UnParent throws after one item
    e.Clear(); RcKept s = S(false);
    if (RcDetach(new List<RcKept> { K(1), K(1), s, K(2) }, e) != 4 || e.Count != 2 || !s.Item.Out || !sInv[1].Full || !sInv[2].Full) return 3;
    RcEmpty(e);
    return sInv[1].Empty && sInv[2].Empty ? 0 : 4;
  }
}`, a3, [['empty-first', swap(a3, 'empty.Add(inv);', 'empty.Add(inv); sRcItemsField.SetValue(inv, new Dictionary<uint, InventoryStack>()); inv.CommodityInteractionMap = null;')]]);

wiring('a3-drop', (s: string) => {
  const e: string[] = [], o = s.slice(s.indexOf('rc = CloudedIc.OutWrite('), s.indexOf('// ---- sliced drop'));
  const rec = o.indexOf('sl.Before = before;'), t = o.indexOf('string dropFail = null;'), hull = o.indexOf('RcHullsOut(rkDrop)'), ring = o.indexOf('RcRingStart(sl);'), emp = o.indexOf('RcEmpty(empty);'), c = o.indexOf('catch (Exception x)\n            {\n                sRcDamaged = true;'), book = o.indexOf('RcDropThrew(sl, x);\n            }');
  if (!(rec > 0 && t > rec && hull > t)) e.push('the drop record is whole before the first step that can throw');
  if (!(ring > t && emp > ring && c > emp && book > c)) e.push('the inventories are emptied last inside the try, whose catch books the lot as out');
  if (o.slice(emp + 'RcEmpty(empty);'.length, c).replace(/\/\/.*|[\s}]/g, '') !== '') e.push('nothing runs after the emptying');
  return e;
}, rc, [
  ['no-book', swap(rc, 'RcDropThrew(sl, x);\n            }', '}')],
  ['empty-early', swap(swap(rc, 'RcEmpty(empty);   //', '//'), 'sl.Detached = RcDetach(kept, empty);', 'sl.Detached = RcDetach(kept, empty); RcEmpty(empty);')],
]);

// what SbRun names beside its own logic: a per-save object, the name guard and the gate's words
const runStubs = (pageInFirst: boolean) => `delegate bool SbOwnFn();
static class Instantiator { public static bool kCloudedSavePageInFirst = ${pageInFirst}; }
class SaveRun { public static SaveRun Cur = new SaveRun(), Move; public bool MoveCancel;
  public struct Resume : IDisposable { public void Dispose() {} } public static Resume Yield() { return new Resume(); }
  public void MoveBegin(ulong task) { MoveCancel = true; Move = this; } }`;
const runMembers = `static string sCnAsked, sCnName; static int sCnAttempt;
  static bool CnThere(string n) { return true; } static void CnApply(string n, bool gone) {} static bool CnOn() { return false; } static bool HhbOn() { return false; } static bool ShortcutOn(string s) { return false; }
  static void SgNotice(string s) {}`;
const guardStub = (ignored: string) => `static class CloudedSaveGuardCore { public const string kMove = "move", kGame = "game", kBusyNotice = "busy"; public static bool MoveCancels, TargetGone; public static bool Ignored(bool travel, string k) { return ${ignored}; } }`;
const simStub = (body: string) => `static class Simulator { public struct Task { public ulong Value; } public static Task CurrentTask { get { return new Task(); } } ${body} }`;

// ---- G2-2: a failed save is written again only when native says backup and copy were never entered ----
const two = method(fix('CloudedSaveBarrier.cs'), 'static uint SbRunTwice(');
// the real redo gate (docs/1001 §10, native says OUR carry write broke) is cut from CloudedCarryCore.cs, not stubbed
const core = fix('CloudedCarryCore.cs');
const gate = ['bool BrokeKnown(', 'bool RedoAllowed(', 'bool Redo(', 'bool RedoRefused(', 'string BrokeName(', 'bool RedoWrite('].map((n) => method(core, 'public static ' + n)).join('\n');
behaviour('g22-redo', (body) => `using System;
static class CloudedCarryCore { ${gate} }
static class SaveBarrierCore { public delegate uint Write(); }
delegate bool SbOwnFn();
static class CloudedIc { public static int V = 3; public static uint A = 1; public static int Version() { return V; } public static uint PageInCost(int w) { if (A == 9) throw new Exception(); return w == 101 ? A : 0; } }
static class T {
  static bool sCarryRedo; static int writes, refused;
  static void ShortcutLog(string s) {} static void DiagLine(string s) {} static int CslDeferCount() { return 0; } static void CarryRedoRefuse(uint r, int carried, int broke) { refused++; }
  static int Broke = 1;
  static uint SbRunOnce(bool travel, string kind, SaveBarrierCore.Write w, SbOwnFn own, out int carried, out int broke) { carried = 1; broke = Broke; return w(); }
  ${body}
  static int Run(int ver, uint answer) { writes = 0; CloudedIc.V = ver; CloudedIc.A = answer; SbRunTwice(false, "save", delegate { writes++; return 16; }, null); return writes; }
  // native says the break was EA's own (0) or does not know (-1): one write, the refusal is booked; our break (1) books none
  static int Main() { return Run(3, 1) == 2 && refused == 0 && Run(3, 0) == 1 && Run(3, 9) == 1 && Run(2, 1) == 1 && refused == 0 && NotOurs(0) == 1 && refused == 1 && NotOurs(-1) == 1 && refused == 2 ? 0 : 1; }
  static int NotOurs(int b) { Broke = b; return Run(3, 1); }
}`, two, [['retry-always', swap(two, 'bool untouched = false;', 'bool untouched = true;')], ['throw-retries', swap(two, 'catch (Exception) { }', 'catch (Exception) { untouched = true; }')],
  ['refusal-unbooked', swap(two, '{ CarryRedoRefuse(r, carried, broke); return r; }', '{ return r; }')], ['refusal-skipped', swap(two, 'if (CloudedCarryCore.RedoRefused(travel, carried, r, broke)) {', 'if (false) {')]]);
wiring('g22-native', (s: string[]) => {
  const e: string[] = [];
  if (!s[0].includes('static inline int SaveNotReplaced() { return ts3native_counters.saveReady && g_st.spanEnd < 0; }')) e.push('no hooks or a step entered = not untouched');
  for (const h of ['SaveBackupHook(', 'SaveCopyHook(', 'SaveFinalHook(']) if (!method(s[0], 'static DWORD __fastcall ' + h).includes('SaveSpanEnd();')) e.push(h + ' does not mark the entry');
  if (!s[1].includes('what == 101 ? (DWORD)SaveNotReplaced()')) e.push('op 101 not answered');
  return e;
}, [src('native/ts3native/savewrite.cpp'), src('native/ts3native/clouded.cpp')], [
  ['copy-unmarked', [swap(src('native/ts3native/savewrite.cpp'), 'static DWORD __fastcall SaveCopyHook(', 'static DWORD __fastcall SaveCopyHook(int skip) {} static void Old('), src('native/ts3native/clouded.cpp')]],
  ['no-op', [src('native/ts3native/savewrite.cpp'), swap(src('native/ts3native/clouded.cpp'), 'what == 101 ? (DWORD)SaveNotReplaced() : ', '')]],
]);


// ---- F1: a second save refused at the gate leaves the running town-move save's flags alone ----
const sbs = fix('CloudedSaveBarrier.cs');
const f1 = method(sbs, 'static uint SbRun(bool travel');
behaviour('f1-gate', (body) => `using System;
${guardStub('travel || k == kMove')}
static class SaveBarrierCore { public delegate uint Write(); }
${simStub('public static void Sleep(int n) {}')}
${runStubs(false)}
namespace Sims3.SimIFace { public class ResetException : Exception {} }
${method(sbs, 'public static class SaveGate')}
static class T {
  static bool sSbTravel, sSaveBarrier, sSbDead; static void SaveThaw() {}
  ${runMembers}
  static bool ThOn() { return true; } static bool ThTry(string k) { return true; }
  static bool SbBusy() { return SaveGate.Busy(Environment.TickCount); }
  static void ShortcutLog(string s) {} static void DiagLine(string s) {}
  static uint SbRunRedo(bool travel, string kind, SaveBarrierCore.Write w, SbOwnFn own) { return w(); }
  static void SbWait(string kind, int t0) {}
  ${body}
  static int Main() {
    bool ran = false;
    uint r = SbRun(false, "move", delegate {
      uint second = SbRun(false, "save", delegate { ran = true; return 0; });
      return second == 11 && CloudedSaveGuardCore.MoveCancels && SaveRun.Move.MoveCancel ? 16u : 0u; });
    return r == 16 && !ran && SaveRun.Move.MoveCancel ? 0 : 1;
  }
}`, f1, [['flags-before-gate', swap(f1, 'int t0 = System.Environment.TickCount;', 'int t0 = System.Environment.TickCount; CloudedSaveGuardCore.MoveCancels = kind == "move";')]]);

// ---- F6: the parked urns are attached again right before the write ----
const snap = method(sbs, 'static void SbSnapshot(');
behaviour('f6-urns', (body) => `using System; using System.Collections.Generic;
static class CloudedSaveGuardCore { public const string kHold = "hold"; }
static class LotManager { public static object GetLot(ulong id) { return null; } }
static class T {
  static int attached; static Dictionary<ulong, List<string>> sRcSaved = new Dictionary<ulong, List<string>>();
  // the owner/workplace ids go back first, once a save: counted, and nothing of the snapshot may run ahead of it
  static int ids, early; static void RhHhSaveIds() { ids++; }
  static void CslAlarmBackRaw(bool a, string b) { if (ids == 0) early++; } static bool CbLive() { return false; } static void CbClock() {} static void CbSaveSnapTake() {}
  static void CslStageStep(string k) {} static bool ScOn() { return false; } static int CbIndex(ulong id) { return -1; }
  static void BuSaveAttach() { attached++; } static void ShortcutLog(string s) {}
  ${body}
  static int Main() { SbSnapshot(false, "save", new List<ulong>()); int a = attached, once = ids; SbSnapshot(false, "hold", new List<ulong>()); return a == 1 && attached == 1 && once == 1 && ids == 2 && early == 0 ? 0 : 1; }
}`, snap, [['no-attach', swap(snap, 'try { BuSaveAttach(); }', 'try { }')], ['hold-attaches', swap(snap, 'if (kind != CloudedSaveGuardCore.kHold) try', 'try')],
  ['no-ids', swap(snap, 'try { RhHhSaveIds(); }', 'try { }')], ['ids-late', swap(swap(snap, 'try { RhHhSaveIds(); }', 'try { }'), 'CslStageStep(kind);', 'CslStageStep(kind); RhHhSaveIds();')]]);

// ---- G1-1: a long check drain keeps the save gate alive ----
const flush = method(fix('CloudedBorn.cs'), 'static int CbSaveFlush(bool travel, bool first)');
const g1stubs = (body: string, main: string) => `using System; using System.Collections.Generic;
namespace Sims3.SimIFace { public class ResetException : Exception {} }
class Lot {} class ObjectGuid {} class Dict : Dictionary<ObjectGuid, bool> {}
class SaveRun { public struct Resume : IDisposable { public void Dispose() {} } public static Resume Yield() { return new Resume(); } }
class CbCheck { public ulong Id; public bool Replayed, Replaying, PreStart; public uint Flags; public int ReplayFail; public List<ObjectGuid> Dropped; public Dictionary<ObjectGuid, bool> WbdPre; }
static class LotManager { public static Lot GetLot(ulong id) { return new Lot(); } }
static class Simulator { public static Exception Boom; public static void Sleep(int n) { if (Boom != null) throw Boom; } }
static class GameStates { public static bool IsEditTownState; }
static class CloudedCore { public static bool SaveDrainMore(bool t, int pending, int frames) { return pending > 0 && frames < 3; } public static bool SaveForceReplay(bool inWorld, bool replayed) { return inWorld && !replayed; } }
static class T {
  static readonly List<CbCheck> sCbChecks = new List<CbCheck>(); static readonly Dictionary<ObjectGuid, bool> sCbWbdOurs = new Dictionary<ObjectGuid, bool>(), sCbWbdForeign = new Dictionary<ObjectGuid, bool>();
  static bool sCbFreezeChecks, sCbWorldStarted; static int sCdOwn, alive, replays; static Dictionary<ulong, bool> sCbEnsureHeld = new Dictionary<ulong, bool>();
  static Action<ulong> onReplay = delegate { };
  static void WalkHandSave() {} static void CiTreeWatchLog(string s) {} static void CtsTick() {} static void CbEnsureLate(string s, bool b) {} static bool CbLive() { return true; }
  static long CbNowUs() { return 0; } static void CbWbdNote(Dictionary<ObjectGuid, bool> a, Dictionary<ObjectGuid, bool> b) {} static void SbAlive() { alive++; }
  static List<ObjectGuid> CbDropArchTwins(Lot l, ulong id) { return null; } static int CbWorldStartReplay(Lot l, uint f) { replays++; onReplay((ulong)f); return 0; }
  static int CbWbdLateKill(Lot l, CbCheck k) { return 0; } static int CbWbdSweep() { return 0; } static void ShortcutLog(string s) { Console.WriteLine(s); } static void CbDiag(string s) {}
  static CbCheck K(uint id) { CbCheck k = new CbCheck(); k.Id = id; k.Flags = id; sCbChecks.Add(k); return k; }
  ${body}
  static int Main() { ${main} }
}`;
behaviour('g11-alive', (body) => g1stubs(body, 'K(1); CbSaveFlush(false, true); return alive == 3 ? 0 : 1;'), flush, [['no-alive', swap(flush, 'SbAlive(); using', 'using')]]);

// ---- a save task destroyed in a yield goes no further: each broad catch lets ResetException through ----
behaviour('reset-drain', (body) => g1stubs(body, 'K(1); Simulator.Boom = new Sims3.SimIFace.ResetException(); try { CbSaveFlush(false, true); return 1; } catch (Sims3.SimIFace.ResetException) {} Simulator.Boom = new InvalidOperationException(); CbSaveFlush(false, true); return 0;'), flush,
  [['swallowed', swap(flush, 'catch (Sims3.SimIFace.ResetException) { throw; }', '')]]);
const SB_RUN_ONCE = 'static uint SbRunOnce(bool travel, string kind, SaveBarrierCore.Write write, SbOwnFn own, out int carried, out int broke)';   // the body, not the overload
const pass = 'catch (Sims3.SimIFace.ResetException) { throw; }';
wiring('reset-settle', (s: string) => method(s, SB_RUN_ONCE).replace(/\/\/.*/g, '').replace(/\s+/g, ' ').includes('try { return SbPass(travel, paged); } ' + pass + ' catch (Exception x)') ? [] : ['the settle catch must rethrow ResetException'], sbs,
  [['swallowed', swap(sbs, pass + '   // destroyed: rollback', '// destroyed: rollback')]]);
const sg = fix('CloudedSaveGuard.cs');
wiring('reset-retry', (s: string) => method(s, 'static int SgRetry(').includes('try { using (SaveRun.Yield()) Simulator.Sleep(0); } ' + pass + ' catch (Exception)') ? [] : ['the retry sleep must rethrow ResetException'], sg,
  [['swallowed', swap(sg, pass + ' catch (Exception) { } }   // not in a task: wall', 'catch (Exception) { } }   // not in a task: wall')]]);

// ---- G1: a check list that changes while a replay yields does not cut the flush short ----
const g1main = 'CbCheck a = K(1); K(2); K(3); bool held = false; onReplay = delegate(ulong id) { if (id == 1) { held = a.Replaying; sCbChecks.RemoveAt(1); K(4); } }; CbSaveFlush(false, true); return held && !a.Replaying && replays == 2 && sCbChecks[1].Replayed ? 0 : 1;';
behaviour('g1-list', (body) => g1stubs(body, g1main), flush, [
  ['live-list', swap(flush, 'foreach (CbCheck k in new List<CbCheck>(sCbChecks))', 'foreach (CbCheck k in sCbChecks)')],
  ['not-marked', swap(flush, 'k.Replayed = k.Replaying = true;', 'k.Replayed = true;')],
]);
wiring('g1-run', (s: string) => method(s, 'static void CbRunChecks()').includes('if (k.Parked || k.Replaying) continue;') ? [] : ['CbRunChecks must skip a check in replay'], fix('CloudedBorn.cs'),
  [['no-skip', swap(fix('CloudedBorn.cs'), 'k.Parked || k.Replaying', 'k.Parked')]]);

// ---- F2: a freeze whose owner died is thawed after kStaleMs, a live owner keeps it ----
const sweep = method(sbs, 'static void SbSweep(int now)');
behaviour('f2-sweep', (body) => `using System;
static class TravelUtil { public static bool PlayerMadeTravelRequest; }
static class GameStates { public static bool WorldMoveRequested, IsTravelling, IsEditTownState; }
${method(sbs, 'public static class SaveGate')}
static class T {
  static bool sSaveBarrier, sSbTravel, sThBusy, sSbIdle, sSbDead, inProgress; static int sSbIdleAt, sSbSwept; static string sSbWhy;
  static bool SaveInProgress() { return inProgress; } static void SaveThaw() { sSaveBarrier = false; }
  static void ShortcutLog(string s) {} static void DiagLine(string s) {}
  ${body}
  // true when the freeze survives an hour of steps
  static bool Kept(int from) { sSaveBarrier = true; sSbIdle = false; for (int t = from; t < from + 3600000; t += 1000) SbSweep(t); return sSaveBarrier; }
  static int Main() {
    sSaveBarrier = true; SbSweep(0); SbSweep(SaveGate.kStaleMs); if (!sSaveBarrier) return 1; SbSweep(SaveGate.kStaleMs + 1); if (sSaveBarrier) return 2;
    inProgress = true; if (!Kept(0)) return 3;
    SaveGate.Enter(0); if (Kept(0)) return 4;                                                 // our save died: the flag EA keeps does not count
    inProgress = false; SaveGate.Reset(); sThBusy = true; if (!Kept(0)) return 5; sThBusy = false;
    TravelUtil.PlayerMadeTravelRequest = true; if (!Kept(0)) return 6; TravelUtil.PlayerMadeTravelRequest = false;
    GameStates.IsEditTownState = true; if (!Kept(0)) return 7; GameStates.IsEditTownState = false;
    inProgress = true; sSbDead = true; if (Kept(0) || sSbDead) return 9; inProgress = false;       // a waiting save was destroyed
    sSbTravel = true; return Kept(0) ? 0 : 8;
  }
}`, sweep, [['no-grace', swap(sweep, 'if (unchecked(now - sSbIdleAt) <= SaveGate.kStaleMs) return;', '')], ['never', swap(sweep, 'SaveThaw(); sSbSwept++;', 'sSbSwept++;')],
  ['ea-flag-blocks', swap(sweep, '(!SaveGate.Held() && !sSbDead && SaveInProgress())', 'SaveInProgress()')], ['trip-ignored', swap(sweep, '|| sThBusy ', '')],
  ['dead-blocks', swap(sweep, '!sSbDead && ', '')], ['dead-sticks', swap(sweep, 'sSbDead = false; SaveGate.Reset(); SaveThaw();', 'SaveGate.Reset(); SaveThaw();')]]);
wiring('f2-step', (s: string) => method(s, 'static void CbStep(double tickMs)').includes('SbSweep(System.Environment.TickCount);') ? [] : ['CbStep must sweep the freeze'], fix('CloudedBorn.cs'),
  [['no-sweep', swap(fix('CloudedBorn.cs'), 'SbSweep(System.Environment.TickCount);', '')]]);

// ---- F3: a trip that throws leaves no freeze and no travel request ----
const thc = fix('CloudedTravelHold.cs');
const f3 = method(thc, 'static void ThHomeTask()') + '\n' + method(thc, 'public static void EditHook(').replace('public static', 'static');
behaviour('f3-trip', (body) => `using System;
enum WorldName { A }
static class T {
  static bool frozen, request, on = true;
  static bool SbBusy() { return busy; } static bool busy; static bool ThHomeHold() { return true; } static void ThHomeOff() { request = false; } static bool ThOn() { return on; } static bool ThWaitTry(string s) { return true; } static void ThEditStays() {}
  static void SaveFreeze(string s) { frozen = true; } static void SaveThaw() { frozen = false; }
  static class ThHooks { public static void HomeOrig() { if (boom) throw new Exception(); } }
  static bool boom; static void EditOrig(WorldName w, bool b) { if (boom) throw new Exception(); }
  ${body}
  static bool Threw(Action a) { try { a(); return false; } catch (Exception) { return true; } }
  static int Main() {
    request = true; ThHomeTask(); if (!frozen || !request) return 1;
    boom = true; busy = true; if (!Threw(ThHomeTask) || !frozen) return 5; busy = false; request = true;
    if (!Threw(ThHomeTask) || frozen || request) return 2;
    if (!Threw(delegate { EditHook(WorldName.A, false); }) || frozen) return 3;
    boom = false; EditHook(WorldName.A, false); return frozen ? 0 : 4;
  }
}`, f3, [['home-unguarded', swap(f3, 'if (!ok) { ThHomeOff(); if (!SbBusy()) SaveThaw(); }', '')], ['edit-unguarded', swap(f3, 'if (froze && !ok && !SbBusy()) SaveThaw();', '')]]);

// ---- F4: no thaw in the trip hooks takes the freeze off another running save ----
wiring('f4-thaw', (s: string) => s.split('\n').filter((l) => !/^\s*\/\//.test(l) && l.includes('SaveThaw();') && !l.includes('!SbBusy()')).map((l) => 'unguarded: ' + l.trim()), thc,
  [['edit-stays', swap(thc, '{\n            if (!SbBusy()) SaveThaw();', '{\n            SaveThaw();')]]);

// ---- F2 travel + J3b-1: an unwound travel save thaws; a destroyed waiting save does not go on to write ----
const sbRun = method(sbs, 'static void SbWait(string kind, int t0)') + '\n' + method(sbs, 'static uint SbRun(bool travel, string kind, SaveBarrierCore.Write write)');
behaviour('f2-travel', (body) => `using System;
namespace Sims3.SimIFace { public class ResetException : Exception {} }
${simStub('public static Exception Boom; public static void Sleep(int n) { if (Boom != null) throw Boom; SaveGate.Reset(); }')}
${guardStub('travel')}
${runStubs(true)}
static class SaveBarrierCore { public delegate uint Write(); }
${method(sbs, 'public static class SaveGate')}
static class T {
  static bool sSaveBarrier, sSbTravel, sSbDead, boom; static int wrote; ${runMembers}
  static bool ThOn() { return false; } static bool ThTry(string s) { return true; } static void ShortcutLog(string s) {} static void DiagLine(string s) {}
  static bool SbBusy() { return SaveGate.Busy(Environment.TickCount); }
  ${method(sbs, 'static void SaveThaw()')}
  static bool drop;
  static uint SbRunRedo(bool travel, string kind, SaveBarrierCore.Write w, SbOwnFn own) { sSaveBarrier = true; if (travel) sSbTravel = true; if (drop) sSbTravel = false; if (boom) throw new Exception(); wrote++; return 0; }
  ${body}
  static bool Threw(bool travel) { try { SbRun(travel, "travel", null); return false; } catch (Exception) { return true; } }
  static int Main() {
    if (Threw(true) || !sSaveBarrier) return 1;
    boom = true; if (!Threw(true) || sSaveBarrier || sSbTravel) return 2;
    boom = false; SaveGate.Enter(Environment.TickCount); Simulator.Boom = new Sims3.SimIFace.ResetException(); wrote = 0;
    if (!Threw(true) || wrote != 0 || !sSbDead) return 3;
    Simulator.Boom = new InvalidOperationException(); if (Threw(true) || wrote != 1 || sSbDead) return 4;
    // B goes ahead over running save A (Sleep throws: not in a task) and fails: A's gate and freeze stay
    boom = true; SaveGate.Reset(); int a = SaveGate.Enter(Environment.TickCount); sSaveBarrier = true; sSbTravel = true;
    if (!Threw(true) || !sSaveBarrier || !sSbTravel || !SbBusy()) return 5;                    // A is a travel save
    sSbTravel = false; if (!Threw(true) || !sSaveBarrier || sSbTravel || !SbBusy()) return 6;   // A is a game save: its own thaw must work
    SaveThaw(); if (sSaveBarrier) return 7;
    // B (game-like, ignored result) finishing over A does not thaw A
    sSaveBarrier = true; SaveGate.Enter(Environment.TickCount); SaveThaw(); if (!sSaveBarrier) return 8;
    // A failed while B ran and dropped the travel mark: B's good write keeps the world frozen
    boom = false; drop = true; SaveGate.Reset(); SaveGate.Enter(Environment.TickCount); sSbTravel = false;
    return !Threw(true) && sSbTravel && sSaveBarrier ? 0 : 9;
  }
}`, sbRun, [['stays-frozen', swap(sbRun, 'if (!keepTravel) sSbTravel = false; if (!SbBusy()) SaveThaw();', '')],
  ['drops-other', swap(sbRun, 'if (!keepTravel) ', '')], ['not-remarked', swap(sbRun, 'if (travel && sSaveBarrier) sSbTravel = true;', '')],
   ['reset-swallowed', swap(sbRun, 'DiagLine(d); throw;', 'DiagLine(d);')],
   ['dead-unmarked', swap(sbRun, 'sSbDead = true;', '')], ['dead-not-cleared', swap(sbRun, 'sSbDead = false;', '')]]);

// ---- a parked urn that cannot attach: retried, undone, logged, and the save that would lose it refused ----
const urn = fix('CloudedBornUrn.cs');
const bu = ['static void BuReattach()', 'static void BuSaveAttach()', 'static void BuUnattach(BuPark p)', 'static void BuSaveDetach()', 'static bool BuSaveRefuse(bool travel, string kind)', 'static bool BuSaveRefuseRun(bool travel, string kind)'].map((m) => method(urn, m)).join('\n');
behaviour('bu-attach', (body) => `using System;
using System.Collections.Generic;
using System.Reflection;
namespace Sims3.Gameplay.UI { public class Responder { public static Responder Instance = new Responder(); public Responder OptionsModel { get { return this; } } public bool SaveGameInProgress; } }
class ObjectGuid { public ulong V; public ObjectGuid(ulong v) { V = v; } }
class IScriptProxy {}
class SimDescription { public ulong SimDescriptionId = 7; public object CreatedSim = 1; public void Fixup() {} }
class Urnstone { public SimDescription DeadSimsDescription; public IScriptProxy Proxy = new IScriptProxy(); public void CreateAlarmSpawnGhost() {} }
static class GameObject { public static Urnstone Back; public static X GetObject<X>(ObjectGuid g) where X : class { return g.V == 1 ? Back as X : null; } }
enum AlarmHandle { kInvalidHandle }
class AlarmManager { public static AlarmManager Global = new AlarmManager(); public void RemoveAlarm(AlarmHandle a) {} }
class Alarm { public object GetValue(object o) { return AlarmHandle.kInvalidHandle; } public void SetValue(object o, object v) {} }
class Method { public void Invoke(object o, object[] a) {} }
static class CloudedIdentityCore { public static bool BornFieldCopies(bool a, bool b, bool c, bool d, string e) { return false; } }
class Group { public int Fail, On; public void AttachObject(Urnstone u) { On++; if (Fail > 0) { Fail--; throw new Exception(); } } public int Stick; public void DetachObject(Urnstone u) { if (Stick > 0) { Stick--; throw new Exception(); } if (On > 0) On--; } }
class BuPark { public ulong Guid; public Urnstone Logic = new Urnstone(); public Group Group = new Group(); public SimDescription Desc = new SimDescription(); public bool In, Stuck, Logged, Served, HadAlarm; }
class Id { public ulong Last; public void SetValue(object o, ObjectGuid g) { Last = g.V; } }
static class CloudedSaveGuardCore { public const string kHold = "hold"; public const string kGame = "game"; public static bool Written(bool travel, string k) { return travel; } public static bool NoScriptRefuses(bool w, string k, bool asked) { return !w && !asked && (k == kGame || k == "background"); } public static string AskNotice(int a, int b, int n) { return "urns " + n; } }
static class T {
  static Dictionary<ulong, BuPark> sBuParked = new Dictionary<ulong, BuPark>(); static bool sBuSaveAttached, sSgOff; static Id sBuProxyId = new Id();
  static void ShortcutLog(string s) {} static int logs; static void DiagLine(string s) { if (s.StartsWith("bornurn: detach threw") || s.StartsWith("bornurn: save detach")) logs++; }
  static Dictionary<ulong, SimDescription> sCiHeld = new Dictionary<ulong, SimDescription>(); static Alarm sCiGhostAlarm = new Alarm(); static Method sCiUrnMaterial = new Method(); static int sBuIn, sBuFail; static void CbDiag(string s) {}
  static int sSgSave = 1, sSgAskUrn; static bool sSgRefused;   // sSgAskUrn: urns SgAskTell is to tell of, this write
  const ulong kSgUrnThrew = 1; delegate bool SgCheckFn(); static bool SgChecked(ulong key, string what, bool travel, string kind, SgCheckFn check) { return check(); }   // the rule: tools/selftest/saveguard
  static Dictionary<ulong, int> sBuAsked = new Dictionary<ulong, int>(); static Dictionary<ulong, string> sBuKept = new Dictionary<ulong, string>(); static List<ulong> sSgKeepUrn = new List<ulong>();
  ${body}
  static int Main() {
    BuPark a = new BuPark(); a.Guid = 1; BuPark b = new BuPark(); b.Guid = 2; sBuParked[1] = a; sBuParked[2] = b;
    a.Group.Fail = 9;
    try { BuSaveAttach(); } catch (Exception) { return 1; }
    if (a.In || a.Group.On != 0 || a.Logic.DeadSimsDescription != null) return 2;   // half done: undone
    if (!b.In || b.Group.On != 1) return 3;
    if (!BuSaveRefuse(false, "background") || sSgAskUrn != 0) return 4;   // background: refused, the player not asked yet
    if (!BuSaveRefuse(false, "game") || sSgAskUrn != 1 || sSgKeepUrn.Count != 0 || !BuSaveRefuse(false, "game") || sSgAskUrn != 0) return 7;   // told once; the same save's redo refuses again
    if (BuSaveRefuse(true, "travel") || sSgKeepUrn.Count != 1 || BuSaveRefuse(false, "hold") || sSgKeepUrn.Count != 0) return 8;   // travel: written, copy armed
    sSgSave = 2; if (BuSaveRefuse(false, "game") || sSgKeepUrn.Count != 1) return 9;   // the next save: written after the copy
    sBuKept[1] = "|a|"; if (BuSaveRefuse(false, "game")) return 10;   // not refused again (SgKeepWrite skips the second copy: keep-travel)
    a.Group.Fail = 1; BuSaveAttach(); if (!a.In || a.Group.On != 1 || b.Group.On != 1 || BuSaveRefuse(false, "game")) return 5;   // one retry, no double attach
    BuSaveDetach(); if (a.In || b.In || a.Group.On != 0 || b.Group.On != 0 || sBuSaveAttached || sBuProxyId.Last != 0 || sBuAsked.Count != 0 || sBuKept.Count != 0) return 6;   // healed: asked again next time
    BuSaveAttach(); a.Group.Stick = 1; BuSaveDetach();
    if (!a.Stuck || !a.In || !sBuSaveAttached || a.Logic.DeadSimsDescription == null) return 11;   // detach threw: recorded as attached
    BuSaveAttach(); if (a.Group.On != 1) return 12;
    BuSaveDetach(); if (a.In || a.Stuck || a.Group.On != 0) return 13;
    a.Group.Fail = 9; a.Group.Stick = 9; BuSaveAttach();
    if (!a.Stuck || a.In || a.Group.On != 1 || a.Logic.DeadSimsDescription == null || !BuSaveRefuse(false, "background")) return 14;   // one attach only
    a.Served = true; sCiHeld[7] = a.Desc; GameObject.Back = new Urnstone(); logs = 0; a.Logged = false;
    for (int i = 0; i < 3; i++) BuSaveDetach(); if (logs != 2) return 15;   // the other urn leaving, then one line for the stuck one, not one a frame
    BuReattach(); if (!sBuParked.ContainsKey(1) || !sCiHeld.ContainsKey(7) || GameObject.Back.DeadSimsDescription != null) return 16;   // detach throws: the park stays
    a.Group.Stick = 0; BuSaveDetach(); return !sBuParked.ContainsKey(1) && a.Group.On == 0 && GameObject.Back.DeadSimsDescription == a.Desc ? 0 : 17;   // freed: moved to the paged-in urn
  }
}`, bu, [['unbounded', swap(bu, 'refuse |= r;', 'refuse |= !written;')], ['no-notice', swap(bu, 'sSgAskUrn++;', ';')], ['no-copy', swap(bu, 'sSgKeepUrn.Add(p.Guid);', ';')],
  ['detach-forgets', swap(bu, 'return;\n            }\n            p.In = p.Stuck = false;', '}\n            p.In = p.Stuck = false;')], ['no-undo', swap(bu, '                        BuUnattach(p);\n', '')], ['no-retry', swap(bu, 'i < 2', 'i < 1')],
  ['log-every-frame', swap(bu, 'if (!p.Logged) {', '{')], ['reattach-forgets', swap(bu, 'if (p.Stuck) continue; }', '}')], ['freed-not-moved', swap(bu, 'if (freed) BuReattach();', '')], ['never-refused', swap(bu, 'return refuse;', 'return false;')],
  ['twice', swap(bu, '|| p.In) continue;', ') continue;').replace('i < 2 && !p.In &&', 'i < 2 &&')]]);
const ask = method(sg, 'static bool SgAskTell(bool refuse)');
wiring('bu-told', (s: string) => ['u = sSgAskUrn,', 's + n + u + t == 0', 'AskNotice(s, n, u, t)', 'UnarmedNotice(s, n, u, t)'].filter((x) => !s.includes(x)).map((x) => 'SgAskTell must tell the parked urns: ' + x), ask,
  [['urns-not-told', swap(ask, 'u = sSgAskUrn,', 'u = 0,')]]);
wiring('bu-write', (s: string) => method(s, SB_RUN_ONCE).split('| BuSaveRefuse(travel, kind)').length === 3 ? [] : ['both write delegates must refuse a lost urn'], sbs,
  [['not-asked', swap(sbs, ' | BuSaveRefuse(travel, kind)', '')]]);

// ---- a travel save whose copy failed or could not be armed does not count as copied: the old save is still there ----
const keep = method(fix('CloudedSaveGuard.cs'), 'static uint SgKeepWrite(bool travel, string kind, SgWriteFn ea)');
behaviour('keep-travel', (body) => `using System; using System.Collections.Generic;
delegate uint SgWriteFn();
class SgEntry { public string Kept; }
static class CloudedSaveGuardCore { public const string kHold = "hold"; public static bool Written(bool t, string k) { return t; } public const string kCheckThrewAgain = ""; public static string NoCopyNotice(bool o, int a, int b, int u, int t) { return ""; } public static string KeepNotice(int a, int b, bool c, int d, int e) { return ""; } public static string KeepResult(int a, int r) { return ""; }
  public static bool KeepWarned(int a, int r, uint w) { return false; } public static bool KeepRefused(bool s, int a, int r, uint w) { return s && a == 1 && r == -1 && w != 0; } public const int kOutCopied = 0, kOutEarlier = 1, kOutNoOld = 2, kOutNone = 3, kOutCopiedLate = 4; public const string kEarlierNoCopy = "", kKeepRefused = "", kKeepFailed = "", kOutNoCopy = "", kBackground = "background save", kMove = "move save"; public static string UnarmedNotice(int a, int b, int c, int d) { return ""; }
  ${method(fix('CloudedSaveGuardCore.cs'), 'public static bool UnarmedRefuses(')} }
static class CloudedIc { public static int Arm, Res, Arms; public static int KeepFrom(string s) { return 1; } public static int Carry(int op, uint a, int b) { if (op == 12) Arms++; return op == 12 ? Arm : Res; } }
static class T {
  static List<SgEntry> sSgKeepShort = new List<SgEntry>(); static List<ulong> sSgKeepNoScript = new List<ulong>(), sSgKeepUrn = new List<ulong>();
  const ulong kSgOutThrew = ulong.MaxValue - 1, kSgShortThrew = ulong.MaxValue - 2, kSgUrnThrew = ulong.MaxValue - 3; static bool IsThrowKey(ulong id) { return id >= kSgUrnThrew && id <= kSgOutThrew; }
  static Dictionary<ulong, string> sSgNoScriptKept = new Dictionary<ulong, string>(), sBuKept = new Dictionary<ulong, string>(), sSgOutKept = new Dictionary<ulong, string>(); static List<ulong> sSgKeepOut = new List<ulong>(); static void SgOutWarn(List<ulong> a, int how) {}
  static Dictionary<string, int> sSgTold = new Dictionary<string, int>(); static int sSgSave = 1; static string sSgName = "a";
  static bool sSgNoRun; static Dictionary<string, bool> sSgNoCopy = new Dictionary<string, bool>(); static bool SgStrictNative() { return true; } static void SgDisarm() {}
  static bool CbLive() { return true; } static string SgTripSave() { return "a.sims3"; } static void SgThrew(int a, string b, Exception x) {} static void SgNotice(string s) {} static void ShortcutLog(string s) {} static void DiagLine(string s) {} static int[] PatchCounters() { return new int[10000]; }
  ${body}
  static bool Marked(bool travel, int arm, int res, uint w) { CloudedIc.Arm = arm; CloudedIc.Res = res; sBuKept.Clear(); sSgKeepUrn.Add(1); SgKeepWrite(travel, "x", delegate { return w; }); return sBuKept.ContainsKey(1); }
  static int Main() {
    if (Marked(true, 1, -1, 0) || Marked(true, 1, -1, 5) || Marked(true, -1, 0, 0) || Marked(true, 1, 2, 0)) return 1;   // no copy made, or none to make
    if (!Marked(true, 1, 1, 0)) return 2;
    if (Marked(false, -1, 0, 0)) return 4;   // unarmed: refused once, nothing marked
    sSgSave++;
    if (Marked(false, -1, 0, 0) || Marked(false, 1, -1, 0) || Marked(false, 1, -1, 5) || Marked(false, 1, 2, 0)) return 3;
    if (!Marked(false, 1, 1, 0)) return 5;
    CloudedIc.Arms = 0; sSgKeepUrn.Add(1); SgKeepWrite(false, "x", delegate { return 0; });
    return CloudedIc.Arms == 0 ? 0 : 6;   // one copy per save name
  }
}`, keep, [['unarmed-marked', swap(keep, 'res == 1 && name', '(res == 1 || armed != 1) && name')], ['failed-marked', swap(keep, 'res == 1 && name', 'res != 0 && name')], ['no-file-marked', swap(keep, 'res == 1 && name', '(res == 1 || res == 2) && name')],
  ['copied-twice', swap(keep, 'sBuKept.TryGetValue(o, out m) && m.Contains(name)', 'false')]]);

// ---- a new freeze clears the mark of a destroyed waiting save ----
const sf = method(sbs, 'static void SaveFreeze(string why)');
behaviour('freeze-new', (body) => `static class T { static bool sSaveBarrier = true, sSbDead = true; static string sSbWhy;
  ${body}
  static int Main() { SaveFreeze("options"); return sSbDead ? 1 : 0; } }`, sf, [['stays-dead', swap(sf, 'sSbDead = false;', '')]]);

// ---- the copy before the write covers the urns ----
wiring('bu-copy', (s: string) => { const m = method(s, 'static uint SgKeepWrite('); return ['sh.Count + ns.Count + us.Count + ouNew.Count == 0', 'armed == 1, us.Count, t)', 'sBuKept[id] = m + name;'].filter((x) => !m.includes(x)); }, sg,
  [['urns-not-copied', swap(sg, ' + us.Count + ouNew.Count == 0', ' + ouNew.Count == 0')], ['not-kept', swap(sg, 'sBuKept[id] = m + name;', ';')]]);

// ---- savewrite.cpp (native, no Win32 run here): the save's mark, the keep copy, the strict and copy-only refusals ----
// Ordered source rules per function (comments dropped, spaces folded). Their mutants are the file's own `// mutant:` lines, applied
// as tools/harness/run-mutants.ts does (marker lines masked, first match): every marker must still match the code and break a rule.
{
  const sw = src('native/ts3native/savewrite.cpp');
  const norm = (t: string) => t.replace(/\/\/.*$/gm, '').replace(/\s+/g, ' ');
  const inOrder = (name: string, body: string, parts: string[]) => {
    const b = norm(body), e: string[] = [];
    let at = 0;
    for (const p of parts) { const i = b.indexOf(norm(p), at); if (i < 0) { e.push(`${name}: missing or out of order: ${p}`); break; } at = i + norm(p).length; }
    return e;
  };
  const rules = (s: string): string[] => [
    // the mark: only a real travel save (bit 1) or no path leaves none; the traveling word (bit 2) never decides it
    ...inOrder('SwMarkFile', method(s, 'static const wchar_t* SwMarkFile('), ['return ((travel & 1) || !nhd || !nhd[0]) ? NULL : nhd;']),
    ...inOrder('SwNoteNhd', method(s, 'static void SwNoteNhd('), ['const wchar_t* nhd = (const wchar_t*)(info + kInfoNhdPath);',
      'if (Readable(nhd, 520 * sizeof(wchar_t)) && wcsnlen(nhd, 520) < MAX_PATH && EndsWithI(nhd, L".nhd")) WCpy(g_swNhd, nhd);']),
    // each save starts with no path and no written file, marks only the path its own info step noted, and leaves no arm, name or path
    ...inOrder('SaveGameHook', method(s, 'static DWORD __fastcall SaveGameHook('), ['g_swTravel = ((travelSave & 0xFF) ? 1 : 0) | ((traveling & 0xFF) ? 2 : 0);',
      'g_swNhd[0] = 0;', 'g_swDone[0] = 0;', 'const DWORD r = g_saveGameOrig(lsm, NULL, desc, travelSave, traveling);',
      'const wchar_t* const done = SwMarkFile(g_swTravel, g_swNhd);', 'ClSavePost(r, done);', 'if (r == 0 && done) WCpy(g_swDone, done);',
      'g_swKeepArm = 0, g_swKeepStrict = 0;', 'g_swKeepName[0] = 0;', 'g_swNhd[0] = 0;']),
    // the info step: path of a step that worked; the armed copy once, only after a step that worked; strict refuses a failed copy (counted);
    // copy only refuses after the copy; the manifest before the write, with the trip flag
    ...inOrder('SaveInfoHook', method(s, 'static DWORD __fastcall SaveInfoHook('), ['const DWORD r = g_saveInfoOrig(lsm, NULL, info, keepId, travelSave);',
      'if (r == 0) SwNoteNhd(info);', 'if (g_swKeepArm) {', 'g_swKeepArm = 0;', 'g_swKeepRes = r == 0 ? SwKeepCopy(g_swNhd, t, (travelSave & 0xFF) != 0) : 0;',
      'if (g_swKeepStrict == 2 && g_swKeepRes == 1) WCpy(g_swKeepOnly, g_swKeepDst);', 'if (g_swKeepStrict && g_swKeepRes == -1) {', 'g_swKeepRefused++;',
      'g_swKeepStrict = 0;', 'return SW_KEEP_REFUSED;', 'if (r == 0 && g_swKeepStrict == 2) {', 'g_swKeepStrict = 0;', 'return SW_KEEP_REFUSED;',
      'if (r == 0 && ClSaveInfo(g_swNhd, (travelSave & 0xFF) != 0)) return SW_KEEP_REFUSED;']),
    // op 12 / 13: no arm without the save hooks; strict as asked; copy only answers 2; a result read ends an unused copy-only request
    ...inOrder('SwKeep', method(s, 'static int SwKeep('), ['if (!arm) {', 'if (strict == 1) g_swKeepName[0] = 0;', 'if (strict == 1 || g_swKeepStrict == 2) g_swKeepArm = g_swKeepStrict = 0;', 'return g_swKeepRes;',
      'if (!ts3native_counters.saveReady) return 0;', 'if (!SwInfoHookLive()) return 0;', 'g_swKeepArm = 1, g_swKeepRes = 0;', 'g_swKeepStrict = strict;', 'return strict == 2 ? 2 : 1;']),
    ...inOrder('SwInfoHookLive', method(s, 'static bool SwInfoHookLive('), ['return Readable(p, 5) && p[0] == 0xE8 && g_swInfoSite + 5 + *(const DWORD*)(p + 1) == (DWORD)(uintptr_t)SaveInfoHook;']),
    ...inOrder('SwKeepThere', method(s, 'static int SwKeepThere('), ['return g_swKeepOnly[0] && GetFileAttributesW(g_swKeepOnly) != INVALID_FILE_ATTRIBUTES ? 1 : 2;']),
    // the .part rename is retried while a file is held, 20 times at most
    ...inOrder('SwRename', method(s, 'static bool SwRename('), ['if (MoveFileExW(part, dst, MOVEFILE_WRITE_THROUGH)) return true;',
      'if (i == 20 || (e != ERROR_SHARING_VIOLATION && e != ERROR_ACCESS_DENIED && e != ERROR_LOCK_VIOLATION)) return false;', 'Sleep(100);']),
    ...inOrder('SwTripSource', method(s, 'static bool SwTripSource('), [String.raw`if (wcslen(n) <= 6 || !EndsWithI(n, L".sims3") || wcspbrk(n, L"\\/:*?\"<>|")) return false;`]),
    // the copy: a trip's save by its name, else the folder of the world file; unreadable = failed, missing = no old save; never over a copy
    // of the same second; copied as .part and renamed when whole; a failed copy leaves no .part
    ...inOrder('SwKeepCopy', method(s, 'static int SwKeepCopy('), ['if (!nhd || !nhd[0] || wcsnlen(nhd, MAX_PATH) >= MAX_PATH || !EndsWithI(nhd, L".nhd")) return -1;',
      'if (travel) {', 'if (!SwTripSource(nhd, src)) return -1;', '} else {', 'WCpy(src, nhd);', 'CutLast(src);', 'if (!EndsWithI(src, L".sims3")) return -1;',
      'const DWORD a = GetFileAttributesW(src);', 'if (a == INVALID_FILE_ATTRIBUTES && GetLastError() != ERROR_FILE_NOT_FOUND && GetLastError() != ERROR_PATH_NOT_FOUND) return -1;',
      'if (a == INVALID_FILE_ATTRIBUTES) return 2;', 'WCpy(g_swKeepDst, dst);', 'if (GetFileAttributesW(dst) != INVALID_FILE_ATTRIBUTES) return 1;',
      'if (!PathFmt(part, L"%s.part", dst)) return -1;', 'if (dir) RemoveTree(part); else DeleteFileW(part);',
      'const bool ok = (dir ? CopyTree(src, part) : CopyFileW(src, part, TRUE) && FlushPath(part)) && SwRename(part, dst);',
      'if (!ok && dir) RemoveTree(part);', 'else if (!ok) DeleteFileW(part);', 'return ok ? 1 : -1;']),
  ];
  const MARK = /^\s*\/\/ mutant: /, marks: string[] = [];
  const masked = sw.split('\n').map(l => MARK.test(l) ? `\u0000M${marks.push(l) - 1}\u0000` : l).join('\n');
  const own: [string, string][] = [];
  for (const l of marks) {
    const [name, from, to] = JSON.parse(l.replace(MARK, '')) as string[];
    const at = masked.indexOf(from);
    check(at >= 0, `savewrite marker matches the code: ${name}`);
    if (at >= 0) own.push([name, (masked.slice(0, at) + to + masked.slice(at + from.length)).replace(/\u0000M(\d+)\u0000/g, (_, i) => marks[+i])]);
  }
  check(own.length >= 36, `savewrite: ${own.length} markers read (36 expected at least)`);
  wiring('savewrite', rules, sw, own);
}

process.exit(failures() === 0 ? 0 : 1);

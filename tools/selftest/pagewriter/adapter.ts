// Offline test of the page writer's adapter. node tools/selftest/pagewriter/adapter.ts [--mutate]
import { readFileSync, writeFileSync, mkdirSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { execFileSync, CSC } from '../csc-shim.ts';
import { stuckLot } from './stuck.ts';

const ROOT = join(import.meta.dirname, '..', '..', '..'), SRC = join(ROOT, 'mods', 'ts3fixes', 'src'), out = join(ROOT, 'build', 'pw-adapter');
mkdirSync(out, { recursive: true });
const src = readFileSync(join(SRC, 'CloudedPwAdapterCore.cs'), 'utf8').replace(/\r\n/g, '\n');
const read = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');

function run(text: string, tag: string, take = join(SRC, 'CloudedPwTake.cs'), keep = join(SRC, 'CloudedPwKeep.cs')): string {   // 'pass', 'killed', else why nothing is proven
  const c = join(out, `core${tag}.cs`), exe = join(out, `test${tag}.exe`);
  rmSync(exe, { force: true });
  writeFileSync(c, text);
  try {
    execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', '/nowarn:649,169,414', '/define:TS3_PAGEWRITER', `/out:${exe}`, join(import.meta.dirname, 'PwAdapterTest.cs'), c,
      take, join(SRC, 'CloudedPwCheckCore.cs'), keep, join(SRC, 'CloudedPwKeepList.cs')], { stdio: 'pipe', timeout: 180_000 });
  } catch (e: any) { return `compile: ${String(e.stdout ?? e.message).split('\n').filter(l => /error/.test(l)).slice(0, 6).join('\n')}`; }
  try { const o = String(execFileSync(exe, [], { stdio: 'pipe', timeout: 30_000 })); if (!tag) console.log(o.trim()); return 'pass'; }
  catch (e: any) { const o = String(e.stdout ?? ''); if (!tag) console.log(o); return e.status === 1 && /^FAIL /m.test(o) ? 'killed' : `run: status ${e.status}`; }
}

// wiring: the switch ships 0, every end of the frozen steps closes the take, no way on to EA's writer behind the switch
const R = ['CloudedRecloud.cs', 'CloudedIdentity.cs', 'CloudedFrozenPageOut.cs', 'CloudedPwTake.cs', 'CloudedFrozenPageOutCore.cs', 'CloudedSaveGuard.cs'].map(read).join('\n'), F = read('CloudedFrozenPageOut.cs'), G = read('CloudedPwAdapter.cs'), B = read('CloudedSaveBarrier.cs');
// the drop record: game code, so its order is pinned in the text; every wire has a mutant below that must break it
const body = (t: string, head: string) => { const i = t.indexOf(head); return i < 0 ? '' : t.slice(i, t.indexOf('\n        }\n', i)); };
type Pin = [string, (r: string, p: string) => boolean, string, string, 'r' | 'p'];
const pins: Pin[] = [
  ['each door slot asks its own type', (_, p) => p.includes('GetLotFrontDoor(lot, at == 8 ? Sims3.SimIFace.eFrontDoorType.kFrontDoorTypeCalculated : Sims3.SimIFace.eFrontDoorType.kFrontDoorTypeOverride).Value;'), 'at == 8 ?', 'at != 8 ?', 'p'],
  ['a pass asks for newly loaded assemblies', (_, p) => p.includes('public void ProvenPass() { mEa.Fresh(); }'), 'mEa.Fresh();', '', 'p'],
  ['short page-in drops the booking, not whole', (_, p) => p.includes('static void PwInShort(ulong lot) { if (sPwPort != null && !sPwPort.LotOut(lot)) sPwPort.Whole(lot); }'), '!sPwPort.LotOut(lot)) sPwPort.Whole(lot);', '!sPwPort.LotOut(lot)) PwWhole(lot);', 'p'],
  ['short page-in reaches the adapter', r => r.includes('if (rc == 0) PwWhole(k.Id); else PwInShort(k.Id);'), 'else PwInShort(k.Id);', '', 'r'],
  ['entry before the game is read', r => { const b = body(r, 'static void RcDropThrew('), i = b.indexOf('sRcLots[s.Id] = r = RcLotFill(s.Rec ?? new RcLot(), s);'); return i > 0 && b.indexOf('RcObj(') > i && b.indexOf('sRsf.') > i; },
    'static void RcDropThrew(RcSlice s, Exception x)\n        {\n', 'static void RcDropThrew(RcSlice s, Exception x)\n        {\n            sRsf.StillLive(s.Id, s.Vector.FindAll(o => RcObj(o) != null));\n', 'r'],
  ['a booking uses the entry made before the swap', r => body(r, 'static void RcDropThrew(').includes('RcLotFill(s.Rec ?? new RcLot(), s);'), 'RcLotFill(s.Rec ?? new RcLot(), s)', 'RcLotOf(s)', 'r'],
  ['every field filled', r => { const b = body(r, 'static RcSlice RcDropFacts(') + body(r, 'static void RcDropRecord(');
    return ['Id', 'Lot', 'All', 'Kept', 'Before', 'Pose', 'Refs', 'KeptLayout', 'NativeOnly', 'Ensure', 'OrphanFx', 'FxSlots', 'Same', 'Census', 'State', 'Fp', 'T0', 'RkKept', 'RhKept', 'RhIds', 'Vector', 'Seeded'].every(f => new RegExp(`sl\\.${f} = `).test(b)); }, 'sl.State = RsStateOut(vector);', '', 'r'],
  ['both paths one record', r => r.split('RcDropFacts(id, lot, vector, kept, before, pose, fieldRefs)').length === 3 && r.includes('RcDropRecord(sl, rkDrop, rkKept, rkKinds, seeded);'), 'pl.Record = delegate { return RcDropFacts', 'pl.Record = delegate { return Other', 'r'],
  ['facts have no side effect', r => !/sSgDue|CbEnsureStore|RcHullsOut|CdForget|FpRcHold|sRsf|CiResAdd/.test(body(r, 'static RcSlice RcDropFacts(')), 'return sl;\n        }', 'CiResAdd(id, vector);\n            return sl;\n        }', 'r'],
  ['own path: all of the row', r => /pl\.Rows = [^\n]*s\.Stepped = stepped; RcDropRecord\([^\n]*s\.Drop = rkDrop; RcDropDue\(s\); RcDropOut\(s, rkDrop\);/.test(r), 'RcDropDue(s); RcDropOut', 'RcDropOut', 'r'],
  ['partial lot: EA\'s writer', r => r.includes('if (why == null && PwOn() && !(rkKept != null || RkOn(id) || rkDrop.Exists(RcIsHull)))'), ' && !(rkKept != null || RkOn(id) || rkDrop.Exists(RcIsHull))', '', 'r'],
  ['to EA only when allowed', r => /if \(!PwToEa\(id, no\)\)\n\s*\{[^]{0,400}?yield break;\n\s*\}\n\s*DiagLine\("pw-own lot=[^\n]*\n\s*\}\n\s*RcLapBegin\(\);/.test(r), 'if (!PwToEa(id, no))', 'if (false)', 'r'],
  ['EA\'s write not in the step that ended our take', r => r.includes('if (pwRan && pw != "written") yield return true;'), 'if (pwRan && pw != "written") yield return true;', '', 'r'],
  ['page set asked again after our take', r => r.includes('(pageSliced || pwRan)) why = RcPageRecheck'), '(pageSliced || pwRan)', '(pageSliced)', 'r'],
  ['our pause asked at the commit', r => /RcLapBegin\(\);\n\s*if \(PwWaitMs\(id\) > 0\)[^\n]*\n\s*\{[^}]{0,200}?yield break;/.test(r), 'if (PwWaitMs(id) > 0)   //', 'if (false)   //', 'r'],
  ['a frozen timeout is no stop', (_, p) => p.includes('if (why == "frozen-timeout" && sPwPlay.Expire(why)) return;'), ' && sPwPlay.Expire(why)', '', 'p'],
  ['a cancel in the step: no writer', (_, p) => p.includes('return sFpoCancelWhy == null && sPwPlay.ToEa(id, no);'), 'sFpoCancelWhy == null && ', '', 'p'],
  ['our pause does not hold the lot', (_, p) => p.includes('PwOn() ? sPwPlay.HoldMs(id) : 0;'), 'sPwPlay.HoldMs(id)', 'sPwPlay.WaitMs(id)', 'p'],
  ['nothing before the row', (_, p) => { const b = body(p, 'public bool Swap('); const row = b.indexOf('if (!PwPackNat.Row(take, lot)) throw'), kid = b.indexOf('PwCheckCore.HasKid(snap,');
    return kid >= 0 && kid < row && b.indexOf('L.Rows(s);') > row && b.indexOf('mOut[lot] = s;') > kid && b.indexOf('mOut[lot] = s;') < row; }, 'if (!PwPackNat.Row(take, lot)) throw new InvalidOperationException("row refused");\n                    L.Rows(s);', 'L.Rows(s);\n                if (!PwPackNat.Row(take, lot)) return false;\n                try\n                {', 'p'],
  ['moved child refuses', (_, p) => /if \(!PwCheckCore\.HasKid\(snap, [^\n]*\n\s*\{\n[^\n]*\n\s*return false;/.test(p), 'id=" + k.Item.ObjectId.Value.ToString("X16"));\n                        return false;', 'id=");', 'p'],
  ['gap armed', (_, p) => p.includes('s.GapTimers = AcStamp(s.Lot, s.Drop); s.GapIds = RcGapIds(s);'), 's.GapIds = RcGapIds(s);', '', 'p'],
  ['timers stamped at the swap', (_, p) => p.includes('s.GapTimers = AcStamp(s.Lot, s.Drop);'), 's.GapTimers = AcStamp(s.Lot, s.Drop); ', '', 'p'],
  ['timers not taken before the detach', (_, p) => !/RcSliceTimers|FpoGlobalRelease|AcCapture/.test(body(p, 'public bool Swap(') || p), 's.GapTimers = AcStamp(', 'RcSliceTimers(s); s.GapTimers = AcStamp(', 'p'],
  ['seal census leaves the drop list alone', (_, p) => p.includes('RcCensus(lot, null);'), 'RcCensus(lot, null);', 'RcCensus(lot, L.Vector);', 'p'],
  ['own drop running: released refs stay out', r => body(r, 'static void CiOutEnd(').includes('if (PwDropping(id)) return;'), 'if (PwDropping(id)) return;', '', 'r'],
  ['own drop running: a page-in waits', r => body(r, 'static bool RcDropPending(').includes('if (PwBlocks(id)) return true;'), 'if (PwBlocks(id)) return true;', '', 'r'],
  ['own drop running: asks the swapped lots', (_, p) => p.includes('Dropping(ulong lot) { return mOut.ContainsKey(lot); }'), 'return mOut.ContainsKey(lot);', 'return false;', 'p'],
  ['a lot that is back in is not booked out', (_, p) => { const b = body(p, 'public bool HalfOut('); return !b.includes('L.Slice') && b.includes('return !LotOut(lot) || RcIsOut(lot);'); }, 'if (!mOut.TryGetValue(lot, out s)) return !LotOut(lot) || RcIsOut(lot);', 'if (!mOut.TryGetValue(lot, out s)) s = L.Slice;', 'p'],
  ['row in, record threw: booked out', (_, p) => /sRcDamaged = true; L\.Slice = null;\n[^}]*RcDropThrew\(s, x\); \}/.test(body(p, 'public bool Swap(')), 'RcDropThrew(s, x);', '', 'p'],
  ['swap failed with the row in: not undone', (_, p) => /catch \(Exception x\)\n\s*\{\n\s*if \(!LotOut\(lot\)\) \{ mOut\.Remove\(lot\); return false; \}/.test(body(p, 'public bool Swap(')), 'if (!LotOut(lot)) { mOut.Remove(lot); return false; }', 'mOut.Remove(lot); return false;', 'p'],
  ['booking has a vector', (_, p) => body(p, 'public bool Swap(').includes('if (s.Vector == null) s.Vector = s.All;'), 'if (s.Vector == null) s.Vector = s.All;', '', 'p'],
  ['cancelled detach: no half out', (_, p) => /if \(RcSliceDetach\(L\.Slice\)\) return 1;\n\s*mOut\.Remove\(lot\);/.test(p), 'mOut.Remove(lot);   // cancelled', '// cancelled', 'p'],
  ['shadow: driver behind the switch only', r => r.split('PwShadowRun(').length === 2 && /\n {16}try \{ if \(PwShadowOn\(\)\) \{ PwShadowRun\(/.test(r), 'if (PwShadowOn())', 'if (true)', 'r'],
  ['shadow: no result for EA\'s path', r => { const i = r.indexOf('if (PwShadowOn())'), b = r.slice(i, r.indexOf('finally', i)); return i > 0 && !/ans\[|\brc\b|yield/.test(b); }, 'through = true; }', 'through = true; ans[0] = "x"; }', 'r'],
  ['shadow: off means off', (_, p) => p.includes('if (!ShortcutOn("cloudedownpageshadow")) return false;') && p.includes('return !ShortcutOn("cloudedownpage");'), 'return !ShortcutOn("cloudedownpage");', 'return true;', 'p'],
  ['counted seal for the shadow port only', (_, p) => p.includes('return PwNat.Seal(take); }, Shadow || kSealCounted);') && p.includes('const bool kSealCounted = false;') && p.split('.Shadow = true').length === 2, 'const bool kSealCounted = false;', 'const bool kSealCounted = true;', 'p'],
  ['a page-in finishes our own drop', r => body(r, 'static bool RcSliceFlush(').includes('if (PwFlush(id)) return true;'), 'if (PwFlush(id)) return true;', '', 'r'],
  ['unbooked: a page-in waits for the entry', (_, p) => p.includes('return Dropping(lot) && !(mUnbooked.ContainsKey(lot) && RcIsOut(lot));'), ' && RcIsOut(lot));', ');', 'p'],
  ['unbooked: the first throw counts', (_, p) => p.includes('catch (Exception) { if (!mUnbooked.ContainsKey(lot)) mUnbooked[lot] = CbNowUs(); throw; }'), 'if (!mUnbooked.ContainsKey(lot)) mUnbooked', 'mUnbooked', 'p'],
  ['unbooked: the wait has a limit', (_, p) => p.includes('mUnbooked.TryGetValue(lot, out t) && CbNowUs() - t >= RecloudCore.kDropStuckUs && Blocks(lot);'), 'CbNowUs() - t >= RecloudCore.kDropStuckUs && ', 'false && ', 'p'],
  ['unbooked past the limit: trips and other lots go on', r => body(r, 'static bool RcDropStuck(').includes('if (PwStuck(id)) return true;'), 'if (PwStuck(id)) return true;', '', 'r'],
  ['a stuck lot is told, also while paused', r => r.includes('if (!sSaveBarrier && !SaveInProgress()) PwStuckTell();'), 'PwStuckTell();   // also', '// also', 'r'],
  ['told again only in another world', (_, p) => /void WorldGone\(\) \{[^\n]*mTold\.Clear\(\);/.test(p), ' mTold.Clear();', '', 'p'],
  ['paged in: nothing left to book', (_, p) => p.includes('public void Whole(ulong lot) { mOut.Remove(lot); mUnbooked.Remove(lot); }') && p.includes('if (sPwPort != null) sPwPort.Whole(lot);'), 'if (sPwPort != null) sPwPort.Whole(lot);', '', 'p'],
  ['take cap under the freeze cap', r => Number(/kTakeMs = (\d+)/.exec(r)?.[1]) * 1000 < Number(/long kCapUs = (\d+)L/.exec(r)?.[1]), 'kTakeMs = 25000', 'kTakeMs = 60000', 'r'],
  ['a cancel from the drive keeps its reason', r => /why = why \?\? late;\n\s*PwLeave\(id, why\);[^\n]*\n\s*FpoFClear\(\);/.test(r), 'PwLeave(id, why);   // before', '// before', 'r'],
  ['record threw: refused', (_, p) => p.includes('return "drop-record-threw";'), 'return "drop-record-threw";', 'return null;', 'p'],
  ...([['same-ids census', 'if (!FrozenPageOutCore.SameIds(vector, now)) { MgMovedNote(id);', 'if (false) { MgMovedNote(id);'],
    ['page recheck', 'return RcPageRecheck(pageVec, all, page) ?? ', 'return '], ['pet settle', ' ?? RcPetSettle(id, lot);\n', ';\n'],
    ['commit tests before the release', 'RcOwnRecheck(id, lot, vector, pageVec, page, kinds) ?? ', ''], ['alarm refusal', 'AcRefusal(lot) ?? RtStay(id, RtNpcHold(lot)) ?? CiOutGate(lot, ci); };', 'RtStay(id, RtNpcHold(lot)) ?? CiOutGate(lot, ci); };'],
    ['a Sim that set off during the take', 'RtStay(id, RtNpcHold(lot)) ?? CiOutGate(lot, ci); };', 'CiOutGate(lot, ci); };']] as const).map(([n, a, b]): Pin =>
    [`own path: ${n}`, r => { const c = body(r, 'static string RcOwnRecheck('); return r.includes('pl.Release = delegate { return RcIdsStale(id, ci, 0) ?? RcOwnRecheck(id, lot, vector, pageVec, page, kinds) ?? RhRecloudGate(lot) ?? AcRefusal(lot) ?? RtStay(id, RtNpcHold(lot)) ?? CiOutGate(lot, ci); };')
      && c.includes('if (!FrozenPageOutCore.SameIds(vector, now)) { MgMovedNote(id); return ') && c.includes('return RcPageRecheck(pageVec, all, page) ?? RcPetSettle(id, lot);'); }, a, b, 'r']),
];
const wires: [string, boolean][] = [
  ['a proven type is listed and EA\'s', G.includes('return mKeep.Proven(t) && mEa.From(t);') && G.includes('new PwEaTypes("Sims3StoreObjects", typeof(object).Assembly, typeof(Stack<object>).Assembly,')],
  ['the type list is the running edition\'s', G.includes('new PwKeep(e == 1 ? PwKeepList.Steam167 : e == 2 ? PwKeepList.Ea169 : null)')],
  ...pins.map(([n, ok]): [string, boolean] => [n, ok(R, G)]),
  ['shadow ships 0', /bool kCloudedOwnPageShadow = false;/.test(read('Instantiator.cs'))],
  ['ships 0', /bool kCloudedOwnPage = false;/.test(read('Instantiator.cs')) && readFileSync(join(ROOT, 'tools/setup/build-fixes.ts'), 'utf8').includes('<kCloudedOwnPage value="False" />')],
  ['clear closes the take', F.includes('static void FpoFClear() { PwLeave(')], ['cancel names its reason', F.includes('PwLeave(id, w); FpoFClear();')],
  ['world load', F.includes('static void FpoReset() { PwWorldLoad();')],
  ['save pays what is owed', /static partial void PwSavePass\(bool travel, ref int broken\)\s*\{\s*if \(sPwPlay == null\) return;\s*PwLeave\(0, travel \? "travel" : "save"\);\s*broken = sPwPlay\.Run\.Owed \+ sPwPlay\.Run\.HalfOwed;/.test(G)],
  ['urn refs counted', G.includes('public long IdsLost() { return sCiDangling + sCiUrnDangling; }')],
  ['lost refs read', G.includes('static partial void PwSaveLost(ref int lost) { if (sPwPlay != null) lost = sPwPlay.TakeLost(); }')],
  ['lost refs read only by the warning', B.split('PwSaveLost(ref lost);').length === 2 && /static void PwSaveWarn[^]{0,200}PwSaveLost\(ref lost\);/.test(B)],
  ['warns once, never stops', /if \(broken > 0 \|\| lost > 0\) SgNotice\([^\n]*SbCopyText\(SbCopyOld\(travel\)\)\);/.test(B) && /static void PwSaveWarn/.test(B) && /catch \(Exception x\) \{ ShortcutLog\("save-barrier: page writer owed threw/.test(B)],
  ['switch 0 makes no adapter', R.split('PwBegin(').length === 2 && /why == null && PwOn\(\)[^\n]*\)\n\s*\{(?:(?!\n {16}\})[^])*?PwBegin\(/.test(R) && /static long PwWaitMs\(ulong id\) \{ return sPwPlay != null && /.test(G)],
  ['switch 0: nothing to do without an adapter', [/static bool PwBroken\(ulong lot\) \{ return sPwPlay != null && /, /static void PwWhole\(ulong lot\) \{ if \(sPwPlay != null\) [^\n]*if \(sPwPort != null\)/,
    /static void PwTick\(\)\s*\{\s*if \(sPwPlay == null\) return;/, /static void PwLeave\(ulong id, string why\)\s*\{\s*if \(sPwPlay == null\) return;/,
    /static void PwWorldLoad\(\) \{ if \(sPwPlay != null\)[^\n]*if \(sPwPort != null\)/].every(r => r.test(G)) && G.split('new PwPlay(').length === 2 && /static string PwBegin[^]{0,120}new PwPlay\(/.test(G)],
  ['RcOut refuses a broken lot whatever the switch says', /\n {12}if \(PwBroken\(id\)\) return "recloud: REFUSED half out/.test(F)],
  ['RcOut refuses only through the pause', F.includes('if (PwWaitMs(id) > 0) return "recloud: REFUSED own page pause')],
  ['page-in closes the take', /static void RcBeforePageIn\(ulong id\)\n\s*\{(?:(?!\n        \})[^])*?\bPwPageIn\(\);/.test(R) && /static void PwPageIn\(\)[^\n]*sPwPlay\.PageIn\(\)/.test(G)],
  ['records closed with the world', /void WorldGone\(\) \{[^\n]*mRec\.Close\(\)/.test(G)],
  ['native calls trapped', ['Open(lot)', 'Start(ids)', 'Seal(take)'].every(c => G.includes(`Rec().Trapped(delegate { return PwNat.${c}; },`))],
  ['names compared with the seed', G.includes('w.Named = mRecGame.NamedStatics;') && G.includes('return mRec.Stale(kSealBudgetUs);')],
  ['named baseline ends with the world', /void WorldGone\(\) \{[^\n]*mWorld\.Named = null;/.test(G)],
  ['half wired refuses', /return L\.Record == null \|\| L\.Rows == null \? "no-drop-record" : null;/.test(G) && G.includes('w.States = delegate { return PwCheckCore.TaskStatesOf(w, ids); };')],
  ['old native refuses the writer', G.includes('if (CloudedIc.Version() < PwNat.kIc) return PwNat.kOld;') && read('CloudedPwNat.cs').includes('kIc = 25;') && !/Version\(\) >= 24/.test(read('CloudedBorn.cs'))],
  ['refused slice names the step', G.includes('}) ? rc : -100;')],
];
let bad = 0;
for (const [n, ok] of wires) if (!ok) { bad++; console.log(`FAIL wiring: ${n}`); }
const base = run(src, '');
if (!stuckLot(SRC, out, process.argv.includes('--mutate'))) bad++;
if (base !== 'pass') { bad++; console.log(`FAIL adapter: ${base}`); }

if (process.argv.includes('--mutate') && !bad) {
  let pinned = 0;
  for (const [n, ok, a, b, f] of pins) {
    const t = f === 'r' ? R : G;
    if (t.includes(a) && !ok(f === 'r' ? t.replace(a, () => b) : R, f === 'p' ? t.replace(a, () => b) : G)) pinned++; else { bad++; console.log(`FAIL wiring mutant ${n}`); }
  }
  console.log(`wiring mutants: ${pinned} of ${pins.length} killed`);
  const muts: [string, string, string][] = [
    ['EA after a stop', ' && Run.LastEnd == PwEnd.Retry;', ';'],
    ['EA never', 'return begun == "pause" || ', 'return false && '],
    ['EA on any answer', 'return begun == "pause" || ', 'return begun != null || '],
    ['released lot forgotten', 'if (A.Released && end != PwEnd.Kept) mAfter.Add(mLot);', ''],
    ['released lot kept for good', 'mAfter.Remove(mLot);', ''],
    ['released lot not held', 'Broken(lot) || mAfter.Contains(lot) ? WaitMs', 'Broken(lot) ? WaitMs'],
    ['children not held', '!PwCheckCore.Hold(mWorld, mSnap, mAt, n)', 'false'],
    ['rings not read in a slice', 'PwCheckCore.Drain(mWorld, mSnap);   // every slice', '// every slice'],
    ['rings not read while packing', '{ PwCheckCore.Drain(mWorld, mSnap); return PwEvent.More; }', 'return PwEvent.More;'],
    ['unknown or differs passes', 'return v.Answer == PwResult.Same ? PwEvent.Done', 'return v.Answer != PwResult.TaskHit ? PwEvent.Done'],
    ['scripts allowed', 'ScriptAllowed(PwScript s) { return false; }', 'ScriptAllowed(PwScript s) { return true; }'],
    ['unknown scripts pass', 'No(PwEvent.TaskCtx, "script-unknown"); return true;', 'return false;'],
    ['refusal said each time', 'mSaid[key] = true;', ''],
    ['no script gate at the seal', 'if (ScriptHit(lot, mIds, 0, mIds.Length, null)) return PwEvent.TaskCtx;\n                    if (', 'if ('],
    ['unknown doors pass', 'if (d < 0)', 'if (d < -9)'],
    ['door ids not checked', 'door != 0 && (', 'false && ('],
    ['second door id not checked', 'doors != null && at < 24;', 'doors != null && at < 16;'],
    ['door outside the page passes', 'Array.IndexOf(ids, door) < 0 || ', ''],
    ['any page object is a door', ' || !P.IsDoor(door)', ''],
    ['empty doors stored', 'if (d == 0) doors = null;', ''],
    ['door identity not asked at the open', 'if (!DoorsAsEa(lot, doors))', 'if (false)'],
    ['door identity not asked after the release', 'if (!DoorsAsEa(lot, mDoors))', 'if (false)'],
    ['second door not compared with EA', 'for (int at = 8; at < 24; at += 8) if (P.EaDoor', 'for (int at = 8; at < 16; at += 8) if (P.EaDoor'],
    ['first door not compared with EA', 'for (int at = 8; at < 24; at += 8) if (P.EaDoor', 'for (int at = 16; at < 24; at += 8) if (P.EaDoor'],
    ['no record passes unasked', 'bool DoorsAsEa(ulong lot, byte[] doors)\n        {\n', 'bool DoorsAsEa(ulong lot, byte[] doors)\n        {\n            if (doors == null) return true;\n'],
    ['no stamp', '!PwCheckCore.Stamp(mWorld, mSnap, first, n)', 'false'],
    ['second write keeps the old stamp', 'if (n == 1) {', 'if (n == -1) {'],
    ['records after the seal not counted', '+ P.RecCount() - mSealed', ''],
    ['no final check', 'return Final(lot, false);   // last', 'return PwEvent.Done;   // last'],
    ['gate ignored', 'string no = P.Gates(lot);', 'P.Gates(lot); string no = null;'],
    ['changed forgotten', 'mChanged = rc == 0;', 'mChanged = false;'],
    ['throwing detach asked again', 'mChanged = true;                        //', '//'],
    ['full check after the release', 'Final(lot, true);', 'Final(lot, false);'],
    ['no check after the release', 'Final(lot, true);', 'PwEvent.Done;'],
    ['drop without detach', 'if (!mDetached) return No(PwEvent.Fail, "drop-before-detach");', ''],
    ['dirty ignored', 'P.Dirty(lot) ? PwEvent.EditTown : PwEvent.More', 'PwEvent.More'],
    ['no pause', 'mHold[mLot] = h;', ''],
    ['page-in does nothing', 'Abort(0, PwEvent.PageIn, "page-in");', ';'],
    ['page-in forces a drop', ' && Run.Phase != PwPhase.Drop) Abort', ') Abort'],
    ['page-in forces a detach', ' && Run.Phase != PwPhase.Detach', ''],
    ['flush does not finish', 'Abort(lot, PwEvent.PageIn, "page-in");\n            return true;', 'return true;'],
    ['flush takes any lot', 'mLot == 0 || lot != mLot || ', 'mLot == 0 || '],
    ['flush before the swap', ' || Run.Phase != PwPhase.Detach && Run.Phase != PwPhase.Drop) return false;', ') return false;'],
    ['page-in without a take', 'if (mLot != 0 && Run.Phase', 'if (Run.Phase'],
    ['EA writer not asked', 'if (rc != 0) return No(PwEvent.Refused, rc < 0', 'if (false) return No(PwEvent.Refused, rc < 0'],
    ['unknown EA writer passes', 'if (rc != 0) return No(PwEvent.Refused', 'if (rc > 0) return No(PwEvent.Refused'],
    ['closed after a good seal', 'rc = P.NatSeal(mTake);', 'rc = P.NatSeal(mTake); P.NatClose();'],
    ['closed when posted', 'if (Posted) return true;', 'if (Posted) { P.FreeBuffers(); return true; }'],
    ['shadow waits in the step', 'if (Shadow) return PwEvent.Done;', ''],
    ['shadow job cancelled unanswered', 'if (!(Shadow && Posted)) P.PackCancel(take);', 'P.PackCancel(take);'],
    ['shadow writer closed unanswered', 'if (!(Shadow && Posted)) P.NatClose();', 'P.NatClose();'],
    ['shadow throw reaches EA', 'Quiet(delegate { P.Log(Line(lot, "threw-"', 'throw; Quiet(delegate { P.Log(Line(lot, "threw-"'],
    ['shadow swallows a reset', 'if (x.GetType().Name == "ResetException") throw;', ''],
    ['timeout without the take\'s own cap', 'if (mLot == 0 || !Run.Expire()) return false;', 'if (mLot == 0) return false; Run.Abort(mLot, PwEvent.Arrive);'],
    ['an open take holds nothing', 'Open || Run.Unclosed ? Math.Max(1, WaitMs(lot))', 'Open || Run.Unclosed ? 0'],
    ['shadow without a time bound', 'else if (P.NowUs() - mT0 > BoundUs)', 'else if (false)'],
    ['partial lot taken by the shadow', 'if (partial || mTake != 0)', 'if (mTake != 0)'],
    ['records sealed on every seal step', 'if (mSealed < 0)        //', 'if (true)        //'],
    ['more seal steps read as done', 'return rc == 0 ? PwEvent.Done : rc == 1 ? PwEvent.More : No(PwEvent.Fail, "native-seal', 'return rc >= 0 ? PwEvent.Done : No(PwEvent.Fail, "native-seal'],
    ['more read as done', 'return rc == 0 ? PwEvent.Done : rc == 1 ? PwEvent.More : No(PwEvent.Fail, "native-slice', 'return rc >= 0 ? PwEvent.Done : No(PwEvent.Fail, "native-slice'],
    ['start not checked', 'if (rc != 0) return No(PwEvent.Fail, "native-start', 'if (rc > 0) return No(PwEvent.Fail, "native-start'],
    ['bytes lost', 'Bytes = bytes;', ''],
    ['page-in losses not counted', ' + (int)Math.Max(0, d - mDangleSeen)', ''],
    ['take losses said again', 'mLostSeen = Run.LostRefs; mDangleSeen = d;', 'mDangleSeen = d;'],
    ['old count kept over a load', 'mHold.Clear(); mAfter.Clear(); mDangleSeen = 0; }', 'mHold.Clear(); }'],
    ['losses from before counted', 'mDangleSeen = p.IdsLost(); }', '}'],
    ['hold not called', 'if (!PwCheckCore.Hold(mWorld, mSnap, mAt, n))', 'if (false)'],
    ['hold answer ignored', 'if (!PwCheckCore.Hold(mWorld, mSnap, mAt, n))', 'if (!PwCheckCore.Hold(mWorld, mSnap, mAt, n) && false)'],
    ['compare skipped', 'if (!mNamed)\n', 'if (!mNamed && (mNamed = true) && false)\n'],
    ['check without the compare', 'if (!mNamed) return No(PwEvent.Differs, "check statics-not-compared");', 'if (false) return PwEvent.Differs;'],
    ['more of the rehash read as sealed', 'if (no == "more") { mSealing = true; return PwEvent.More; }', 'if (no == "more") no = null;'],
    ['more of the compare read as same', 'if (no == "more") return PwEvent.More;', 'if (no == "more") no = "same";'],
    ['only the last part of the compare counted', 'mSnap.UsNamed += ', 'mSnap.UsNamed = '],
    ['records of the seal unchecked', 'else if (no == null) no = Untyped();', ''],
    ['doors not read again', 'return No(PwEvent.Differs, "doors-changed");', '{ }'],
    ['kept type answers not asked again', 'P.ProvenPass();\n', '\n'],
    ['type rule gone', 'if (!P.Proven(o.GetType())) return', 'if (false) return'],
    ['shadow gated by type', 'if (!mSealing && !Shadow && (no = Untyped()) != null)', 'if ((no = Untyped()) != null)'],
    ['no take gated by type', 'if (!mSealing && !Shadow && (no = Untyped()) != null)', 'if (false)'],
    ['shadow flag kept', 'A.Shadow = shadow;', 'A.Shadow |= shadow;'],
    ['compare kept for the next take', 'mChanged = mSealing = mNamed = mHanded = false;', 'mChanged = mSealing = mHanded = false;'],
    ['unknown names pass', 'if (no != "same")', 'if (no == "changed")'],
    ['changed names pass', 'if (no != "same")', 'if (no == "unknown" || no == null)'],
    ['compare time not in the first check', 'mSnap.UsNamed += P.NowUs() - t;', ''],
    ['longest step lost', 'if (now - t > mLongest) { mLongest = now - t; mLongestAt = A.At; }', ''],
    ['name of the longest step lost', 'mLongestAt = A.At;', ''],
    ['part of the seal not named', 'At = "Seal-statics";', ''],
    ['open in one call', 'Shadow ? long.MaxValue : t + kOpenSliceUs', 'long.MaxValue'],
    ['open takes over a stopped take', 'mTake = take; mOpening = false;', 'mTake = take;'],
    ['early script forgotten', 'if (ScriptHit(lot, ids, mAt, n, mScan)) mScriptHit = true;', 'mScriptHit = ScriptHit(lot, ids, mAt, n, mScan);'],
    ['changed objects not rechecked', 'if (!SameIds(P.PageIds(lot), ids) || !SameIds(mWorld.LotIds(), mSnap.LotIds))', 'if (false)'],
    ['changed page list not rechecked', '!SameIds(P.PageIds(lot), ids) || ', ''],
    ['new context not rechecked', 'if (mWorld.TaskContexts(ids) != 0)', 'if (false)'],
    ['detach line lost', 'SliceLog("detach", lot, 1, us, us);', ''],
  ];
  let killed = 0;
  for (const [n, a, b] of muts) {
    const r = src.split(a).length === 2 ? run(src.replace(a, () => b), '-mut') : 'anchor not found once';
    if (r === 'killed') killed++; else { bad++; console.log(`FAIL mutant ${n}: ${r === 'pass' ? 'survived' : `not proven, ${r}`}`); }
  }
  // the take itself closes the native writer when it seals: the adapter's test must see the lost page
  // and it gives a frame away between the two final checks
  const take = read('CloudedPwTake.cs'), ta = 'if (e == PwEvent.Done) s.Held |= PwState.Job;', tf = join(out, 'take-mut.cs');
  writeFileSync(tf, take.replace(ta, () => 'if (e == PwEvent.Done) { s.Held |= PwState.Job; s.Held &= ~PwState.Native; }'));
  const tr = take.split(ta).length === 2 ? run(src, '-mut', tf) : 'anchor not found once';
  const oa = 'return p == PwPhase.Release || ', of = join(out, 'take-mut2.cs');
  writeFileSync(of, take.replace(oa, () => 'return '));
  const or = take.split(oa).length === 2 ? run(src, '-mut', of) : 'anchor not found once';
  if (or === 'killed') killed++; else { bad++; console.log(`FAIL mutant yields after the check: ${or}`); }
  if (tr === 'killed') killed++; else { bad++; console.log(`FAIL mutant take closes at the seal: ${tr}`); }
  const keep = read('CloudedPwKeep.cs'), kf = join(out, 'keep-mut.cs'), keeps = [
    ['unknown type passes', 'mNames.ContainsKey(Name(t))', 'true'],
    ['cut list still counts', ' || n != l.Length - 1', ''],
    ['other head counts', 'head[0] != "pagewriter-keep" || ', ''],
    ['generic arguments lost', 'b.Append(i == 0 ? "" : ",").Append(Name(a[i]));', ';'],
    ['array spelled as .NET', 'if (t.IsArray) return "[]<"', 'if (false) return "[]<"'],
    ['any assembly passes', 'if (Array.IndexOf(mKnown, t.Assembly) < 0 && !Only(t.Assembly)) return false;', ''],
    ['array element not checked', 'return From(t.GetElementType());', 'return true;'],
    ['generic argument not checked', 'if (!From(a)) return false;', '{ }'],
    ['a prefix of the name passes', 'if (a.GetName().Name != mName) return false;', 'if (a.GetName().Name.StartsWith(mName)) return true;'],
    ['the first of two passes', 'if (one != null) return false;', 'if (one != null) break;'],
    ['the last of two passes', 'if (one != null) return false;', ''],
    ['not compared', 'return one == a;', 'return false;'],
    ['a kept yes outlives a second assembly', 'mLoaded = n; mTypes.Clear();', 'mLoaded = n;'],
    ['loaded assemblies not counted', 'if (b.GetName().Name == mName) n++;', ';'],
  ];
  for (const [n, a, b] of keeps) {
    writeFileSync(kf, keep.replace(a, () => b));
    const r = keep.split(a).length === 2 ? run(src, '-mut', undefined, kf) : 'anchor not found once';
    if (r === 'killed') killed++; else { bad++; console.log(`FAIL mutant ${n}: ${r}`); }
  }
  console.log(`mutants: ${killed} of ${muts.length + 2 + keeps.length} killed`);
}
process.exit(bad ? 1 : 0);

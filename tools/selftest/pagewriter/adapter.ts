// Offline test of the page writer's adapter. node tools/selftest/pagewriter/adapter.ts [--mutate]
import { readFileSync, writeFileSync, mkdirSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { execFileSync, CSC } from '../csc-shim.ts';

const ROOT = join(import.meta.dirname, '..', '..', '..'), SRC = join(ROOT, 'mods', 'ts3fixes', 'src'), out = join(ROOT, 'build', 'pw-adapter');
mkdirSync(out, { recursive: true });
const src = readFileSync(join(SRC, 'CloudedPwAdapterCore.cs'), 'utf8').replace(/\r\n/g, '\n');
const read = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');

function run(text: string, tag: string, take = join(SRC, 'CloudedPwTake.cs')): string {   // 'pass', 'killed', else why nothing is proven
  const c = join(out, `core${tag}.cs`), exe = join(out, `test${tag}.exe`);
  rmSync(exe, { force: true });
  writeFileSync(c, text);
  try {
    execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', '/nowarn:649,169,414', '/define:TS3_PAGEWRITER', `/out:${exe}`, join(import.meta.dirname, 'PwAdapterTest.cs'), c,
      take, join(SRC, 'CloudedPwCheckCore.cs')], { stdio: 'pipe', timeout: 180_000 });
  } catch (e: any) { return `compile: ${String(e.stdout ?? e.message).split('\n').filter(l => /error/.test(l)).slice(0, 6).join('\n')}`; }
  try { const o = String(execFileSync(exe, [], { stdio: 'pipe', timeout: 30_000 })); if (!tag) console.log(o.trim()); return 'pass'; }
  catch (e: any) { const o = String(e.stdout ?? ''); if (!tag) console.log(o); return e.status === 1 && /^FAIL /m.test(o) ? 'killed' : `run: status ${e.status}`; }
}

// wiring: the switch ships 0, every end of the frozen steps closes the take, no way on to EA's writer behind the switch
const R = read('CloudedRecloud.cs'), F = read('CloudedFrozenPageOut.cs'), P = read('CloudedPwAdapter.cs');
// the drop record: game code, so its order is pinned in the text; every wire has a mutant below that must break it
const body = (t: string, head: string) => { const i = t.indexOf(head); return i < 0 ? '' : t.slice(i, t.indexOf('\n        }\n', i)); };
type Pin = [string, (r: string, p: string) => boolean, string, string, 'r' | 'p'];
const pins: Pin[] = [
  ['every field filled', r => { const b = body(r, 'static RcSlice RcDropFacts(') + body(r, 'static void RcDropRecord(');
    return ['Id', 'Lot', 'All', 'Kept', 'Before', 'Pose', 'Refs', 'KeptLayout', 'NativeOnly', 'Ensure', 'OrphanFx', 'FxSlots', 'Same', 'Census', 'State', 'Fp', 'T0', 'RkKept', 'RhKept', 'RhIds', 'Vector', 'Seeded'].every(f => new RegExp(`sl\\.${f} = `).test(b)); }, 'sl.State = RsStateOut(vector);', '', 'r'],
  ['both paths one record', r => r.split('RcDropFacts(id, lot, vector, kept, before, pose, fieldRefs)').length === 3 && r.includes('RcDropRecord(sl, rkDrop, rkKept, rkKinds, seeded);'), 'pl.Record = delegate { return RcDropFacts', 'pl.Record = delegate { return Other', 'r'],
  ['facts have no side effect', r => !/sSgDue|CbEnsureStore|RcHullsOut|CdForget|FpRcHold|sRsf|CiResAdd/.test(body(r, 'static RcSlice RcDropFacts(')), 'return sl;\n        }', 'CiResAdd(id, vector);\n            return sl;\n        }', 'r'],
  ['own path: all of the row', r => /pl\.Rows = [^\n]*s\.Stepped = stepped; RcDropRecord\([^\n]*s\.Drop = rkDrop; RcDropDue\(s\); RcDropOut\(s, rkDrop\);/.test(r), 'RcDropDue(s); RcDropOut', 'RcDropOut', 'r'],
  ['partial lot refused', r => r.includes('bool part = rkKept != null || RkOn(id) || rkDrop.Exists(RcIsHull);') && r.includes('pl.Gates = delegate { if (part) return "partial-lot";'), 'if (part) return', 'if (false) return', 'r'],
  ['nothing before the row', (_, p) => { const b = body(p, 'public bool Swap('); const row = b.indexOf('if (!PwPackNat.Row(take, lot)) return false;'), kid = b.indexOf('PwCheckCore.HasKid(snap,');
    return kid >= 0 && kid < row && b.indexOf('L.Rows(s);') > row && b.indexOf('mOut[lot] = s;') > row; }, 'if (!PwPackNat.Row(take, lot)) return false;\n                try\n                {\n                    L.Rows(s);', 'L.Rows(s);\n                if (!PwPackNat.Row(take, lot)) return false;\n                try\n                {', 'p'],
  ['moved child refuses', (_, p) => /if \(!PwCheckCore\.HasKid\(snap, [^\n]*\n\s*\{\n[^\n]*\n\s*return false;/.test(p), 'id=" + k.Item.ObjectId.Value.ToString("X16"));\n                        return false;', 'id=");', 'p'],
  ['gap armed', (_, p) => p.includes('RcSliceTimers(s); s.GapKept = RcLayout(s.Kept); s.GapIds = RcGapIds(s);'), 's.GapIds = RcGapIds(s);', '', 'p'],
  ['Global hold off for the alarm capture', (_, p) => p.includes('FpoGlobalRelease(s.Id, true); RcSliceTimers(s);'), 'FpoGlobalRelease(s.Id, true); ', '', 'p'],
  ['row in, record threw: booked out', (_, p) => /sRcDamaged = true; L\.Slice = null; mOut\.Remove\(lot\);[^}]*RcDropThrew\(s, x\);/.test(p), 'RcDropThrew(s, x);', '', 'p'],
  ['cancelled detach: no half out', (_, p) => /if \(RcSliceDetach\(L\.Slice\)\) return 1;\n\s*mOut\.Remove\(lot\);/.test(p), 'mOut.Remove(lot);   // cancelled', '// cancelled', 'p'],
  ['record threw: refused', (_, p) => p.includes('return "drop-record-threw";'), 'return "drop-record-threw";', 'return null;', 'p'],
];
const wires: [string, boolean][] = [
  ...pins.map(([n, ok]): [string, boolean] => [n, ok(R, P)]),
  ['ships 0', /bool kCloudedOwnPage = false;/.test(read('Instantiator.cs')) && readFileSync(join(ROOT, 'tools/setup/build-fixes.ts'), 'utf8').includes('<kCloudedOwnPage value="False" />')],
  ['clear closes the take', F.includes('static void FpoFClear() { PwLeave(')], ['cancel names its reason', F.includes('PwLeave(id, w); FpoFClear();')],
  ['world load', F.includes('static void FpoReset() { PwWorldLoad();')],
  ['page-in closes the take', /static void RcBeforePageIn\(ulong id\)\n\s*\{(?:(?!\n        \})[^])*?\bPwPageIn\(\);/.test(R) && /static void PwPageIn\(\)[^\n]*sPwPlay\.PageIn\(\)/.test(P)],
  ['records closed with the world', /void WorldGone\(\) \{[^\n]*mRec\.Close\(\)/.test(P)],
  ['native calls trapped', ['Open(lot)', 'Start(ids)', 'Seal()'].every(c => P.includes(`Rec().Trapped(delegate { return PwNat.${c}; },`))],
  ['names compared with the seed', P.includes('w.Named = mRecGame.NamedStatics;') && P.includes('return mRec.Stale();')],
  ['named baseline ends with the world', /void WorldGone\(\) \{[^\n]*mWorld\.Named = null;/.test(P)],
  ['half wired refuses', /if \(kStates == null\) return "task-states-missing";\n\s*return L\.Record == null \|\| L\.Rows == null \? "no-drop-record" : null;/.test(P) && P.includes('w.States = kStates;')],
  ['refused slice names the step', P.includes('}) ? rc : -100;')],
  ['no fallback to EA', /while \(PwStep\(\)\) yield return true;[^]{0,500}?yield break;\n/.test(R)],
];
let bad = 0;
for (const [n, ok] of wires) if (!ok) { bad++; console.log(`FAIL wiring: ${n}`); }
const base = run(src, '');
if (base !== 'pass') { bad++; console.log(`FAIL adapter: ${base}`); }

if (process.argv.includes('--mutate') && !bad) {
  let pinned = 0;
  for (const [n, ok, a, b, f] of pins) {
    const t = f === 'r' ? R : P;
    if (t.includes(a) && !ok(f === 'r' ? t.replace(a, () => b) : R, f === 'p' ? t.replace(a, () => b) : P)) pinned++; else { bad++; console.log(`FAIL wiring mutant ${n}`); }
  }
  console.log(`wiring mutants: ${pinned} of ${pins.length} killed`);
  const muts: [string, string, string][] = [
    ['scripts allowed', 'ScriptAllowed(PwScript s) { return false; }', 'ScriptAllowed(PwScript s) { return true; }'],
    ['unknown scripts pass', 'No(PwEvent.TaskCtx, "script-unknown"); return true;', 'return false;'],
    ['refusal said each time', 'mSaid[key] = true;', ''],
    ['no script gate at the seal', 'if (ScriptHit(lot)) return PwEvent.TaskCtx;\n                    if (', 'if ('],
    ['unknown doors pass', 'if (d < 0)', 'if (d < -9)'],
    ['empty doors stored', 'd == 0 ? null : doors', 'doors'],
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
    ['page-in forces a drop', ' && Run.Phase != PwPhase.Drop', ''],
    ['page-in forces a detach', ' && Run.Phase != PwPhase.Detach', ''],
    ['page-in without a take', 'if (mLot != 0 && Run.Phase', 'if (Run.Phase'],
    ['EA writer not asked', 'if (rc != 0) return No(PwEvent.Refused, rc < 0', 'if (false) return No(PwEvent.Refused, rc < 0'],
    ['unknown EA writer passes', 'if (rc != 0) return No(PwEvent.Refused', 'if (rc > 0) return No(PwEvent.Refused'],
    ['closed after a good seal', 'rc = P.NatSeal();', 'rc = P.NatSeal(); P.NatClose();'],
    ['closed when posted', 'if (P.PackPost(take, mLot, mDoors)) return true;', 'if (P.PackPost(take, mLot, mDoors)) { P.FreeBuffers(); return true; }'],
    ['records sealed on every seal step', 'if (mSealed < 0)        //', 'if (true)        //'],
    ['more seal steps read as done', 'return rc == 0 ? PwEvent.Done : rc == 1 ? PwEvent.More : No(PwEvent.Fail, "native-seal', 'return rc >= 0 ? PwEvent.Done : No(PwEvent.Fail, "native-seal'],
    ['more read as done', 'return rc == 0 ? PwEvent.Done : rc == 1 ? PwEvent.More : No(PwEvent.Fail, "native-slice', 'return rc >= 0 ? PwEvent.Done : No(PwEvent.Fail, "native-slice'],
    ['start not checked', 'if (rc != 0) return No(PwEvent.Fail, "native-start', 'if (rc > 0) return No(PwEvent.Fail, "native-start'],
    ['bytes lost', 'Bytes = bytes;', ''],
    ['hold not called', 'if (!PwCheckCore.Hold(mWorld, mSnap, 0, ids.Length))', 'if (false)'],
    ['hold answer ignored', 'if (!PwCheckCore.Hold(mWorld, mSnap, 0, ids.Length))', 'if (!PwCheckCore.Hold(mWorld, mSnap, 0, ids.Length) && false)'],
    ['compare skipped', 'if (!mNamed)\n', 'if (!mNamed && (mNamed = true) && false)\n'],
    ['check without the compare', 'if (!mNamed) return No(PwEvent.Differs, "check statics-not-compared");', ''],
    ['compare kept for the next take', 'mChanged = mNamed = false;', 'mChanged = false;'],
    ['unknown names pass', 'if (no != "same")', 'if (no == "changed")'],
    ['changed names pass', 'if (no != "same")', 'if (no == "unknown" || no == null)'],
    ['compare time not in the first check', 'mSnap.UsNamed = P.NowUs() - t;', ''],
    ['longest step lost', 'if (now - t > mLongest) mLongest = now - t;', ''],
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
  console.log(`mutants: ${killed} of ${muts.length + 2} killed`);
}
process.exit(bad ? 1 : 0);

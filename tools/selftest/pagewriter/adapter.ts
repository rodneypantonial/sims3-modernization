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
const R = read('CloudedRecloud.cs'), F = read('CloudedFrozenPageOut.cs'), G = read('CloudedPwAdapter.cs'), B = read('CloudedSaveBarrier.cs');
const wires: [string, boolean][] = [
  ['ships 0', /bool kCloudedOwnPage = false;/.test(read('Instantiator.cs')) && readFileSync(join(ROOT, 'tools/setup/build-fixes.ts'), 'utf8').includes('<kCloudedOwnPage value="False" />')],
  ['clear closes the take', F.includes('static void FpoFClear() { PwLeave(')], ['cancel names its reason', F.includes('PwLeave(id, w); FpoFClear();')],
  ['world load', F.includes('static void FpoReset() { PwWorldLoad();')],
  ['save pays what is owed', /static partial void PwSavePass\(bool travel, ref int broken\)\s*\{\s*if \(sPwPlay == null\) return;\s*PwLeave\(0, travel \? "travel" : "save"\);\s*broken = sPwPlay\.Run\.Owed \+ sPwPlay\.Run\.HalfOwed;/.test(G)],
  ['urn refs counted', G.includes('public long IdsLost() { return sCiDangling + sCiUrnDangling; }')],
  ['lost refs read', G.includes('static partial void PwSaveLost(ref int lost) { if (sPwPlay != null) lost = sPwPlay.TakeLost(); }')],
  ['lost refs read only by the warning', B.split('PwSaveLost(ref lost);').length === 2 && /static void PwSaveWarn[^]{0,200}PwSaveLost\(ref lost\);/.test(B)],
  ['warns once, never stops', /if \(broken > 0 \|\| lost > 0\) SgNotice\([^\n]*SbCopyText\(SbCopyOld\(travel\)\)\);/.test(B) && /static void PwSaveWarn/.test(B) && /catch \(Exception x\) \{ ShortcutLog\("save-barrier: page writer owed threw/.test(B)],
  ['switch 0 makes no adapter', R.split('PwBegin(').length === 2 && /why == null && PwOn\(\)[^]{0,900}PwBegin\(/.test(R) && /static long PwWaitMs\(ulong id\) \{ return sPwPlay != null && /.test(G)],
  ['switch 0: nothing to do without an adapter', [/static bool PwBroken\(ulong lot\) \{ return sPwPlay != null && /, /static void PwWhole\(ulong lot\) \{ if \(sPwPlay != null\)/,
    /static void PwTick\(\)\s*\{\s*if \(sPwPlay == null\) return;/, /static void PwLeave\(ulong id, string why\)\s*\{\s*if \(sPwPlay == null\) return;/,
    /static void PwWorldLoad\(\) \{ if \(sPwPlay != null\)[^\n]*if \(sPwPort != null\)/].every(r => r.test(G)) && G.split('new PwPlay(').length === 2 && /static string PwBegin[^]{0,120}new PwPlay\(/.test(G)],
  ['RcOut refuses a broken lot whatever the switch says', /\n {12}if \(PwBroken\(id\)\) return "recloud: REFUSED half out/.test(F)],
  ['RcOut refuses only through the pause', F.includes('if (PwWaitMs(id) > 0) return "recloud: REFUSED own page pause')],
  ['page-in closes the take', /static void RcBeforePageIn\(ulong id\)\n\s*\{(?:(?!\n        \})[^])*?\bPwPageIn\(\);/.test(R) && /static void PwPageIn\(\)[^\n]*sPwPlay\.PageIn\(\)/.test(G)],
  ['records closed with the world', /void WorldGone\(\) \{[^\n]*mRec\.Close\(\)/.test(G)],
  ['native calls trapped', ['Open(lot)', 'Start(ids)', 'Seal()'].every(c => G.includes(`Rec().Trapped(delegate { return PwNat.${c}; },`))],
  ['names compared with the seed', G.includes('w.Named = mRecGame.NamedStatics;') && G.includes('return mRec.Stale();')],
  ['named baseline ends with the world', /void WorldGone\(\) \{[^\n]*mWorld\.Named = null;/.test(G)],
  ['half wired refuses', /return L\.Slice == null \? "no-drop-record" : null;/.test(G) && G.includes('w.States = delegate { return PwCheckCore.TaskStatesOf(w, ids); };')],
  ['refused slice names the step', G.includes('}) ? rc : -100;')],
  ['no fallback to EA', /while \(PwStep\(\)\) yield return true;[^]{0,500}?yield break;\n/.test(R)],
];
let bad = 0;
for (const [n, ok] of wires) if (!ok) { bad++; console.log(`FAIL wiring: ${n}`); }
const base = run(src, '');
if (base !== 'pass') { bad++; console.log(`FAIL adapter: ${base}`); }

if (process.argv.includes('--mutate') && !bad) {
  const muts: [string, string, string][] = [
    ['children not held', '!PwCheckCore.Hold(mWorld, s, 0, ids.Length)', 'false'],
    ['rings not read in a slice', 'PwCheckCore.Drain(mWorld, mSnap);   // every slice', '// every slice'],
    ['rings not read while packing', '{ PwCheckCore.Drain(mWorld, mSnap); return PwEvent.More; }', 'return PwEvent.More;'],
    ['unknown or differs passes', 'return v.Answer == PwResult.Same ? PwEvent.Done', 'return v.Answer != PwResult.TaskHit ? PwEvent.Done'],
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
    ['page-in losses not counted', ' + (int)Math.Max(0, d - mDangleSeen)', ''],
    ['take losses said again', 'mLostSeen = Run.LostRefs; mDangleSeen = d;', 'mDangleSeen = d;'],
    ['old count kept over a load', 'mHold.Clear(); mDangleSeen = 0; }', 'mHold.Clear(); }'],
    ['losses from before counted', 'mDangleSeen = p.IdsLost(); }', '}'],
    ['hold not called', 'if (!PwCheckCore.Hold(mWorld, s, 0, ids.Length))', 'if (false)'],
    ['hold answer ignored', 'if (!PwCheckCore.Hold(mWorld, s, 0, ids.Length))', 'if (!PwCheckCore.Hold(mWorld, s, 0, ids.Length) && false)'],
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

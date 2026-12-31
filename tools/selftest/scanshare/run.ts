// docs/handoff/clouding-scans-1231.md: shared scan reads give the same answers as full reads. Windows (.NET Framework csc).
// Each mutant breaks one rule or hook and must fail.
//   node tools/selftest/scanshare/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const read = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');

function rules(src: string, name: string, quiet: boolean): boolean {
  const cs = join(out, `${name}.cs`), exe = join(out, `${name}.exe`);
  writeFileSync(cs, src);
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'ScanTest.cs'), cs], { stdio: 'pipe' });
  try { execFileSync(exe, [], { stdio: quiet ? 'pipe' : 'inherit', timeout: 60000 }); return true; } // selftest-pure-ok: a hang limit only
  catch { return false; }
}

// the source hooks: file, text that must be there
const SHAPES: [string, string][] = [
  ['Instantiator.cs', 'kCloudedScanFull = false;'],
  ['Fixes.cs', 'case "cloudedscanfull": return Instantiator.kCloudedScanFull;'],
  // A: one carrier map per RtNpcHold call, local so a later call reads again
  ['CloudedRecloudTrigger.cs', 'ScanOnce<Dictionary<Sim, bool>> car = new ScanOnce<Dictionary<Sim, bool>>();\n                if (!ShortcutOn("cloudedscanfull")) car.Open();'],
  ['CloudedRecloudTrigger.cs', 'VcAsk(s, lot, car.Get(delegate { return VcCarriers(Sims3.Gameplay.Queries.GetObjects<Sim>()); }), out vcWhy)'],
  // B: one read a scan slice, closed in a finally; the removal still reads fresh
  ['CloudedRecloudTrigger.cs', 'if (!ShortcutOn("cloudedscanfull")) { sSliceSims.Open(); sSliceCar.Open(); sSliceRk.Open(); }'],
  ['CloudedRecloudTrigger.cs', 'try { RtScanSliceBody(p, now, until); }\n            finally { sSliceSims.Close(); sSliceCar.Close(); sSliceRk.Close(); }'],
  ['CloudedRecloudTrigger.cs', 'try { sRkScan = sSliceRk.Get(RkScanMap); return sRkScan == null || RkSimsOn(lot, RtSliceSims()); } finally { sRkScan = null; }'],
  ['CloudedVisitorClear.cs', 'Sim[] all = RtSliceSims();   // one read a scan slice\n                Dictionary<Sim, bool> carriers = sSliceCar.Get('],
  ['CloudedVisitorClear.cs', 'Sim[] all = Sims3.Gameplay.Queries.GetObjects<Sim>();\n            RtMovers m = RtScan(all);'],
  // B: the split scan map: a failed or switched-off read leaves no map from an earlier call
  ['CloudedRabbitHoleLive.cs', 'static void RkScanBegin() { sRkScan = null; sRkScan = RkScanMap(); }'],
  ['CloudedRabbitHoleLive.cs', 'if (!CloudedIc.RhCloudOn()) return null;'],
  // C: switches once a frame, one reused id list
  ['FarSimT4.cs', 'bool farWake = ShortcutOn("unloaddesimfarwake"), homeWake = ShortcutOn("unloaddesimhomewake"), release = ShortcutOn("recloudrefusalrelease")'],
  ['FarSimT4.cs', 'List<ulong> ids = sFt4IdBuf.Take(ShortcutOn("cloudedscanfull"));\n                foreach (ulong id in sFt4.Ids(ids))'],
  ['FarSimT4.cs', 'sFt4IdBuf.Give(ids);\n                if (sFpCore == null) return;\n                ids = sFt4IdBuf.Take(ShortcutOn("cloudedscanfull"));\n                foreach (ulong id in Fp.Ids(ids))'],
  ['FarSimT4Core.cs', 'into.Clear(); into.AddRange(mPh.Keys); return into;'],
  ['FarSimParkCore.cs', 'into.Clear(); into.AddRange(mPark.Keys); into.Sort(); return into;'],
  // D: default off; the slice test uses the same place and radius as the full check
  ['Instantiator.cs', 'kFarWakeSlice = false;'],
  ['Fixes.cs', 'case "farwakeslice": return Instantiator.kFarWakeSlice;'],
  ['FarSimT4.cs', 'if (slice && !WakeSlice.Due(IsPlayerDesc(d), live || sFt4Pos.ContainsKey(id), FsDistCm(at), wakeCm, id, sFt4FrameNo)) continue;'],
  ['FarSimT4.cs', 'FsDistCm(at), wakeCm);'],
  ['FarSimT4.cs', 'sFt4FrameNo++;\n'],
];
const shapes = (files: (f: string) => string) => SHAPES.filter(([f, t]) => !files(f).includes(t));

let bad = 0;
const core = read('ScanOnce.cs');
if (!rules(core, 'ScanOnce', false)) bad++;
for (const [f, t] of shapes(read)) { bad++; console.log(`FAIL shape ${f}: ${t}`); }

const MUTANTS: [string, string, string][] = [
  ['Close keeps the value and stays open', 'public void Close() { mValue = null; mOpen = false; }', 'public void Close() { }'],
  ['Open keeps the old value', 'public void Open() { mValue = null; mOpen = true; }', 'public void Open() { mOpen = true; }'],
  ['never shares', 'return mValue ?? (mValue = make());', 'return make();'],
  ['always shares', 'if (!mOpen) return make();', ''],
  ['a given list keeps its ids', 'l.Clear(); mSpare = l;', 'mSpare = l;'],
  ['two callers get one list', 'if (!fresh) mSpare = null;', ''],
  ['household waits its turn', 'if (player || !known', 'if (!known'],
  ['unknown place waits its turn', 'if (player || !known ||', 'if (player ||'],
  ['near only inside the radius', '2L * wakeCm', 'wakeCm'],
  ['exactly twice the radius waits', 'distCm <= 2L', 'distCm < 2L'],
  ['far never checked', '& 7) == 0;', '& 7) == 8;'],
  ['slice ignores the id', '(((int)(id ^ (id >> 32))) + frame)', '(frame)'],
  ['old path reuses', 'List<ulong> l = fresh ? null : mSpare;', 'List<ulong> l = mSpare;'],
];
for (const [n, a, b] of MUTANTS) {
  if (!core.includes(a)) { bad++; console.log(`FAIL mutant text missing: ${n}`); continue; }
  if (rules(core.replace(a, b), 'ScanOnceMutant', true)) { bad++; console.log(`FAIL mutant survived: ${n}`); }
}
for (const [f, t] of SHAPES) if (shapes(g => g === f ? read(g).replaceAll(t, '') : read(g)).length === 0) { bad++; console.log(`FAIL shape mutant survived: ${f}`); }
console.log(bad === 0 ? `scanshare: OK (${SHAPES.length} shapes, ${MUTANTS.length} mutants)` : `scanshare: ${bad} FAIL`);
process.exit(bad === 0 ? 0 : 1);

// Hired resort staff kept while the lot is out (docs/handoff/resort-staff-1228.md): rules of ResortStaffCore and their wiring.
//   node tools/selftest/resortstaff/run.ts            rules + wiring
//   node tools/selftest/resortstaff/run.ts --mutate   each mutation of a scratch copy (core or wiring) must FAIL
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src'), OUT = join(ROOT, 'build', 'selftest');
mkdirSync(OUT, { recursive: true });
const rd = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');
const core = rd('ResortStaffCore.cs');

function run(src: string, tag: string): boolean {
  const c = join(OUT, `resortstaff-core${tag}.cs`), exe = join(OUT, `resortstaff${tag}.exe`);
  writeFileSync(c, src);
  // a mutant that does not compile throws here: it must not count as killed
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'ResortStaffTest.cs'), c], { stdio: tag ? 'ignore' : 'inherit' });
  try { execFileSync(exe, [], { stdio: tag ? 'ignore' : 'inherit' }); return true; } catch { return false; }
}

const files = ['CloudedResortStaff.cs', 'CloudedIdentity.cs', 'CloudedIdentityUrn.cs', 'CloudedRecloud.cs', 'CloudedBorn.cs'];
type Src = Record<string, string>;
const real: Src = Object.fromEntries(files.map(f => [f, rd(f)]));
const before = (t: string, a: string, b: string) => { const i = t.indexOf(a), j = t.indexOf(b); return i >= 0 && j > i; };
const wiring = (s: Src): [string, boolean][] => {
  const rs = s['CloudedResortStaff.cs'], id = s['CloudedIdentity.cs'], rc = s['CloudedRecloud.cs'];
  const unreg = rs.slice(rs.indexOf('static bool RsfUnregister('), rs.indexOf('static List<ResortWorker> RsfServices('));
  return [
    ['the shift ends before any answer, so EA\'s body finds none', before(unreg, 'RsfEndShift(w, info);', 'if (!RsfOn()) return false;')],
    ['the Sim leaves in EA\'s one-shot task, never in our frame', rs.includes('OneShotFunctionTask(s.SetToLeave)') && !/SetToLeave\(\)|DisposeOrig\(ownerObject\);/.test(rs)],
    ['ids noted before the drop', before(rc, 'sRsf.Out(id, vector);', 'RcSliceIndex(sl);')],
    ['drop marked around the destroys only', before(rc, 'sRsfDropping = s.Id;', 'try { g.Destroy(); s.Destroyed++; }') && rc.includes('finally { sRsfDropping = rsWas;')],
    ['records move with the collision pairs', id.includes('RsfMove(o, nu);')],
    ['failed page-in keeps everything', id.includes('if (CloudedIdentityCore.LotIn(rc)) { CiResPageIn(id); RsfPageIn(id); }')],
    ['checked page-in: pairs first, then the missing', /CiResPageIn\(id\);[^\n]*\n\s*RsfPageIn\(id\);\n\s*CiReattach\(id\);/.test(id)],
    ['identity switch off still checks', id.includes('if (!CiOn()) { RsfPageIn(id); return; }')],
    ['world load and quit', id.includes('static void CiResWorld(bool born)\n        {\n            RsfWorld(born);')],
    ['urn path', s['CloudedIdentityUrn.cs'].includes('if (isIn) { CiResPageIn(lot); RsfPageIn(lot); }')],
    ['hooks applied', s['CloudedBorn.cs'].includes('ApplyCloudedResortStaff();')],
  ];
};

const MUT: [string, string, string][] = [
  ['cloud-out deletes', 'ids != null && ids.Contains(id)', 'false'],
  ['any object in the drop kept', 'ids != null && ids.Contains(id)', 'ids != null'],
  ['a sale is kept while a lot is out', 'return droppingLot != 0 && mOut.TryGetValue(droppingLot, out ids) && ids != null && ids.Contains(id);', 'return mOut.Count > 0;'],
  ['pass deletes while a lot is out', '(anyLotOut || mOut.Count > 0)', 'anyLotOut'],
  ['pass ignores the native list', '(anyLotOut || mOut.Count > 0)', 'mOut.Count > 0'],
  ['pass always keeps', '!found && (anyLotOut || mOut.Count > 0)', '!found'],
  ['found object kept', '!found && (', '('],
  ['lot stays out after page-in', 'mOut.Remove(lot);', ''],
  ['page-in names no object', 'return ids ?? new List<ulong>();', 'return new List<ulong>();'],
  ['record not moved', 'records[to] = rec;', ''],
  ['old id keeps the record', 'records.Remove(from);', ''],
  ['replaced record not handed back', 'records.TryGetValue(to, out replaced);', ''],
  ['quit keeps lots', 'public void Clear() { mOut.Clear(); }', 'public void Clear() { }'],
];
const WMUT: [string, string, string, string][] = [
  ['EA leave call in our frame', 'CloudedResortStaff.cs', 'Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(s.SetToLeave))', 's.SetToLeave()'],
  ['shift not ended', 'CloudedResortStaff.cs', '            RsfEndShift(w, info);\n            if (!RsfOn())', '            if (!RsfOn())'],
  ['ids not noted', 'CloudedRecloud.cs', 'sRsf.Out(id, vector);', ''],
  ['drop never unmarked', 'CloudedRecloud.cs', 'finally { sRsfDropping = rsWas;', 'finally {'],
  ['pairs not followed', 'CloudedIdentity.cs', 'RsfMove(o, nu);', ''],
  ['failed page-in deletes', 'CloudedIdentity.cs', '{ CiResPageIn(id); RsfPageIn(id); }', 'CiResPageIn(id); RsfPageIn(id);'],
];

let bad = 0;
if (!run(core, '')) bad++;
for (const [n, ok] of wiring(real)) if (!ok) { bad++; console.log(`FAIL wiring: ${n}`); }
if (process.argv.includes('--mutate')) {
  let killed = 0;
  MUT.forEach(([n, a, b], i) => {
    if (core.split(a).length !== 2) { bad++; console.log(`FAIL mutant text not unique: ${n}`); return; }
    if (run(core.replace(a, () => b), `-m${i}`)) { bad++; console.log(`SURVIVED ${n}`); } else killed++;
  });
  for (const [n, f, a, b] of WMUT) {
    if (real[f].split(a).length !== 2) { bad++; console.log(`FAIL mutant text not unique: ${n}`); continue; }
    if (wiring({ ...real, [f]: real[f].replace(a, () => b) }).every(r => r[1])) { bad++; console.log(`SURVIVED ${n}`); } else killed++;
  }
  console.log(`mutants killed ${killed} of ${MUT.length + WMUT.length}`);
}
console.log(bad ? `FAIL resortstaff ${bad}` : 'PASS resortstaff');
process.exit(bad ? 1 : 0);

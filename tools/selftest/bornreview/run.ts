// Offline self-check of the born-lot review fixes (docs/handoff/managed-born-review-1229.md, 5, 7): the real functions are
// cut out of mods/ts3fixes/src and run on a model world; every fix is then taken out again (mutants) and the check must FAIL.
//   node tools/selftest/bornreview/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const src = (f: string) => readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', f), 'utf8').replace(/\r\n/g, '\n');
function cut(f: string, a: string, b: string): string {
  const t = src(f), from = t.indexOf(a), to = t.indexOf(b, from + a.length);
  if (from < 0 || to < 0) { console.log(`FAIL: ${a.trim()} not found in ${f}`); process.exit(1); }
  return t.slice(from, to);
}
const born = 'CloudedBorn.cs';
const body = [
  cut('CloudedBornUrn.cs', '        static void BuParkOne(', '        // ---- page-in (CiUrnsReattach)'),
  cut('CloudedBornScript.cs', '        static void BsBind(', '        // DisposeSaveHook, before EA writes.'),
].join('\n');

const pre = 'using System;\nusing System.Collections.Generic;\nusing System.Reflection;\nusing Sims3.SimIFace;\nnamespace Ts3Fixes {\npublic static partial class Fixes {\n';
function run(code: string, tag: string): 'pass' | 'fail' | 'no-compile' {
  const f = join(out, `bornreview${tag}.cs`), exe = join(out, `bornreview-test${tag}.exe`);
  writeFileSync(f, pre + code + '\n}\n}\n');
  try {
    execFileSync(CSC, ['/nologo', '/nowarn:0649,0169,0414', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'BornReviewTest.cs'), f], { stdio: tag ? 'ignore' : 'inherit' });
  } catch { return 'no-compile'; }
  try { execFileSync(exe, [], { stdio: tag ? 'ignore' : 'inherit', timeout: 20000 }); return 'pass'; } catch { return 'fail'; }
}
if (run(body, '') !== 'pass') { console.log('FAIL bornreview'); process.exit(1); }

const mutants: [string, string, string][] = [
  ['5 a failed bind stays held', 'try\n                {\n                    if (GameObject', 'sBsHeld.Remove(index);\n                try\n                {\n                    if (GameObject'],
  ['5 a reset goes through', 'catch (Sims3.SimIFace.ResetException) { throw; }\n                catch (Exception x) { sBsFail++;', 'catch (Exception x) { sBsFail++;'],
  ['7 a detached urn is recorded first', 'p.Group.DetachObject(u);\n', 'p.Group.DetachObject(u);\n                Simulator.DestroyObject(new ObjectGuid(p.Guid));\n'],
];
let bad = 0;
for (const [name, a, b] of mutants) {
  const m = body.replace(a, () => b);
  const r = m === body ? 'no anchor' : run(m, '-m');
  if (r !== 'fail') { console.log(`FAIL mutant ${name}: ${r}`); bad++; }
}

if (bad) process.exit(1);
console.log(`PASS bornreview (${mutants.length} mutants failed as they must)`);

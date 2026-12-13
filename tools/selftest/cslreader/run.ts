// Offline self-check of save-load rows without a reader (docs/370 sec. 233): the block of CloudedSaveLoad.cs and its EndLoadObjects hook
// are cut out of the source and run on a model world, then source mutants that must FAIL. Windows (.NET Framework csc).
//   node tools/selftest/cslreader/run.ts [--self-check]
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const text = readFileSync(join(SRC, 'CloudedSaveLoad.cs'), 'utf8').replace(/\r\n/g, '\n');
function cut(a: string, b: string): string {
  const from = text.indexOf(a), to = text.indexOf(b, from);
  if (from < 0 || to < 0) { console.log(`FAIL: ${a.trim()} not found in CloudedSaveLoad.cs`); process.exit(1); }
  return text.slice(from, to);
}
const body = cut('        // ---- docs/370 sec. 233: rows without a reader', '        // ---- end of the rows without a reader ----')
  + cut('            static void EndLoadHook()', '            static void EndLoadOrig()');
const libs = ['CloudedCore.cs', 'CloudedSaveGuardCore.cs', 'UnloadDesimCore.cs', 'CloudedSpawnGateCore.cs', 'RecloudCore.cs', 'CloudedIdentityCore.cs'].map(f => join(SRC, f));

function run(code: string, tag: string): 'pass' | 'fail' | 'no-compile' {
  const f = join(out, `cslreader${tag}.cs`), exe = join(out, `cslreader-test${tag}.exe`);
  writeFileSync(f, 'using System;\nusing System.Collections.Generic;\nnamespace Ts3Fixes\n{\n    public static partial class Fixes\n    {\n' + code + '    }\n}\n');
  try {
    execFileSync(CSC, ['/nologo', '/nowarn:0649,0169,0414', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'CslReaderTest.cs'), f, ...libs], { stdio: tag ? 'ignore' : 'inherit' });
  } catch { return 'no-compile'; }
  try { execFileSync(exe, [], { stdio: tag ? 'ignore' : 'inherit', timeout: 20000 }); return 'pass'; } catch { return 'fail'; }
}
if (run(body, '') !== 'pass') process.exit(1);

const mutants: [string, string, string][] = [
  ['loads a second copy', 'if (on == 0 || on == uint.MaxValue) return false;', 'return false;'],
  ['an empty lot is kept empty', 'if (on == 0 || on == uint.MaxValue)', 'if (on == uint.MaxValue)'],
  ['a live reader is ignored', 'if (sCslReader != null || CloudedIc.Version() < 17', 'if (CloudedIc.Version() < 17'],
  ['an older native is asked', 'CloudedIc.Version() < 17 || ', ''],
  ['a lot without a row is kept', ' || !CslDeferred(id)) return false;', ') return false;'],
  ['the row stays', '            CloudedIc.Done(Lo(id), Hi(id), 0, 1);\n', ''],
  ['not marked', 'sCslNoReader[id] = (int)on;', ''],
  ['EA\'s step not held', 'sCbEnsureHeld[id] = CloudedCore.kEnsureUnbound;', ''],
  ['the books throw out', 'catch (Exception x) { SgThrew(id, "kept as loaded", x); }', 'finally { }'],
  ['a refused lot loses the reader', 'bool held = CslHold();', 'bool held = false;'],
  ['EA disposes the held reader', '            return held;', '            return false;'],
  ['no hold, EA\'s body skipped', '            return held;', '            return true;'],
  ['all in, EA\'s body skipped', 'if (left <= 0) return false;', 'if (left <= 0) return true;'],
  ['a second load-now over a hold', 'if (sCslReader != null) { DiagLine(', 'if (false) { DiagLine('],
  ['held for another game', 'if (match && CslHold()) return;', 'if (CslHold()) return;'],
  ['the throw path ignores the hold', 'try { if (CslLoadNow(n, "end-load threw")) return; }', 'try { CslLoadNow(n, "end-load threw"); }'],
];
let bad = 0;
mutants.forEach(([name, a, b], i) => {
  if (body.split(a).length !== 2) { console.log(`FAIL mutant anchor (${body.split(a).length - 1}x): ${name}`); bad++; return; }
  const r = run(body.replace(a, () => b), `-m${i}`);
  if (r !== 'fail') { console.log(`FAIL mutant ${r === 'pass' ? 'survives' : 'does not compile'}: ${name}`); bad++; }
});
if (bad) process.exit(1);
console.log(`cslreader mutants killed ${mutants.length}/${mutants.length}`);

// CloudedOtherSimsSliceCore: a slice keeps its position and gives no result until finished; a Sim in the police car.
//   node tools/selftest/othersims-slice/run.ts [--mutate]   (--mutate: each mutation must FAIL)
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), SRC = join(ROOT, 'mods', 'ts3fixes', 'src'), out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const core = readFileSync(join(SRC, 'CloudedOtherSimsSliceCore.cs'), 'utf8').replace(/\r\n/g, '\n');
const test = (text: string, tag: string): boolean => {
  const c = join(out, `othersims-slice-core${tag}.cs`), exe = join(out, `othersims-slice-test${tag}.exe`), stdio = tag ? 'ignore' : 'inherit';
  writeFileSync(c, text);
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'SliceTest.cs'), c, ...(tag === '-d' ? [] : [join(SRC, 'CloudedOtherSimsDeathCore.cs')])], { stdio });
  try { execFileSync(exe, [], { stdio, timeout: 60000 }); return true; } catch { return false; } // selftest-pure-ok: a hang limit only
};
let bad = 0;
if (!test(core, '')) bad++;
if (process.argv.includes('--mutate')) {
  const rows = [...core.matchAll(/^\/\/ mutant: (\[.*\])$/gm)].map((m) => JSON.parse(m[1]) as [string, string, string]);
  const body = core.split('\n// mutant:')[0];
  for (const [what, a, b] of rows) {
    if (body.split(a).length !== 2) { bad++; console.log('STALE ' + what); continue; }
    if (test(body.replace(a, () => b), '-m')) { bad++; console.log('SURVIVED ' + what); }
  }
  console.log(`mutants: ${rows.length}`);
  const death = readFileSync(join(SRC, 'CloudedOtherSimsDeathCore.cs'), 'utf8').replace(/\r\n/g, '\n');
  for (const m of death.matchAll(/^\/\/ mutant: (\["leftover.*\])$/gm)) {
    const [what, a, b] = JSON.parse(m[1]) as [string, string, string], d = join(out, 'othersims-slice-death-m.cs'), exe = join(out, 'othersims-slice-death-m.exe');
    const text = death.split('\n// mutant:')[0];
    if (text.split(a).length !== 2) { bad++; console.log('STALE ' + what); continue; }
    writeFileSync(d, text.replace(a, () => b));
    execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'SliceTest.cs'), join(SRC, 'CloudedOtherSimsSliceCore.cs'), d], { stdio: 'ignore' });
    try { execFileSync(exe, [], { stdio: 'ignore', timeout: 60000 }); bad++; console.log('SURVIVED ' + what); } catch { } // selftest-pure-ok: a hang limit only
  }
}
console.log(bad ? 'othersims-slice FAIL' : 'othersims-slice OK');
process.exit(bad ? 1 : 0);

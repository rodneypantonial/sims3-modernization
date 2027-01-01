// Offline self-check of the rh_inside verdicts (mods/ts3agent/src/plugin/RhInsideCore.cs). Windows (.NET Framework csc).
//   node tools/selftest/rhinside/run.ts [--mutate]
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { killed, once, testPasses } from '../mutant.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const CORE = join(ROOT, 'mods', 'ts3agent', 'src', 'plugin', 'RhInsideCore.cs');

function build(core: string, tag: string): string {
  const exe = join(out, `rhinside-test${tag}.exe`);
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
    join(import.meta.dirname, 'RhInsideTest.cs'), core], { stdio: 'inherit' });
  return exe;
}

const MUT: [string, string, string][] = [
  ['skipped Sim judged', 'if (skipped) return "";', ''],
  ['missing Sim not lost', 'if (!found) return "lost";', ''],
  ['start ignored by same', ' && start == wasStart', ''],
  ['same rule gone', 'return "same";', 'return "changed";'],
  ['shift end ignores the schedule', 'works && !shouldBeAtWork', 'works'],
  ['shift end for visitors', 'works && !shouldBeAtWork', '!shouldBeAtWork'],
  ['left for workers', '!works && !inside', '!inside'],
  ['visitor inside counted left', '!works && !inside', '!works'],
  ['no interaction not lost', 'if (type == "none") return "lost";', ''],
  ['new target counted restarted', 'type == wasType && target == wasTarget) return "restarted"', 'type == wasType) return "restarted"'],
  ['restart counted changed', 'return "restarted";', 'return "changed";'],
  ['skipped Sim counted new', 'id != skip && ', ''],
  ['snapped Sim counted new', ' && !snapped.Contains(id)', ''],
];

if (process.argv.includes('--mutate')) {
  const text = readFileSync(CORE, 'utf8');
  let dead = 0;
  for (const [i, [name, a, b]] of MUT.entries()) {
    const file = join(out, `RhInsideCore-m${i}.cs`);
    writeFileSync(file, once(text, a, b));
    const exe = build(file, `-m${i}`);
    if (killed(name, () => testPasses(exe, name, 300_000))) dead++;
  }
  console.log(`rhinside mutation: ${dead}/${MUT.length} killed`);
  process.exit(dead === MUT.length ? 0 : 1);
}
process.exit(testPasses(build(CORE, ''), '', 300_000) ? 0 : 1);

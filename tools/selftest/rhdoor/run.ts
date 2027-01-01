// Offline self-check of the rh_door verdicts (mods/ts3agent/src/plugin/RhDoorCore.cs). Windows (.NET Framework csc).
//   node tools/selftest/rhdoor/run.ts [--mutate]
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { killed, once, testPasses } from '../mutant.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const CORE = join(ROOT, 'mods', 'ts3agent', 'src', 'plugin', 'RhDoorCore.cs');

function build(core: string, tag: string): string {
  const exe = join(out, `rhdoor-test${tag}.exe`);
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
    join(import.meta.dirname, 'RhDoorTest.cs'), core], { stdio: 'inherit' });
  return exe;
}

const MUT: [string, string, string][] = [
  ["left hole ignored", "if (!listed) return \"next\";", ""],
  ["hidden sends", "!hidden && !flagged", "!flagged"],
  ["flag sends", "!hidden && !flagged", "!hidden"],
  ["waits for ever", "polls < kPolls", "true"],
  ["other lot read", "a.IndexOf(\"lot=\" + lotHex) < 0", "a.IndexOf(\"lot=\") < 0"],
  ["busy waits", "a.IndexOf(\"REFUSED\") >= 0", "a.IndexOf(\"REFUSED\") > 1000"],
  ["door hold unseen", "if (a.IndexOf(\"at the door\") >= 0) return \"held\";", ""],
  ["unbounded", "tries < kTries", "true"],
  ["lost passes", "desc == 1", "desc <= 1"],
  ["two live pass", " && live <= 1", ""],
];

if (process.argv.includes('--mutate')) {
  const text = readFileSync(CORE, 'utf8');
  let dead = 0;
  for (const [i, [name, a, b]] of MUT.entries()) {
    const file = join(out, `RhDoorCore-m${i}.cs`);
    writeFileSync(file, once(text, a, b));
    const exe = build(file, `-m${i}`);
    if (killed(name, () => testPasses(exe, name, 300_000))) dead++;
  }
  console.log(`rhdoor mutation: ${dead}/${MUT.length} killed`);
  process.exit(dead === MUT.length ? 0 : 1);
}
process.exit(testPasses(build(CORE, ''), '', 300_000) ? 0 : 1);

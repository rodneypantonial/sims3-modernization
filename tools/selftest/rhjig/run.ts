// Offline self-check of the rh_jig verdicts (mods/ts3agent/src/plugin/RhJigCore.cs). Windows (.NET Framework csc).
//   node tools/selftest/rhjig/run.ts [--mutate]
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { killed, once, testPasses } from '../mutant.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const CORE = join(ROOT, 'mods', 'ts3agent', 'src', 'plugin', 'RhJigCore.cs');

function build(core: string, tag: string): string {
  const exe = join(out, `rhjig-test${tag}.exe`);
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
    join(import.meta.dirname, 'RhJigTest.cs'), core], { stdio: 'inherit' });
  return exe;
}

const MUT: [string, string, string][] = [
  ["closed not reported", "if (!ceremony) return \"closed\";", ""],
  ["no jig passes", "if (jig == 0) return \"none\";", ""],
  ["other jig passes", "if (noted != 0 && jig != noted) return \"other\";", ""],
  ["unnoted compares", "noted != 0 && ", ""],
  ["count not checked", "if (n != 1) return \"count\";", ""],
  ["duplicate passes", "n != 1", "n < 1"],
];

if (process.argv.includes('--mutate')) {
  const text = readFileSync(CORE, 'utf8');
  let dead = 0;
  for (const [i, [name, a, b]] of MUT.entries()) {
    const file = join(out, `RhJigCore-m${i}.cs`);
    writeFileSync(file, once(text, a, b));
    const exe = build(file, `-m${i}`);
    if (killed(name, () => testPasses(exe, name, 300_000))) dead++;
  }
  console.log(`rhjig mutation: ${dead}/${MUT.length} killed`);
  process.exit(dead === MUT.length ? 0 : 1);
}
process.exit(testPasses(build(CORE, ''), '', 300_000) ? 0 : 1);

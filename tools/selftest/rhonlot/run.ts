// Offline self-check of the rh_onlot verdicts (mods/ts3agent/src/plugin/RhOnLotCore.cs). Windows (.NET Framework csc).
//   node tools/selftest/rhonlot/run.ts [--mutate]
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { killed, once, testPasses } from '../mutant.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const CORE = join(ROOT, 'mods', 'ts3agent', 'src', 'plugin', 'RhOnLotCore.cs');

function build(core: string, tag: string): string {
  const exe = join(out, `rhonlot-test${tag}.exe`);
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
    join(import.meta.dirname, 'RhOnLotTest.cs'), core], { stdio: 'inherit' });
  return exe;
}

const MUT: [string, string, string][] = [
  ["unknown scope movable", "if (!hasHousehold) return \"unknown\";", ""],
  ["household movable", "if (active) return \"household\";", ""],
  ["selectable movable", "if (selectable) return \"selectable\";", ""],
  ["hidden movable", "if (hidden) return \"hidden\";\n            return \"\";", "return \"\";"],
  ["lost not reported", "if (!found) return \"lost\";", ""],
  ["hidden on lot counts", "if (hidden) return \"hidden\";\n            return simLot", "return simLot"],
  ["any lot is on", "simLot == lot ? \"on\" : \"off\"", "\"on\""],
];

if (process.argv.includes('--mutate')) {
  const text = readFileSync(CORE, 'utf8');
  let dead = 0;
  for (const [i, [name, a, b]] of MUT.entries()) {
    const file = join(out, `RhOnLotCore-m${i}.cs`);
    writeFileSync(file, once(text, a, b));
    const exe = build(file, `-m${i}`);
    if (killed(name, () => testPasses(exe, name, 300_000))) dead++;
  }
  console.log(`rhonlot mutation: ${dead}/${MUT.length} killed`);
  process.exit(dead === MUT.length ? 0 : 1);
}
process.exit(testPasses(build(CORE, ''), '', 300_000) ? 0 : 1);

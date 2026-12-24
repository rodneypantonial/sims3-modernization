// Offline self-check of the household-leftover rules (mods/ts3fixes/src/CloudedLeftoversCore.cs, docs/2016 part 3).
//   node tools/selftest/cloudedleftovers/run.ts [--quick]   (--quick: without the mutations)
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, writeFileSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const CORE = join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedLeftoversCore.cs');
const TEST = join(import.meta.dirname, 'LeftoversTest.cs');
const run = (core: string, exe: string, quiet: boolean) => {
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, TEST, core], { windowsHide: true, stdio: quiet ? 'pipe' : 'inherit' });
  execFileSync(exe, [], { windowsHide: true, stdio: quiet ? 'pipe' : 'inherit' });
};
run(CORE, join(out, 'cloudedleftovers-test.exe'), false);

if (!process.argv.includes('--quick')) {
  const mutants: [string, string, string][] = [
    ['grave ignored', 'if (grave) return kWhoHousehold;', ''],
    ['our owner lot not proof', 'activeKnown && ownerOurs) return kWhoHousehold;', 'activeKnown && ownerOurs && taken) return kWhoHousehold;'],
    ['any owner lot ours', 'activeKnown && ownerOurs)', 'activeKnown)'],
    ['taken not proof', 'if (taken) return kWhoHousehold;', ''],
    ['no owner is someone else', 'if (!ownerKnown) return kWhoUnknown;', 'if (!ownerKnown) return kWhoOther;'],
    ['active unknown is someone else', 'ownerHasHousehold && !activeKnown ? kWhoUnknown : kWhoOther', 'kWhoOther'],
    ['made is proof', 'return made || unknownOrigin ? kWhoUnknown : kWhoOther;', 'return made ? kWhoHousehold : unknownOrigin ? kWhoUnknown : kWhoOther;'],
    ['unknown origin is someone else', 'made || unknownOrigin ?', 'made ?'],
    ['names swapped', '"other" : "unknown"', '"unknown" : "other"'],
  ];
  const src = readFileSync(CORE, 'utf8');
  let survived = 0;
  for (const [name, a, b] of mutants) {
    if (!src.includes(a)) { console.log(`FAIL mutant anchor missing: ${name}`); process.exit(1); }
    const m = join(out, 'cloudedleftovers-mutant.cs');
    writeFileSync(m, src.replace(a, b));
    try { run(m, join(out, 'cloudedleftovers-mutant.exe'), true); survived++; console.log(`FAIL mutant survived: ${name}`); } catch { /* killed */ }
  }
  console.log(`cloudedleftovers mutants: ${mutants.length - survived} killed, ${survived} survived`);
  if (survived) process.exit(1);
}

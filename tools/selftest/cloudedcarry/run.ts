// Offline self-check of the carry-save rules (mods/ts3fixes/src/CloudedCarryCore.cs, docs/1001) with mutants, plus source
// shape checks on CloudedCarry.cs (household exemption, unknown scope). Windows (.NET Framework csc).
//   node tools/selftest/cloudedcarry/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const core = join(SRC, 'CloudedCarryCore.cs');
const build = (name: string, coreFile: string) => {
  const exe = join(out, name);
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'CloudedCarryTest.cs'), coreFile], { stdio: 'pipe' });
  return exe;
};
let bad = 0, killed = 0;
const fail = (m: string) => { console.log('FAIL ' + m); bad++; };
execFileSync(build('cloudedcarry-test.exe', core), [], { stdio: 'inherit' });

const text = readFileSync(core, 'utf8');
const mutants: [string, string, string][] = [
  ['Why order: travel before exempt', 'if (exempt) return kWhyExempt;\n            if (travel) return kWhyTravel;', 'if (travel) return kWhyTravel;\n            if (exempt) return kWhyExempt;'],
  ['Why: exempt ignored', 'if (exempt) return kWhyExempt;', ''],
  ['Why: touched ignored', 'if (touched) return kWhyTouched;', ''],
  ['Refuse >= to >', 'tries >= kRetries', 'tries > kRetries'],
  ['Refuse ignores stillOut', 'return stillOut && tries', 'return tries'],
  ['LotT0 clamp dropped', '(saveClock < 0 || rowT0 <= saveClock)', 'true'],
  ['LotT0 > 0 to >= 0', 'rowT0 > 0 &&', 'rowT0 >= 0 &&'],
  ['RowT0 ignores carried', 'return carried && lotT0 > 0', 'return lotT0 > 0'],
  ['Days off by one day', '/ (24 * tph)', '/ (24 * tph) + 1'],
];
mutants.forEach(([name, from, to], i) => {
  if (!text.includes(from)) { fail(`mutant anchor missing: ${name}`); return; }
  const mut = join(out, `CloudedCarryCore.mut${i}.cs`);
  writeFileSync(mut, text.replace(from, to));
  let red = false;
  try { execFileSync(build(`cloudedcarry-mut${i}.exe`, mut), [], { stdio: 'pipe' }); } catch { red = true; }
  if (red) { killed++; console.log(`mutant killed: ${name}`); } else fail(`mutant survived: ${name}`);
});
console.log(`mutants killed ${killed}/${mutants.length}`);

// source shape: household home, household / selected Sim on the lot and unknown scope (no active household) never carried
const c = readFileSync(join(SRC, 'CloudedCarry.cs'), 'utf8');
if (!c.includes('Household.ActiveHousehold == null || lot.Household == Household.ActiveHousehold) return true;')) fail('CarryExempt must exempt unknown scope and the household home');
if (!c.includes('HouseholdExempt(s)) return true;')) fail('CarryExempt must use the shared HouseholdExempt predicate');
if (!c.includes('catch (Exception) { return true; }')) fail('CarryExempt must fail closed');
process.exit(bad ? 1 : 0);

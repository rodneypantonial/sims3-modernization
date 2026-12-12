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

const text = readFileSync(core, 'utf8').replace(/\r\n/g, '\n');   // autocrlf checkouts: the multi-line mutant anchors use LF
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
  ['MapOk: group unchecked', 'if (g < 0 || !heldGroup(g)) return false;', ''],
  ['MapOk: held unchecked', 'if (old >= 0 && !held(old)) return false;', ''],
  ['MapOk: -1 refused', 'if (old >= 0 && !held(old))', 'if (!held(old))'],
  ['MapOk: empty accepted', 'return i > 0;', 'return true;'],
  ['Near: y ignored', 'dx * dx + dy * dy + dz * dz', 'dx * dx + dz * dz'],
  ['Near: <= to <', '<= tol * tol', '< tol * tol'],
  ['Near: tol sign unchecked', 'return tol >= 0 && ', 'return '],
  ['RowT0Bad: > to >=', 'row > loadClock; }', 'row >= loadClock; }'],
  ['RowT0Bad: unknown clock unchecked', 'return loadClock >= 0 && row', 'return row'],
  ['MapOk: no cap', 'return false;\n        }\n\n        public static string Name', 'return true;\n        }\n\n        public static string Name'],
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
// re-emit (docs/1001 §7 item 2): the map is checked before the pick, the emitter mirrors SaveObjectGroup (event, PreSave, AddObject)
if (!c.includes('CloudedIc.Carry(0, Lo(id), Hi(id)) > 0 && CarryMapOk()')) fail('CarryPick must check the old -> held map before the pick');
if (!c.includes('w.AddGroup(g);') || !c.includes('sCarryPreSave.Invoke(g, null);')) fail('CarryEmit must save the group as SaveObjectGroup does');
process.exit(bad ? 1 : 0);

// Offline self-check of kCloudedRabbitHoleHousehold (docs/370 sec. 56): CloudedRhHouseholdCore rules, mutants, the reader table
// (readers.tsv: every reader classified, every G/S/P reader has its guard in CloudedRabbitHoleHousehold.cs) and the hook shape
// (household scope, fail closed). The game DLLs are not loadable here, so hooks are pinned by text.
//   node tools/selftest/rhhousehold/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const test = join(import.meta.dirname, 'RhHouseholdTest.cs');
const deps = [join(SRC, 'CloudedCore.cs'), join(SRC, 'UnloadDesimCore.cs')];
const build = (core: string, exe: string, stdio: 'inherit' | 'ignore') =>
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, test, core, ...deps], { stdio });
const exe = join(out, 'rhhousehold-test.exe');
build(join(SRC, 'CloudedRhHouseholdCore.cs'), exe, 'inherit');
execFileSync(exe, [], { stdio: 'inherit' });

let fails = 0;
const must = (ok: boolean, what: string) => { if (!ok) { fails++; console.log('FAIL ' + what); } };
const hh = readFileSync(join(SRC, 'CloudedRabbitHoleHousehold.cs'), 'utf8');
const live = readFileSync(join(SRC, 'CloudedRabbitHoleLive.cs'), 'utf8');
const proxy = readFileSync(join(SRC, 'CloudedProxy.cs'), 'utf8');
const fixes = readFileSync(join(SRC, 'Fixes.cs'), 'latin1');
const inst = readFileSync(join(SRC, 'Instantiator.cs'), 'latin1');
const bf = readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8');
must(/kCloudedRabbitHoleHousehold = false;/.test(inst), 'switch defaults off');
must(/<kCloudedRabbitHoleHousehold value="False" \/>/.test(bf), 'tuning xml lists the switch off');
must(/static bool RhHhOn\(\) \{ return RhLiveOn\(\) && Instantiator\.kCloudedRabbitHoleHousehold; \}/.test(hh), 'needs rh-live');
must(/ApplyCloudedRabbitHoleHousehold\(\);/.test(fixes), 'ApplyCloudedRabbitHoleHousehold called');
// scope: only household / selected / unknown-scope occupations park; NPCs keep the rh-live rule
must(/RhScope\(d\) == CloudedRhLiveCore\.kUnseen\) return false;/.test(hh), 'unseen NPCs never park');
must(/!sRhHhReadersOk \|\| RhScope/.test(hh), 'readers not ok = no park (fail closed)');
must(/catch \(Exception\) \{ f\.Known = false; \}/.test(hh), 'fact throw = in (fail closed)');
must(/return RhScope\(kv\.Key\) == CloudedRhLiveCore\.kUnseen \? 'rabbit hole commute' : RhHhMust\(kv\.Key, o\)|RhHhMust\(kv\.Key, o\)/.test(live), 'household rows use the household rule');
must(/RhHhPark\(cm, d, job, school\)/.test(proxy), 'FixHook parks household occupations');
must(/RhHhAfterRebind\(d\)/.test(proxy), 'rebind clears the parked set');

// reader table: every census row is in the game table with the same class; a row without its guard (RhHhTodo) or an F row
// must leave the household rule failing closed (ReadersOk false, pinned by the core test)
const tsv = readFileSync(join(import.meta.dirname, 'readers.tsv'), 'utf8').split(/\r?\n/).slice(1).filter(l => l.trim());
let rows = 0, missing = 0, todo = 0, built = 0;
for (const l of tsv) {
  const [site, , , clsRaw] = l.split('\t');
  const cls = (clsRaw || '').trim();
  rows++;
  const key = 'new RhHhReader("' + site.replace(/"/g, '') + '", ' + "'" + cls + "', ";
  const at = hh.indexOf(key);
  const hook = at < 0 ? null : (hh.slice(at + key.length).match(/^(\w+)\)/) || [])[1];
  if (!hook) { missing++; console.log('reader not in the game table: ' + site); continue; }
  if (hook === 'RhHhTodo') todo++; else if (hook !== 'null') built++;
  if ((cls === 'W') !== (hook === 'null')) { missing++; console.log('hook does not fit the class: ' + site); }
}
must(rows >= 40, 'reader table has the census rows (' + rows + ')');
must(missing === 0, 'every census row in the game table with its class');
must(hh.includes('static bool RhHhTodo() { return false; }'), 'an unbuilt guard installs false (fail closed)');
must(hh.includes('sRhHhReadersOk = CloudedRhHouseholdCore.ReadersOk(cls, ok);'), 'readers gate the household rule');
console.log(`rhhousehold: readers ${rows}, guards built ${built}, to build ${todo} (household rows stay in until 0)`);

// mutants of the core: each must make the test fail
const core = readFileSync(join(SRC, 'CloudedRhHouseholdCore.cs'), 'utf8');
const mutants: [string, string, string][] = [
  ['unknown facts cloud', 'if (!f.Known) return', 'if (false) return'],
  ['unclassified reader clouds', 'if (!f.ReadersOk) return', 'if (false) return'],
  ['Sim at work clouds', 'if (f.AtLotOrInside > 0) return', 'if (f.AtLotOrInside > 9) return'],
  ['commute clouds', 'if (f.Commuting > 0) return', 'if (f.Commuting > 9) return'],
  ['on demand clouds', 'if (f.OnDemand > 0) return', 'if (f.OnDemand > 9) return'],
  ['unknown schedule clouds', 'if (f.ScheduleUnknown > 0) return', 'if (f.ScheduleUnknown > 9) return'],
  ['window ignored', 'if (f.InWindow > 0) return', 'if (f.InWindow > 9) return'],
  ['no page-in margin', 'public const double kPageInMarginMinutes = 60;', 'public const double kPageInMarginMinutes = 0;'],
  ['page-in after the two-hour alarm', 'public const double kAlarmLeadMinutes = 120;', 'public const double kAlarmLeadMinutes = 30;'],
  ['overnight tail dropped', 'bool overnightTail = startHour + dayLengthHours > 24 && ', 'bool overnightTail = false && '],
  ['day off ignored', 'if (!workDay && leadStart >= 0 && !overnightTail) return false;', 'if (false) return false;'],
  ['compensation over-credits', 'double h = arrivalHour - waitMinutes / 60.0;', 'double h = arrivalHour - waitMinutes / 30.0;'],
  ['negative wait credited', 'if (!(waitMinutes > 0)) return arrivalHour;', 'if (waitMinutes == 0) return arrivalHour;'],
  ['F reader accepted', 'if (c != kGuarded && c != kSkip && c != kPageIn) return false;', 'if (c == \'?\') return false;'],
  ['missing guard accepted', 'if (!hookInstalled[i]) return false;', 'if (false) return false;'],
  ['bad day length accepted', 'if (dayLengthHours <= 0 || dayLengthHours >= 24) return true;', 'if (false) return true;'],
];
let killed = 0;
for (const [name, from, to] of mutants) {
  if (!core.includes(from)) { console.log('FAIL mutant anchor missing: ' + name); process.exit(1); }
  const mf = join(out, 'CloudedRhHouseholdCore.mutant.cs'), me = join(out, 'rhhousehold-mutant.exe');
  writeFileSync(mf, core.replace(from, to));
  build(mf, me, 'ignore');
  try { execFileSync(me, [], { stdio: 'ignore' }); console.log('FAIL mutant survived: ' + name); } catch { killed++; }
}
console.log(`rhhousehold: shape ${fails ? 'FAIL' : 'ok'}, mutations killed ${killed}/${mutants.length}`);
if (fails || killed !== mutants.length) process.exit(1);

// Offline self-check of kCloudedRabbitHoleHousehold (docs/370 sec. 74): CloudedRhHouseholdCore rules, mutants, the reader table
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
const hh = readFileSync(join(SRC, 'CloudedRabbitHoleHousehold.cs'), 'utf8') + readFileSync(join(SRC, 'CloudedRhHhProSports.cs'), 'utf8');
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
must(/catch \(Exception\) \{ f\.Known = false; \}/.test(hh), 'fact throw = in (fail closed)');
must(/return RhScope\(kv\.Key\) == CloudedRhLiveCore\.kUnseen \? 'rabbit hole commute' : RhHhMust\(kv\.Key, o\)|RhHhMust\(kv\.Key, o\)/.test(live), 'household rows use the household rule');
must(/masked = RhHhMaskAll\(cm\);/.test(proxy) && /finally \{ if \(masked != null\) RhHhUnmask\(cm, masked\); \}/.test(proxy), 'FixHook masks household owner ids and always restores them');
// docs/370 sec. 158: every scope parks (the old household-only filter is gone); park needs the hold switch, every reader guard
// and every gate hook (RhParkOn), else the old hold (fail closed)
must(/sRhOwner\.SetValue\(c, ObjectGuid\.InvalidObjectGuid\)/.test(hh) && /if \(c == null \|\| c\.OwnerDescription == null\) continue;/.test(hh) && !/RhScope\(c\.OwnerDescription\) == CloudedRhLiveCore\.kUnseen\) continue;/.test(hh), 'every scope parks (sec. 158)');
must(/if \(!RhParkOn\(\) \|\| CbCount\(\) <= 0\) return null;/.test(hh), 'park off / readers not ok = no park (fail closed)');
must(/RhHhLotOf\(c\) == 0\) \{ CbDiag\([^;]*\); continue; \}/.test(hh), 'a career with no unique out row is not masked (fail closed, logged)');
must(/RhHhNoPark\(c\) \|\| RhHhPsMaskThrows\(c\)\) continue;/.test(hh) && hh.includes('static bool RhHhNoPark(Career c) { return c is ProSports && !RhHhPsOn(); }'), 'ProSports parks only with kCloudedRhHhProSports (docs/370 §130)');
// sv-clouded-proxy 1208: Career.OnStartup -> ScheduleCarpool runs inside EA's CareerManager.OnLoadFixup while the owner id is
// masked; the carpool guard must serve masked careers too, else the NRE aborts SimDescription.Fixup and PostLoadFixUp disposes the Sim
must(/sRhHhMasking\[c\] = g;/.test(hh) && /sRhOwner\.SetValue\(m\.C, m\.G\); sRhHhMasking\.Remove\(m\.C\);/.test(hh), 'masked careers are tracked for the fixup and dropped at unmask');
must(/if \(RhHhParkedOcc\(c\) \|\| sRhHhMasking\.ContainsKey\(c\)\)[^\n]*\n\s*\{\s*ulong id = RhHhLotOf\(c\);/.test(hh), 'carpool end lot comes from the row for a masked career (no NRE in the load fixup)');
must(/static void RhHhReset\(\) \{ sRhHhMasking\.Clear\(\);/.test(hh), 'mask set cleared on reset');
must(/c is ProSports && c\.OwnerDescription != null \? c\.OwnerDescription\.CreatedSim : null;\s*return s != null && s\.IsSelectable;/.test(hh), 'selectable ProSports is not masked (game-day carpool reads CareerLoc.Owner directly)');
must(/static bool RhHhPsOn\(\) \{ return RhHhOn\(\) && Instantiator\.kCloudedRhHhProSports; \}/.test(hh) && /kCloudedRhHhProSports = false;/.test(inst) && /<kCloudedRhHhProSports value="False" \/>/.test(bf), 'ProSports switch defaults off, needs the household switch');
must(/if \(c is ProSports && RhHhPsWindow\(\)\) f\.InWindow\+\+;/.test(hh), 'ProSports game-day window keeps the stadium in');
must(/RhHhPsOn\(\) && RhHhParkedOcc\(c\) \? RhHhPsLend\(c, "game-day carpool"\)/.test(hh) && /RhHhPsLend\(c, "game end"\)/.test(hh) && /RhHhPsLend\(c, "start game"\)/.test(hh), 'ProSports readers lent only when parked');
must(/try \{ EndOrig\(\); \} finally \{ RhHhUnlend\(l\); \}/.test(hh), 'ProSports lend always undone');
must(/"CreateWorkInteractionInstance", Type\.EmptyTypes, typeof\(RhHhWorkHook\)/.test(hh) && /if \(RhHhParkedOcc\(c\) && c\.OwnerDescription\.CreatedSim != null\) \{ sRhHhGuardHits\+\+; return RhHhStandIn\(c, null\); \}/.test(hh), 'work-trip choke point returns the stand-in for a parked job');
must(/while \(RhHhParkedOcc\(c\)\)/.test(hh) && /Actor\.InteractionQueue\.PushAsContinuation\(w, true\)/.test(hh), 'stand-in waits for the bind, then runs EA\'s interaction');
must(/RhHhBind\(d\)\) \{ RhHhAfterRebind\(d\);/.test(proxy), 'rebind of a parked Sim is EA\'s bind step only');
must(!/\w\.CareerLoc = /.test(hh), 'never the CareerLoc setter (clears the owner id)');
must(/"StartWorking", Type\.EmptyTypes, typeof\(RhHhStartHook\)/.test(hh) && /StartOrig\(\); RhHhCompensate/.test(hh), 'Career.StartWorking compensation hook after EA');
must(/RhHhDetach\(d, loc\); n\+\+; continue; \}/.test(live), 're-cloud parks workers before CareerLocation.Dispose');
must(/RhHhAfterRebind\(d\)/.test(proxy), 'rebind clears the parked set');
must(/"get_CareerLoc", Type\.EmptyTypes, typeof\(RhHhLocHook\)/.test(hh) && /\|\| !RhHhRhCaller\(\)\) return null;/.test(hh) && /return false;   \/\/ unknown caller: null/.test(hh), 'generic RH readers: getter hook serves only the two named frames, unknown callers keep null');
must(/name == "InRabbitHole" && d == typeof\(RabbitHole\.VisitRabbitHoleBase<>\)/.test(hh) && /name == "BeforeExitRabbitHoleAndRouteAway" && d == typeof\(RabbitHole\.RabbitHoleInteraction<,>\)/.test(hh), 'generic RH readers: frames matched on the generic definitions (mod subclasses calling base keep them)');
must(/return c != null && sRhLoc\.GetValue\(c\) == null;/.test(hh), 'parked check reads the field (no stack walk from our own code)');
must(/if \(\(!ps && !pj\) \|\| \(actor\.Occupation != null && jc == null\)\)/.test(hh) && /if \(!target\.CanBeUsedBy\(actor, false\)\) return;/.test(hh), 'car menu: EA body when nothing parked, CanBeUsedBy first otherwise');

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
// census check: every row maps to a guard that exists; the code table has exactly the census rows; unbuilt = RhHhTodo (lot stays in)
const codeRows = (hh.match(/new RhHhReader\("/g) || []).length;
must(codeRows === rows, `game table rows ${codeRows} = census rows ${rows}`);
let undef = 0;
for (const l of tsv) {
  const site = l.split('\t')[0].replace(/"/g, '');
  const at = hh.indexOf('new RhHhReader("' + site + '"');
  const g = at < 0 ? null : (hh.slice(at).match(/', (\w+)\)/) || [])[1];
  if (!g || (g !== 'null' && !new RegExp('static bool ' + g + '\\(\\)').test(hh))) { undef++; console.log('FAIL reader row without a defined guard: ' + site); }
}
must(undef === 0, 'every reader row names a defined guard');
console.log(`rhhousehold: readers ${rows}, guards built ${built}, to build ${todo} (household rows stay in until 0)`);

// mutants of the core: each must make the test fail
const core = readFileSync(join(SRC, 'CloudedRhHouseholdCore.cs'), 'utf8');
const mutants: [string, string, string][] = [
  ['unknown facts cloud', 'if (!f.Known) return', 'if (false) return'],
  ['unclassified reader clouds', 'if (!f.ReadersOk) return', 'if (false) return'],
  ['Sim at work clouds', 'if (f.AtLotOrInside > 0) return', 'if (f.AtLotOrInside > 9) return'],
  ['commute clouds', 'if (f.Commuting > 0) return', 'if (f.Commuting > 9) return'],
  ['on demand clouds', 'if (f.OnDemand > 0) return', 'if (f.OnDemand > 9) return'],
  ['game day ignored', 'if (!gameDay) return false;', 'if (gameDay) return false;'],
  ['game-day margin dropped', 'nowHour >= firstAlarmHour - kPageInMarginMinutes / 60.0', 'nowHour >= firstAlarmHour'],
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
  ['compensation over-credits start', 'long back = (long)(waitMinutes * ticksPerMinute);', 'long back = (long)(waitMinutes * ticksPerMinute * 2);'],
  ['negative start wait credited', 'if (startedTicks <= 0 || !(waitMinutes > 0) || ticksPerMinute <= 0) return startedTicks;', 'if (startedTicks <= 0 || ticksPerMinute <= 0) return startedTicks;'],
  ['leave hour not clamped', 'Math.Min(avgReachHours, kAlarmLeadMinutes / 60.0)', 'avgReachHours'],
  ['end alarm outside window', 'public const double kEndMarginMinutes = 15;', 'public const double kEndMarginMinutes = 0;'],
  ['lost minutes not capped by the wait', 'return Math.Min(lateMin, waitMinutes);', 'return lateMin;'],
  ['early arrival credited', 'if (lateMin <= 0) return 0;', 'if (false) return 0;'],
  ['midnight wrap dropped', 'if (lateMin < -12 * 60) lateMin += 24 * 60;', 'if (false) lateMin += 24 * 60;'],
  ['credit per minute not per hour', 'ratePerHour * lostMinutes / 60.0', 'ratePerHour * lostMinutes / 30.0'],
  ['beeper: bound job swallowed', 'if (!parked || !markerChanged || !queueOk) return false;', 'if (!markerChanged || !queueOk) return false;'],
  ['beeper: marker ignored', 'if (!parked || !markerChanged || !queueOk) return false;', 'if (!parked || !queueOk) return false;'],
  ['beeper: callee throw swallowed', 'return topFrame == null || topFrame == "BeeperEventHandler" || topFrame == "BeepOrig";', 'return true;'],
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

// ---- docs/370 sec. 158 occupation gate (park-all careers): core matrix + branch coverage, core mutants, game-code shape + mutants ----
const gTest = join(import.meta.dirname, 'RhGateTest.cs');
const gDeps = [join(SRC, 'CloudedRhLiveCore.cs'), join(SRC, 'CloudedCore.cs'), join(SRC, 'UnloadDesimCore.cs')];
const gBuild = (core: string, exe: string, stdio: 'inherit' | 'ignore') =>
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, gTest, core, ...gDeps], { stdio });
const gExe = join(out, 'rhgate-test.exe');
gBuild(join(SRC, 'CloudedRhGateCore.cs'), gExe, 'inherit');
execFileSync(gExe, [], { stdio: 'inherit' });
const gCore = readFileSync(join(SRC, 'CloudedRhGateCore.cs'), 'utf8');
const gCoreMutants: [string, string, string][] = [
  ['held treated as bound', 'if (state != kStParked && state != kStHeld)', 'if (state != kStParked)'],
  ['parked treated as bound', 'if (state != kStParked && state != kStHeld)', 'if (state != kStHeld)'],
  ['worker thread runs the gate', 'if (onWorker || reentry || !live)', 'if (reentry || !live)'],
  ['re-entry runs the gate', 'if (onWorker || reentry || !live)', 'if (onWorker || !live)'],
  ['not live runs the gate', 'if (onWorker || reentry || !live)', 'if (onWorker || reentry)'],
  ['held not put back', 'int a = state == kStHeld ? kUnhold : kNone;', 'int a = kNone;'],
  ['parked unheld', 'int a = state == kStHeld ? kUnhold : kNone;', 'int a = kUnhold;'],
  ['need ignored', 'if (!need) {', 'if (false) {'],
  ['no page-in', 'return a | kPageIn;', 'return a;'],
  ['household add into NPC households pages in', 'if (entry == kEnHouseholdAdd) return targetIsPlayer;', 'if (entry == kEnHouseholdAdd) return true;'],
  ['household creation skipped', 'return scope == CloudedRhLiveCore.kHousehold || windowDue;', 'return windowDue;'],
  ['NPC creation storms', 'return scope == CloudedRhLiveCore.kHousehold || windowDue;', 'return true;'],
  ['unknown entry pages in', 'return entry >= 0 && entry < kEntries;', 'return true;'],
  ['bind before the building is made', 'return buildingReady ? kBind : kLend;', 'return kBind;'],
  ['never binds', 'return buildingReady ? kBind : kLend;', 'return kLend;'],
];
let gKilled = 0;
for (const [name, from, to] of gCoreMutants) {
  if (!gCore.includes(from)) { console.log('FAIL gate core mutant anchor missing: ' + name); process.exit(1); }
  const mf = join(out, 'CloudedRhGateCore.mutant.cs'), me = join(out, 'rhgate-mutant.exe');
  writeFileSync(mf, gCore.replace(from, to));
  gBuild(mf, me, 'ignore');
  try { execFileSync(me, [], { stdio: 'ignore' }); console.log('FAIL gate core mutant survived: ' + name); } catch { gKilled++; }
}

// game code: text pins (the game DLLs are not loadable here); each game mutant must break at least one pin
type Src = { hh: string; live: string; proxy: string; gate: string; recloud: string; born: string };
const lf = (t: string) => t.replace(/\r\n/g, '\n');
const srcNow: Src = {
  hh: lf(hh), live: lf(live), proxy: lf(proxy),
  gate: lf(readFileSync(join(SRC, 'CloudedRhGate.cs'), 'utf8')),
  recloud: lf(readFileSync(join(SRC, 'CloudedRecloud.cs'), 'utf8')),
  born: lf(readFileSync(join(SRC, 'CloudedBorn.cs'), 'utf8')),
};
const before = (code: string, entry: string, orig: string) =>
  new RegExp('List<RhHhLent> \\w+ = RhGate\\([^;]*CloudedRhGateCore\\.' + entry + '[^;]*\\);[^\\n]*\\n\\s*(\\{[^\\n]*\\n\\s*)?try \\{ (return )?' + orig + '\\(').test(code);
function gatePins(x: Src): string[] {
  const bad: string[] = [];
  const pin = (ok: boolean, what: string) => { if (!ok) bad.push(what); };
  // the gate runs before EA's body at every change entry (a gate after the body would let EA drop / misread the career)
  pin(before(x.gate, 'kEnAcquire', 'AcqOrig'), 'AcquireOccupation gated before EA');
  pin(before(x.gate, 'kEnLeave', 'LeaveOrig'), 'Career.LeaveJob gated before EA');
  pin(before(x.gate, 'kEnLevel', 'PromOrig') && before(x.gate, 'kEnLevel', 'DemOrig') && before(x.gate, 'kEnLevel', 'XpOrig'), 'promote / demote / level-up gated before EA');
  pin(before(x.gate, 'kEnHouseholdAdd', 'AddOrig'), 'Household.Add gated before EA');
  pin(/List<RhHhLent> l = RhGate\(d, CloudedRhGateCore\.kEnActiveChange, true\);[\s\S]{0,200}try \{ ActiveOrig\(newHousehold, bForce\); \}/.test(x.gate), 'active household change gated before EA');
  pin(/RhGate\(RhCmOwner\(cm\), CloudedRhGateCore\.kEnAssignJob, false\), p = RhHhLendPeers\(cm\);\s*try \{ return JobOrig\(c\); \}/.test(x.hh), 'AssignJob gated before EA');
  pin(/RhGate\(RhCmOwner\(cm\), CloudedRhGateCore\.kEnAssignSchool, false\), p = RhHhLendPeers\(cm\);\s*try \{ return SchoolOrig\(school\); \}/.test(x.hh), 'AssignSchool gated before EA');
  pin(/RhGate\(d, CloudedRhGateCore\.kEnDescSchool, false\);[^\n]*\n\s*try\s*\{[\s\S]{0,400}return AssignOrig\(debugCreateCareer\);/.test(x.hh), 'SimDescription.AssignSchool gated before EA');
  pin(/CreateOrig\(\);\s*Sim s = \(Sim\)\(object\)this;\s*RhHhUnlend\(RhGate\(s\.SimDescription, CloudedRhGateCore\.kEnCreation, false\)\);/.test(x.gate), 'creation gate after EA (wake -> FixHook -> gate)');
  for (const m of ['AcquireOccupation', 'LeaveJob', 'PromoteIfShould', 'DemoteSim', 'LevelUp', 'Add', 'CheckForChangeInActiveHousehold', 'OnCreation'])
    pin(new RegExp('Patch\\([^;]*"' + m + '"').test(x.gate), 'gate hook installed: ' + m);
  pin(/static bool RhParkOn\(\) \{ return Instantiator\.kCloudedRabbitHoleHold && sRhHhReadersOk && RhGateOk\(\); \}/.test(x.gate), 'park needs every gate hook (fail closed)');
  pin(/RhGateInstall\(\);/.test(x.hh), 'gate installed with the reader guards');
  // never a drop: worker / re-entry yields, unhold only fills an empty slot
  pin(/CloudedRhGateCore\.Gate\(st, GameStates\.IsLiveState, OnWorker\(\), sRhGating, need\)/.test(x.gate), 'gate yields off thread / re-entry / outside live');
  pin(/if \(cur == null\) \{ fi\.SetValue\(cm, o\); any = true; \}/.test(x.gate), 'unhold never overwrites a slot');
  pin(/sRhGating = true;[\s\S]{0,1200}finally \{ sRhGating = false; \}/.test(x.gate), 're-entry flag always cleared');
  // scope: household / selected / unknown = household; the household rule needs its switch; Household.Add target
  pin(/if \(!RhHhOn\(\) && RhScope\(d\) == CloudedRhLiveCore\.kHousehold\) return "rabbit hole bound job";/.test(x.hh), 'household parked lot stays in without the household switch');
  pin(/if \(!RhHhOn\(\) && RhScope\(d\) == CloudedRhLiveCore\.kHousehold\) return false;/.test(x.hh), 'household re-cloud refused without the household switch');
  pin(/act == null \|\| act == me\);   \/\/ no active household = unknown = player/.test(x.gate), 'Household.Add: player household or unknown = household');
  pin(/RhScope\(kv\.Key\) != CloudedRhLiveCore\.kUnseen \|\| sRhHhParked\.ContainsKey\(kv\.Key\)\) \{ string hw = RhHhMust\(kv\.Key, o\);/.test(x.live), 'parked NPCs follow the facts rule (no creation storm)');
  // every scope parks; mask add / remove; owner record
  pin(/if \(c == null \|\| c\.OwnerDescription == null\) continue;\s*ObjectGuid g = \(ObjectGuid\)sRhOwner\.GetValue\(c\);/.test(x.hh) && !/OwnerDescription\) == CloudedRhLiveCore\.kUnseen/.test(x.hh), 'mask: every scope');
  pin(/sRhHhMasking\[c\] = g;/.test(x.hh), 'mask add recorded');
  pin(/sRhOwner\.SetValue\(m\.C, m\.G\); sRhHhMasking\.Remove\(m\.C\);/.test(x.hh), 'mask removed with the id restore');
  pin(/if \(sRhParkLot\.TryGetValue\(c, out rec\)\) return rec;/.test(x.hh) && /rec = RhRecLot\(og\);\s*if \(rec != 0\) \{ sRhParkLot\[c\] = rec; return rec; \}/.test(x.hh), 'owner record read first (no one-building limit)');
  pin(/sRhParkLot\[c\] = owner\.LotCurrent\.LotId;/.test(x.hh), 'detach writes the owner record');
  pin(!/c\.Locations\.Count == 1/.test(x.hh), 'no one-building limit at re-cloud park');
  // G5: refusal + detach in one function, called before every rabbit-hole page-out
  pin(/string r = RhRecloudRefusal\(lot\);\s*if \(r != null\) return r;\s*RhRecloudDetach\(lot\);\s*return null;/.test(x.live), 'RhRecloudGate: refusal before detach');
  pin(/if \(why == null\) why = RhRecloudGate\(lot\);/.test(x.recloud), 'RcOut calls RhRecloudGate before the page-out');
  pin(/\n        static int RhRecloudDetach\(Lot lot\)/.test(x.live) && (Object.values(x).join('\n').match(/RhRecloudDetach\(lot\);/g) || []).length === 1, 'RhRecloudDetach is private and has exactly one caller (RhRecloudGate)');
  // G4 active careers pinned
  pin(/AcScanBegin\(\);/.test(x.born) && /if \(r == CloudedCore\.kCloudable\) r = AcMust\(id\);/.test(x.born), 'active-career lots pinned in the scan');
  pin(/if \(o == null \|\| !o\.IsActive\) continue;\s*ulong id = o\.ActiveCareerLotID;/.test(x.gate), 'active-career lot read from EA (household + instantiated)');
  // follow-up 1: household active-career lots stay in under every switch config (no switch gate before the scan)
  pin(/static void AcScanBegin\(\)\s*\{\s*sAcLots\.Clear\(\);\s*try\s*\{/.test(x.gate), 'active-career pin runs whenever clouding is on (no switch gate)');
  return bad;
}
const gNow = gatePins(srcNow);
for (const b of gNow) { fails++; console.log('FAIL gate pin: ' + b); }
const gGameMutants: [keyof Src, string, string, string][] = [
  ['gate', 'delete the acquire gate', 'List<RhHhLent> l = RhGate(RhCmOwner((CareerManager)(object)this), CloudedRhGateCore.kEnAcquire, false);', 'List<RhHhLent> l = null;'],
  ['gate', 'delete the leave gate', 'List<RhHhLent> l = RhGate(((Career)(object)this).OwnerDescription, CloudedRhGateCore.kEnLeave, false);', 'List<RhHhLent> l = null;'],
  ['gate', 'delete the household-add gate', 'List<RhHhLent> l = RhGate(simDescription, CloudedRhGateCore.kEnHouseholdAdd,', 'List<RhHhLent> l = RhNo(simDescription, CloudedRhGateCore.kEnHouseholdAdd,'],
  ['gate', 'delete the active-household gate', 'List<RhHhLent> l = RhGate(d, CloudedRhGateCore.kEnActiveChange, true);', 'List<RhHhLent> l = null;'],
  ['gate', 'delete the creation gate', 'RhHhUnlend(RhGate(s.SimDescription, CloudedRhGateCore.kEnCreation, false));', ''],
  ['hh', 'delete the assign-job gate', 'RhGate(RhCmOwner(cm), CloudedRhGateCore.kEnAssignJob, false)', 'null'],
  ['hh', 'delete the desc-school gate', 'List<RhHhLent> l = RhGate(d, CloudedRhGateCore.kEnDescSchool, false);', 'List<RhHhLent> l = null;'],
  ['gate', 'rebind after the EA body (leave)', 'List<RhHhLent> l = RhGate(((Career)(object)this).OwnerDescription, CloudedRhGateCore.kEnLeave, false);\n                try { LeaveOrig(showTNS, reason); } finally { RhHhUnlend(l); }', 'LeaveOrig(showTNS, reason);\n                RhHhUnlend(RhGate(((Career)(object)this).OwnerDescription, CloudedRhGateCore.kEnLeave, false));'],
  ['gate', 'rebind after the EA body (acquire)', 'List<RhHhLent> l = RhGate(RhCmOwner((CareerManager)(object)this), CloudedRhGateCore.kEnAcquire, false);\n                try { return AcqOrig(p); } finally { RhHhUnlend(l); }', 'bool r = AcqOrig(p); RhHhUnlend(RhGate(RhCmOwner((CareerManager)(object)this), CloudedRhGateCore.kEnAcquire, false)); return r;'],
  ['gate', 'creation gate before FixHook', 'CreateOrig();\n                Sim s = (Sim)(object)this;\n                RhHhUnlend(RhGate(s.SimDescription, CloudedRhGateCore.kEnCreation, false));', 'Sim s = (Sim)(object)this;\n                RhHhUnlend(RhGate(s.SimDescription, CloudedRhGateCore.kEnCreation, false));\n                CreateOrig();'],
  ['hh', 'invert the scope test (household rule)', 'if (!RhHhOn() && RhScope(d) == CloudedRhLiveCore.kHousehold) return "rabbit hole bound job";', 'if (!RhHhOn() && RhScope(d) != CloudedRhLiveCore.kHousehold) return "rabbit hole bound job";'],
  ['hh', 'invert the scope test (re-cloud park)', 'if (!RhHhOn() && RhScope(d) == CloudedRhLiveCore.kHousehold) return false;', 'if (!RhHhOn() && RhScope(d) != CloudedRhLiveCore.kHousehold) return false;'],
  ['gate', 'invert the scope test (household add)', 'act == null || act == me);', 'act != null && act != me);'],
  ['hh', 'park household scope only again', 'if (c == null || c.OwnerDescription == null) continue;', 'if (c == null || c.OwnerDescription == null || RhScope(c.OwnerDescription) == CloudedRhLiveCore.kUnseen) continue;'],
  ['hh', 'drop the mask add', 'sRhHhMasking[c] = g;', ''],
  ['hh', 'drop the mask remove', 'sRhOwner.SetValue(m.C, m.G); sRhHhMasking.Remove(m.C);', 'sRhOwner.SetValue(m.C, m.G);'],
  ['hh', 'skip the owner record (read)', 'if (sRhParkLot.TryGetValue(c, out rec)) return rec;', ''],
  ['hh', 'skip the owner record (mark lookup)', 'if (rec != 0) { sRhParkLot[c] = rec; return rec; }', ''],
  ['hh', 'skip the owner record (detach)', 'sRhParkLot[c] = owner.LotCurrent.LotId;', ''],
  ['live', 'remove the refusal', 'string r = RhRecloudRefusal(lot);\n            if (r != null) return r;\n            RhRecloudDetach(lot);', 'RhRecloudDetach(lot);'],
  ['recloud', 'remove the re-cloud gate call', 'if (why == null) why = RhRecloudGate(lot);', ''],
  ['gate', 'unhold overwrites a taken slot', 'if (cur == null) { fi.SetValue(cm, o); any = true; }', 'if (true) { fi.SetValue(cm, o); any = true; }'],
  ['gate', 'gate runs off the sim thread', 'OnWorker(), sRhGating, need)', 'false, sRhGating, need)'],
  ['gate', 'gate re-enters', 'OnWorker(), sRhGating, need)', 'OnWorker(), false, need)'],
  ['gate', 'park without the gate hooks', 'sRhHhReadersOk && RhGateOk(); }', 'sRhHhReadersOk; }'],
  ['gate', 'active-career pin behind the hold switch', 'sAcLots.Clear();', 'sAcLots.Clear();\n            if (!Instantiator.kCloudedRabbitHoleHold) return;'],
  ['gate', 'active-career pin behind the household switch', 'sAcLots.Clear();', 'sAcLots.Clear();\n            if (!RhHhOn()) return;'],
  ['born', 'active-career pin dropped', 'if (r == CloudedCore.kCloudable) r = AcMust(id);', ''],
  ['live', 'parked NPC storms at creation', ' || sRhHhParked.ContainsKey(kv.Key)) { string hw', ') { string hw'],
];
let gGameKilled = 0;
for (const [f, name, from, to] of gGameMutants) {
  const src = srcNow[f].replace(/\r\n/g, '\n');
  if (!src.includes(from)) { console.log('FAIL gate game mutant anchor missing: ' + name); fails++; continue; }
  const m: Src = { ...srcNow, [f]: src.replace(from, to) };
  if (gatePins(m).length > gNow.length) gGameKilled++; else console.log('FAIL gate game mutant survived: ' + name);
}
console.log(`rhgate: pins ${gNow.length ? 'FAIL' : 'ok'}, core mutations killed ${gKilled}/${gCoreMutants.length}, game mutations killed ${gGameKilled}/${gGameMutants.length}`);
if (fails || gKilled !== gCoreMutants.length || gGameKilled !== gGameMutants.length) process.exit(1);

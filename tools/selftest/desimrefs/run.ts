// Offline self-check of the dead-reference scrub of removed NPC bodies (mods/ts3fixes/src/DesimRefsCore.cs + DesimRefs.cs,
// docs/handoff/desim-dead-refs-fix-1213.md). Windows (.NET Framework csc), or TS3_CSC on Linux.
//   node tools/selftest/desimrefs/run.ts            rules, the field walk, source shape
//   node tools/selftest/desimrefs/run.ts --mutate   each mutation must FAIL (prints which survived)
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });

function run(core: string, tag: string): boolean {
  const c = join(out, `desimrefs-core${tag}.cs`), exe = join(out, `desimrefs-test${tag}.exe`);
  writeFileSync(c, core);
  try {
    execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'DesimRefsTest.cs'), c], { stdio: tag ? 'ignore' : 'inherit' });
    execFileSync(exe, [], { stdio: tag ? 'ignore' : 'inherit' }); return true;
  } catch { return false; }
}

const core = readFileSync(join(SRC, 'DesimRefsCore.cs'), 'utf8');
const dh = readFileSync(join(SRC, 'DesimRefs.cs'), 'utf8'), ud = readFileSync(join(SRC, 'UnloadDesim.cs'), 'utf8');
const ft = readFileSync(join(SRC, 'FarTake.cs'), 'utf8'), t4 = readFileSync(join(SRC, 'FarSimT4.cs'), 'utf8');
const inst = readFileSync(join(SRC, 'Instantiator.cs'), 'latin1'), fx = readFileSync(join(SRC, 'Fixes.cs'), 'latin1'), born = readFileSync(join(SRC, 'CloudedBorn.cs'), 'latin1');
const body = (src: string, from: string, to: string) => src.slice(src.indexOf(from), src.indexOf(to, src.indexOf(from) + 1));
const fade = body(ud, 'static void UdFade(Sim s)', '\n        }\n');   // to the method's end (the next member differs per branch)
const scrub = body(dh, 'static void DhScrub(Sim s)', 'static void DhTick()'), tick = body(dh, 'static void DhTick()', 'static bool DhNames(');
const report = body(dh, 'static void DhReport(', 'static void DhTick()');
const clean = body(dh, 'static void DhClean()', 'static bool DhKeeps('), census = dh.slice(dh.indexOf('static string DhCensus()'));
const shape: [string, boolean][] = [
  ['switches: both default off, both mapped', ['kDesimRefs', 'kDesimSitKeep'].every(k => inst.includes(`public static bool ${k} = false;`)) && fx.includes('case "desimrefs": return Instantiator.kDesimRefs;') && fx.includes('case "desimsitkeep": return Instantiator.kDesimSitKeep;')],
  ['switch: off = nothing read or cleared at the fade, nothing cleared after the dispose', scrub.indexOf('if (!DhOn()) { DhPendAdd(s, null); return; }') > 0 && scrub.indexOf('if (!DhOn()) { DhPendAdd(s, null); return; }') < scrub.indexOf('UdPlayer(s)') && tick.includes('bool on = DhOn();') && tick.indexOf('if (on)\n') > 0 && tick.indexOf('if (on)\n') < tick.indexOf('DH.Scrub(') && tick.indexOf('DhTimersEnd(hit, ref kept);') < tick.indexOf('DhReport(') && tick.split('DH.Scrub(').length === 3 && tick.split('DhTimersEnd(').length === 2],
  ['gone: a situation that still runs is never written (desimsitkeep keeps the body)', tick.includes('foreach (Situation x in p.Running) if (DhStored(x)) DH.Scrub(x, hit, true, ref n, ref kept, null);') && tick.includes('foreach (Situation x in all) if (DhStored(x)) DH.Scrub(x, hit, true, ref n, ref kept, null);')],
  ['detection: one DEADREF line per holder field after the dispose, fix on or off, read only', tick.includes('DhReport(s, name, on, player, all);') && tick.indexOf('DhReport(s, name, on, player, all);') > tick.indexOf('DhTimersEnd(') && report.includes('DH.DeadRefLine(fix, player, state, e.Key, e.Value, name)') && report.includes('DH.Scrub(x, hit, false, ref n, ref none, DhStored(x) ? stored : run);') && !report.includes(', true, ref') && !report.includes('RemoveAlarm') && report.includes('DhNodeTimers(true)') && core.includes('public const string kDeadRef = "desimrefs: DEADREF ";')],
  ['switch: the keep rule needs its switch and the stub', dh.includes('static bool DhKeepOn() { return ShortcutOn("desimsitkeep") && UdOn(); }') && dh.includes('if (!DhKeepOn()) return false;')],
  ['fade: the stub scrubs after its scope refusal and before the reset and fade', fade.indexOf('if (UdPlayer(s))') >= 0 && fade.indexOf('if (UdPlayer(s))') < fade.indexOf('DhScrub(s);') && fade.indexOf('DhScrub(s);') < fade.indexOf('s.SetObjectToReset();')],
  ['fade: the far take scrubs before its fade', ft.indexOf('DhScrub(s);') > 0 && ft.indexOf('DhScrub(s);') < ft.indexOf('s.FadeOut(false, true);', ft.indexOf('DhScrub(s);')) && ft.indexOf('if (UdPlayer(s)) { UhCount(UhMust0);') < ft.indexOf('DhScrub(s);')],
  ['fade: the T4 demote scrubs before its destroy', /DhScrub\(s\);[^\n]*\n\s*s\.Destroy\(\);/.test(t4)],
  ['scope: the scrub asks UdPlayer itself and clears nothing for a household, selected or unknown Sim', scrub.includes('bool player = UdPlayer(s);') && scrub.includes('if (DH.AtFade(true, player) != DH.kClear) { DhAdd(kDhHh, 1); return; }')],
  ['scope: a destroyed object is judged by its description, unreadable = household', dh.includes('return x.HasBeenDestroyed ? IsPlayerDesc(d) : IsPlayerSim(x);') && /if \(d == null\) return true;[\s\S]{0,160}catch \(Exception\) \{ return true; \}/.test(body(dh, 'static bool DhPlayer(Sim x)', 'static FieldInfo sDhGroups'))],
  ['scope: the pass after the dispose asks the scope again (a switch to that family)', tick.includes('bool player = DhPlayer(s);') && tick.includes('DH.AtFade(DhNames(o, s), player)')],
  ['fade: running situations are only read, stored ones written', /if \(DhStored\(x\)\) \{ DH\.Scrub\(x, hit, true, ref stored, ref kept, null\); continue; \}\s*int n = 0;\s*DH\.Scrub\(x, hit, false,/.test(scrub)],
  ['stored: off EA\'s list or exited; unreadable = EA\'s', dh.includes('return DH.Stored(!r.SituationExited && Situation.sAllSituations.Contains(r));') && /catch \(Exception\) \{ return false; \}   \/\/ unreadable: EA's/.test(dh)],
  ['timers: ended through EA\'s RemoveAlarm, only by the orphan rule', dh.includes('if (!DH.OrphanTimer(true, t.HasOwner, a == DH.kClear)) continue;') && dh.includes('AlarmManager.Global.RemoveAlarm(t.Handle);') && dh.indexOf('if (a == DH.kHousehold) { kept++; continue; }') < dh.indexOf('AlarmManager.Global.RemoveAlarm(t.Handle);')],
  ['clean: once per load, live mode, an active household, no save or travel', tick.includes('if (on && sDhCleanDue && sCbWorldStarted && Household.ActiveHousehold != null && GameStates.IsLiveState && !GameStates.IsTravelling && !SaveInProgress())') && dh.includes('sDhCleanDue = true;') && ud.includes('DsReset(); DhReset();')],
  ['clean: destroyed objects only, stored situations only', clean.includes('if (DhStored(x)) { stored++; DH.Scrub(x, DhDead, true, ref n, ref kept, null); }') && dh.includes('return x == null || !x.HasBeenDestroyed ? DH.kLeave : DH.AtClean(true, DhPlayer(x));')],
  ['tick: polled each frame with the stub\'s tick', /try \{ DhTick\(\); \}[^\n]*\n\s*(try \{ DsHouseholdTick\(\); \}[^\n]*\n\s*)?UhTick\(\);/.test(ud)],
  ['keep: asked where the stub decides who is odd', ud.includes('|| UdTied(s) || DhKeeps(s);') && dh.includes('if (!DH.KeepsBody(true, false, !root.SituationExited, root is GroupInteractionSituation, n > 0)) continue;')],
  ['keep: unreadable = keeps its body', /catch \(Exception\) \{ DhAdd\(kDhErrors, 1\); return true; \}/.test(body(dh, 'static bool DhKeeps(Sim s)', 'static string DhCensus()'))],
  ['census: read only, both switches may be off, wired as a harness op', !census.includes(', true, ref') && !census.includes('RemoveAlarm') && !census.includes('if (!DhOn()') && born.includes('if (op == "desimrefs") return DhCensus();')],
  ['counters: the reserved block', dh.includes('const int kDh = 9345;') && dh.includes('static readonly int[] sDhN = new int[10];')],
  ['no save data: nothing persistable, no save hook', !/Persistable|SaveGame|sSaveBarrier|SbRunOnce|CslPageIn/.test(dh.replace(/^\s*\/\/.*$/gm, ''))],
];
let bad = 0;
for (const [name, ok] of shape) if (!ok) { bad++; console.log('FAIL shape: ' + name); }

const mutants: [string, string, string][] = [
  ['fade clears a household Sim', 'return !same ? kLeave : player ? kHousehold : kClear;', 'return !same ? kLeave : kClear;'],
  ['fade clears any Sim', 'return !same ? kLeave : player ? kHousehold : kClear;', 'return player ? kHousehold : kClear;'],
  ['clean clears live Sims', 'return !destroyed ? kLeave : player ? kHousehold : kClear;', 'return player ? kHousehold : kClear;'],
  ['clean clears household objects', 'return !destroyed ? kLeave : player ? kHousehold : kClear;', 'return !destroyed ? kLeave : kClear;'],
  ['running counts as stored', 'return !rootOnEaList;', 'return true;'],
  ['keep ignores the switch', 'return on && !player && running && !conversation && named;', 'return !player && running && !conversation && named;'],
  ['keep counts conversations', 'return on && !player && running && !conversation && named;', 'return on && !player && running && named;'],
  ['keep counts exited situations', 'return on && !player && running && !conversation && named;', 'return on && !player && !conversation && named;'],
  ['gone pass before the dispose', 'if (destroyed && !descStillHasIt) return kGoneRun;', 'if (destroyed) return kGoneRun;'],
  ['gone pass never drops', 'return ageS > kGoneMaxS ? kGoneDrop : kGoneWait;', 'return kGoneWait;'],
  ['timer with an owner ended', 'return nodeCallback && !alarmHasOwner && nodeOwnerHit;', 'return nodeCallback && nodeOwnerHit;'],
  ['timer of another Sim ended', 'return nodeCallback && !alarmHasOwner && nodeOwnerHit;', 'return nodeCallback && !alarmHasOwner;'],
  ['count-only writes a field', 'if (a == kClear) { n++; if (write) f.SetValue(holder, null); }', 'if (a == kClear) { n++; f.SetValue(holder, null); }'],
  ['count-only writes a list', 'if (!write) continue;', ''],
  ['household list item removed', 'if (a == kHousehold) { k++; continue; }\n                if (a != kClear) continue;\n                n++;\n                if (!write) continue;', 'if (a == kLeave) continue;\n                n++;\n                if (!write) continue;'],
  ['array shrinks or throws', 'if (l.IsFixedSize) l[i] = null; else l.RemoveAt(i);', 'l.RemoveAt(i);'],
  ['pair items skipped', 'if (!t.IsGenericType || !t.Name.StartsWith("Pair`")) return kLeave;', 'return kLeave;'],
  ['map values skipped', 'if (a == kLeave) a = Item(e.Value, decide);', ''],
  ['map entries never removed', 'if (write && drop != null) foreach (object key in drop) d.Remove(key);', ''],
  ['detection line loses the fix flag', '"fix=" + (fix ? 1 : 0)', '"fix=1"'],
  ['detection line calls a household Sim an NPC', '(player ? "household" : "npc")', '"npc"'],
  ['detection line loses the field', 'key.Substring(dot + 1)) + " n="', 'key.Substring(0, dot)) + " n="'],
  ['base fields skipped', 'x != typeof(object); x = x.BaseType)', 'x != typeof(object); x = null)'],
];
const lf = core.replace(/\r\n/g, '\n');
if (process.argv.includes('--mutate')) {
  let survived = 0;
  for (const [name, from, to] of mutants) {
    if (lf.split(from).length !== 2) { survived++; console.log(`mutant not applicable (text not unique): ${name}`); continue; }
    if (run(lf.replace(from, () => to), '-mut')) { survived++; console.log(`SURVIVED: ${name}`); }
  }
  console.log(`desimrefs mutants: ${mutants.length - survived}/${mutants.length} killed`);
  process.exit(survived ? 1 : 0);
}
for (const [name, from] of mutants) if (lf.split(from).length !== 2) { bad++; console.log('FAIL mutant text not unique: ' + name); }
const ok = run(core, '');
console.log(`desimrefs shape: ${shape.length - bad}/${shape.length} ok, ${mutants.length} mutants listed`);
process.exit(ok && !bad ? 0 : 1);

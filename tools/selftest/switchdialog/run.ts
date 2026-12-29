// Offline self-check: the autopilot's "Switch anyway?" rule matches ts3fixes' question and auto_dialog keeps its expect guard.
//   node tools/selftest/switchdialog/run.ts
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const read = (p: string): string => readFileSync(join(ROOT, p), 'utf8');
const agent = read('mods/ts3agent/src/plugin/Handlers/HarnessHandlers.cs');
const question = /Question\(string name\)\s*\{\s*return name \+ "([^"]+)";/.exec(read('mods/ts3fixes/src/CloudedPlayPickCore.cs'))![1].toLowerCase();

const rule = /new\[\] \{ new\[\] \{ "(could not be loaded[^"]*)" \}, new\[\] \{ "no" \} \}/.exec(agent);
assert.ok(rule, 'kDialogRules row missing or its button is not only "no"');
assert.ok(question.includes(rule[1]), 'rule text is not in CloudedPlayPickCore.Question');
assert.ok(question.includes('switch anyway?'));
const guard = agent.indexOf('dialog is not the expected one, nothing clicked');
assert.ok(guard > 0 && guard < agent.indexOf('AnswerLifetimeWish(modal, r)) return r'), 'expect guard must run before every answer path');
// the only dialog of the family switch is the question
assert.ok(!/SimpleMessageDialog|Switch not made/.test(read('mods/ts3fixes/src/CloudedFamilySwitch.cs')), 'second dialog');
// a caller that cannot sleep: queued as a task on EA's own method, before EA's switch, and never re-queued from a task
const fsw = read('mods/ts3fixes/src/CloudedFamilySwitch.cs').replace(/^\s*\/\/ mutant:.*$/gm, '');   // a marker quotes the code
assert.ok(fsw.includes('if (canSleep) sFsDeferred = false;') && fsw.includes('GetMethod("SwitchToClick"') && fsw.includes('new Sims3.Gameplay.OneShotFunctionTask(click)'));
const hook = fsw.indexOf('FsDefer((object)this))) return;');
assert.ok(hook > 0 && hook < fsw.indexOf('try { ClickOrig();'), 'deferred click must return before EA\'s switch');
// EA can yield between our check and ActivateSim: a destroyed or fading Sim is no body, and ActivateSim checks again (our switches only)
const body = (t: string): string[] => [
  t.includes('EaCanBe(DsHasSim(d) && !DsFades(d), d.IsNeverSelectable)') ? '' : 'a fading Sim counts as a body',
  t.includes('if (s == null || !DsHasSim(d) || DsFades(d)) continue;') ? '' : 'a placed body that is gone counts',
  /static bool FsBodyThere\(Lot lot\)\s*\{\s*if \(!FsSettle\(lot\)\) return true;/.test(t) ? '' : 'fades not ended before the body check',
  /k < kFsDisposeTicks && FsDying\(lot\)[\s\S]{0,120}CheckYieldingContext\(false\)\) return false;\s*SaveSleep\(0\);/.test(t) ? '' : 'Dispose wait has no ceiling',
  t.includes('sFsGoing != 0 && household.HouseholdId == sFsGoing') && t.includes('return ActOrig(household, lot);') ? '' : 'other ActivateSim callers are not EA\'s, or EA\'s code is skipped',
  /FsBeforeActivate\(household\);\s*Sim old = FsKeepOld\(household\);\s*if \(old != null\) return old;\s*\}\s*return ActOrig/.test(t) ? '' : 'EA gets a family with no body to select',
  t.includes('if (home == null || FsHasBody(home, true)) return null;') && t.includes('old == null || old.HasBeenDestroyed || old.LotHome == null) return null;') && /LotManager\.UnlockActiveLot\(\);\s*return old;/.test(t) ? '' : 'old family kept wrongly, or the new lot stays locked',
  t.includes('if (FsDying(lot) && FsSettle(lot) && (FsHasBody(lot, false) || FsPlaceOne(lot, false))) return true;') ? '' : 'no second try after a slow fade',
  t.includes('"ActivateSim", new Type[] { typeof(Household), typeof(Lot) }') && t.includes('sFsGoing = household;') ? '' : 'ActivateSim not hooked for the Edit Town switch',
  t.includes('if (!done) FsNotSwitching();') && t.includes('IsSwitchingHouseholds = false') ? '' : 'IsSwitchingHouseholds stays set after a throw',
].filter(Boolean);
assert.deepEqual(body(fsw), []);
for (const [from, to] of [
  ['DsHasSim(d) && !DsFades(d), d.Is', 'd.CreatedSim != null, d.Is'],                 // mutant: EA's test, as before
  ['if (s == null || !DsHasSim(d) || DsFades(d)) continue;', 'if (s == null) continue;'], // mutant: any returned Sim
  ['if (!FsSettle(lot)) return true;', ''],                                              // mutant: no fade end
  ['k < kFsDisposeTicks && ', ''],                                                       // mutant: unbounded wait
  ['sFsGoing != 0 && household.HouseholdId == sFsGoing', 'true'],                       // mutant: every caller
  ['sFsGoing = household;', ''],                                                        // mutant: hook never armed
  ['if (!done) FsNotSwitching();', ''],                                                  // mutant: flag left set
]) { assert.ok(fsw.includes(from), 'mutant anchor ' + from); assert.ok(body(fsw.replace(from, to)).length > 0, 'mutant survived: ' + from); }
assert.equal(read('mods/ts3fixes/src/CloudedPlayPick.cs').split('FsGoing(lot); play();').length - 1, 2, 'picker arms the ActivateSim check');
console.log('switchdialog: OK');

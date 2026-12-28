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
const fsw = read('mods/ts3fixes/src/CloudedFamilySwitch.cs');
assert.ok(fsw.includes('if (canSleep) sFsDeferred = false;') && fsw.includes('GetMethod("SwitchToClick"') && fsw.includes('new Sims3.Gameplay.OneShotFunctionTask(click)'));
const hook = fsw.indexOf('FsDefer((object)this))) return;');
assert.ok(hook > 0 && hook < fsw.indexOf('try { ClickOrig(); }'), 'deferred click must return before EA\'s switch');
console.log('switchdialog: OK');

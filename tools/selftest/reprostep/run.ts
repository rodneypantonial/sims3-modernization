// Which handler a repro step goes to in tools/harness/profile-world.ts. That script runs the game as soon as it is loaded, so
// this takes its `const call = ...;` dispatch out of the file and runs it with stand-in handlers.
//   node tools/selftest/reprostep/run.ts
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { stripTypeScriptTypes } from 'node:module';
import { valueWindowStep } from '../../harness/fixes-require.ts';
import { untilMet } from '../../harness/repro-loop.ts';

const src = readFileSync(join(import.meta.dirname, '..', '..', 'harness', 'profile-world.ts'), 'utf8').replaceAll('\r\n', '\n');
const code = /^  const call = (\(\) => s\.cmd === 'native_set'[\s\S]*?);$/m.exec(src)?.[1];
assert.ok(code, 'profile-world.ts: the step dispatch (const call = ...) was not found');
const NAMES = ['s', 'nativeSet', 'nativeWindowStep', 'get', 'nativeMarks', 'valueWindowStep', 'readFileSync', 'NLOG', 'ag', 'valueMarks', 'gifStep'];
const run = new Function(...NAMES, `return (${stripTypeScriptTypes(`(${code})`)})();`);
const nm = new Map(), vm = new Map();
const go = (s: any) => run(s, () => ['native_set'], (_s: any, read: () => string, m: unknown) => ['native', read(), m === nm], (p: string) => `get ${p}`, nm,
  (_s: any, io: any, m: unknown) => ['value', io.log(), io.ag('time')[1], m === vm], (f: string, enc: string) => `${f} ${enc}`, 'the log', (cmd: string, _a: unknown, ms?: number) => ['agent', cmd, ms], vm, () => ['gif']);

assert.deepEqual(go({ cmd: 'native_set' }), ['native_set']);
for (const cmd of ['native_mark', 'native_check']) assert.deepEqual(go({ cmd }), ['native', 'get native', true], cmd);
for (const cmd of ['value_mark', 'value_check']) assert.deepEqual(go({ cmd }), ['value', 'the log latin1', 'time', true], cmd);
for (const cmd of ['gif_begin', 'gif_label', 'gif_end']) assert.deepEqual(go({ cmd }), ['gif'], cmd);
assert.deepEqual(go({ cmd: 'sim_where' }), ['agent', 'sim_where', undefined]);
assert.deepEqual(go({ cmd: 'spawn_sims' }), ['agent', 'spawn_sims', 30000]);
assert.deepEqual(go({ cmd: 'spawn_sims', timeoutS: 5 }), ['agent', 'spawn_sims', 5000]);
// both runners fail a step whose verdict is not the one the repro's "expect" names (the rule itself: fixes-require.ts verdictFail)
const code2 = (f: string) => readFileSync(join(import.meta.dirname, '..', '..', 'harness', f), 'utf8').replace(/^\s*\/\/.*$/gm, '');
assert.match(code2('profile-world.ts'), /const vf = verdictFail\(reproEntry\.expect, r\);\s*if \(vf\) await reproFail\(vf\);/);
assert.match(code2('repro.ts'), /const vf = verdictFail\(r\.expect, resF\);\s*if \(vf\) await bad\(/);
assert.match(code2('repro.ts'), /if \(same && await bad\(/);
// a clouded_sweep with a FAILed lot reads as that failure, never as hollow; a save that did not reach the disk fails the step
assert.match(code2('repro.ts'), /const sweepHollow = s\.cmd === 'clouded_sweep' && !res\.rows\?\.some\(\(x: any\) => x\.kind === 'FAIL'\);/);
assert.match(code2('profile-world.ts'), /if \(v\.error\) await reproFail\(`save not written: /);
// gap2-epvenue 2026-12-19: repro.ts sent value_mark to the agent (unknown command)
assert.match(code2('repro.ts'), /s\.cmd === 'value_mark' \|\| s\.cmd === 'value_check'[^?]*\?\s*await valueWindowStep\(\{ \.\.\.s, args \}, [^\n]*valueMarks\)/);
assert.match(code2('repro.ts'), /if \(\(s\.cmd === 'value_check' \|\| s\.cmd === 'save_lot' \|\| s\.cmd === 'camera_away'\) && \/\^hollow repro: \/\.test\(String\(res\.error\)\)\) await bad\(s, stepNo, `FAIL: \$\{res\.error\}`\); else if \(walkHollow\)/);
assert.match(code2('repro.ts'), /if \(!last\?\.ok\) seenSame\.since = undefined;/);
// walk-target.ts in repro.ts: the local walk_target step, {{name}} from "keep", and until.moves taking part in every poll
assert.match(code2('repro.ts'), /s\.cmd === 'walk_target'[^?]*\?\s*await walkTarget\(args, /);
assert.match(code2('repro.ts'), /try \{ s = fillStep\(s0, vars\); \}/);
assert.match(code2('repro.ts'), /if \(s\.keep\) try \{[^\n]*keepVars\(s\.keep, /);
assert.match(code2('repro.ts'), /const walkHollow = \(\(s\.cmd === 'walk_target' \|\| s\.cmd === 'recloud_free' \|\| s\.cmd === 'os_role' \|\| sweepHollow\) && \/\^hollow: \/\.test\(String\(res\.error\)\)\) \|\| \(!!s\.tiers && TIER_HOLLOW\.test\(String\(res\.error\)\)\);\s*if \(!res\.ok && \(!s\.optional \|\| s\.tiers\) && !s\.until\) \{[^\n]*? if \(walkHollow\) await bad\(s, stepNo, s\.tiers \? `FAIL: \$\{String\(res\.error\)\}` : `FAIL: hollow repro: /);
assert.match(code2('repro.ts'), /s\.cmd === 'value_mark' \|\| s\.cmd === 'value_check'[^?]*\?\s*await valueWindowStep\(\{ \.\.\.s, args \}, [^\n]*valueMarks\)/);
assert.match(code2('repro.ts'), /if \(\(s\.cmd === 'value_check' \|\| s\.cmd === 'save_lot' \|\| s\.cmd === 'camera_away'\) && \/\^hollow repro: \/\.test\(String\(res\.error\)\)\) await bad\(s, stepNo, `FAIL: \$\{res\.error\}`\); else if \(walkHollow\)/);
assert.match(code2('repro.ts'), /const moved = mv \? movesSeen\(mv, u\.moves, res, Date\.now\(\)\) : true; return moved && res\?\.ok/);
// a FarReproCheck step that answers HOLLOW reads as a hollow repro, not as FAIL: step failed (homewake-*)
assert.match(code2('repro.ts'), /else if \(\/\(far repro check: WRONG\|farwalk check\): HOLLOW: \/\.test\(String\(res\.error\)\)\) await bad\(s, stepNo, `FAIL: hollow repro: /);
assert.match(code2('repro.ts'), /s\.cmd === 'camera_away' \? await cameraAway\(args, ag\)/);
console.log('reprostep selftest: ok');

// trip-wait-stuck-1228: the return checks against made-up logs, with the harness's own value and until matching
const tw = JSON.parse(code2('repros.json')).find((r: any) => r.id === 'trip-wait-stuck-1228').steps;
const home = tw.findIndex((s: any) => s.cmd === 'travel_home'), after = tw.slice(home);
const checks = ['read', 'filled'].map(n => after.find((s: any) => s.cmd === 'value_check' && s.args.name === n));
const left0 = after.find((s: any) => s.until?.all[0]?.matches?.startsWith('status left 0'));
// [second after the home world is live, lots]; done = when "left 0 ... checks 0" starts to answer
async function returned(pre: string, lots: number, done: number, fill = Math.min(done, 3)): Promise<string> {
  const realNow = Date.now; let now = 0; Date.now = () => now;
  try {
    const marks = new Map<string, number>([['home-live', 0]]);
    let live = false;
    const post = () => [[2, `clouded: born manifest-read lots=${lots} of 46`], [fill, 'born pagein-native lot=0x0908001FDB5CDC40 vanilla=7 x left=0']]
      .filter(([at]) => live && now >= (at as number) * 1000).map(x => x[1]);
    const io = { log: () => { now += 100; return [pre, ...post()].join('\n'); }, ag: async () => ({ ok: true }) };
    for (const s of tw.slice(0, home).filter((s: any) => s.cmd === 'value_mark' && ['read', 'filled'].includes(s.args.name))) await valueWindowStep(s, io, marks, 0);
    live = true; now = 0;
    for (const s of checks) { const r = await valueWindowStep(s, io, marks, 0); if (!r.ok) return r.error!.startsWith('hollow') ? 'HOLLOW' : 'FAIL'; }
    const clock = { now: () => now, sleep: async (ms: number) => { now += ms; }, halted: () => false };
    return await untilMet(left0.until, { ...clock, ag: async () => ({ ok: true, result: `cloudedborn: status left 0 marks 12 checks ${now >= done * 1000 ? 0 : 3} deferred 0` }) })
      .then(() => 'PASS', () => 'FAIL');
  } finally { Date.now = realNow; }
}
assert.equal(await returned('', 20, 45), 'FAIL', 'old fault: lots half loaded for 45 s');
assert.equal(await returned('', 20, 45, 45), 'FAIL', 'fill line at 45 s');
assert.equal(await returned('', 5, 6), 'HOLLOW', 'only 5 lots back');
assert.notEqual(await returned('clouded: born manifest-read lots=46 of 46\nborn pagein-native lot=0x0908001FDB5CDC40 vanilla=7 x left=0', 0, 999), 'PASS', 'pre-trip lines only');
assert.equal(await returned('', 20, 6), 'PASS', '20 lots in 6 s');
console.log('trip-wait-stuck return checks: ok');

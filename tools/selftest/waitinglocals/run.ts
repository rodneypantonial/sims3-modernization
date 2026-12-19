// Builds Ts3Fixes.dll (Windows csc, game DLLs) and checks the waiting-hook list; proof: the v0.3.5 push hook (a ScRun local) must fail.
//   node tools/selftest/waitinglocals/run.ts
import { execFileSync } from 'node:child_process';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { loadStandalone } from '../../managed-callgraph.ts';
import { check } from '../../waiting-hook-locals.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest-waitinglocals');
mkdirSync(out, { recursive: true });
execFileSync('node', [join(ROOT, 'tools', 'setup', 'build-fixes.ts')], { cwd: ROOT, env: { ...process.env, TS3_BUILD_DIR: out }, stdio: 'pipe', maxBuffer: 1 << 28 });
const a = loadStandalone(join(out, 'Ts3Fixes.dll'), 'Ts3Fixes');
const v = check(a, readFileSync(join(import.meta.dirname, 'waiting-hooks.txt'), 'utf8'));
if (v.length) { console.error('FAIL waiting hooks with a non-persistable local:\n' + v.join('\n')); process.exit(1); }
const old = check(a, 'Ts3Fixes.Fixes+ScPushHook::PushHook_v035\n');  // the old SeatClash frame: ScRun local
if (old.length !== 1 || !/ScRun/.test(old[0])) { console.error('FAIL the check does not catch the old SeatClash frame: ' + JSON.stringify(old)); process.exit(1); }
if (check(a, 'Ts3Fixes.Fixes+NoSuchHook::X\n').length !== 1) { console.error('FAIL a missing hook must fail'); process.exit(1); }
console.log('waitinglocals ok (' + old[0] + ')');

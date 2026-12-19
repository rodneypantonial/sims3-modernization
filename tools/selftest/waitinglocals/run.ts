// Save-unsafe hook frames (tools/waiting-hook-locals.ts, docs/1041, docs/51 section 872).
//  1. Planted fixture (Planted.cs, plain csc): every Bad* kind (class local, closure, delegate, enumerator, argument, evaluation-stack
//     value, struct holding a class, generic of ours, transitive caller) must fail; Ok*/NotAHook must pass; an allow line with a proof
//     clears AllowedLocal, one without a proof is itself an error.
//  2. Real Ts3Fixes.dll: discovery over every *Orig caller; a method NOT in known-offenders.txt with a finding fails (ratchet).
//   node tools/selftest/waitinglocals/run.ts
import { execFileSync } from 'node:child_process';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { loadStandalone } from '../../managed-callgraph.ts';
import { check } from '../../waiting-hook-locals.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest-waitinglocals');
mkdirSync(out, { recursive: true });
const CSC = process.env.TS3_CSC ?? 'C:/Windows/Microsoft.NET/Framework/v4.0.30319/csc.exe';
execFileSync(CSC, ['/nologo', '/target:library', '/optimize+', '/langversion:5', '/out:' + join(out, 'Planted.dll'), join(import.meta.dirname, 'Planted.cs')], { stdio: 'pipe' });
const fail = (w: string) => { console.error('FAIL ' + w); process.exit(1); };
const pa = loadStandalone(join(out, 'Planted.dll'), 'Ts3Fixes');
const ALLOW = 'allow Ts3Fixes.Planted::AllowedLocal Ts3Fixes.OwnC # fixture: proof that this frame is never saved asleep\n';
const r = check(pa, ALLOW);
const hit = (n: string) => r.violations.some((v) => v.includes('Planted::' + n + '('));
for (const n of ['BadLocalClass', 'BadClosure', 'BadDelegate', 'BadEnumerator', 'BadArg', 'BadStack', 'BadStruct1', 'BadGeneric', 'BadTransitiveOuter']) if (!hit(n)) fail('planted offender not found: ' + n + '\n' + r.violations.join('\n'));
for (const n of ['OkPlain', 'NotAHook', 'AllowedLocal', 'BadTransitiveInner']) if (hit(n)) fail('clean method flagged: ' + n);
if (!r.violations.some((v) => /BadStack.*stack/.test(v))) fail('BadStack must be found as an evaluation-stack value');
if (!r.violations.some((v) => /BadArg.*arg/.test(v))) fail('BadArg must be found as an argument');
if (!check(pa, 'allow Ts3Fixes.Planted::AllowedLocal Ts3Fixes.OwnC\n').violations.some((v) => /proof is required/.test(v))) fail('an allow line without a proof must fail');
if (!check(pa, ALLOW + 'allow Ts3Fixes.Nope::X T # a stale entry that matches nothing\n').violations.some((v) => /matches nothing/.test(v))) fail('a stale allow line must fail');

const dir = join(out, 'real');
mkdirSync(dir, { recursive: true });
execFileSync('node', [join(ROOT, 'tools', 'setup', 'build-fixes.ts')], { cwd: ROOT, env: { ...process.env, TS3_BUILD_DIR: dir }, stdio: 'pipe', maxBuffer: 1 << 28 });
const a = loadStandalone(join(dir, 'Ts3Fixes.dll'), 'Ts3Fixes');
const base = new Set(readFileSync(join(import.meta.dirname, 'known-offenders.txt'), 'utf8').split(/\r?\n/).filter((l) => l && !l.startsWith('#')));
const real = check(a, readFileSync(join(import.meta.dirname, 'waiting-hooks.txt'), 'utf8'), base);
if (real.violations.length) fail('new save-unsafe hook frame(s) (fix, or allow-list with a proof in waiting-hooks.txt):\n' + real.violations.join('\n'));
console.log(`waitinglocals ok: planted kinds found, ${real.checked.length} real methods checked, ${real.known.length} known (known-offenders.txt: ${base.size}), ${real.allowed.length} allowed`);

// Offline self-check of CgbMove (mods/ts3fixes/src/ContainerGiveBack.cs, docs/2185): the real method text against a small
// fake inventory that throws at each step. Every item must end in exactly one place, never destroyed by a throw.
//   node tools/selftest/containergiveback/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const src = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'ContainerGiveBack.cs'), 'utf8');
const from = src.indexOf('internal static bool CgbHolds('), to = src.indexOf('public class CgbHook');
if (from < 0 || to < from) { console.error('FAIL CgbHolds / CgbMove not found'); process.exit(1); }
if (!/finally \{ DisposeOrig\(\); \}/.test(src)) { console.error('FAIL a throw skips EA\'s dispose'); process.exit(1); }
const cs = join(out, 'containergiveback-move.cs'), exe = join(out, 'containergiveback-test.exe');
writeFileSync(cs, `using System; using System.Collections.Generic; using Sims3.Gameplay;
public static partial class T { const int kCgbErrors = 0; const int kCgbAll = 1;
${src.slice(from, to)}
}`);
execFileSync(CSC, ['/nologo', '/langversion:5', `/out:${exe}`, cs, join(import.meta.dirname, 'ContainerGiveBackTest.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

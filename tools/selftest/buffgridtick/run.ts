// Offline self-check of the buffgridtick fold / rebuild rule (mods/ts3fixes/src/BuffGridTickCore.cs, docs/1040): the shipped
// core runs against a fake scheduler and panel, in three rules (0 ours, 1 PR 1178, 2 v0.3.5).
// Windows (.NET Framework csc), or Linux with TS3_CSC (csc-shim).
//   node tools/selftest/buffgridtick/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'buffgridtick-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'BuffGridTickTest.cs'), join(ROOT, 'mods', 'ts3fixes', 'src', 'BuffGridTickCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

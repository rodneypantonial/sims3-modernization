// Offline self-check of the game-independent part of playwaitguard (mods/ts3fixes/src/PlayWaitCore.cs).
// Windows (.NET Framework csc).
//   node tools/selftest/playwait/run.ts
import { execFileSync } from 'node:child_process';
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const CSC = 'C:/Windows/Microsoft.NET/Framework/v4.0.30319/csc.exe';
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'playwait-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'PlayWaitTest.cs'), join(ROOT, 'mods', 'ts3fixes', 'src', 'PlayWaitCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

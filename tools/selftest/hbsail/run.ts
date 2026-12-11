// Offline self-check of clouded houseboat sailing rules (mods/ts3fixes/src/HbSailCore.cs, docs/394 §15).
//   node tools/selftest/hbsail/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'hbsail-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'HbSailTest.cs'), join(ROOT, 'mods', 'ts3fixes', 'src', 'HbSailCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

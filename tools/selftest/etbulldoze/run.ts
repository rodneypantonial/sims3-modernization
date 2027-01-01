// Offline self-check of et_move_lot bulldoze refusals (mods/ts3agent/src/plugin/EtBulldozeCore.cs). Windows (.NET Framework csc).
//   node tools/selftest/etbulldoze/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'etbulldoze-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'EtBulldozeTest.cs'), join(ROOT, 'mods', 'ts3agent', 'src', 'plugin', 'EtBulldozeCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

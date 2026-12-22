// Offline self-check of the rules that clear a lost NPC from the save (mods/ts3fixes/src/ClearNpcCore.cs). Windows (.NET Framework csc).
//   node tools/selftest/clearnpc/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), out = join(ROOT, 'build', 'selftest'), exe = join(out, 'clearnpc-test.exe');
mkdirSync(out, { recursive: true });
execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'ClearNpcTest.cs'), join(ROOT, 'mods', 'ts3fixes', 'src', 'ClearNpcCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit', timeout: 20000 });

// Offline self-check of the pet look order (mods/ts3fixes/src/PetStockCore.cs). Windows (.NET Framework csc).
//   node tools/selftest/petstock/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), out = join(ROOT, 'build', 'selftest'), exe = join(out, 'petstock-test.exe');
mkdirSync(out, { recursive: true });
execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'PetStockTest.cs'), join(ROOT, 'mods', 'ts3fixes', 'src', 'PetStockCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit', timeout: 20000 });

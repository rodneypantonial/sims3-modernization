// Verdict of the cagepets test command (ts3agent CagePetsCore.cs) on made-up reads. Windows (.NET Framework csc).
//   node tools/selftest/cagepets/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'cagepets-test.exe');
execFileSync(CSC, ['/nologo', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'CagePetsTest.cs'),
  join(ROOT, 'mods', 'ts3agent', 'src', 'plugin', 'Handlers', 'CagePetsCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit', timeout: 60000 });

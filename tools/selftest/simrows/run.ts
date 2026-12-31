// SimRowsCore (the rows that hold what a clouded Sim needs back) against a fake native channel, and ItemIdCore's verdict.
// Windows (.NET Framework csc).
//   node tools/selftest/simrows/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), SRC = join(ROOT, 'mods', 'ts3fixes', 'src'), out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'simrows-test.exe');
execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'RowsTest.cs'),
  join(SRC, 'SimRowsCore.cs'), join(SRC, 'ItemIdCore.cs')], { stdio: 'inherit' });
try { execFileSync(exe, [], { stdio: 'inherit', timeout: 300000 }); } catch { process.exit(1); } // selftest-pure-ok: a hang limit only

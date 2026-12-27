// Offline self-check of the queue swap around EA's save write (mods/ts3fixes/src/SaveOwnCore.cs) and of its place in the
// save barrier. Windows (.NET Framework csc), or TS3_CSC on Linux.
//   node tools/selftest/saveown/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'saveown-test.exe');
const src = (name: string) => join(ROOT, 'mods', 'ts3fixes', 'src', name);
if (!/raw = delegate \{ SoOut\(\); try \{ return inner\(\); \} finally \{ SoBack\(\); \} \};/.test(readFileSync(src('CloudedSaveBarrier.cs'), 'utf8')))
  throw new Error('saveown: CloudedSaveBarrier.cs no longer wraps the EA write in SoOut and a finally SoBack');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'SaveOwnTest.cs'), src('SaveOwnCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

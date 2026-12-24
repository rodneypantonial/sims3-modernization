// Offline self-check of objfailmemo (mods/ts3fixes/src/ObjFailMemoCore.cs, docs/650): counting per attempt,
// K fails in the window, autonomous-only refusal, exemption, expiry, bounded table.
// Windows (.NET Framework csc), or Linux with TS3_CSC (csc-shim).
//   node tools/selftest/objfailmemo/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'objfailmemo-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'ObjFailMemoTest.cs'), join(ROOT, 'mods', 'ts3fixes', 'src', 'ObjFailMemoCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });
// game-side wiring: probes are filtered before the memo counts, a success clears, a world load clears
const read = (name: string) => readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', name), 'utf8');
const log = read('RouteFailLog.cs');
const probe = log.indexOf('RfpPlan(sim, kind, res, r, t0)) return;');
if (probe < 0 || log.indexOf('OfmPlan(sim, res)') < probe) throw new Error('objfailmemo: OfmPlan must come after the probe filter');
if (!log.includes('if (ok) OfmSuccess(sim, kind);')) throw new Error('objfailmemo: a successful plan must clear the memo');
if (!read('Instantiator.cs').includes('Fixes.ObjFailMemoWorldLoad()') || !read('ObjFailMemo.cs').includes('sOfm.Clear(); }'))
  throw new Error('objfailmemo: not cleared at world load');

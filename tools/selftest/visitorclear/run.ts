// docs/12387 kCloudedVisitorClear: the pure rules and the source shape. Windows (.NET Framework csc). Mutants: not written yet.
//   node tools/selftest/visitorclear/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'visitorclear-test.exe');
execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'ClearTest.cs'), join(SRC, 'CloudedVisitorClearCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit', timeout: 60000 }); // selftest-pure-ok: a hang limit only

const SHAPES: [string, string][] = [
  ['Instantiator.cs', 'kCloudedVisitorClear = false;'],
  ['CloudedVisitorClear.cs', 'if (VcPlayer(s) ||'], ['CloudedVisitorClear.cs', 'return UdPlayer(s) || Household.ActiveHousehold == null;'],
  ['CloudedRecloudTrigger.cs', 'if (warp == null && p.Movers.Vc.Count > 0) return VcClearNow(lot, p);'],
];
for (const [f, s] of SHAPES) if (!readFileSync(join(SRC, f), 'utf8').includes(s)) { console.log(`FAIL shape ${f}: ${s}`); process.exit(1); }

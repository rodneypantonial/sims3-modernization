// Offline self-check of the lost-Sim list (mods/ts3fixes/src/LostSimCore.cs, LostSim.cs). Windows (.NET Framework csc).
//   node tools/selftest/lostsim/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'lostsim-test.exe');
execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'LostSimTest.cs'), join(SRC, 'LostSimCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

const src = (f: string) => readFileSync(join(SRC, f), 'latin1');
const pins: [string, boolean][] = [
  ['noted at the end of DsBeforeSave', src('DesimSave.cs').includes('LsRecord(hhLost, n.Lost, desc);')],
  ['written only after a good non-travel save', src('CloudedBorn.cs').includes('if (r == 0 && !travel) try { LsWrite(); }')],
  ['load hook runs with clouding off too', src('CloudedBorn.cs').indexOf('LsWorldLoaded();') > 0 && src('CloudedBorn.cs').indexOf('LsWorldLoaded();') < src('CloudedBorn.cs').indexOf('if (!CbLive()) return;\n'.trim(), src('CloudedBorn.cs').indexOf('static void CbWorldLoaded('))],
  ['switch ON by default', src('Instantiator.cs').includes('kLostSimKeep = true;') && src('Fixes.cs').includes('case "lostsimkeep": return Instantiator.kLostSimKeep;')],
];
let bad = 0;
for (const [name, ok] of pins) if (!ok) { bad++; console.log(`FAIL ${name}`); }
console.log(`lostsim source: ${pins.length} checks, ${bad} FAIL`);
process.exit(bad ? 1 : 0);

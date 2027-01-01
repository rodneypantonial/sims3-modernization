// The other-Sims package decisions, compiled from the real cores (CloudedGhostReturnCore, CloudedOtherSimsButlerCore,
// CloudedOtherSimsDeathCore, CloudedOtherSimsGenieCore, CloudedOtherSimsMummyCore, CloudedOtherSimsPregnantCore,
// CloudedOtherSimsRoleCore, CloudedOtherSimsVehicleCore, CloudedOtherSimsVisitorCore). Windows (.NET Framework csc).
//   node tools/selftest/othersims-core/run.ts
// The marker lines in each core are for the fold; the merger runs them.
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), SRC = join(ROOT, 'mods', 'ts3fixes', 'src'), out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const cores = ['CloudedGhostReturnCore', ...['Butler', 'Death', 'Genie', 'Mummy', 'Pregnant', 'Role', 'Vehicle', 'Visitor'].map(n => `CloudedOtherSims${n}Core`)];
const exe = join(out, 'othersims-core-test.exe');
execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'CoresTest.cs'),
  ...cores.map(n => join(SRC, n + '.cs'))], { stdio: 'inherit' });
try { execFileSync(exe, [], { stdio: 'inherit', timeout: 300000 }); } catch { process.exit(1); } // selftest-pure-ok: a hang limit only

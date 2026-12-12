// Offline self-check of the save guard: CloudedSaveGuardCore.cs + CloudedSaveGuard.cs run on a model world, and the hook points by text.
// The mutants are the `// mutant:` lines of both files (gate-check.ts --run-mutants). Windows (.NET Framework csc).
//   node tools/selftest/saveguard/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'saveguard-test.exe');
const files = ['CloudedSaveGuard.cs', 'CloudedSaveGuardCore.cs', 'CloudedCore.cs', 'UnloadDesimCore.cs', 'CloudedSpawnGateCore.cs', 'RecloudCore.cs', 'CloudedIdentityCore.cs'];
execFileSync(CSC, ['/nologo', '/nowarn:0649,0169,0414', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'SaveGuardTest.cs'), ...files.map(f => join(SRC, f))], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit', timeout: 60000 });

const rd = (f: string) => readFileSync(join(SRC, f), 'latin1').replace(/\r\n/g, '\n');
const born = rd('CloudedBorn.cs'), rc = rd('CloudedRecloud.cs'), sb = rd('CloudedSaveBarrier.cs');
const shape: [string, boolean][] = [
  ['born / deferred page-in judged in CbFinish after the set-piece pairing', /int paired = CbPageInMovieSetPaired\(id, st\);[^\n]*\n\s*SgJudge\(k, null, st, paired\);/.test(born)],
  ['re-cloud judged in RcFinish after the boat filter, before the late kills', /static void RcFinish\((?:(?!\n        static )[^])*?HsSkip\(k\.Id\)(?:(?!\n        static )[^])*?SgJudge\(k, r\.Census, null, 0\);(?:(?!\n        static )[^])*?FpoKillAfterPageIn\(/.test(rc)],
  ['retry runs in the settle pass, the refusal in the write', /work \+= SgRetry\(travel, paged\);/.test(sb) && /CslSaveRefuse\(travel, kind, notSettled\) \| SgRefuse\(travel, kind\)\) return 11;/.test(sb.replace('| SgRefuse(travel, kind)))', '| SgRefuse(travel, kind))'))],
  ['the saved census is kept before RcSaveBegin clears it', sb.indexOf('sSgSaved = rcSaved;') > 0 && sb.indexOf('sSgSaved = rcSaved;') < sb.indexOf('RcSaveBegin();')],
  ['reset at world quit', /static void SbReset\(\) \{[^\n]*SgShortReset\(\);/.test(sb)],
  ['load line at world load', /static void CbWorldLoaded\([^]{0,900}SgLoadLine\(\);/.test(born)],
];
const bad = shape.filter(([, ok]) => !ok);
for (const [n] of bad) console.log('FAIL shape: ' + n);
if (bad.length) process.exit(1);
console.log(`saveguard source shape ok (${shape.length} checks)`);

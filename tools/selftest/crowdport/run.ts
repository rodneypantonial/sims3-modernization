// Offline self-check of the game-independent rules of crowdport / crowdporthh
// (mods/ts3fixes/src/CrowdPortCore.cs, docs/686 §19). Windows (.NET Framework csc), or TS3_CSC on Linux.
// Plus a source pin on CrowdPort.cs (the game DLLs are not loadable here): the rabbit hole teleport's household exemption.
//   node tools/selftest/crowdport/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'crowdport-test.exe');
const src = (name: string) => join(ROOT, 'mods', 'ts3fixes', 'src', name);
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'CrowdPortTest.cs'), src('CrowdPortCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

// docs/1024 (Alienware PR #3 7954082504): CpRhTeleport is a teleport, so household, selected and unknown-scope Sims never reach
// it, whatever crowdporthh says: the plain player-Sim test (not the HouseholdToo-aware one) right before its only call.
let fails = 0;
const must = (ok: boolean, what: string) => { if (!ok) { fails++; console.log('FAIL crowdport source pin: ' + what); } };
const cp = readFileSync(src('CrowdPort.cs'), 'utf8').replace(/\/\/[^\n]*/g, '');  // comments (and the mutant markers) out
must((cp.match(/\bCpRhTeleport\s*\(/g) ?? []).length === 2, 'CpRhTeleport has one definition and one call');
must(/\n\s*if \(IsPlayerSim\(s\)\) \{ PatchCounters\(\)\[kCpExempt\]\+\+; return ObjShareCore\.kGotTurn; \}\s*\n\s*if \(!CpRhTeleport\(rh, slot, s, /.test(cp),
  'IsPlayerSim(s) exempts (counted, the game\'s wait) right before the rabbit hole teleport');
console.log(fails ? `crowdport source pin: ${fails} FAIL` : 'crowdport source pin: 2 checks ok');
if (fails) process.exit(1);

// Offline self-check of the game-independent rules of liveness
// (mods/ts3fixes/src/LivenessCore.cs, docs/1002 §3, §6.1). Windows (.NET Framework csc), or TS3_CSC on Linux.
//   node tools/selftest/liveness/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'liveness-test.exe');
const src = (name: string) => join(ROOT, 'mods', 'ts3fixes', 'src', name);
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'LivenessTest.cs'), src('LivenessCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

// game side, pinned by text (far-review-1212 M4): the party put-back leaves a count and a capped line, in a slot no mirror overwrites
import { readFileSync } from 'node:fs';
import assert from 'node:assert/strict';
const lv = readFileSync(src('Liveness.cs'), 'utf8').replace(/\s+/g, ' ');
assert.ok(lv.includes('if (back != null) { candidateHosts.AddRange(back); LgPutBack(back.Count, npcPartyType); }'), 'RiHook counts the hosts it puts back');
assert.ok(lv.includes('if (kLgHostsBack < c.Length) c[kLgHostsBack] += n; if (sLgBackLines++ < kLgBackLogCap) DiagLine("npcparty: far hosts put back "'), 'count and capped line');
const slot = Number(/const int kLgHostsBack = (\d+)/.exec(lv)![1]), mirrorEnd = Number(/const int kLgSlots = (\d+)/.exec(lv)![1]) + 16;
assert.ok(slot >= mirrorEnd + 12 && slot <= 9231, `put-back slot ${slot} is a spare liveness slot, outside the liveness (16) and livecensus (11 + errors) mirrors and 9308-9323`);
assert.ok(lv.includes('// live-swaps: LgPartyHook 3'), 'the live check asks for the three party swaps (M1)');
console.log('liveness: source pins ok');

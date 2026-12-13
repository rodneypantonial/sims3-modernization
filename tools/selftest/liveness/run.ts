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
// far-park-crowd-1213: the floor asks the venue near the viewers before the radius count can stop it
assert.ok(!lv.includes('if (sLg.Need(live, target) == 0) return false;'), 'the radius count alone no longer ends the floor check');
assert.ok(lv.includes('Lot venue = LgVenue(rCm, hour, out gap); if (sLg.Short(live, target, venue != null ? (int)gap : 0) == 0) return false;'), 'venue gap goes into LivenessCore.Short');
assert.ok(lv.indexOf('LgVenue(rCm, hour, out gap)') < lv.indexOf('if (venue == null) return false;'), 'venue first');
assert.ok(lv.includes('IsPlayerSim(s) || World.IsObjectOnScreen(s.ObjectId) || s.SimDescription == null'), 'a parked Sim on screen is no floor candidate (no pop-in), player Sims never');
assert.ok(lv.includes('bool forVenue = sLg.Need(live, target) == 0;') && (lv.match(/if \(forVenue\) sLgForVenue\[x\.Id\] = venue;/g) ?? []).length === 2, 'both wake paths mark a venue wake');
assert.ok(lv.includes('LivenessCore.IsArrived(gone, !gone && FsDistCm(s.Position) <= rCm, fv, !gone && fv && (s.LotCurrent == v || (v.ReferenceList != null && v.ReferenceList.Contains(s))))'), 'a venue wake stays pending until EA counts it');
assert.ok(lv.includes('sLg.Clear(); sLgForVenue.Clear();'), 'the venue table is dropped at reset');
console.log('liveness: source pins ok');

// Offline self-check of the game-independent rules of farwalk (F3) and farviewcars (F6)
// (mods/ts3fixes/src/FarWalkCore.cs, docs/handoff/farsim-liveness-design-1218.md). Windows (.NET Framework csc), or TS3_CSC on Linux.
//   node tools/selftest/farwalk/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import assert from 'node:assert/strict';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'farwalk-test.exe');
const src = (name: string) => join(ROOT, 'mods', 'ts3fixes', 'src', name);
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'FarWalkTest.cs'), src('FarWalkCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

// game side, pinned by text: switches off by default, the frame is called, scope re-checked before every push, the stub does nothing
const fw = readFileSync(src('FarWalk.cs'), 'utf8').replace(/\s+/g, ' ');
const ins = readFileSync(src('Instantiator.cs'), 'utf8'), fx = readFileSync(src('Fixes.cs'), 'utf8');
const lv = readFileSync(src('Liveness.cs'), 'utf8').replace(/\s+/g, ' ');
assert.ok(/public static bool kFarWalk = false;/.test(ins) && /public static bool kFarViewCars = false;/.test(ins), 'both switches default off');
assert.ok(fx.includes('case "farwalk": return Instantiator.kFarWalk;') && fx.includes('case "farviewcars": return Instantiator.kFarViewCars;'), 'switch map');
assert.ok(lv.includes('sLgFrame++; FwkFrame(now);'), 'LgFrame calls the frame before the G switches return');
assert.ok(fw.includes('if (DrHeld() || CameraController.IsMapViewModeEnabled()) return;'), 'no make while held (pause, save, travel) or in map view');
const at = [...fw.matchAll(/bool ok = FsvPush\(s, (lot|to)\);/g)].map(m => m.index!);
assert.equal(fw.split('FsvPush(').length - 1, 2, 'two push sites');
for (const i of at) assert.ok(fw.slice(Math.max(0, i - 200), i).includes('if (IsPlayerSim(s)) { sFwk.K[FarWalkCore.Player]++; return'), 'IsPlayerSim right before each push');
assert.equal(at.length, 2, 'both pushes found');
assert.ok(fw.includes('if (v == null || v.HasBeenDestroyed || !v.InWorld) continue;'), 'vehicle census skips cars out of the world');
assert.ok(/static string FvcNoSteer\(\) \{ sFwk\.K\[FarWalkCore\.CNoSteer\]\+\+; return "no-steer"; \}/.test(fw), 'no steer in a city: EA has no call to route a taxi (fact 3), it only counts');
assert.ok(fw.includes('return FarWalkCore.CityWorld(GameUtils.IsInstalled(ProductVersion.EP3), GameUtils.GetCurrentWorldType() == WorldType.Downtown);'), 'city check = the traffic manager\'s own (fact 3)');
assert.ok(fw.includes('string act = city ? FvcNoSteer() : FvcTransit(sFvrCentre);'), 'city: no steer; other worlds: transit');
assert.ok(!/\bnew (Car|Vehicle|LightweightTaxi)|CreateObject\(/.test(fw), 'no car is ever made');
assert.ok(fw.includes('UfPosUnseen(x, kUfSimRadiusM)') && fw.includes('EcMake(d, true, spot)'), 'walkers are made only at an unseen spot');
console.log('farwalk: source pins ok');

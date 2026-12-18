// Offline self-check of the game-independent rules of farschoolbus (F9 option A, ambient school bus)
// (mods/ts3fixes/src/FarSchoolBusCore.cs, docs/handoff/farsim-liveness-design-1218.md). Windows (.NET Framework csc), or TS3_CSC on Linux.
//   node tools/selftest/farschoolbus/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import assert from 'node:assert/strict';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'farschoolbus-test.exe');
const src = (name: string) => join(ROOT, 'mods', 'ts3fixes', 'src', name);
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'FarSchoolBusTest.cs'), src('FarSchoolBusCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

// game side, pinned by text: off by default, called from the view frame, never while held, no hook on EA's carpool path,
// the save flush runs from FpSaveFlush (not the save hook body), scope checked on the driver, the bus placed only unseen
const sb = readFileSync(src('FarSchoolBus.cs'), 'utf8').replace(/\s+/g, ' ');
const fw = readFileSync(src('FarWalk.cs'), 'utf8').replace(/\s+/g, ' ');
const ins = readFileSync(src('Instantiator.cs'), 'utf8'), fx = readFileSync(src('Fixes.cs'), 'utf8');
const fp = readFileSync(src('FarSimPark.cs'), 'utf8'), ds = readFileSync(src('DisposeSpread.cs'), 'utf8');
const bf = readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8');
assert.ok(/public static bool kFarSchoolBus = false;/.test(ins), 'farschoolbus is OFF in code');
assert.ok(bf.includes('<kFarSchoolBus value="False" />'), 'TUNING_XML holds the switch');
assert.ok(fx.includes('case "farschoolbus": return Instantiator.kFarSchoolBus;'), 'switch map');
assert.ok(fw.includes('bus = FsbOn();') && fw.includes('FsbGuard(bus);') && fw.includes('if (bus) FsbTick(us);'), 'FwkFrame calls the bus');
assert.ok(fw.indexOf('if (DrHeld() || CameraController.IsMapViewModeEnabled()) return;') < fw.indexOf('if (bus) FsbTick(us);'), 'no bus while held (pause, save, travel) or in map view');
assert.ok(/static void FpSaveFlush\(\) \{ try \{ ScnSaveFlush\(\); \} catch \(Exception\) \{ \}[^\n]*try \{ FsbSaveFlush\(\); \} catch \(Exception\) \{ \}[^\n]*Ft4Flush\(true\);/.test(fp), 'the bus flush runs in FpSaveFlush before EA writes');
assert.ok(!ds.includes('FsbSaveFlush'), 'the save hook body stays as it is');
assert.ok(!/Patch\(/.test(sb), 'no hook: the household carpool path stays EA\'s');
assert.ok(!/\.(PickUpCarpool|TakeHomeCarpool)\s*=[^=]/.test(sb) && !/CarpoolManager\.(Schedule|Add|Remove)/.test(sb), 'carpool data is read, never written');
assert.ok(sb.includes('if (IsPlayerSim(drv)) { sFsb.K[SB.Player]++;'), 'the driver is checked for household scope before use');
assert.ok(sb.includes('if (drv != null && !drv.HasBeenDestroyed && !IsPlayerSim(drv))'), 'a household-scope Sim is never destroyed');
assert.ok(sb.includes('if (!UfPosUnseen(spot, kFsbBusRadiusM)) { sFsb.K[SB.NoSpot]++;') && sb.indexOf('if (!UfPosUnseen(spot, kFsbBusRadiusM))') < sb.indexOf('car.PlaceAt(spot, fwd, drv);'), 'placed only at an unseen spot, re-checked right before');
assert.equal(sb.split('.PlaceAt(').length - 1, 1, 'one placement site');
assert.ok(sb.includes('static bool FsbOn() { return ShortcutOn("farschoolbus") && sFs != null && FsoLive(); }'), 'switch needs the live far driver');
assert.ok(!/HouseholdToo/.test(sb), 'HouseholdToo is not read');
assert.ok(sb.includes('CbOut(x.L)'), 'a school whose lot is out is never a target (never paged in)');
console.log('farschoolbus: source pins ok');

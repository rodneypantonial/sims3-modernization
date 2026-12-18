// Offline self-check of the game-independent rules of farview / farscene (mods/ts3fixes/src/FarViewCore.cs, FarSceneCore.cs;
// F1 and F2 of the far-Sim liveness design 2026-12-18). Windows (.NET Framework csc), or TS3_CSC on Linux.
//   node tools/selftest/farview/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import assert from 'node:assert/strict';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'farview-test.exe');
const src = (name: string) => join(ROOT, 'mods', 'ts3fixes', 'src', name);
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, '/define:SCENE',
  join(import.meta.dirname, 'FarViewTest.cs'), join(import.meta.dirname, 'Rule2Test.cs'), src('FarViewCore.cs'), src('FarSceneCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

// game side, pinned by text: reads only, the frustum query is ts3native's code 41, household Sims are never counted
const fv = readFileSync(src('FarView.cs'), 'utf8').replace(/\s+/g, ' ');
assert.ok(fv.includes('static bool VwOn() { return ShortcutOn("farview") && sFs != null; }'), 'switch');
assert.ok(fv.includes('kVwInView = 41') && fv.includes('UfCamAsk(5, c.z) && UfCamAsk(kVwInView, r)'), 'in view = ts3native code 41 after the centre');
assert.ok(fv.includes('if (s == null || s.HasBeenDestroyed || IsPlayerSim(s)'), 'household, selected, unknown scope never counted as NPCs');
assert.ok(fv.includes('if (l == null || !l.IsCommunityLot || l.IsWorldLot || CbOut(l)) continue;'), 'only loaded community lots');
assert.ok(!/SetPosition|SetOpacity|Instantiate|EcMake|PushSimToLot|FsvPush/.test(fv), 'farview reads only');
const fx = readFileSync(src('Fixes.cs'), 'utf8'), ins = readFileSync(src('Instantiator.cs'), 'utf8');
assert.ok(fx.includes('case "farview": return Instantiator.kFarView;') && /public static bool kFarView = false;/.test(ins), 'farview is OFF in code');
const sh = readFileSync(src('FarSimShadow.cs'), 'utf8');
assert.ok(sh.indexOf('VwFrame(now);') > sh.indexOf('Ft4Frame(now);') && sh.indexOf('VwFrame(now);') < sh.indexOf('LgFrame(now);'), 'the view is read before the floor runs');
const nat = readFileSync(join(ROOT, 'native', 'ts3native', 'unseenfb.cpp'), 'utf8').replace(/\s+/g, ' ');
assert.ok(nat.includes('if (code == 41) {') && nat.includes('return UfSphereInView(g_ufQ);'), 'ts3native answers code 41 with the frustum alone');
// farscene (F2): household scope at every step, one make site, nothing pushed, the save flush, the switch
const sc = readFileSync(src('FarScene.cs'), 'utf8').replace(/\s+/g, ' ');
assert.ok(sc.includes('static bool ScnOn() { return ShortcutOn("farscene") && VwOn() && FsoLive(); }'), 'farscene needs farview and the live far driver');
assert.ok(fx.includes('case "farscene": return Instantiator.kFarScene;') && /public static bool kFarScene = false;/.test(ins), 'farscene is OFF in code');
assert.equal(sc.split('EcMake(').length - 1, 1, 'one make site');
assert.ok(sc.includes('Sim s = EcMake(d, true, spot);') && sc.indexOf('s.SetOpacity(0f, 0f); // the same step as the build') > sc.indexOf('Sim s = EcMake(d, true, spot);'), 'hidden in the same step as the build');
assert.ok(sc.includes('if (!EcSpot(sScnAt, out spot) || !UfPosUnseen(spot, kUfSimRadiusM))'), 'built at a hidden spot');
assert.ok(sc.includes('!IsPlayerDesc(d) && Ft4AgeOk(d) && d.AssignedRole == null && d.CreatedByService == null'), 'pick: scope, age, no role or service');
assert.ok(sc.includes('if (IsPlayerSim(s)) { sScnL.RemoveAt(i); s.SetOpacity(1f, 0f);'), 'a Sim that turns household scope is shown at once');
assert.ok(sc.includes('|| IsPlayerSim(s) || IsPlayerDesc(d)) return false;'), 'the take refuses household scope');
assert.ok(sc.includes('ScnHhCm(pos)') && sc.includes('if (!FarSceneCore.Rule2(inView, true)) continue;'), 'the move asks the 3 m household rule and go-live rule 2');
assert.ok(!/InteractionQueue\.Add|PushSimToLot|FsvPush|LaPush|\.PushInteraction/.test(sc), 'nothing is pushed (go-live rule 3)');
assert.ok(sc.includes('if (!sLg.BudgetOk(sLgFrame))') && sc.includes('sLg.Spent(sLgFrame);'), 'the docs/325 build budget is the floor\'s');
const ds = readFileSync(src('DisposeSpread.cs'), 'utf8'), fp = readFileSync(src('FarSimPark.cs'), 'utf8');
assert.ok(!ds.includes('ScnSaveFlush'), 'the save hook body stays as it is (a Sim asleep in it restarts on load)');
assert.ok(/static void FpSaveFlush\(\) \{ try \{ ScnSaveFlush\(\); \} catch \(Exception\) \{ \}[^\n]*Ft4Flush\(true\);/.test(fp), 'the scene flush runs first in FpSaveFlush, before FS-16 and before EA writes');
assert.ok(ds.indexOf('FpSaveFlush();') > 0 && ds.indexOf('FpSaveFlush();') < ds.indexOf('try { saved = SaveOrig('), 'FpSaveFlush runs before EA writes');
console.log('farview: source pins ok');

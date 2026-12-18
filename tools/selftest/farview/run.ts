// Offline self-check of the game-independent rules of farview / farscene (mods/ts3fixes/src/FarViewCore.cs, FarSceneCore.cs;
// F1 and F2 of the far-Sim liveness design 2026-12-18). Windows (.NET Framework csc), or TS3_CSC on Linux.
//   node tools/selftest/farview/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { existsSync, mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import assert from 'node:assert/strict';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'farview-test.exe');
const src = (name: string) => join(ROOT, 'mods', 'ts3fixes', 'src', name);
const scene = existsSync(src('FarSceneCore.cs'));
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, ...(scene ? ['/define:SCENE'] : []),
  join(import.meta.dirname, 'FarViewTest.cs'), src('FarViewCore.cs'), ...(scene ? [src('FarSceneCore.cs')] : [])], { stdio: 'inherit' });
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
console.log('farview: source pins ok');

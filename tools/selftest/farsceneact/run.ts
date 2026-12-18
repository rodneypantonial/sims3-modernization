// Offline self-check of the game-independent rules of farsceneact (F7 activity table) and farscenepacks (F8 pack rows)
// (mods/ts3fixes/src/FarSceneActCore.cs; far-Sim liveness design 2026-12-18). Windows (.NET Framework csc), or TS3_CSC on Linux.
//   node tools/selftest/farsceneact/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import assert from 'node:assert/strict';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'farsceneact-test.exe');
const src = (name: string) => join(ROOT, 'mods', 'ts3fixes', 'src', name);
const tests = ['FarSceneActTest.cs', 'Rule3Test.cs'].map(f => join(import.meta.dirname, f));
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, ...tests, src('FarSceneActCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

// game side, pinned by text
const ga = readFileSync(src('FarSceneAct.cs'), 'utf8').replace(/\s+/g, ' ');
const sc = readFileSync(src('FarScene.cs'), 'utf8').replace(/\s+/g, ' ');
const fx = readFileSync(src('Fixes.cs'), 'utf8'), ins = readFileSync(src('Instantiator.cs'), 'utf8');
const bf = readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8');
assert.ok(/public static bool kFarSceneAct = false;/.test(ins) && /public static bool kFarScenePacks = false;/.test(ins), 'both switches OFF in code');
assert.ok(fx.includes('case "farsceneact": return Instantiator.kFarSceneAct;') && fx.includes('case "farscenepacks": return Instantiator.kFarScenePacks;'), 'switch map');
assert.ok(bf.includes('<kFarSceneAct value="False" />') && bf.includes('<kFarScenePacks value="False" />'), 'TUNING_XML lists both');
assert.ok(ga.includes('static bool FsaOn() { return ShortcutOn("farsceneact") && ScnOn(); }'), 'farsceneact needs farscene');
assert.ok(ga.includes('bool packs = ShortcutOn("farscenepacks")'), 'pack rows need farscenepacks');
// hooks in F2: the table is asked before F2's own placement, and a row Sim fades on its row's test
assert.ok(sc.includes('if (!FsaPlace(r, act) && !ScnMove(s, lot, act))'), 'ScnTry asks the table first');
assert.ok(sc.includes('bool row; if (FsaLooksRight(s, out row)) return row;'), 'ScnLooksRight asks the row test first');
// one push site, behind scope and go-live rule 3, at autonomy priority, through EA's own test
assert.equal(ga.split('InteractionQueue.Add(').length - 1, 1, 'one push site');
assert.ok(ga.includes('if (IsPlayerSim(s) || !FsaMayPush(r, i, lvl))') && ga.indexOf('if (IsPlayerSim(s) || !FsaMayPush(r, i, lvl))') < ga.indexOf('InteractionQueue.Add('), 'scope and rule 3 before the push');
assert.ok(ga.includes('InteractionPriorityLevel lvl = InteractionPriorityLevel.Autonomous;') && ga.includes('new InteractionPriority(lvl), row.Auto, true)'), 'autonomy priority');
// the move: F2's rules (spot, household 3 m, rule 2), scope first; never a make, never an opacity change of its own
assert.ok(/static bool FsaBeside\(Sim s, Lot lot, Household act, GameObject o\) \{ if \(IsPlayerSim\(s\)\) return false;/.test(ga), 'the move refuses household scope');
assert.ok(ga.includes('ScnHhCm(pos)') && ga.includes('if (!FarSceneCore.Rule2(inView, true)) continue;'), 'the move asks the 3 m household rule and go-live rule 2');
assert.equal(ga.split('SetPosition(').length - 1, 1, 'one move site');
assert.ok(!/EcMake\(|SetOpacity|Destroy\(\)|\.Save\(|FsvPush\(/.test(ga), 'no make, no opacity, no destroy, no save, no visit push: F2 owns those');
assert.ok(ga.includes('if (IsPlayerSim(s) || IsPlayerDesc(r.D)) return false;'), 'the table asks scope again');
// PR #3 Read 5 round 4: the row's own state, the household performer, deep snow; F2's outfit part (fact 2)
assert.ok(ga.includes('performerHh = p == null || IsPlayerSim(p);'), 'busker: a household performer never counts (tips are money)');
assert.ok(ga.includes('return A.LooksRight(ScnOutfitOk(s), A.Match(row.FadeBy, ia, posture, inRow, obj, performing, performerHh), s.IsRouting);'), 'row fade: F2 outfit, the row state, not routing');
assert.ok(ga.includes('SeasonsManager.Enabled && Sims3.Gameplay.Seasons.SeasonsManager.CurrentSnowLevel == Sims3.Gameplay.Seasons.SnowLevel.Deep'), 'snowman: Seasons on and deep snow');
// PR #3 comment 7839353615: the dance floor is pushed non-autonomous and checks itself before the push (lot, object state, music)
assert.ok(ga.includes('snow = FsaDeepSnow(), open = FsaLotOpen(r.L);') && ga.includes('sFsaDef[i] != null, snow, open);'), 'the lot rule reaches Why');
assert.ok(ga.includes('return A.LotOpen(l.IsCommunityLot, has, has && l.IsOpenVenue());'), 'lot open: community lot and EA venue hours');
const wo = ga.indexOf('why = A.WhyObj(i, o.InWorld, o.Charred, (row.Flags & A.WMusic) != 0 ? FsaMusic(all, o) : -1);');
assert.ok(wo > 0 && wo < ga.indexOf('sFsa.RowTried[i]++;') && wo < ga.indexOf('InteractionQueue.Add('), 'object state and music asked before the row is tried and pushed');
assert.ok(ga.includes('if (why != null) { FsaWhy(why); continue; }') && ga.includes('return A.Music(any, on);'), 'refused object: next row; music from the core');
const gate = /static bool FsaMayPush\(ScnRec r, int i, InteractionPriorityLevel lvl\) \{ (.*?) \}/.exec(ga);
assert.ok(gate, 'FsaMayPush found');
assert.ok(gate![1].includes('return sFsa.PushOk(row, lvl == InteractionPriorityLevel.Autonomous, r.Phase == FarSceneCore.PHidden && r.D.CreatedSim == r.S, !IsPlayerSim(r.S));'), 'go-live rule 3: only the table allow-list (docs/355 §4.2)');
const doc = readFileSync(join(ROOT, 'docs', '355-far-boundary-and-golive-contract.md'), 'utf8');
assert.ok(doc.includes('### 4.2 Line 3 exception: table rows of reason `scene`') && doc.includes('`farsimForgedPush` (0 outside table rows)'), 'docs/355 states the allow-list');
console.log('farsceneact: source pins ok');

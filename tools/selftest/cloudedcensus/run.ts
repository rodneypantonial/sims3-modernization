// Offline self-check of the must-load rules of clouded progressive world load (mods/ts3fixes/src/CloudedCore.cs, docs/370).
// Windows (.NET Framework csc).
//   node tools/selftest/cloudedcensus/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'cloudedcensus-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'CloudedCensusTest.cs'), join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedCore.cs'), join(ROOT, 'mods', 'ts3fixes', 'src', 'UnloadDesimCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

// Source-shape check of the page-in replay (docs/370 §27): the game DLLs are not loadable here, so the replay's EA steps are
// pinned by text. A dropped step (door/light LoadWorldBuilderData, the key-remap clear, a pin step) must fail here.
import { readFileSync } from 'node:fs';
const src = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedReplay.cs'), 'utf8');
const steps = ['step = "Bed"', 'step = "Counter"', 'step = "ParkingSpace"', 'step = "MooringPost"', 'step = "world builder data"', 'step = "TV"',
  'o.DestroyIfEmpty()', 'DonatableComponent.LoadAllWorldBuilderData()', 'TreasureComponent.LoadAllWorldBuilderData()', 'TombObjectData.LoadWorldBuilderData()',
  'WorldBuilderData.Get("AdventureComponent"', 'h.LoadWorldBuilderData()', 'WorldBuilderData.ClearKeyRemap()', 'd.Method.Invoke', 'o.Destroy()'];
let at = 0, bad = 0;
for (const s of steps) {
  const i = src.indexOf(s, at);
  if (i < 0) { console.log(`FAIL replay step missing or out of order: ${s}`); bad++; } else at = i;
}
if (bad) process.exit(1);
console.log(`replay source shape ok (${steps.length} steps in order)`);

// docs/370 §28: OnWorldLoadFinished runs before InWorldState's PostWorldInitializers, so the mark must run after EA's
// WorldBuilderData.StartupComplete body (HasData read before it), never from the world-loaded handler (rerun2: lift never applied).
const born = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedBorn.cs'), 'utf8');
const body = (name: string) => { const i = born.indexOf(name); return i < 0 ? '' : born.slice(i, born.indexOf('\n        }', i)); };
const loaded = body('static void CbWorldLoaded('), hook = body('public static void WbCompleteHook(');
const hasData = hook.indexOf('WorldBuilderData.HasData'), orig = hook.indexOf('WbCompleteOrig();'), mark = hook.indexOf('CbMark();');
if (!loaded || /CbMark\(\)/.test(loaded) || !/sCbMarkPending = /.test(loaded)) { console.log('FAIL the mark runs from CbWorldLoaded (before StartupComplete)'); process.exit(1); }
if (!(hasData >= 0 && hasData < orig && orig < mark)) { console.log('FAIL WbCompleteHook order: HasData, EA body, then the mark'); process.exit(1); }
console.log('mark timing ok (after StartupComplete)');

// docs/370 §30: CbRunChecks waits (CheckAfterReplay) after the replay until the lot's destroyed world-builder data objects left
// it, before CbFinish (rerun3: `diff extra WorldBuilderDataObject` on every check at passes=6).
const checks = body('static void CbRunChecks(');
const replay = checks.indexOf('CbWorldStartReplay('), wait = checks.indexOf('CloudedCore.CheckAfterReplay('), finish = checks.indexOf('CbFinish(');
if (!(replay >= 0 && replay < wait && wait < finish) || !/WorldBuilderDataObject>\(\)\.Length/.test(checks)) { console.log('FAIL CbRunChecks: replay, wait for data objects, then finish'); process.exit(1); }
console.log('check waits for data objects after the replay ok');

// docs/370 §31: the layer's copies of pre-existing architecture objects (Stairs, Pool) are dropped before the replay, the check
// waits until they left the lot, and the architecture objects are never spawns (not kept, never moved by CbSettleKept).
const clear = body('static int CbClearEnsure(');
const drop = checks.indexOf('CbDropArchTwins('), replay2 = checks.indexOf('CbWorldStartReplay(');
if (!(drop >= 0 && drop < replay2) || !checks.includes('CbStillOnLot(lot, k.Dropped)')) { console.log('FAIL CbRunChecks: drop architecture twins before the replay, wait until they left'); process.exit(1); }
if (!clear.includes('if (CbArchObj(g)) { arch.Add') || !clear.includes('sCbKept[id] = keep;')) { console.log('FAIL CbClearEnsure: architecture objects must not be kept spawns'); process.exit(1); }
console.log('architecture twins dropped before the replay ok');

// docs/370 §33: the check and the round trip count the page-in's native-only objects as the lot holds them now (HiddenNow),
// never the page-in snapshot alone (rerun19: hidden 2 then 1 read objects 15/16 with the census equal).
const state = body('static CbLotState CbState(');
if (!/hidden = CloudedCore\.HiddenNow\(hidden, native, visible\);/.test(state) || !/visible\+\+;/.test(state) || !/s\.Count = native - s\.Rand - kept - hidden;/.test(state)) { console.log('FAIL CbState: hidden must be HiddenNow(page-in, native, visible)'); process.exit(1); }
console.log('hidden objects counted as they are now ok');

// docs/370 §35: the round trip names each differing lot's classes against the mark (rerun6 ip: 113/105 with no class named),
// so the mark's classes must outlive the page-in check (cleared only at the next mark).
const trip = body('static string CbRoundTrip(');
if (!trip.includes('"cloudedborn: roundtrip-diff lot=0x"') || !trip.includes('CloudedCore.ClassDiff(mark, st.Classes)') || /sCbMarkClasses\.Remove\(/.test(born)) { console.log('FAIL CbRoundTrip: differing lots must log roundtrip-diff with the mark classes kept for the session'); process.exit(1); }
console.log('round trip names differing classes ok');

// docs/370 §40 R4: mutation - RecloudDecide without the Occupied fact (an NPC home whose residents are not instantiated
// re-clouds) must FAIL the test above.
{
  const core = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedCore.cs'), 'utf8');
  const from = 'kHouseboat, kOccupied, kSimsOn, kHouseholdNear, kSelectedNear', to = 'kHouseboat, kSimsOn, kHouseholdNear, kSelectedNear';
  const fromV = 'f.Houseboat, f.Occupied, f.SimsOn, f.HouseholdNear, f.SelectedNear', toV = 'f.Houseboat, f.SimsOn, f.HouseholdNear, f.SelectedNear';
  if (!core.includes(from) || !core.includes(fromV)) { console.log('FAIL R4 mutation not applied (RecloudDecide text moved)'); process.exit(1); }
  const msrc = join(out, 'cloudedcensus-mut-r4.cs'), mexe = join(out, 'cloudedcensus-mut-r4.exe');
  writeFileSync(msrc, core.replace(from, to).replace(fromV, toV));
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${mexe}`, join(import.meta.dirname, 'CloudedCensusTest.cs'), msrc, join(ROOT, 'mods', 'ts3fixes', 'src', 'UnloadDesimCore.cs')], { stdio: 'pipe' });
  let failed = false;
  try { execFileSync(mexe, [], { stdio: 'pipe' }); } catch { failed = true; }
  if (!failed) { console.log('FAIL R4 mutation (NPC home re-clouds) PASSED - the test does not guard it'); process.exit(1); }
  console.log('R4 mutation (no Occupied fact in RecloudDecide): FAIL as expected');
}

// docs/370 §42 D10: R4 lifts only through DesimClear, which only RcFacts sets, only with unloaddesim on and the household walk
// complete and clear; RecloudOut then calls ClearArea and holds the page-out while a Sim instance is still on the lot.
{
  const core = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedCore.cs'), 'utf8');
  const from = 'if (f.DesimClear == kYes && UnloadDesimCore.Lifts(rule[i])) continue;   // docs/370 §42 (D10)', to = 'if (UnloadDesimCore.Lifts(rule[i])) continue;   // docs/370 §42 (D10)';
  if (!core.includes(from)) { console.log('FAIL D10 mutation anchor missing (RecloudDecide DesimClear gate)'); process.exit(1); }
  const msrc = join(out, 'cloudedcensus-mut-d10.cs'), mexe = join(out, 'cloudedcensus-mut-d10.exe');
  writeFileSync(msrc, core.replace(from, to));
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${mexe}`, join(import.meta.dirname, 'CloudedCensusTest.cs'), msrc, join(ROOT, 'mods', 'ts3fixes', 'src', 'UnloadDesimCore.cs')], { stdio: 'pipe' });
  let failed = false;
  try { execFileSync(mexe, [], { stdio: 'pipe' }); } catch { failed = true; }
  if (!failed) { console.log('FAIL D10 mutation (R4 lifted without DesimClear) PASSED - the test does not guard it'); process.exit(1); }
  const rcs = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedRecloud.cs'), 'utf8');
  const need: [string, string][] = [
    ['UdOn gate', 'ud = UdOn();'],
    ['DesimClear only with the switch and a clear household walk', 'if (ud) f.DesimClear = house ? CloudedCore.kNo : CloudedCore.kYes;'],
    ['household walk runs with the switch', 'if (f.SimRefers == CloudedCore.kNo || ud)'],
    ['household Sims still refuse open interactions', '!(ud && !UdPlayer(s) && ('],
    ['ClearArea before the page-out', 'ClearArea(lot, "recloud", false, out refs)'],
    ['page-out waits for the Sim instances to leave', 'why = "desim in flight (retry)"'],
  ];
  for (const [n, t] of need) if (!rcs.includes(t)) { console.log('FAIL D10 re-cloud wiring: ' + n); process.exit(1); }
  console.log('D10 mutation (R4 lifted without DesimClear): FAIL as expected; re-cloud desim wiring ok');
}

// docs/370 §43: a first-try -7 that is only a lag waits uncounted (SettleWait); the forced retry stays the ceiling with its own
// line. Mutation: SettleWait without the cap (a real foreign lot would never reach the counted path) must FAIL the test above.
{
  const core = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedCore.cs'), 'utf8');
  const from = '&& tries >= 0 && tries < kSettleMaxTries;', to = '&& tries >= 0;';
  if (!core.includes(from)) { console.log('FAIL settle mutation anchor missing (SettleWait cap)'); process.exit(1); }
  const msrc = join(out, 'cloudedcensus-mut-settle.cs'), mexe = join(out, 'cloudedcensus-mut-settle.exe');
  writeFileSync(msrc, core.replace(from, to));
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${mexe}`, join(import.meta.dirname, 'CloudedCensusTest.cs'), msrc, join(ROOT, 'mods', 'ts3fixes', 'src', 'UnloadDesimCore.cs')], { stdio: 'pipe' });
  let failed = false;
  try { execFileSync(mexe, [], { stdio: 'pipe' }); } catch { failed = true; }
  if (!failed) { console.log('FAIL settle mutation (no cap) PASSED - the test does not guard it'); process.exit(1); }
  const page = body('static bool CbPageIn('), clear2 = body('static int CbClearEnsure(');
  const settle = page.indexOf('CloudedCore.SettleWait('), counted = page.indexOf('sCbFails[id] = ++f;');
  if (!(settle >= 0 && settle < counted) || !page.includes('rc = CbClearEnsure(id, out lag);') || !page.includes('"cloudedborn: pagein-forced-retry lot=0x"')
    || !clear2.includes('if (tries == 0) lag = CloudedCore.kLagView;') || !clear2.includes('{ lag = CloudedCore.kLagDestroy; return -7; }')) {
    console.log('FAIL CbPageIn / CbClearEnsure: a lag must settle before the counted failure, the forced retry logs its own line'); process.exit(1);
  }
  console.log('settle mutation (no cap): FAIL as expected; first-try lag settles uncounted ok');
}

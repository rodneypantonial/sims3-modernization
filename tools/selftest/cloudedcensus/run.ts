// Offline self-check of the must-load rules of clouded progressive world load (mods/ts3fixes/src/CloudedCore.cs, docs/370).
// Windows (.NET Framework csc).
//   node tools/selftest/cloudedcensus/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync } from 'node:fs';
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
const steps = ['step = "Bed"', 'step = "Counter"', 'step = "ParkingSpace"', 'step = "MooringPost"', 'step = "SlidingBookcase"', 'step = "world builder data"', 'step = "TV"',
  'CbOwnablesReplay(lot, ref step);', 'step = "Vehicle"', 'OnStartupFogSnow', 'CreateHoverEffectHelper', 'step = "BikeRack"', 'mReservedBikes', 'step = "Crib"', 'ParentStuffedAnimal',
  'o.DestroyIfEmpty()', 'CbReadKeyed(lot)',
  'WorldBuilderData.Get("AdventureComponent"', 'h.LoadWorldBuilderData()', 'WorldBuilderData.ClearKeyRemap()', 'd.Method.Invoke', 'o.Destroy()'];
let at = 0, bad = 0;
for (const s of steps) {
  const i = src.indexOf(s, at);
  if (i < 0) { console.log(`FAIL replay step missing or out of order: ${s}`); bad++; } else at = i;
}
// §41.11: the data-keyed readers, EA's order, each per object on the lot
const rkFn = src.indexOf('static int CbReadKeyed(Lot lot)');
let at2 = rkFn;
for (const s of ['GetAllAttributes("DonatableComponent")', 'g.LotCurrent == lot && g.Donatable', 'GetAllAttributes("TreasureComponent")', 'g.LotCurrent == lot && g.TreasureComponent', 'GetAllRoots("TombObjectComponent")', 'g.LotCurrent != lot', 'TombObjectData.ComponentIsMissing(g)']) {
  const i = rkFn < 0 ? -1 : src.indexOf(s, at2);
  if (i < 0) { console.log(`FAIL data-keyed reader step missing or out of order: ${s}`); bad++; } else at2 = i;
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
if (!state.includes('s.Count = CloudedCore.CountNow(native, s.Rand, kept, keptOff, hidden, visible);') || !state.includes('visible++;') || !state.includes('g.LotCurrent != lot')) { console.log('FAIL CbState: count via CountNow with kept spawns seen and off-query (§41.5)'); process.exit(1); }
console.log('hidden objects counted as they are now ok');

// docs/370 §43.4: an untagged non-residential lot gets its venue type from an object count at Lot.PostWorldLoad, so the mark
// pins it (UntaggedVenue), and a page-in from an older list recounts it once the objects are in.
const census = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedCensus.cs'), 'utf8');
if (!census.includes('f.UntaggedVenue = CldB(lot.LotType != LotType.Residential && lot.CommercialLotSubType == CommercialLotSubType.kCommercialUndefined);')) { console.log('FAIL CloudedCensus: UntaggedVenue must use the EA condition'); process.exit(1); }
const fin = body('static void CbFinish(');
if (!/kCommercialUndefined\) \{ lot\.CalculateMetaAutonomyTypeAndConsiderAddingToPublicMetaObjects\(\);/.test(fin)) { console.log('FAIL CbFinish: recount the venue type of an untagged lot after the page-in'); process.exit(1); }
console.log('untagged venue pinned and recounted ok');

// docs/370 §35: the round trip names each differing lot's classes against the mark (rerun6 ip: 113/105 with no class named),
// so the mark's classes must outlive the page-in check (cleared only at the next mark).
const trip = body('static string CbRoundTrip(');
if (!trip.includes('"cloudedborn: roundtrip-diff lot=0x"') || !trip.includes('CloudedCore.ClassDiff(mark, st.Classes)') || /sCbMarkClasses\.Remove\(/.test(born)) { console.log('FAIL CbRoundTrip: differing lots must log roundtrip-diff with the mark classes kept for the session'); process.exit(1); }
console.log('round trip names differing classes ok');

// docs/370 §37: every clouded diag line goes out whole (split pieces, never cut at 470), the level diff rides on the differs and
// roundtrip-diff lines, and the round trip ends with the summary line.
const diagBody = born.slice(born.indexOf('static void CbDiag('), born.indexOf('static void CbDiag(') + 200);
if (!diagBody.includes('DiagPieces(s, CloudedCore.kDiagMax)')) { console.log('FAIL CbDiag must split with DiagPieces'); process.exit(1); }
for (const t of ['CbDiag("cloudedborn: roundtrip-diff lot=', 'CbDiag("cloudedborn: differs lot=', 'CbDiag("cloudedborn: pagein lot=0x" + id.ToString("X16") + " why=" + k.Why', 'CbDiag("cloudedborn: kept lot=', 'CbDiag("cloudedborn: arch-twins lot=', 'CbDiag(l);', 'CbDiag(CloudedCore.Summary(', '" leveldiff "'])
  if (!born.includes(t)) { console.log('FAIL CloudedBorn lost a whole-line diag: ' + t); process.exit(1); }
if (/DiagLine\("cloudedborn: (roundtrip-diff|differs|kept|arch-twins|foreign) /.test(born)) { console.log('FAIL a long clouded diag line bypasses CbDiag (470 cap)'); process.exit(1); }
console.log('clouded diag lines whole + summary ok');
// docs/370 §38 G1: a layer twin's world-builder data (keyed by its world-file id) moves to the kept twin before the drop; a
// conflict or unreadable data keeps the layer copy (differs). Without it a kept Stairs loses its world-file mIsHidden.
const dropFn = body('static List<ObjectGuid> CbDropArchTwins(');
const rk = dropFn.indexOf('CbRekeyWbd(lot, g.ObjectId, arch[pair[i]].ObjectId)'), add = dropFn.indexOf('dropped.Add(g.ObjectId)');
if (!(rk >= 0 && rk < add) || !dropFn.includes('if (rk < 0) { wbdKept++; continue; }')) { console.log('FAIL CbDropArchTwins: re-key world-builder data before the drop, keep the copy on conflict'); process.exit(1); }
console.log('architecture twin world-builder data re-keyed before the drop ok');

// docs/370 §38 G9/G10: the twin drop does not skip a lot a household moved into after its page-in (the drop restores vanilla);
// a household found on a still-born lot is never cleared and is logged (household-born).
if (/lot\.Household != null\) return dropped;/.test(dropFn)) { console.log('FAIL CbDropArchTwins skips household move-in lots (duplicate Stairs stay)'); process.exit(1); }
if (!clear.includes('"cloudedborn: household-born lot=0x"') || !/if \(lot\.Household != null\) \{[^\n]*return -7; \}/.test(clear)) { console.log('FAIL CbClearEnsure: household lot must stay untouched and be logged'); process.exit(1); }
console.log('household move-in twin drop and household-born log ok');

// docs/370 §41: the mark decides pins by hooks (CldHookPin), the page-in kinds (REC / ENG / ENSURE) come from the classifier.
const cen = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedCensus.cs'), 'utf8');
if (!cen.includes('string pin = sCldLiftWb >= 0 ? CldHookPin(g, out key) : CldPinOf(g, out key);') || !cen.includes('"cloudedhooks: disagree type="')) { console.log('FAIL mark not wired to the hook classifier'); process.exit(1); }
if (!born.includes('CbArchObj(GameObject g) { return CloudedCore.Has(CldHooksOf(g.GetType()), CloudedCore.kRuleRec)') || !born.includes('CloudedCore.kRuleEng)) l.Add(g);') || !born.includes('CloudedCore.kRuleEnsure)) l.Add(g);')) { console.log('FAIL page-in kinds not by hook'); process.exit(1); }
console.log('hook classifier wired (mark + page-in) ok');

// mutations: each must turn the selftest red (proves the tests see the rule)
import { writeFileSync } from 'node:fs';
const core = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedCore.cs'), 'utf8');
const mutants: [string, string, string][] = [
  ['CC override no longer pins', 'if (!l.Known && (l.Statics > 0 || l.Instance > 0 || l.Cctor))', 'if (false)'],
  ['unknown H3 default not PIN', 'H3(kRulePin, "BarProfessional"', 'H3(kRuleWhole, "BarProfessional"'],
  ['RP always lifted', 'h.Pins = !(lifts && PinLifted(h.Key, wbKnown, spawnerQuiet));', 'h.Pins = false;'],
  ['Platform not REC', '{ "Stairs", "Pool", "Platform" }', '{ "Stairs", "Pool" }'],
  ['drop keeps unrecorded copies', 'Array.IndexOf(recordIds, layerIds[i]) < 0', 'Array.IndexOf(recordIds, layerIds[i]) >= 0'],
  ['untagged venue not refused', 'f.PurchasableVenue, f.UntaggedVenue, f.TombOrShell', 'f.PurchasableVenue, kNo, f.TombOrShell'],
  ['kept spawn off-query counted', 'native - rand - keptSeen - keptOff -', 'native - rand - keptSeen -'],
  ['ownables lifted without the switch', 'case "Crib": return OwnablesLift;', 'case "Crib": return true;'],
  ['proxy: unserved pin born', 'if (p == null || !Served(p)) return false;', 'if (p == null) return false;'],
  ['proxy: owned-elsewhere vehicle served', 'pinKey == "resident vehicle" ||', 'pinKey.EndsWith("vehicle") ||'],
  ['proxy: lead ignored', 'return MinutesUntil(nowHour, startHour, endHour) <= leadMinutes;', 'return MinutesUntil(nowHour, startHour, endHour) <= 0;'],
  ['proxy: midnight window', 'h >= start || h < end', 'h >= start && h < end'],
  ['resident vehicle released', 'if (resident) return "resident vehicle";', 'if (false) return "resident vehicle";'],
  ['ownables pin again', 'H3(kRuleRp, "Vehicle", "BikeRack", "Crib");', 'H3(kRulePin, "Vehicle", "BikeRack", "Crib");'],
  ['keep: other pins ignored', 'if (pins[i] && !keep[i]) return null;', 'if (false) return null;'],
  ['keep: children not kept', 'if (keep[p] && !keep[i]) { keep[i] = true; grew = true; }', ''],
  ['keep: off-lot link allowed', 'if (p < -1 || p >= n) { if (keep[i]) return null; continue; }', 'if (p < -1 || p >= n) continue;'],
  ['keep: whole lot accepted', 'return kept < n ? keep : null;', 'return keep;'],
  ['role giver pins residential', 'if (community && HasIface(ifaces, "IRoleGiver"))', 'if (HasIface(ifaces, "IRoleGiver"))'],
  ['H7 role-giver class pins residential', '&& (community || !RoleGiverClass(l.Name))', ''],
  ['proxy: wrap cover ignored', 'if (a > b) maxWrapE', 'if (false) maxWrapE'],
  ['proxy: window end not widened', 'Math.Ceiling(end * 4) + 1', 'Math.Ceiling(end * 4)'],
  ['keep: urnstone kind', 'pinKey == "rabbit hole" || pinKey == "role giver"', 'pinKey != null'],
];
let killed = 0;
for (const [name, from, to] of mutants) {
  if (!core.includes(from)) { console.log('FAIL mutant anchor missing: ' + name); process.exit(1); }
  const mf = join(out, 'CloudedCore.mutant.cs'), me = join(out, 'cloudedcensus-mutant.exe');
  writeFileSync(mf, core.replace(from, to));
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${me}`, join(import.meta.dirname, 'CloudedCensusTest.cs'), mf, join(ROOT, 'mods', 'ts3fixes', 'src', 'UnloadDesimCore.cs')], { stdio: 'ignore' });
  try { execFileSync(me, [], { stdio: 'ignore' }); console.log('FAIL mutant survived: ' + name); } catch { killed++; }
}
if (killed !== mutants.length) process.exit(1);
console.log(`mutations killed ${killed}/${mutants.length}`);

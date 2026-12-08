// Behaviour tests of the clouding gate decisions with a mutation kill rate (test audit 12-08 part B): teleport gate, spawn gate,
// venue hooks H1 / H2 on the sliced page-in, lot states (CloudedCore), save-load hold (CSL, only once S4's HoldObject is in).
// Each area compiles GatesTest.cs with its define and its cores; then every mutation (one per exemption branch, ceiling,
// refusal-to-vanilla and never-strand rule) is compiled from a copy of its core and must FAIL. Source-shape checks pin the
// wiring (household predicates, HouseholdToo never lifting a teleport / refusal / clear), each with a source mutation it must catch.
// Windows (.NET Framework csc).
//   node tools/selftest/cloudinggates/run.ts            tests + every mutation (prints killed/total)
//   node tools/selftest/cloudinggates/run.ts --quick    tests + shape only
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const rd = (f: string) => readFileSync(join(SRC, f), 'latin1');

const hasCsl = rd('CloudedCore.cs').includes('public static bool HoldObject(');
const AREAS: Record<string, string[]> = {
  TP: ['CloudedTeleportGateCore.cs'],
  SPAWN: ['CloudedSpawnGateCore.cs'],
  SLICED: ['CloudedSlicedCore.cs'],
  LOT: ['CloudedCore.cs', 'UnloadDesimCore.cs'],
  ...(hasCsl ? { CSL: ['CloudedCore.cs', 'UnloadDesimCore.cs'] } : {}),
};

// compile one area (one core optionally replaced by mutated text) and run it; true = all cases passed
function run(area: string, tag: string, swap?: [string, string]): boolean {
  const files = AREAS[area].map((f) => {
    if (!swap || swap[0] !== f) return join(SRC, f);
    const p = join(out, `cloudinggates-${tag}-${f}`);
    writeFileSync(p, swap[1], 'latin1');
    return p;
  });
  const exe = join(out, `cloudinggates-${area}${tag ? '-' + tag : ''}.exe`);
  const quiet = !!swap;
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/define:${area}`, `/out:${exe}`,
    join(import.meta.dirname, 'GatesTest.cs'), ...files], { stdio: quiet ? 'ignore' : 'inherit' });
  try { execFileSync(exe, [], { stdio: quiet ? 'ignore' : 'inherit' }); return true; } catch { return false; }
}

let bad = 0;
const fail = (m: string) => { console.log('FAIL ' + m); bad++; };
for (const a of Object.keys(AREAS)) if (!run(a, '')) fail(`area ${a}`);
if (!hasCsl) console.log('note: CSL area skipped (CloudedCore.HoldObject not in this tree; it comes with docs/389 S4)');

// ---- source shape: the production sites feed the cores the right household facts ----
type Shape = [string, string, (s: string) => boolean, [string, string]];   // name, file, check, source mutation it must catch
const SHAPES: Shape[] = [
  ['tpgate: HouseholdToo never lifts a teleport / far take (no HouseholdExempt)', 'CloudedTeleportGate.cs', (s) => !s.includes('HouseholdExempt('),
    ['if (!UhOn() || !TpGateCore.FarScope(true, UdPlayer(sim), false)) return false;', 'if (!UhOn() || !TpGateCore.FarScope(true, HouseholdExempt(sim), false)) return false;']],
  ['tpgate: far take scope from UdPlayer', 'CloudedTeleportGate.cs', (s) => s.includes('if (!UhOn() || !TpGateCore.FarScope(true, UdPlayer(sim), false)) return false;'),
    ['TpGateCore.FarScope(true, UdPlayer(sim), false)', 'TpGateCore.FarScope(true, false, false)']],
  ['tpgate: H1 trip start scope + TripTake npc = !UdPlayer', 'CloudedTeleportGate.cs',
    (s) => s.includes('if (a == null || !TpGateCore.FarScope(true, UdPlayer(a), a.LotCurrent == lot)) return true;') && s.includes('TpGateCore.TripTake(true, !UdPlayer(a), TownieUnseen(a, null), a.LotCurrent == lot, st)'),
    ['TpGateCore.TripTake(true, !UdPlayer(a),', 'TpGateCore.TripTake(true, true,']],
  ['tpgate: H2 far candidate scope', 'CloudedTeleportGate.cs', (s) => s.includes('!UhOn() || !TpGateCore.FarScope(true, UdPlayer(a), a.LotCurrent == lot)) return false;'),
    ['!UhOn() || !TpGateCore.FarScope(true, UdPlayer(a), a.LotCurrent == lot)) return false;', '!UhOn()) return false;']],
  ['tpgate: route catch-all scope', 'CloudedTeleportGate.cs', (s) => s.includes('!UhOn() || !TpGateCore.FarScope(true, UdPlayer(s), false)) return false;'),
    ['!TpGateCore.FarScope(true, UdPlayer(s), false)', 'false']],
  ['tpgate: seen-after-hold gives up', 'CloudedTeleportGate.cs', (s) => s.includes('st = TpGateCore.AfterHold(was, st, TownieUnseen(sim, null) && UfGoalUnseen(pos));'),
    ['TownieUnseen(sim, null) && UfGoalUnseen(pos)', 'true']],
  ['tpgate: an error refuses (vanilla path)', 'CloudedTeleportGate.cs', (s) => /catch \(Exception\) \{ return true; \}\s*\/\/ unknown = no placement/.test(s),
    ['catch (Exception) { return true; }   // unknown = no placement', 'catch (Exception) { return false; }   // unknown = no placement']],
  ['tpgate: hold gives up on cancel / gone', 'CloudedTeleportGate.cs', (s) => s.includes('if (sim.HasBeenDestroyed || sim.HasExitReason(ExitReason.Canceled) || sim.HasExitReason(ExitReason.CanceledByScript)) { st = TpGateCore.kGiveUp; break; }'),
    ['{ st = TpGateCore.kGiveUp; break; }', '{ break; }']],
  ['spawngate: household reference by IsPlayerSim, never HouseholdExempt', 'CloudedSpawnGate.cs', (s) => s.includes('foreach (Sim s in refs) if (IsPlayerSim(s)) hh = true;') && !s.includes('HouseholdExempt('),
    ['if (IsPlayerSim(s)) hh = true;', 'if (HouseholdExempt(s)) hh = true;']],
  ['sliced: H1 run act from IsPlayerSim', 'CloudedSliced.cs', (s) => s.includes('CloudedSlicedCore.RunAct(IsPlayerSim(a), SpiLoading(lot.LotId), SpiEtaOn());'),
    ['RunAct(IsPlayerSim(a),', 'RunAct(false,']],
  ['sliced: H2 queue act from IsPlayerSim', 'CloudedSliced.cs', (s) => s.includes('bool p = IsPlayerSim(a);') && s.includes('CloudedSlicedCore.QueueAct(p, SpiLoading(id), SpiEtaOn(), p && CbIndex(id) >= 0);'),
    ['bool p = IsPlayerSim(a);', 'bool p = HouseholdExempt(a);']],
  ['sliced: HouseholdToo never lifts a refusal (no HouseholdExempt)', 'CloudedSliced.cs', (s) => !s.includes('HouseholdExempt('),
    ['bool p = IsPlayerSim(a);', 'bool p = HouseholdExempt(a);']],
  ['venues: H1 runs the gate, then the sliced hook, then the page-in', 'CloudedVenues.cs',
    (s) => /if \(!TgTripStart\(ii, VnLotOf\(ii\.Target\)\)\) return false; if \(!SpiRunHook\(ii, VnLotOf\(ii\.Target\)\)\) return false; VnDest\(/.test(s),
    ['if (!SpiRunHook(ii, VnLotOf(ii.Target))) return false; ', '']],
];
const src: Record<string, string> = {};
let shapeKilled = 0;
for (const [name, file, ok, [a, b]] of SHAPES) {
  const s = src[file] ??= rd(file);
  if (!ok(s)) { fail(`shape: ${name}`); continue; }
  if (!s.includes(a)) { fail(`shape mutation anchor missing: ${name}`); continue; }
  if (ok(s.replace(a, b))) fail(`shape check does not catch its mutation: ${name}`); else shapeKilled++;
}

if (process.argv.includes('--quick')) {
  if (bad) process.exit(1);
  console.log(`cloudinggates ok (shape ${SHAPES.length})`);
  process.exit(0);
}

// ---- core mutations: [area, core file, name, exact text, replacement] ----
const MUTS: [string, string, string, string, string][] = [
  ['TP', 'CloudedTeleportGateCore.cs', 'far scope: player lifted', 'return farOn && !player && !sameLot;', 'return farOn && !sameLot;'],
  ['TP', 'CloudedTeleportGateCore.cs', 'far scope: same lot', 'return farOn && !player && !sameLot;', 'return farOn && !player;'],
  ['TP', 'CloudedTeleportGateCore.cs', 'trip take: npc only', 'return farOn && npc && unseen && !sameLot && st == kClouded;', 'return farOn && unseen && !sameLot && st == kClouded;'],
  ['TP', 'CloudedTeleportGateCore.cs', 'trip take: seen never', 'return farOn && npc && unseen && !sameLot && st == kClouded;', 'return farOn && npc && !sameLot && st == kClouded;'],
  ['TP', 'CloudedTeleportGateCore.cs', 'far state: unloading', 'return st == kClouded || st == kUnloading; }', 'return st == kClouded; }'],
  ['TP', 'CloudedTeleportGateCore.cs', 'far state: loading joins', 'return st == kClouded || st == kUnloading; }', 'return st != kLoaded; }'],
  ['TP', 'CloudedTeleportGateCore.cs', 'after hold: seen ignored', 'return st == kLoaded && was != st && !stillUnseen ? kGiveUp : st;', 'return st;'],
  ['TP', 'CloudedTeleportGateCore.cs', 'state: unloading first', 'if (unloading) return kUnloading;', ''],
  ['TP', 'CloudedTeleportGateCore.cs', 'holds: unloading', 'return st == kLoading || st == kUnloading;', 'return st == kLoading;'],
  ['TP', 'CloudedTeleportGateCore.cs', 'ceiling never', 'return waitedMs >= kHoldCeilingMs;', 'return false;'],
  ['TP', 'CloudedTeleportGateCore.cs', 'ceiling off by one', 'return waitedMs >= kHoldCeilingMs;', 'return waitedMs > kHoldCeilingMs;'],
  ['TP', 'CloudedTeleportGateCore.cs', 'ceiling short', 'kHoldCeilingMs = 60000;', 'kHoldCeilingMs = 5000;'],
  ['TP', 'CloudedTeleportGateCore.cs', 'placement: give-up places', 'return kRefuse;   // clouded with far off', 'return kPlace;   // clouded with far off'],
  ['TP', 'CloudedTeleportGateCore.cs', 'placement: far on without switch', 'if (st == kClouded && farOn) return kFarFirst;', 'if (st == kClouded) return kFarFirst;'],
  ['SPAWN', 'CloudedSpawnGateCore.cs', 'clear: household reference ignored', 'return !inInventory && !hasParent && !inUse && !householdRef;', 'return !inInventory && !hasParent && !inUse;'],
  ['SPAWN', 'CloudedSpawnGateCore.cs', 'clear: inventory ignored', 'return !inInventory && !hasParent && !inUse && !householdRef;', 'return !hasParent && !inUse && !householdRef;'],
  ['SPAWN', 'CloudedSpawnGateCore.cs', 'clear: held ignored', 'return !inInventory && !hasParent && !inUse && !householdRef;', 'return !inInventory && !inUse && !householdRef;'],
  ['SPAWN', 'CloudedSpawnGateCore.cs', 'clear: in use ignored', 'return !inInventory && !hasParent && !inUse && !householdRef;', 'return !inInventory && !hasParent && !householdRef;'],
  ['SPAWN', 'CloudedSpawnGateCore.cs', 'class C exclusion off', 'return !Excluded(classChain) && !Any(classChain, kOneShotNot) && Any(classChain, kOneShot);', 'return !Any(classChain, kOneShotNot) && Any(classChain, kOneShot);'],
  ['SPAWN', 'CloudedSpawnGateCore.cs', 'collected rock cleared', 'return !collected && rgmGuid != null', 'return rgmGuid != null'],
  ['SLICED', 'CloudedSlicedCore.cs', 'H1 player refused on loading', 'if (!player) return loading ? kActRefuse : kActRun;\r\n            return etaOn ? kActWait : kActRun;', 'if (!player || loading) return loading ? kActRefuse : kActRun;\r\n            return etaOn ? kActWait : kActRun;'],
  ['SLICED', 'CloudedSlicedCore.cs', 'H1 NPC refused always', 'if (!player) return loading ? kActRefuse : kActRun;\r\n            return etaOn ? kActWait : kActRun;', 'if (!player) return kActRefuse;\r\n            return etaOn ? kActWait : kActRun;'],
  ['SLICED', 'CloudedSlicedCore.cs', 'H1 player never waits', 'return etaOn ? kActWait : kActRun;', 'return kActRun;'],
  ['SLICED', 'CloudedSlicedCore.cs', 'H2 player refused on loading', 'if (!player) return loading ? kActRefuse : kActRun;\r\n            return etaOn && clouded', 'if (!player || loading) return loading ? kActRefuse : kActRun;\r\n            return etaOn && clouded'],
  ['SLICED', 'CloudedSlicedCore.cs', 'H2 queues a loaded lot', 'return etaOn && clouded ? kActWait : kActRun;', 'return etaOn ? kActWait : kActRun;'],
  ['SLICED', 'CloudedSlicedCore.cs', 'wait: no hard cap', 'if (waitedMs >= kHardCapMs) return 3;', ''],
  ['SLICED', 'CloudedSlicedCore.cs', 'wait: no 5 s cap', 'return waitedMs >= kEdgeCapMs ? 2 : 1;', 'return 1;'],
  ['SLICED', 'CloudedSlicedCore.cs', 'route wait: uncapped', 'return leftMs > etaMs && waitedMs < kEdgeCapMs; }', 'return leftMs > etaMs; }'],
  ['LOT', 'CloudedCore.cs', 'decide: household unknown lifted', 'if (f.HouseholdKnown != kYes) return f.HouseholdKnown == kNo ? kNoHousehold : kUnknownFact;\r\n            int[] rule = { kActive, kHome, kHouseholdProperty, kHouseboat, kSimsOn', 'int[] rule = { kActive, kHome, kHouseholdProperty, kHouseboat, kSimsOn'],
  ['LOT', 'CloudedCore.cs', 'decide: unknown fact = no', 'if (val[i] == kYes) return rule[i];\r\n                if (val[i] != kNo) return kUnknownFact;\r\n            }\r\n            if (f.ObjectsScanned != kYes || f.Objects < 0) return kUnknownFact;\r\n            if (f.PinnedObject', 'if (val[i] == kYes) return rule[i];\r\n            }\r\n            if (f.ObjectsScanned != kYes || f.Objects < 0) return kUnknownFact;\r\n            if (f.PinnedObject'],
  ['LOT', 'CloudedCore.cs', 'decide: near-household skipped', 'continue;  // vacant home: later', 'continue;  // vacant home: later\r\n                if (rule[i] == kHouseholdNear) continue;'],
  ['LOT', 'UnloadDesimCore.cs', 'de-sim lifts household home', 'return reason == CloudedCore.kSimsOn ||', 'return reason == CloudedCore.kHome || reason == CloudedCore.kHouseholdProperty || reason == CloudedCore.kHouseholdNear || reason == CloudedCore.kSimsOn ||'],
  ['LOT', 'CloudedCore.cs', 'decide: unknown resort lifted', 'f.Resort == kNo) continue;   // venue: page-in', 'f.Resort != kYes) continue;   // venue: page-in'],
  ['LOT', 'CloudedCore.cs', 're-cloud: selected-near dropped', 'f.HouseholdNear, f.SelectedNear', 'f.HouseholdNear, kNo'],
  ['LOT', 'CloudedCore.cs', 're-cloud: household unknown lifted', 'if (f.HouseholdKnown != kYes) return f.HouseholdKnown == kNo ? kNoHousehold : kUnknownFact;\r\n            int[] rule = { kActive, kHome, kHouseholdProperty, kHouseboat, kOccupied', 'int[] rule = { kActive, kHome, kHouseholdProperty, kHouseboat, kOccupied'],
  ['LOT', 'CloudedCore.cs', 're-cloud: unknown fact = no', '(D10): ClearArea clears the NPC Sims\r\n                if (val[i] == kYes) return rule[i];\r\n                if (val[i] != kNo) return kUnknownFact;', '(D10): ClearArea clears the NPC Sims\r\n                if (val[i] == kYes) return rule[i];'],
  ['LOT', 'CloudedCore.cs', 'vacant row: household unknown', 'f.DesimClear == kYes && f.HouseholdKnown == kYes && f.HouseholdHome == kNo', 'f.DesimClear == kYes && f.HouseholdHome == kNo'],
  ['LOT', 'CloudedCore.cs', 'vacant row: home', '&& f.HouseholdHome == kNo\r\n', '\r\n'],
  ['LOT', 'CloudedCore.cs', 'vacant row: property unknown', '&& f.HouseholdProperty == kNo && f.ActiveLot == kNo;', '&& f.HouseholdProperty != kYes && f.ActiveLot == kNo;'],
  ['LOT', 'CloudedCore.cs', 'vacant row: active lot', '&& f.HouseholdProperty == kNo && f.ActiveLot == kNo;', '&& f.HouseholdProperty == kNo;'],
  ['LOT', 'CloudedCore.cs', 'born page-in: unknown state', 'return !hasHousehold || (hhKnown && !isActiveHousehold && !isActiveLot);', 'return !hasHousehold || (!isActiveHousehold && !isActiveLot);'],
  ['LOT', 'CloudedCore.cs', 'born page-in: active household', 'return !hasHousehold || (hhKnown && !isActiveHousehold && !isActiveLot);', 'return !hasHousehold || (hhKnown && !isActiveLot);'],
  ['LOT', 'CloudedCore.cs', 'born page-in: active lot', 'return !hasHousehold || (hhKnown && !isActiveHousehold && !isActiveLot);', 'return !hasHousehold || (hhKnown && !isActiveHousehold);'],
  ['LOT', 'CloudedCore.cs', 'check: no ceiling (strands)', 'return passes >= kCheckMaxPasses || (passes >= 2 && visible >= native);', 'return passes >= 2 && visible >= native;'],
  ['LOT', 'CloudedCore.cs', 'replay check: no ceiling', 'return dataObjectsLeft <= 0 || passes >= kWbdMaxPasses;', 'return dataObjectsLeft <= 0;'],
  ['LOT', 'CloudedCore.cs', 'save drain: no ceiling', 'return !travel && pending > 0 && frames < kSaveDrainFrames;', 'return !travel && pending > 0;'],
  ['LOT', 'CloudedCore.cs', 'save drain: travel waits', 'return !travel && pending > 0 && frames < kSaveDrainFrames;', 'return pending > 0 && frames < kSaveDrainFrames;'],
  ['LOT', 'CloudedCore.cs', 'settle: no ceiling', '&& tries >= 0 && tries < kSettleMaxTries;', '&& tries >= 0;'],
  ...(hasCsl ? [
    ['CSL', 'CloudedCore.cs', 'hold: unknown proxy held', 'return scriptLogic && proxyBound == kNo; }', 'return scriptLogic && proxyBound != kYes; }'],
    ['CSL', 'CloudedCore.cs', 'hold: any object', 'return scriptLogic && proxyBound == kNo; }', 'return proxyBound == kNo; }'],
    ['CSL', 'CloudedCore.cs', 'defer: refusal ignored', 'return decide == kCloudable && owned == kNo', 'return owned == kNo'],
    ['CSL', 'CloudedCore.cs', 'defer: owner unknown listed', 'return decide == kCloudable && owned == kNo', 'return decide == kCloudable && owned != kYes'],
    ['CSL', 'CloudedCore.cs', 'defer: community unknown listed', '(community == kYes || (community == kNo && vacantHome))', '(community == kYes || vacantHome)'],
  ] as [string, string, string, string, string][] : []),
];
let killed = 0;
MUTS.forEach(([area, file, name, a0, b0], i) => {
  const text = readFileSync(join(SRC, file), 'latin1');
  const eol = (t: string) => text.includes('\r\n') ? t : t.replace(/\r\n/g, '\n');   // anchors are written CRLF (Windows checkout); LF trees too
  const a = eol(a0), b = eol(b0);
  if (text.split(a).length !== 2) { fail(`mutation anchor not unique or missing: ${area} ${name}`); return; }
  const ok = run(area, `m${i}`, [file, text.replace(a, b)]);
  console.log(`${ok ? 'SURVIVED' : 'killed'} mutation: ${area} ${name}`);
  if (ok) bad++; else killed++;
});
console.log(`cloudinggates mutations: killed ${killed}/${MUTS.length} core, ${shapeKilled}/${SHAPES.length} shape`);
if (bad) process.exit(1);
console.log('cloudinggates ok');

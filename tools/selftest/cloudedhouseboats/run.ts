// Offline self-check of clouded lever 2 (port + houseboat units, mods/ts3fixes/src/CloudedHouseboatsCore.cs, docs/370 §44).
// Windows (.NET Framework csc).
//   node tools/selftest/cloudedhouseboats/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const test = join(import.meta.dirname, 'CloudedHouseboatsTest.cs'), coreFile = join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedHouseboatsCore.cs');
const exe = join(out, 'cloudedhouseboats-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, test, coreFile], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

// glue shape (game DLLs not loadable here): the switch gate, the household-first candidate call, whole-unit marking, the unit
// page-in from CbPageIn, the split check from CbStep, and the pin skip only while the mark's unit set is filled
const src = (f: string) => readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', f), 'utf8');
const glue = src('CloudedHouseboats.cs'), born = src('CloudedBorn.cs'), cen = src('CloudedCensus.cs');
const unit = src('CloudedRecloudUnit.cs'), rc = src('CloudedRecloud.cs');
const need: [string, string, string][] = [
  [glue, 'Instantiator.kCloudedHouseboats', 'switch gate'],
  [glue, 'if (hh == null) return true;', 'unknown household scope counts as household'],
  [glue, 'CloudedHouseboatsCore.Whole(sHbMembers[r.Unit], k)', 'whole units only'],
  [born, 'if (hbU > 0) return HbPageUnit(id, hbU, why);', 'CbPageIn pages a unit whole'],
  [born, 'HbSplitCheck();', 'split check in live mode'],
  [born, 'if (hbUnit > 0) { HbDefer(hbUnit, lot, st, rowFlags, rowExt); continue; }', 'unit members deferred, not marked alone'],
  [glue, 'CloudedIc.MarkExt(Lo(id), Hi(id), r.Ext | CloudedHouseboatsCore.UnitBits(r.Unit));', 'unit number in the ext word (docs/370 §55)'],
  [glue, 'UnitOf(CloudedIc.Expect(Lo(id), Hi(id), 5))', 'born unit read from the ext word'],
  [born, 'added += HbMarkUnits(markSp);', 'units marked before the mark closes'],
  [glue, 'FpMark(r.Lot, id, markSp);', 'unit rows get the identity basis (docs/370 §145.7)'],
  // docs/394 I-749-12: pairing from the live hull's own port, in both unit gates, and the conflict refusal
  [glue, 'Houseboat hull = HbHullAt(g, hulls, out twoHulls);', 'mark pairs from the live hull'],
  [unit, 'hull = HbHullAt(g, HbLiveHulls(), out twoHulls);', 'unit re-cloud pairs from the live hull'],
  [glue, 'if (!Instantiator.kCloudedHouseboats || hulls == null) return back;', 'pairing behind kCloudedHouseboats'],
  [glue, 'h.GetPortGangway() != g', 'claims read the hull own port'],
  [glue, 'busy, units, twoHulls);', 'mark passes the conflict'],
  [unit, 'busy, 0, twoHulls);', 'unit re-cloud passes the conflict'],
  [cen, 'if (sHbObj.Count > 0 && sHbObj.ContainsKey(g.ObjectId)) continue;', 'hull / gangway pin skip'],
  // docs/370 §78.2 unit re-cloud glue
  [unit, 'RecloudOn() && ShortcutOn("cloudedrecloudunits")', 'unit re-cloud switch gate (needs cloudedrecloud)'],
  [unit, 'bool hullHh = CloudedHouseboatsCore.HullHousehold(hh == null, owner == null, owner != null && (owner == hh || owner.IsActive));', 'unit re-cloud: unknown scope counts as household (HullHousehold unit-tested in householdexempt)'],
  [unit, 'CloudedHouseboatsCore.Candidate(HbHouseholdSails(),', 'unit re-cloud: household sails first'],
  [unit, 'CloudedIc.PagedExt(Lo(hbId), Hi(hbId), CloudedHouseboatsCore.UnitBits(unit))', 'unit word on the houseboat page row'],
  [unit, 'CloudedIc.PagedExt(Lo(portId), Hi(portId), CloudedHouseboatsCore.UnitBits(unit))', 'unit word on the port page row'],
  [unit, 'sRcHullLotField.SetValue(h, 0UL);', 'hull Dispose cannot delete the houseboat lot'],
  [unit, 'lot.ParentToHouseboat(hull);', 'hull re-parents its lot after page-in'],
  [unit, 'if (RcIsOut(hb.LotId)) return dock;', 'a retry picks the unit whose houseboat lot is already out'],
  [rc, 'if (RcUnitLifted(lot.LotId)) return null;', 'unit refusal lifted only for the op members'],
  [rc, 'string hullWhy = RcHullsOut(vector);', 'hull detach before the port destroys'],
  [rc, 'RcHullRebind();', 'rebind on page-in'],
  [rc, 'if (op.StartsWith("recloud-unit")) return RcUnitRun(op);', 'unit op dispatch'],
];
let bad = 0;
for (const [s, n, w] of need) if (!s.includes(n)) { console.log('FAIL glue missing: ' + w); bad++; }
if (bad) process.exit(1);
console.log(`glue shape ok (${need.length})`);

// mutations: each must turn the selftest red
const core = readFileSync(coreFile, 'utf8');
const mutants: [string, string, string][] = [
  ['household boat allowed', 'if (hull && hullHousehold) return kHouseholdBoat;', ''],
  ['household sails ignored', 'if (householdSails) return kHouseholdSails;', ''],
  ['part unit marks', 'members > 0 && markable == members', 'members > 0 && markable > 0'],
  ['split misses one-of-two', 'born > 0 && born < listed', 'born > 0 && born < listed - 1'],
  ['ports not first', 'if (isPort[i]) o[k++] = i;', 'if (!isPort[i]) o[k++] = i;'],
  ['no-row reads as unit', 'ext == ~0u ? 0 :', ''],
  ['unit port lifted before the houseboat lot is out', 'return lot == opPort && hbOut;', 'return lot == opPort;'],
  ['free unit reuses a held number', 'if (x == u) taken = true;', ''],
  ['lone houseboat lot never paged back', 'return !retry || waitedUs >= kUnitRetryUs;', 'return waitedUs >= kUnitRetryUs;'],
  ['two claims pair', 'if (claims > 1) return kPairConflict;', ''],
  ['live claim ignored', 'if (claims == 1) return kPairLive;', ''],
  ['stale back-ref used', 'return backRefLive && !backRefClaimsOther ? kPairBackRef : kPairNone;', 'return backRefLive ? kPairBackRef : kPairNone;'],
  ['conflict clouds', 'if (twoHulls) return kTwoHulls;', ''],
  ['unit op lifts any lot', 'if (lot == 0) return false;', 'if (lot != 0) return true;'],
];
let killed = 0;
for (const [name, from, to] of mutants) {
  if (!core.includes(from)) { console.log('FAIL mutant anchor missing: ' + name); process.exit(1); }
  const mf = join(out, 'CloudedHouseboatsCore.mutant.cs'), me = join(out, 'cloudedhouseboats-mutant.exe');
  writeFileSync(mf, core.replace(from, to));
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${me}`, test, mf], { stdio: 'ignore' });
  try { execFileSync(me, [], { stdio: 'ignore' }); console.log('FAIL mutant survived: ' + name); } catch { killed++; }
}
if (killed !== mutants.length) process.exit(1);
console.log(`mutations killed ${killed}/${mutants.length}`);

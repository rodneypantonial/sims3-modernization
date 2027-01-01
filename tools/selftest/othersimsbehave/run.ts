// Behaviour harness of the other-Sims visitor watch (docs/handoff/othersims-port-1231.md, "NOT DONE" 1 and 2) and the role-hour record.
// Compiles the REAL code: whole CloudedOtherSims.cs, CloudedOtherSimsVisitors.cs, CloudedOtherSimsHeld.cs, CloudedOtherSimsPairs.cs,
// CloudedOtherSimsRoleHours.cs and their pure cores, plus slices of CloudedVisitorClear.cs (the visitor clear's question and scan),
// CloudedOtherSimsService.cs (OsServiceAsk, OsServiceLeave) and the act line of CloudedRecloudTrigger.cs (RtScanSlice), against the
// stand-ins in Game.cs (EA) and Ours.cs (our code that is not compiled here), then runs the cases in BehaveTest.cs. Windows (.NET Framework csc).
//   node tools/selftest/othersimsbehave/run.ts [--mutate] [--group N]   (--mutate: each mutant of the real code must fail its group)
// XFAIL lists known faults that another lane fixes: such a case must still fail; once it passes the run is RED until it leaves the list.
import { execFileSync, CSC } from '../csc-shim.ts';
import { killed, once, testPasses } from '../mutant.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), SRC = join(ROOT, 'mods', 'ts3fixes', 'src'), OUT = join(ROOT, 'build', 'selftest', 'othersimsbehave');
const XFAIL: string[] = [];
const WHOLE = ['CloudedOtherSims.cs', 'CloudedOtherSimsVisitors.cs', 'CloudedOtherSimsHeld.cs', 'CloudedOtherSimsPairs.cs', 'CloudedOtherSimsRoleHours.cs',
  'CloudedOtherSimsCore.cs', 'CloudedOtherSimsSliceCore.cs', 'OsVisitCore.cs', 'CloudedOtherSimsHeldCore.cs', 'CloudedOtherSimsRoleHoursCore.cs', 'CloudedOtherSimsPairsCore.cs',
  'CloudedOtherSimsServiceCore.cs', 'CloudedScopeCore.cs', 'CloudedVisitorClearCore.cs', 'CloudedRhCloudCore.cs', 'ScanOnce.cs', 'CloudedStepCore.cs'];
const SLICED: Record<string, RegExp[]> = {
  'CloudedVisitorClear.cs': [/public abstract class VcMethod\b/, /static readonly List<VcMethod> sVcMethods\b/, /sealed class VcOtherType\b/, /static readonly VcOtherType sVcOs\b/,
    /static bool VcPlayer\(Sim s\)/, /static readonly Dictionary<ulong, KeyValuePair<float, long>> sVcNoHhSince\b/, /static bool VcHhFresh\(Sim s\)/,
    /static VcMethod VcAsk\(/, /static Dictionary<Sim, bool> VcCarriers\(/, /static bool VcOnlyLeavers\(/],
  'CloudedOtherSimsService.cs': [/internal static OsAnswer OsServiceAsk\(/, /internal static bool OsServiceLeave\(/],
};
const TRIGGER = 'CloudedRecloudTrigger.cs', ACT_LINE = /if \(RtOccupied\(lot\) && !VcOnlyLeavers\(lot\)\)[^\n]*/;
const rd = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');
const src: Record<string, string> = Object.fromEntries([...WHOLE, ...Object.keys(SLICED), TRIGGER].map(f => [f, rd(f)]));

// one member from its first line to the brace that closes it (strings, chars and line comments do not count)
function member(text: string, start: RegExp, file: string): string {
  const lines = text.split('\n'), at = lines.flatMap((l, i) => start.test(l) ? [i] : []);
  if (at.length !== 1) throw new Error(`${file}: ${start} found ${at.length} times, not once`);
  let depth = 0, opened = false;
  for (let k = at[0]; k < lines.length; k++) {
    const l = lines[k].replace(/"(?:[^"\\]|\\.)*"/g, '""').replace(/'(?:[^'\\]|\\.)'/g, "''").replace(/\/\/.*$/, '');
    for (const ch of l) { if (ch === '{') { depth++; opened = true; } else if (ch === '}') depth--; }
    if ((opened && depth === 0) || (!opened && /;\s*$/.test(l))) return lines.slice(at[0], k + 1).join('\n');
  }
  throw new Error(`${file}: ${start} never closes`);
}

function slices(s: Record<string, string>): string {
  const parts = Object.entries(SLICED).map(([f, res]) => `// ${f}\n` + res.map(r => member(s[f], r, f)).join('\n'));
  const act = ACT_LINE.exec(s[TRIGGER]);
  if (!act) throw new Error(`${TRIGGER}: the act line of RtScanSlice is gone`);
  const line = act[0].replace(/\s*\/\/.*$/, '');
  return `using System; using System.Collections.Generic; using Sims3.Gameplay.Actors; using Sims3.Gameplay.CAS; using Sims3.Gameplay.Core;
using Sims3.Gameplay.Services; using Sims3.Gameplay.Utilities; using Sims3.SimIFace; using Core = Ts3Fixes.CloudedVisitorClearCore;
namespace Ts3Fixes { public static partial class Fixes {
${parts.join('\n')}
// ${TRIGGER}, RtScanSlice: an occupied lot that the visitor clear holds; true = the scan waits for it
internal static bool ScanSlice(Lot lot) { int v = RecloudTriggerCore.kReady; bool occupied = false;
${line}
OsActStep();   // the game acts from OsStep, one slice a step
return occupied && v == RecloudTriggerCore.kWait; }
} }\n`;
}

// the shipped values the cases compare against (Instantiator.cs)
function shipped(): string {
  const ins = rd('Instantiator.cs'), str = (k: string) => { const m = new RegExp(`\\b${k} = "([^"]*)"`).exec(ins); if (!m) throw new Error('Instantiator.cs: no ' + k); return m[1]; };
  const num = (k: string) => { const m = new RegExp(`\\b${k} = ([\\d.]+)f`).exec(ins); if (!m) throw new Error('Instantiator.cs: no ' + k); return m[1]; };
  return `namespace Ts3Fixes { static class Shipped { public const string Hold = ${JSON.stringify(str('kCloudedOtherSimsHold'))}, HeldKinds = ${JSON.stringify(str('kCloudedOtherSimsHeldKinds'))};
public const float LimitMin = ${num('kCloudedOtherSimsServiceLimitMin')}f, LeaveMin = ${num('kCloudedOtherSimsLeaveMin')}f; } }\n`;
}

function build(s: Record<string, string>, tag: string): string {
  const dir = join(OUT, tag || 'base');
  mkdirSync(dir, { recursive: true });
  const files = WHOLE.map(f => { const p = join(dir, f); writeFileSync(p, s[f]); return p; });
  const sl = join(dir, 'Slices.cs'), sh = join(dir, 'Shipped.cs'), exe = join(dir, 'othersimsbehave-test.exe');
  writeFileSync(sl, slices(s)); writeFileSync(sh, shipped());
  const own = ['Game.cs', 'Ours.cs', 'BehaveTest.cs'].map(f => join(import.meta.dirname, f));
  try {
    execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', '/nowarn:0067,0169,0414,0649,0168,0219', `/out:${exe}`, ...own, sl, sh, ...files],
      { stdio: 'pipe', encoding: 'utf8', timeout: 600_000 }); // selftest-pure-ok: a hang limit only
  } catch (e: any) {
    const errs = `${e.stdout ?? ''}${e.stderr ?? ''}\n${e.message ?? ''}`.split('\n').filter(l => /error CS\d+/.test(l)).slice(0, 30);
    throw new Error(`csc failed (${tag || 'base'}):\n` + errs.join('\n'));
  }
  return exe;
}

const groupArg = process.argv.indexOf('--group') >= 0 ? process.argv[process.argv.indexOf('--group') + 1] : null;
const caseArgs = (g: string | null) => [...(g ? ['--group', g] : []), '--xfail', XFAIL.join('|')];
let bad = 0;
let exe = '';
try { exe = build(src, ''); } catch (e: any) { console.log('FAIL the harness does not compile: ' + e.message); process.exit(1); }
let text = '';
try { text = execFileSync(exe, caseArgs(groupArg), { encoding: 'utf8', stdio: 'pipe', timeout: 600_000 }); } // selftest-pure-ok: a hang limit only
catch (e: any) { text = e.stdout ?? ''; if (e.status !== 1) { console.log(text + (e.stderr ?? '')); console.log('FAIL the cases did not run: ' + String(e.message).split('\n')[0]); process.exit(1); } }
process.stdout.write(text);
const lines = text.split('\n');
for (const g of ['0', '1', '2', '3', '4', '5', '6']) {
  if (groupArg && groupArg !== g) continue;
  const of = (k: string) => lines.filter(l => l.startsWith(k + ' ' + g + ': ')).length;
  console.log(`group ${g}: ${of('PASS')} pass, ${of('FAIL')} fail, ${of('XFAIL')} known fail, ${of('XPASS')} known fail now passing`);
}
bad += lines.filter(l => l.startsWith('FAIL ')).length;
for (const x of XFAIL) {
  if (groupArg && !x.startsWith(groupArg + ': ')) continue;
  if (lines.some(l => l.startsWith('XPASS ' + x))) { bad++; console.log(`FAIL known fail now passes, take it off XFAIL in run.ts: ${x}`); }
  else if (!lines.some(l => l.startsWith('XFAIL ' + x))) { bad++; console.log(`FAIL known fail not run (renamed?): ${x}`); }
}

// mutants of the real code: [group whose cases must kill it, file, from, to]
const V = 'CloudedOtherSimsVisitors.cs', G = 'CloudedOtherSims.cs', H = 'CloudedOtherSimsHeld.cs', S = 'CloudedOtherSimsService.cs', VC = 'CloudedVisitorClear.cs';
const MUTANTS: [string, string, string, string][] = [
  ['6', 'CloudedOtherSims.cs', 'if (r.Anchors == null) return;\n            }', 'if (r.Anchors == null) { sOsRound = null; return; }\n            }'],
  ['6', 'CloudedOtherSims.cs', 'sOsBlindAt = -1; }', '}'],
  // 1: settled once, then the lot can go
  ['1', V, 'if (officer != null) officer.Exit();\n            bs.Exit();', 'if (officer != null) officer.Exit();'],
  ['1', V, 'officer.Exit(); officer = null;', 'officer = null;'],
  ['1', V, 'Household home = lot.EffectiveHousehold;\n            if ((bool)OsVisitValue(typeof(BurglarSituation), "SituationExited", bs)) return;', 'Household home = lot.EffectiveHousehold;'],
  ['1', V, '{ why = "scope changed"; return; }\n            if ((bool)OsVisitValue(typeof(BurglarSituation), "SituationExited", bs)) return;', '{ why = "scope changed"; return; }'],
  ['1', V, 'if (may) sOsVisitSeen[id] = m;', 'if (false) sOsVisitSeen[id] = m;'],
  ['1', V, '((MethodInfo)OsVisitHandle(typeof(RepomanSituation), "RescheduleRepossessionThenLeave")).Invoke(ss, null);', ''],
  ['1', V, 'm.Nudged = true;                    // once', '//'],
  ['1', V, 'm.Nudged = true;\n                child.Exit();', 'child.Exit();'],
  ['1', 'OsVisitCore.cs', 'v.Stuck && !v.Nudged ? kCancel', 'v.Stuck ? kCancel'],
  ['1', V, 'if (held != null) why = "held back: " + held + ", " + why;\n                        else OsVisitWatch', 'OsVisitWatch'],
  ['1', V, 'if (!Instantiator.kCloudedOsVisitors) return false;', ''],
  ['1', G, 'if (!s.HasBeenDestroyed && s.LotCurrent == lot) OsAct(s, lot, carriers);', 'if (!s.HasBeenDestroyed && s.LotCurrent == lot) OsAsk(s, lot, carriers);'],
  ['1', TRIGGER, 'if (VcOn()) OsActOn(lot); }', '}'],
  ['1', V, 'if (keeps) foreach (Sim x in home.Sims) EventTracker.SendEvent((EventTypeId)0x91, x);', ''],
  // 2: asking never acts
  ['2', G, 'OsAsk(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return OsAskOr(s, lot, carriers, false); }', 'OsAsk(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return OsAskOr(s, lot, carriers, true); }'],
  ['2', V, 'if (may) sOsVisitSeen[id] = m;', 'sOsVisitSeen[id] = m;'],
  ['2', V, 'if (!may && plan != OsVisitCore.kHold && plan != OsVisitCore.kLive) why += ", the act step settles this";\n            else if', 'if'],
  ['2', V, 'else OsVisitWatch(s, ss, scope, may, ref act, ref why);', 'else OsVisitWatch(s, ss, scope, true, ref act, ref why);'],
  ['2', G, 'OsServiceAsk(s, lot, act)', 'OsServiceAsk(s, lot, true)'],
  ['2', S, 'OsAnswer v; if (OsVisitorAsk(s, lot, act, out v)) return v;', 'OsAnswer v; if (OsVisitorAsk(s, lot, true, out v)) return v;'],
  ['2', S, 'OsAnswer v; if (OsVisitorAsk(s, lot, false, out v)) return false;', 'OsAnswer v; if (OsVisitorAsk(s, lot, true, out v)) return false;'],
  ['2', H, 'if (!act) return 0.0;', ''],
  ['2', H, 'state == "Leave" ? OsPtLeaving(p, act) : 0.0', 'state == "Leave" ? OsPtLeaving(p, true) : 0.0'],
  ['2', H, 'teen ? OsPtWhy(p, act) : null', 'teen ? OsPtWhy(p, true) : null'],
  ['2', H, 'since = now;\n                if (act)\n', 'since = now;\n                if (true)\n'],
  // 3: officer (and burglar) left alone until the next scan
  ['3', V, 'if (CqHousehold(cop, out hh)) return "officer is household:" + hh;', ''],
  ['3', V, 'return TownieUnseen(cop, null) ? null : "officer in sight";', 'return null;'],
  ['3', V, 'if (p != null && p.RequestingSim != null && CqHousehold(p.RequestingSim, out hh)) return "household caller";', ''],
  ['3', V, 'if (HeldSimsCore.HeldBack(HeldSimsCore.kPolice, Instantiator.kCloudedOtherSimsHeldKinds)) return "police held back";', ''],
  ['3', V, 'OsOfficerStays(cop, false)', 'OsOfficerStays(cop, true)'],
  ['3', V, 'string stays = OsOfficerStays(cop, true);\n            if (stays != null) { why = stays; return; }\n            if (OsCarUsed(officer)) { why = "a Sim is in the police car"; return; }\n            if (officer != null)', 'if (OsCarUsed(officer)) { why = "a Sim is in the police car"; return; }\n            if (officer != null)'],
  ['3', V, 'string stays = OsOfficerStays(cop, true);\n            if (stays != null) { why = stays; return; }\n            if (OsCarUsed(officer)) { why = "a Sim is in the police car"; return; }\n            bool curfew', 'if (OsCarUsed(officer)) { why = "a Sim is in the police car"; return; }\n            bool curfew'],
  ['3', V, 'string stays = OsOfficerStays(cop, false);\n                if (stays != null) { why = stays; return; }\n                m.Nudged = true;', 'm.Nudged = true;'],
  ['3', G, 'if (by == null && !TownieUnseen(s, null)) return OsHold(type, "seen");', ''],
  ['3', G, 'if (DrHeld() || !RtGate(CbNowUs(), true)) return;', 'if (!RtGate(CbNowUs(), true)) return;'],
  ['3', G, 'if (DrHeld() || !RtGate(CbNowUs(), true)) return;', 'if (DrHeld()) return;'],
  ['3', G, 'OsLeavingHolds(lot) != null || RcFestivalRefusal(lot) != null)', 'RcFestivalRefusal(lot) != null)'],
  ['3', G, 'OsLeavingHolds(lot) != null || RcFestivalRefusal(lot) != null)', 'OsLeavingHolds(lot) != null)'],
  ['3', G, 'if (player || on.Count == 0)', 'if (on.Count == 0)'],
  // 4: the household sites of the visitor package
  ['4', V, 'h != null && (h == active || OsTravel(h))', 'h != null && (h == active)'],
  ['4', V, 'h != null && (h == active || OsTravel(h))', 'h != null && (OsTravel(h))'],
  ['4', V, 'OsVisitCore.Scope(h != null, active != null,', 'OsVisitCore.Scope(h != null, true,'],
  ['4', V, 'if (CqHousehold(x, out why)) { there = true; break; }', 'if (false) { there = true; break; }'],
  ['4', V, 'return t != null && h == t;', 'return h == t;'],
  ['4', V, 'lot.EffectiveHousehold == null && lot.Household == null && active != null', 'lot.EffectiveHousehold == null && active != null'],
  ['4', V, '&& OsVisitScope(lot) == OsVisitCore.kScopeUnknown', ''],
  ['4', V, '&& active.RealEstateManager.FindProperty(lot) == null &&', '&&'],
  ['4', V, '(travel == null || travel.RealEstateManager.FindProperty(lot) == null)', 'true'],
  ['4', V, 'if (CqHousehold(s, out hh) || !OsHomeless(bs.Lot) || bs.StolenObjects.Count > 0)', 'if (!OsHomeless(bs.Lot) || bs.StolenObjects.Count > 0)'],
  ['4', V, 'if (CqHousehold(s, out hh) || !OsHomeless(bs.Lot) || bs.StolenObjects.Count > 0)', 'if (CqHousehold(s, out hh) || bs.StolenObjects.Count > 0)'],
  ['4', V, 'if (CqHousehold(s, out hh) || !OsHomeless(bs.Lot) || bs.StolenObjects.Count > 0)', 'if (CqHousehold(s, out hh) || !OsHomeless(bs.Lot))'],
  ['4', V, 'if (CqHousehold(s, out hh) || OsVisitScope(lot) != OsVisitCore.kScopeOther) { why = "scope changed"; return; }', 'if (OsVisitScope(lot) != OsVisitCore.kScopeOther) { why = "scope changed"; return; }'],
  ['4', V, 'if (CqHousehold(s, out hh) || OsVisitScope(lot) != OsVisitCore.kScopeOther) { why = "scope changed"; return; }', 'if (CqHousehold(s, out hh)) { why = "scope changed"; return; }'],
  ['4', V, 'if (CqHousehold(s, out hh) || OsVisitScope(lot) != OsVisitCore.kScopeOther || lot.Household', 'if (OsVisitScope(lot) != OsVisitCore.kScopeOther || lot.Household'],
  ['4', V, '|| OsVisitScope(lot) != OsVisitCore.kScopeOther || lot.Household == Household.ActiveHousehold', '|| lot.Household == Household.ActiveHousehold'],
  ['4', V, '|| lot.Household == Household.ActiveHousehold || OsTravel(lot.Household))', '|| OsTravel(lot.Household))'],
  ['4', V, '|| lot.Household == Household.ActiveHousehold || OsTravel(lot.Household))', '|| lot.Household == Household.ActiveHousehold)'],
  ['4', V, 'if (CqHousehold(s, out why)) why = "household:" + why;\n                else', 'if (false) why = "household:" + why;\n                else'],
  // 5: the six callers ask only
  ['5', VC, 'public override bool May(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return OsAsk(s, lot, carriers).Act', 'public override bool May(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return OsAct(s, lot, carriers).Act'],
  ['5', VC, 'OsAnswer a = OsAsk(s, lot, OsCarriers(', 'OsAnswer a = OsAct(s, lot, OsCarriers('],
  ['5', VC, 'OsAnswer os = OsAsk(s, lot, carriers);', 'OsAnswer os = OsAct(s, lot, carriers);'],
  ['5', G, 'OsAnswer a = OsAsk(s, lot, carriers);\n                    if (a.Act == OtherSimsCore.kPush', 'OsAnswer a = OsAct(s, lot, carriers);\n                    if (a.Act == OtherSimsCore.kPush'],
  ['5', G, 'OsAnswer a = OsAsk(s, s.LotCurrent, carriers);', 'OsAnswer a = OsAct(s, s.LotCurrent, carriers);'],
  ['5', 'CloudedOtherSimsPairs.cs', 'OsAnswer a = OsAsk(s, lot, carriers);\n            if (a.Act != OtherSimsCore.kPush) return;', 'OsAnswer a = OsAct(s, lot, carriers);\n            if (a.Act != OtherSimsCore.kPush) return;'],
  // 6: the role-hour record
  ['6', 'CloudedOtherSimsRoleHoursCore.cs', 'Key k = new Key(id, lot);\n            if (!d.TryGetValue(k, out h))', 'Key k = new Key(id, 0);\n            if (!d.TryGetValue(k, out h) || h.Lot != lot)'],   // one record per Sim, reset by the other lot
  ['6', 'CloudedOtherSimsRoleHoursCore.cs', 'return Id == o.Id && Lot == o.Lot;', 'return Id == o.Id;'],
  ['6', 'CloudedOtherSimsRoleHoursCore.cs', 'if (at == kGone) (gone', 'if (false) (gone'],
  ['6', 'CloudedOtherSimsRoleHoursCore.cs', 'if (at != kOffLot) h.Off = false;\n                else if', 'if (at == kOffLot && !h.Off) { h.Off = true; h.Due = 0; }\n                else if'],
  ['6', 'CloudedOtherSimsRoleHours.cs', 'if (s.HasBeenDestroyed) return OtherSimsRoleHoursCore.kGone;', ''],
  ['6', 'CloudedOtherSimsRoleHours.cs', 'finally { sRtNoCount = quiet;', 'finally {'],
  ['6', 'CloudedOtherSimsRoleHours.cs', 'sRtWalkUs = walk; sRtOwnSamples = own; }', 'sRtOwnSamples = own; }'],
  ['6', 'CloudedOtherSimsRoleHours.cs', 'sRtWalkUs = walk; sRtOwnSamples = own; }', 'sRtWalkUs = walk; }'],
  ['6', 'CloudedOtherSimsRoleHoursCore.cs', 'h.Lot = lot; h.T0 = now;', 'h.Lot = lot; h.T0 = 0;'],
  ['6', 'CloudedOtherSimsRoleHoursCore.cs', 'return now - h.T0;', 'return now;'],
  ['6', 'CloudedOtherSimsRoleHoursCore.cs', 'if (hasGiver && !giverHere && minutesHere < kTransitMin)', 'if (hasGiver && minutesHere < kTransitMin)'],
  ['6', 'CloudedOtherSimsRoleHoursCore.cs', 'if (hasGiver && !giverHere && minutesHere < kTransitMin)', 'if (hasGiver && !giverHere && minutesHere < 0)'],
  ['6', 'CloudedOtherSimsRoleHours.cs', 'OtherSimsRoleHoursCore.DropLeft(sOsRhHere, OsRhWhere, OsRhHolds, CbNowUs(), kOsRhScanUs, kOsRhScans);', ''],
  ['6', 'CloudedOtherSimsRoleHours.cs', 'const int kOsRhScans = 2;', 'const int kOsRhScans = 99;'],
  ['6', 'CloudedOtherSimsRoleHours.cs', 'foreach (RtMover x in RtMoversOf(', 'foreach (RtMover x in RtScan('],
  ['6', 'CloudedOtherSimsRoleHours.cs', 'catch (Exception) { return OtherSimsRoleHoursCore.kGone; }', 'catch (ArgumentException) { return OtherSimsRoleHoursCore.kGone; }'],
  ['6', 'CloudedOtherSimsRoleHours.cs', 'catch (Exception) { return false; }   // unreadable: the clock restarts', 'catch (ArgumentException) { return false; }'],
  ['6', 'CloudedOtherSimsRoleHoursCore.cs', 'next.Due = now + every;', 'next.Due = now;'],
  ['6', 'CloudedOtherSimsRoleHoursCore.cs', 'else if (!h.Off) { h.Off = true; h.Due = 0; }', 'else if (!h.Off) { h.Off = true; h.Due = long.MaxValue; }'],
  ['6', 'CloudedOtherSimsRoleHours.cs', 'foreach (RtMover x in RtMoversOf(new Sim[] { (Sim)who }).L) return OsHolds(x, lot, OsBox(lot));', ''],
  // a tie or an ask that throws holds the Sim, and a held type stops the base removal
  ['5', G, 'a = OsHold(OtherSimsCore.kTied, "threw "', 'a = OsHold(OtherSimsCore.kNotMine, "threw "'],
  ['5', VC, 'if (os.Type == OtherSimsCore.kTied) { why = Core.kTied; return null; }', ''],
];
if (process.argv.includes('--mutate')) {
  const per: Record<string, [number, number]> = {}, survivors: string[] = [];
  for (const [g, f, from, to] of MUTANTS) {
    if (groupArg && groupArg !== g) continue;
    const name = `${g}/${f}: ${JSON.stringify(from).slice(0, 90)} -> ${JSON.stringify(to).slice(0, 60)}`;
    per[g] = per[g] ?? [0, 0]; per[g][1]++;
    const ok = killed(name, () => testPasses(build({ ...src, [f]: once(src[f], from, to) }, 'm'), 'm', 600_000, caseArgs(g)));
    if (ok) per[g][0]++; else { bad++; survivors.push(name); }
  }
  for (const [g, [k, n]] of Object.entries(per)) console.log(`group ${g} mutants: ${k}/${n} killed`);
  for (const s of survivors) console.log('survivor: ' + s);
}
console.log(bad ? `othersimsbehave: ${bad} FAIL` : 'othersimsbehave ok');
process.exit(bad ? 1 : 0);

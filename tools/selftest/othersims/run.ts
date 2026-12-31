// docs/12392 package S: types, holds, exits and the switches. Windows (.NET Framework csc).
//   node tools/selftest/othersims/run.ts [--mutate]   (--mutate: each mutation must FAIL)
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), SRC = join(ROOT, 'mods', 'ts3fixes', 'src'), out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const rd = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');
const core = rd('CloudedOtherSimsCore.cs');
const rules = (text: string, tag: string): boolean => {
  const c = join(out, `othersims-core${tag}.cs`), exe = join(out, `othersims-test${tag}.exe`), stdio = tag ? 'ignore' : 'inherit';
  writeFileSync(c, text);
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'OtherTest.cs'), c], { stdio });
  try { execFileSync(exe, [], { stdio, timeout: 60000 }); return true; } catch { return false; } // selftest-pure-ok: a hang limit only
};
let bad = 0;
const check = (name: string, ok: boolean) => { if (!ok) { bad++; console.log('FAIL ' + name); } };
check('rules', rules(core, ''));
const g = rd('CloudedOtherSims.cs'), ins = rd('Instantiator.cs');
check('household first in OsAsk', /OsAskBody\(Sim s[^\n]*\n\s*\{\n\s*string why;\n\s*if \(CqHousehold\(s, out why\)\) return OsHold/.test(g));
// every caller of the question, by file: a new one fails here until it is listed as a question
const askers = Object.fromEntries(readdirSync(SRC).filter(f => f.endsWith('.cs')).map(f => [f, rd(f).split('\n').filter(l => !/^\s*\/\//.test(l)).join('\n').split(/(?<!OsAnswer )\bOsAsk\(/).length - 1]).filter(([, n]) => n));
check('callers of OsAsk ' + JSON.stringify(askers), JSON.stringify(askers) === '{"CloudedOtherSims.cs":3,"CloudedOtherSimsPairs.cs":1,"CloudedVisitorClear.cs":3}');
check('household again in OsLeave', /bool OsLeave\([^\n]*\n\s*\{\n\s*string why;\n\s*if \(CqHousehold\(s, out why\)\) \{[^\n]*household-touched[^\n]*return false; \}/.test(g));
check('slot rule in OsLeave', g.includes('else if (OsInSlot(s, OsCarriers('));
check('exit noted before it starts', g.indexOf('sOsLeaving[lot.LotId] = OsNow();') < g.indexOf('OsTiedLeave(s, lot) :'));
for (const f of [ins, readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8')]) check('butler held by default', /kCloudedOtherSimsHold( = | value=)"[^"]*\bservice\.butler\b/.test(f));
check('both hold tests ask by kind and log the entry', g.split('"held back: " + ').length === 3 && g.split('= OsHeldBy(s, ').length === 3 && !g.includes('OtherSimsCore.HeldBack('));
check('kind from the running situation', g.includes('sub = ss.Service.ServiceType.ToString();') && g.includes('return OtherSimsCore.HeldBy(type, sub, Instantiator.kCloudedOtherSimsHold);'));
check('leaving check for the trigger: free = null, reason ends in (retry), a throw refuses', /string OsLeavingHolds\(Lot lot\)\n\s*\{\n\s*try \{ return OsLeavingHolds\(lot\.LotId\) \? "[^"]*\(retry\)" : null; \}\n\s*catch \(Exception x\) \{ return [^\n]* \(retry\)"; \}/.test(g));
check('household queue pass lives one take-out decision', g.includes('sOsQueuedKeep = true;') && g.includes('finally { sOsSliceSims = null; sRkScan = null; sOsQueuedKeep = false; sOsQueued = null; }'));
check('a death holds a carried or carrying Sim', rd('CloudedOtherSimsDeath.cs').includes('i.Special = lot.IsDivingLot || d.IsMermaid || OsInSlot(s, OsCarriers('));
const urn = rd('CloudedOtherSimsDeath.cs');
const vc = rd('CloudedVisitorClear.cs'), tiedAt = vc.indexOf('if (os.Type == OtherSimsCore.kTied) { why = Core.kTied; return null; }');
check('a throwing ask answers a held type', g.includes('a = OsHold(OtherSimsCore.kTied, "threw "'));
check('the held type stops the base removal', tiedAt > 0 && tiedAt < vc.indexOf('if (s.SimDescription.Household == null)', tiedAt - 600) && tiedAt < vc.indexOf('return sVcFar;'));
check('the pass never clouds', !/RcQueue|RcBegin|RtNow\(/.test(g));
const urnAsk = 'if (!d.IsValidDescription || CqHouseholdDesc(d, out why)) return false;\n';
const urnGuarded = (t: string) => /static bool OsGraveRule[^\n]*\n\s*\{(?:(?!static )[\s\S])*?if \(!d\.IsValidDescription \|\| CqHouseholdDesc\(d, out why\)\) return false;\n\s*g\.Destroy\(\);/.test(t);
check('urn: household or unknown asked at the destroy', urnGuarded(urn));
check('urn: a kept urn is placed', urn.includes('try { if (OsGraveRule(g, d)) return; }') && urn.includes('if (!OsGraveRule(grave, d) && !grave.InWorld) OsUrnPlace(grave, pos);'));
// fix I: a question changes nothing; the acts run only from the commit points
const sit = rd('CloudedOtherSimsSituationScope.cs');
const askPure = (t: string) => /if \(!sOsSitActing\) return null;[^\n]*\n(?:(?!static )[\s\S])*?\.RemoveGuest\(/.test(t) && /if \(!sOsSitActing\) return null;[^\n]*\n(?:(?!static )[\s\S])*?done\.Add\(/.test(t)
  && t.split('sOsSitActing = true;').length === 2 && /if \(DhKeeps\(s\)\) return true;\n\s*sOsSitActing = true;\n\s*try \{ return DhKeeps\(s\); \}\n\s*finally \{ sOsSitActing = false; \}/.test(t);
check('situations: a question changes nothing', askPure(sit));
for (const f of ['UnloadDesim.cs', 'CloudedHousehold.cs', 'FarTake.cs', 'FarSimT4.cs', 'FarScene.cs', 'FarGroup.cs']) check('situations: acts at the commit in ' + f, rd(f).includes('OsSitActHolds(s)'));
check('off: the step does nothing', g.includes('if (!Instantiator.kCloudedOtherSims) return;'));
// household caller, a call without a caller, the travel household as our own
const held = rd('CloudedOtherSimsHeld.cs'), vis = rd('CloudedOtherSimsVisitors.cs');
const pins: [string, string, string, string][] = [
  ['household caller holds', held, 'if (!teen && p.RequestingSim != null && CqHousehold(p.RequestingSim, out hh)) return "household caller";', ''],
  ['no caller is not household', held, 'bool household = p.RequestingSim != null && CqHousehold(', 'bool household = CqHousehold('],
  ['travel scope', vis, '(h == active || OsTravel(h))', 'h == active'],
  ['travel repo', vis, '|| OsTravel(lot.Household))', ')'],
  ['travel resort', held, '|| OsTravel(lot.EffectiveHousehold)\n', '\n'],
  ['travel social', held, '|| OsTravel(lot.EffectiveHousehold) || OsTravel(lot.Household), state)', ', state)'],
  ['police burglar now, not when called', held, 'teen ? OsPtWhy(p, act) : null, OsBurglarOn(lot)', 'teen ? OsPtWhy(p, act) : null, p.WasBurglarOnLotWhenCalled || OsBurglarOn(lot)'],
  ['a teen call is not a burglary', vis, '|| OsCurfewCall((PoliceSituation)ss))) return false;', ')) return false;'],
  // the ask/act split: text pins only, no behaviour test yet
  ['OsAsk is a question', g, 'OsAsk(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return OsAskOr(s, lot, carriers, false); }', 'OsAsk(Sim s, Lot lot, Dictionary<Sim, bool> carriers) { return OsAskOr(s, lot, carriers, true); }'],
  ['a question writes no visit clock', vis, 'if (may) sOsVisitSeen[id] = m;', 'sOsVisitSeen[id] = m;'],
  ['a question starts no plan', vis, 'if (!may && plan != OsVisitCore.kHold && plan != OsVisitCore.kLive) why +=', 'if (plan == -1) why +='],
  ['a question clears no teen clock', held, '{ if (act) sOsPtSince.Remove(p); since = now; }', '{ sOsPtSince.Remove(p); since = now; }'],
  ['a question starts no Leave clock', held, 'if (!act) return 0.0;', ''],
  ['the exit asks, it does not act', rd('CloudedOtherSimsService.cs'), 'OsVisitorAsk(s, lot, false, out v)) return false;', 'OsVisitorAsk(s, lot, true, out v)) return false;'],
  ['no act in a save, trip or page-in', g, 'DrHeld() || !RtGate(CbNowUs(), true)) return;', 'false) return;'],
  ['a household Sim on the lot: nobody touched', g, 'if (player || on.Count == 0) {', 'if (on.Count == 0) {'],
  ['the trigger scan acts', rd('CloudedRecloudTrigger.cs'), 'occupied = true; if (VcOn()) OsActOn(lot); }', 'occupied = true; }'],
  ['officer: household, selected or unknown scope stays', vis, 'if (CqHousehold(cop, out hh)) return "officer is household:" + hh;', ''],
  ['a role Sim who left loses his clock', rd('CloudedOtherSimsRoleHours.cs'), 'OtherSimsRoleHoursCore.DropLeft(sOsRhHere, OsRhWhere, OsRhHolds, CbNowUs(), kOsRhScanUs, kOsRhScans);', ''],
  ['officer in sight stays', vis, 'return TownieUnseen(cop, null) ? null : "officer in sight";', 'return null;'],
  ['death: a carried or carrying Sim is held', urn, '|| d.IsMermaid || OsInSlot(s, OsCarriers(', '|| d.IsMermaid || Nothing('],
  ['death: an orphan urn is seen to', urn, 'if (final && grave != null) OsUrnOrphan(grave, d, lot, pos, settled || (ri != null && grave.InWorld));', ''],
  ['orphan urn: the home test', urn, 'bool home = Household.ActiveHousehold != null && Household.ActiveHousehold.LotHome == lot;\n            int end', 'bool home = false;\n            int end'],
  ['orphan urn: a placed or sent urn is left', urn, 'if (end == OtherSimsCore.kUrnDone) return;', ''],
  ['orphan urn: the grave rule first', urn, 'try { if (OsGraveRule(g, d)) return; }\n                catch', 'try { }\n                catch'],
  ['orphan urn: else placed', urn, '            OsUrnPlace(g, pos);\n        }', '        }'],
  ['death test needs its switch', rd('CloudedOtherSimsDeathTest.cs'), '|| !Instantiator.kCloudedOtherSimsDeathTest) return "death-test: switch off";', ') return "death-test: switch off";'],
  ...['kCloudedOtherSims', 'kCloudedOtherSimsOwnPass', 'kCloudedOtherSimsDeathTest', 'kCloudedScopeLog'].map((k): [string, string, string, string] => [k + ' ships off', ins, `bool ${k} = false;`, `bool ${k} = true;`]),
  ['travel null guard', vis, 'return t != null && h == t;', 'return h == t;'],
];
for (const [n, text, pin] of pins) check(n, text.includes(pin));
// the held-Sim and burglar rules (pure cores), each mutation must fail them
const heldCores: Record<string, string> = { 'CloudedOtherSimsHeldCore.cs': rd('CloudedOtherSimsHeldCore.cs'), 'OsVisitCore.cs': rd('OsVisitCore.cs'), 'CloudedOtherSimsRoleHoursCore.cs': rd('CloudedOtherSimsRoleHoursCore.cs'), 'CloudedOtherSimsCore.cs': core };
const heldRules = (cores: Record<string, string>, tag: string): boolean => {
  const exe = join(out, `othersims-held${tag}.exe`), stdio = tag ? 'ignore' : 'inherit';
  const files = Object.entries(cores).map(([n, t]) => { const p = join(out, n.replace('.cs', `${tag}.cs`)); writeFileSync(p, t); return p; });
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'HeldTest.cs'), ...files], { stdio });
  try { execFileSync(exe, [], { stdio, timeout: 60000 }); return true; } catch { return false; } // selftest-pure-ok: a hang limit only
};
check('the officer is asked before the cancel and both settles', vis.split('string stays = OsOfficerStays(cop);\n').length === 4 && vis.split('if (stays != null) { why = stays; return; }').length === 4);
check('held rules', heldRules(heldCores, ''));
const heldMutants: [string, string, string][] = [
  ['OsVisitCore.cs', 'v.Stuck && !v.Nudged ? kCancel : kHold', 'kHold'],
  ['OsVisitCore.cs', 'v.Stuck && !v.Nudged ? kCancel', 'v.Stuck ? kCancel'],
  ['OsVisitCore.cs', 'v.Goods == 0 ? kExitEmpty : kHold', 'kExitEmpty'],
  ['OsVisitCore.cs', '!v.Stuck ? kLive : v.Goods', 'v.Goods'],
  ['OsVisitCore.cs', 'v.Homeless && !v.Repo', 'v.Homeless'],
  ['CloudedOtherSimsHeldCore.cs', 'if (teen) return teenPlan;', 'if (burglar) return "burglar"; if (teen) return teenPlan;'],
  ['CloudedOtherSimsHeldCore.cs', 'return burglar ? "burglar" : null;', 'return null;'],
  ['CloudedOtherSimsHeldCore.cs', 'state == "Leave" && leaveMinutes < limit', 'state == "Leave"'],
  ['OsVisitCore.cs', 'return burglarThere && inBurglary;', 'return burglarThere;'],
  ['CloudedOtherSimsRoleHoursCore.cs', 'if (gone != null) foreach (Key id in gone) d.Remove(id);', ''],
  ['CloudedOtherSimsRoleHoursCore.cs', 'if (!holds(next.Who, next.Lot))', 'if (false)'],
];
if (process.argv.includes('--mutate')) {
  for (const [f, a, b] of heldMutants) check('SURVIVED held ' + a + ' -> ' + b, heldCores[f].includes(a) && !heldRules({ ...heldCores, [f]: heldCores[f].replace(a, b) }, '-m'));
  for (const [n, text, pin, bad2] of pins) check('SURVIVED ' + n, !text.replace(pin, bad2).includes(pin));
  const lines = core.split('\n').map((l, i) => ({ l, i })).filter(x => /^ {12,16}if \(.*\) return /.test(x.l) && !/IsNullOrEmpty\(holdList\)/.test(x.l));
  for (const { l, i } of lines) check('SURVIVED without: ' + l.trim(), !rules(core.split('\n').filter((_, k) => k !== i).join('\n'), '-m'));
  check('SURVIVED without the urn ask', !urnGuarded(urn.replace(urnAsk, '\n')));
  check('SURVIVED with the act in the question', !askPure(sit.replace(/if \(!sOsSitActing\) return null;[^\n]*/g, '')));
  console.log(`othersims mutations: ${lines.length + 2 + pins.length + heldMutants.length} tried`);
}
console.log(bad ? `othersims: ${bad} FAIL` : 'othersims ok');
process.exit(bad ? 1 : 0);

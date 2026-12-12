// Offline self-check of the in-play re-cloud trigger (mods/ts3fixes/src/RecloudTriggerCore.cs + CloudedRecloudTrigger.cs, docs/416).
// Windows (.NET Framework csc).
//   node tools/selftest/recloudtrigger/run.ts            rules + source shape
//   node tools/selftest/recloudtrigger/run.ts --mutate   each mutation must FAIL (prints which survived)
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });

function run(core: string, tag: string): boolean {
  const c = join(out, `recloudtrigger-core${tag}.cs`), exe = join(out, `recloudtrigger-test${tag}.exe`);
  writeFileSync(c, core);
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
    join(import.meta.dirname, 'TriggerTest.cs'), c, join(SRC, 'CloudedPreloadCore.cs')], { stdio: tag ? 'ignore' : 'inherit' });
  try { execFileSync(exe, [], { stdio: tag ? 'ignore' : 'inherit' }); return true; } catch { return false; }
}

const core = readFileSync(join(SRC, 'RecloudTriggerCore.cs'), 'utf8');
const rt = readFileSync(join(SRC, 'CloudedRecloudTrigger.cs'), 'utf8');
const born = readFileSync(join(SRC, 'CloudedBorn.cs'), 'utf8');
const rcl = readFileSync(join(SRC, 'CloudedRecloud.cs'), 'utf8');
const inst = readFileSync(join(SRC, 'Instantiator.cs'), 'utf8');
const fx = readFileSync(join(SRC, 'Fixes.cs'), 'utf8');
const fpo = readFileSync(join(SRC, 'CloudedFrozenPageOut.cs'), 'utf8');
const fpoc = readFileSync(join(SRC, 'CloudedFrozenPageOutCore.cs'), 'utf8');
const xml = readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8');
const arr = readFileSync(join(SRC, 'CloudedArrive.cs'), 'utf8').replace(/\r\n/g, '\n');
function shapes(rt: string, born: string, rcl: string, fpo: string, fpoc: string): [string, boolean][] { return [
  ['no Sim on the lot or heading there: pre-check, before the facts act, at the commit', /string hold = RtNpcHold\(lot\); if \(hold != null\) return hold;/.test(rt) && /if \(RtOurs\(id\)\) why = RtNpcHold\(lot\);[^\n]*\r?\n\s*if \(why != null\) \{ \}/.test(rcl) && /ans\[0\] = st; yield break; \}\s*\n\s*why = RtNpcHold\(lot\);[^\n]*\n\s*\}\s*\n\s*if \(why == null\) FpoGlobalRelease/.test(rcl)],
  ['hold: on the lot, mid-use or queued target, planned route; threw = hold', /s\.LotCurrent == lot \? "on the lot" : RcSimUses\(s, lot\);\s*\n\s*if \(r == null && RtRouteTo\(s, lot\)\) r = "route";/.test(rt) && /catch \(Exception x\) \{ return "Sim check threw "/.test(rt)],
  ['our job never cancels an NPC: routes, object users, arrivals', /if \(RtOurs\(lot\.LotId\)\) return "a Sim routes to the lot:"/.test(rcl) && /if \(RtOurs\(lot\.LotId\)\) foreach \(GameObject g in busy\)/.test(fpo) && /if \(!player && !RtOurs\(lot\.LotId\)\) return false;/.test(fpo) && /if \(RtOurs\(lot\.LotId\) && FpoArriveCancel\(lot, sim\)\) return;/.test(arr)],
  ['an occupied lot is not ready', /v == RecloudTriggerCore\.kReady && lot\.GetSimsCount\(\) != 0\) v = RecloudTriggerCore\.kWait;/.test(rt)],
  ['switch default on (clouding line) and in TUNING_XML', /kCloudedRecloudAuto = true;/.test(inst) && /<kCloudedRecloudAuto value="True" \/>/.test(xml)],
  ['switch gate: switch cloudedrecloudauto + harness off + cloudedrecloud', /ShortcutOn\("cloudedrecloudauto"\) && !sRtHarnessOff && RecloudOn\(\)/.test(rt)],
  ['switch default from the tuning', /case "cloudedrecloudauto": return Instantiator\.kCloudedRecloudAuto;/.test(fx)],
  ['CbStep: RtStep right after RcStep', /\n\s*RcStep\(\);[^\n]*\n\s*if \(rt0 != 0\) RtJobCost\(CbNowUs\(\) - rt0\);\s*\n\s*RtStep\(\);/.test(born)],
  ['ended job read before the switch gate', /if \(sRtPending != 0\) \{ if \(sRcJob != null\) return; RtAfter\(\); \}\s*\n\s*if \(!RtOn\(\)\) \{ sRtRound = null; return; \}/.test(rt)],
  ['unknown scope: no active household or selected Sim = no run', /Household\.ActiveHousehold != null && Sim\.ActiveActor != null/.test(rt)],
  ['busy covers job, slice, F iterator and freeze', /sRcJob != null \|\| sRcSlice != null \|\| sFpoIt != null \|\| sFpoId != 0/.test(rt)],
  ['save gate', /sSaveBarrier \|\| SaveInProgress\(\)/.test(rt)],
  ['shared lot exemption FarLotExempt', /bool exempt = FarLotExempt\(lot\);/.test(rt)],
  ['anchors: household scope only (IsPlayerSim), unreadable route end = unknown', /!IsPlayerSim\(s\)\) continue;/.test(rt) && /out end\)\) return null;/.test(rt)],
  ['no anchor = no candidates', /if \(anchors == null\) return;/.test(rt) && /return l\.Count > 0 \? l : null;/.test(rt)],
  ['an unreadable lot is skipped', /catch \(Exception\) \{ v = RecloudTriggerCore\.kSkip; \}/.test(rt)],
  ['camera seen: exception = seen', /try \{ return UfLotSeen\(lot\); \} catch \(Exception\) \{ return true; \}/.test(rt)],
  ['the job is the existing re-cloud op (frozen sliced page-out)', /sRcJob = "recloud:0x" \+ id\.ToString\("X16"\);/.test(rt)],
  ['job answer read with SaveAllCore.After', /SaveAllCore\.After\(sRcJobAnswer, sRtFirst, now\)/.test(rt)],
  ['harness ops mark the quiet time (not recloud-auto)', /if \(!op\.StartsWith\("recloud-auto:"\)\) sRtHarnessAt = CbNowUs\(\);/.test(rcl)],
  ['harness dispatch', /if \(op\.StartsWith\("recloud-auto:"\)\) return RtHarness\(op\.Substring\(13\)\);/.test(rcl)],
  ['world load resets the clocks', /sRcNative = -1;\s*\n\s*RtReset\(\);/.test(rcl)],
  // docs/416 §5 stutter: sliced round, sliced job walk, stale abort, 1 ms budget for our jobs
  ['round: one slice per step, the scan reads the clock every 4 lots', /long until = now \+ RecloudTriggerCore\.kSliceUs;/.test(rt) && /\(p\.At & 3\) == 0 && p\.At > 0 && CbNowUs\(\) >= until/.test(rt)],
  ['round: a household walk past its cap = no lot this round', /if \(!p\.Complete\) \{ c\[kRt2 \+ 2\]\+\+; RtEnd\(/.test(rt) && /if \(st == 0\) p\.Complete = false;/.test(rt)],
  ['round: a routing household Sim without a routing component = unknown', /if \(rc == null\) \{ p\.Complete = false; continue; \}/.test(rt)],
  ['round: dropped when the gate closes', /if \(!RtGate\(now, p\.Force\)\) \{ sRtRound = null; return; \}/.test(rt)],
  ['pre-check: one lot per step, threw = refused', /int i = p\.Order\[p\.Next\+\+\];/.test(rt) && /catch \(Exception x\) \{ why = "check threw "/.test(rt)],
  ['pre-check: RecloudDecide + HeldGate', /r = CloudedCore\.HeldGate\(r, CldHeld\(lot, hh\)\);\s*\n\s*return r == CloudedCore\.kCloudable \? null/.test(rt)],
  ['round cost counter 6279 in finally', /finally \{ RtMax\(kRt2, CbNowUs\(\) - t0\); \}/.test(rt)],
  ['job cost counter 6280 around RcStep', /long rt0 = sRtPending != 0 \? CbNowUs\(\) : 0;[^\n]*\n\s*RcStep\(\);[^\n]*\n\s*if \(rt0 != 0\) RtJobCost\(CbNowUs\(\) - rt0\);/.test(born)],
  ['our jobs: 1 ms budget for the F steps and the drop slices', /static long RtBudget\(ulong id, long us\) \{ return RtOurs\(id\) \? RecloudTriggerCore\.kSliceUs : us; \}/.test(rt) && /Drive\(sFpoIt, RtBudget\(id, FrozenPageOutCore\.kFBudgetUs\)/.test(fpo) && /RcSliceTick\(s, RtBudget\(s\.Id, RecloudCore\.kSliceBudgetUs\)\)/.test(rcl)],
  ['job walk: sliced for our stepped jobs, yield false ends the step', /if \(stepped && RtOurs\(id\)\)[\s\S]{0,200}?swGen = RcGen\(id\);[\s\S]{0,120}?while \(\(ws = sw\.Step\(CbNowUs\(\) \+ RecloudTriggerCore\.kSliceUs\)\) < 0\) yield return false;/.test(rcl)],
  ['job walk: threw = refused', /if \(ws != 1\) \{ c\[kRcRefused\]\+\+;/.test(rcl)],
  ['job walk: pre-decide and facts read the walk, sRcOp restored', /if \(sw != null\) sRcOp = sw\.W;\s*\n\s*try \{ pre = RcPreDecide/.test(rcl) && /finally \{ sRcOp = keepF; \}/.test(rcl) && /RcWalk keepF = sRcOp; if \(sw != null\) sRcOp = sw\.W;/.test(rcl)],
  ['stale check before the facts act and at the commit', (rcl.match(/string st = RcStale\(id, vector, swGen\);\s*\n\s*if \(st != null\) \{ ans\[0\] = st; yield break; \}/g) || []).length === 2],
  ['stale: lot ids vs census, unreadable stamp = stale, counter 6284, retry answer', /!FrozenPageOutCore\.SameIds\(census, now\)/.test(rcl) && /g == 0 \|\| g != gen/.test(rcl) && /c\[kRt2 \+ 5\]\+\+;/.test(rcl) && /changed since the walk began \(retry\)"/.test(rcl)],
  ['stamp: household-scope Sims by UdPlayer, other Sims only when on the lot, order-free', /long k = UdPlayer\(s\) \? RcGenSim\(s, lot\) : s\.LotCurrent == lot \? RecloudTriggerCore\.Mix\(2, \(long\)s\.ObjectId\.Value\) : 0;/.test(rcl) && /set \+= k;/.test(rcl)],
  ['stamp: refusal inputs, not positions (camera band, in-use set, Sim bands, lot stamp at start and at the check)', /h = RecloudTriggerCore\.Mix\(h, RecloudTriggerCore\.CamNear\(CldDist\(CameraController\.GetTarget\(\), lot\), CldDist\(CameraController\.GetPosition\(\), lot\), kCldFarM\)/.test(rcl) && /g\.InUse \|\| \(g\.ActorsUsingMe != null && g\.ActorsUsingMe\.Count > 0\)\)\) unchecked \{ used \+= /.test(rcl) && /h = RecloudTriggerCore\.Mix\(h, used\);/.test(rcl) && /bool near = RecloudTriggerCore\.Near\(CldDist\(s\.Position, lot\), kCldFarM\);/.test(rcl) && /RecloudTriggerCore\.Near\(CldDist\(e, lot\), kCldFarM\) \? RecloudTriggerCore\.kEndNear/.test(rcl) && /swGen = RcGen\(id\);/.test(rcl) && /long g = RcGen\(id\);/.test(rcl) && !/RecloudTriggerCore\.Cell\(/.test(rcl)],
  ['stamp: route end unreadable or no routing component = its own band', /if \(rc == null\) end = RecloudTriggerCore\.kEndUnknown;/.test(rcl) && /: RecloudTriggerCore\.kEndUnknown;/.test(rcl)],
  ['stamp: queued target and posture container on the lot', /if \(t != null && t\.LotCurrent == lot\) targets = true;/.test(rcl) && /s\.LotCurrent == lot, targets, pc != null && pc\.LotCurrent == lot\)/.test(rcl)],
  ['sliced walk: refs step alone, route then house walk as RcRouteLots / RcHouseLots', /phase = 1; return -1;/.test(rcl) && /new RcReacher\(r, 5, 5000, true, mine\)/.test(rcl) && /new RcReacher\(roots, 6, 60000, false, W\.House\)/.test(rcl)],
  ['harness status: hh-out counts re-clouded household-scope lots (FarLotExempt)', /" hh-out=" \+ RtHhOut\(\)/.test(rt) && /RcIsOut\(l\.LotId\) && FarLotExempt\(l\)\) n\+\+;/.test(rt)],
  ['Drive: a step that yields false ends the sim step', /if \(!it\.MoveNext\(\)\) return kRunDone;\s*\n\s*if \(!it\.Current\) return kRunMore;/.test(fpoc)],
]; }
const shape = shapes(rt, born, rcl, fpo, fpoc);
let bad = 0;
for (const [n, ok] of shape) if (!ok) { console.log(`FAIL source shape: ${n}`); bad++; }

if (process.argv.includes('--mutate')) {
  const muts: [string, string, string][] = [
    ['gate switch', 'return on && live', 'return live'],
    ['gate paused', '&& !paused ', '&& true '],
    ['gate saving', '&& !saving ', '&& true '],
    ['gate busy', '&& !jobBusy ', '&& true '],
    ['gate damaged', '&& !damaged ', '&& true '],
    ['gate unknown scope', '&& hhKnown ', '&& true '],
    ['gate harness quiet', 'harnessAgoS >= kHarnessQuietS', 'harnessAgoS >= 0'],
    ['far anchor radius', 'dAnchor >= PreloadCore.OutM(farM)', 'dAnchor >= farM'],
    ['far camera margin', 'PreloadCore.OutM(farM) + PreloadCore.kCamExtraM;', 'PreloadCore.OutM(farM);'],
    ['far eye', '&& dEye >= cam', ''],
    ['far boundary', 'dAnchor >= PreloadCore.OutM(farM) &&', 'dAnchor > PreloadCore.OutM(farM) &&'],
    ['exempt', 'if (exempt || npcHome || clouded) return kSkip;', 'if (npcHome || clouded) return kSkip;'],
    ['npc home', 'if (exempt || npcHome || clouded)', 'if (exempt || clouded)'],
    ['clouded', 'npcHome || clouded) return kSkip', 'npcHome) return kSkip'],
    ['held', 'if (held || seen || !far)', 'if (seen || !far)'],
    ['seen', 'held || seen || !far', 'held || !far'],
    ['near', 'held || seen || !far', 'held || seen'],
    ['cooldown', 'if (cooldownLeftS > 0) return kWait;', ''],
    ['idle boundary', 'idleS >= (tight', 'idleS > (tight'],
    ['tight idle', '(tight ? kIdleTightS : kIdleS)', 'kIdleS'],
    ['tight idle value', 'kIdleTightS = 30;', 'kIdleTightS = 0;'],
    ['cooldown retry', 'after == 2 ? 3 * kScanS : kCooldownS', 'kCooldownS'],
    ['rank farthest first', 'dAnchor[b].CompareTo(dAnchor[a])', 'dAnchor[a].CompareTo(dAnchor[b])'],
    ['rank ready only', 'if (verdicts[i] == kReady) r.Add(i);', 'if (verdicts[i] != kSkip) r.Add(i);'],
    ['rank ties by index', 'c != 0 ? c : a.CompareTo(b)', 'c != 0 ? c : b.CompareTo(a)'],
    ['tight-early tight', 'return tight && !force &&', 'return !force &&'],
    ['tight-early force', 'tight && !force && idleS', 'tight && idleS'],
    ['tight-early boundary', 'idleS < kIdleS; }', 'idleS <= kIdleS; }'],
    ['mix seed', 'ulong x = (ulong)h ^ 14695981039346656037UL;', 'ulong x = 14695981039346656037UL;'],
    ['mix high bytes', 'i < 8; i++', 'i < 4; i++'],
    ['mix order', 'x ^= (ulong)(v >> (8 * i)) & 0xFF; x *= 1099511628211UL;', 'x += (ulong)(v >> (8 * i)) & 0xFF;'],
    ['stamp margin', 'kStampMarginM = 20;', 'kStampMarginM = 0;'],
    ['near boundary', 'return d < PreloadCore.OutM(farM) - kStampMarginM;', 'return d <= PreloadCore.OutM(farM) - kStampMarginM;'],
    ['near margin dropped', 'return d < PreloadCore.OutM(farM) - kStampMarginM;', 'return d < PreloadCore.OutM(farM);'],
    ['cam band extra', 'PreloadCore.OutM(farM) + PreloadCore.kCamExtraM - kStampMarginM;', 'PreloadCore.OutM(farM) - kStampMarginM;'],
    ['cam band eye', 'return dCam < c || dEye < c;', 'return dCam < c;'],
    ['cam band target', 'return dCam < c || dEye < c;', 'return dEye < c;'],
    ['sim word id', 'long k = Mix(1, simId);', 'long k = 1;'],
    ['sim word near', '(near ? 1 : 0) | ', ''],
    ['sim word on lot', '(onLot ? 2 : 0) | ', ''],
    ['sim word target', '(targetsLot ? 4 : 0) | ', ''],
    ['sim word posture', ' | (postureOnLot ? 8 : 0)', ''],
    ['sim word flags overlap', '(postureOnLot ? 8 : 0)', '(postureOnLot ? 4 : 0)'],
    ['sim word route end', 'return Mix(k, routeEnd);', 'return k;'],
    ['route end bands merged', 'kEndNear = 2,', 'kEndNear = 1,'],
  ];
  let survived = 0;
  muts.forEach(([n, a, b], i) => {
    const c2 = core.replace(a, b);
    if (c2 === core) { console.log(`FAIL mutation anchor missing: ${n}`); survived++; return; }
    const ok = run(c2, `-m${i}`);
    console.log(`${ok ? 'SURVIVED' : 'killed'} mutation: ${n}`);
    if (ok) survived++;
  });
  // wiring mutants (docs/416 §5 slicing + stale abort): each must break a source-shape check
  const wire: [string, string, string, string][] = [
    ['rt', 'pre-check skips the Sim hold', 'if (hold != null) return hold;', ''],
    ['rt', 'hold ignores a Sim on the lot', 's.LotCurrent == lot ? "on the lot" : RcSimUses(s, lot);', 'RcSimUses(s, lot);'],
    ['rt', 'hold ignores routes', 'if (r == null && RtRouteTo(s, lot)) r = "route";', ''],
    ['rt', 'occupied lot ready', 'lot.GetSimsCount() != 0) v = RecloudTriggerCore.kWait;', 'false) v = RecloudTriggerCore.kWait;'],
    ['rcl', 'no hold before the facts act', 'if (RtOurs(id)) why = RtNpcHold(lot);', ''],
    ['rcl', 'no hold at the commit', 'why = RtNpcHold(lot);   // an NPC', '   // an NPC'],
    ['rcl', 'our job cancels NPC routes', 'if (RtOurs(lot.LotId)) return "a Sim routes', 'if (false) return "a Sim routes'],
    ['fpo', 'our job cancels object users', 'if (RtOurs(lot.LotId)) foreach (GameObject g in busy)', 'if (false) foreach (GameObject g in busy)'],
    ['fpo', 'an arriving NPC is held', 'if (!player && !RtOurs(lot.LotId)) return false;', 'if (!player) return false;'],
    ['rcl', 'job walk not sliced', 'if (stepped && RtOurs(id))', 'if (false && stepped && RtOurs(id))'],
    ['rcl', 'walk slice does not end the step', ') < 0) yield return false;', ') < 0) yield return true;'],
    ['rcl', 'walk threw accepted', 'if (ws != 1) { c[kRcRefused]++;', 'if (ws == 3) { c[kRcRefused]++;'],
    ['rcl', 'facts ignore the walk', 'RcWalk keepF = sRcOp; if (sw != null) sRcOp = sw.W;', 'RcWalk keepF = sRcOp;'],
    ['rcl', 'sRcOp not restored', 'finally { sRcOp = keepF; }', ''],
    ['rcl', 'no stale check', 'string st = RcStale(id, vector, swGen);', 'string st = null;'],
    ['rcl', 'stale ignores the lot ids', '!FrozenPageOutCore.SameIds(census, now)', 'false'],
    ['rcl', 'unreadable stamp not stale', 'g == 0 || g != gen', 'g != gen'],
    ['rcl', 'stale not counted', 'c[kRt2 + 5]++;', ''],
    ['rcl', 'stale answer not a retry', 'changed since the walk began (retry)"', 'changed since the walk began"'],
    ['rcl', 'stamp skips household Sims', 'UdPlayer(s) ? RcGenSim(s, lot) :', 'false ? RcGenSim(s, lot) :'],
    ['rcl', 'stamp skips Sims on the lot', 's.LotCurrent == lot ? RecloudTriggerCore.Mix(2, (long)s.ObjectId.Value) : 0;', '0;'],
    ['rcl', 'stamp ignores the camera band', 'h = RecloudTriggerCore.Mix(h, RecloudTriggerCore.CamNear(', 'h = RecloudTriggerCore.Mix(h, 0 & RecloudTriggerCore.CamNear('],
    ['rcl', 'stamp ignores the in-use set', 'h = RecloudTriggerCore.Mix(h, used);', ''],
    ['rcl', 'stamp ignores ActorsUsingMe', 'g.InUse || (g.ActorsUsingMe != null && g.ActorsUsingMe.Count > 0))) unchecked', 'g.InUse)) unchecked'],
    ['rcl', 'stamp: Sim distance band from raw cells', 'bool near = RecloudTriggerCore.Near(CldDist(s.Position, lot), kCldFarM);', 'bool near = false;'],
    ['rcl', 'stamp: route end band dropped', 'RecloudTriggerCore.Near(CldDist(e, lot), kCldFarM) ? RecloudTriggerCore.kEndNear', 'false ? RecloudTriggerCore.kEndNear'],
    ['rcl', 'stamp: no routing component counts as no route', 'if (rc == null) end = RecloudTriggerCore.kEndUnknown;', 'if (rc == null) end = RecloudTriggerCore.kEndNone;'],
    ['rcl', 'stamp: queued targets ignored', 'if (t != null && t.LotCurrent == lot) targets = true;', ''],
    ['rcl', 'stamp: posture container ignored', 'pc != null && pc.LotCurrent == lot)', 'false)'],
    ['rcl', 'refs share a step with the walks', 'phase = 1; return -1;', 'phase = 1;'],
    ['rcl', 'drop slices keep 10 ms for our jobs', 'RcSliceTick(s, RtBudget(s.Id, RecloudCore.kSliceBudgetUs))', 'RcSliceTick(s, RecloudCore.kSliceBudgetUs)'],
    ['fpo', 'F steps keep 10 ms for our jobs', 'RtBudget(id, FrozenPageOutCore.kFBudgetUs)', 'FrozenPageOutCore.kFBudgetUs'],
    ['fpoc', 'Drive ignores yield false', 'if (!it.Current) return kRunMore;', ''],
    ['rt', 'budget not 1 ms for our jobs', 'return RtOurs(id) ? RecloudTriggerCore.kSliceUs : us;', 'return us;'],
    ['rt', 'round not sliced', 'long until = now + RecloudTriggerCore.kSliceUs;', 'long until = long.MaxValue;'],
    ['rt', 'household walk cap ignored', 'if (st == 0) p.Complete = false;', ''],
    ['rt', 'hh-out ignores the exemption', 'RcIsOut(l.LotId) && FarLotExempt(l)) n++;', 'RcIsOut(l.LotId)) n++;'],
    ['rt', 'round cost not counted', 'finally { RtMax(kRt2, CbNowUs() - t0); }', 'finally { }'],
  ];
  for (const [f, n, a, b] of wire) {
    const S: Record<string, string> = { rt, born, rcl, fpo, fpoc };
    if (!S[f].includes(a)) { console.log(`FAIL wiring mutation anchor missing: ${n}`); survived++; continue; }
    S[f] = S[f].replace(a, b);
    const caught = shapes(S.rt, S.born, S.rcl, S.fpo, S.fpoc).some(([, ok]) => !ok);
    console.log(`${caught ? 'killed' : 'SURVIVED'} wiring mutation: ${n}`);
    if (!caught) survived++;
  }
  const total = muts.length + wire.length;
  console.log(`mutations: ${total - survived} killed, ${survived} survived`);
  process.exit(survived ? 1 : 0);
}

if (!run(core, '') || bad) process.exit(1);
console.log(`recloudtrigger source shape ok (${shape.length} checks)`);

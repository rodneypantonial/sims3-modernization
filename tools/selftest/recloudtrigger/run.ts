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
const xml = readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8');
const shape: [string, boolean][] = [
  ['switch default on (clouding line) and in TUNING_XML', /kCloudedRecloudAuto = true;/.test(inst) && /<kCloudedRecloudAuto value="True" \/>/.test(xml)],
  ['switch gate: tuning + harness off + cloudedrecloud', /Instantiator\.kCloudedRecloudAuto && !sRtHarnessOff && RecloudOn\(\)/.test(rt)],
  ['CbStep: RtStep right after RcStep', /\n\s*RcStep\(\);[^\n]*\n\s*RtStep\(\);/.test(born)],
  ['ended job read before the switch gate', /if \(sRtPending != 0\) \{ if \(sRcJob != null\) return; RtAfter\(\); \}\s*\n\s*if \(!RtOn\(\)\) return;/.test(rt)],
  ['unknown scope: no active household or selected Sim = no run', /Household\.ActiveHousehold != null && Sim\.ActiveActor != null/.test(rt)],
  ['busy covers job, slice, F iterator and freeze', /sRcJob != null \|\| sRcSlice != null \|\| sFpoIt != null \|\| sFpoId != 0/.test(rt)],
  ['save gate', /sRcSaving \|\| sCbSaving \|\| SaveInProgress\(\)/.test(rt)],
  ['shared lot exemption FarLotExempt', /bool exempt = FarLotExempt\(lot\);/.test(rt)],
  ['anchors: household scope only (IsPlayerSim), unreadable route end = unknown', /!IsPlayerSim\(s\)\) continue;/.test(rt) && /out end\)\) return null;/.test(rt)],
  ['no anchor = no candidates', /if \(anchors == null\) return;/.test(rt) && /return l\.Count > 0 \? l : null;/.test(rt)],
  ['an unreadable lot is skipped', /catch \(Exception\) \{ v = RecloudTriggerCore\.kSkip; \}/.test(rt)],
  ['camera seen: exception = seen', /try \{ return UfLotSeen\(lot\); \} catch \(Exception\) \{ return true; \}/.test(rt)],
  ['the job is the existing re-cloud op (frozen sliced page-out)', /sRcJob = "recloud:0x" \+ pick\.ToString\("X16"\);/.test(rt)],
  ['job answer read with SaveAllCore.After', /SaveAllCore\.After\(sRcJobAnswer, sRtFirst, now\)/.test(rt)],
  ['harness ops mark the quiet time (not recloud-auto)', /if \(!op\.StartsWith\("recloud-auto:"\)\) sRtHarnessAt = CbNowUs\(\);/.test(rcl)],
  ['harness dispatch', /if \(op\.StartsWith\("recloud-auto:"\)\) return RtHarness\(op\.Substring\(13\)\);/.test(rcl)],
  ['world load resets the clocks', /sRcNative = -1;\s*\n\s*RtReset\(\);/.test(rcl)],
];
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
    ['pick farthest', 'dAnchor[i] > dAnchor[best]', 'dAnchor[i] < dAnchor[best]'],
    ['pick ready only', 'verdicts[i] == kReady &&', 'verdicts[i] != kSkip &&'],
    ['pick ties first', 'dAnchor[i] > dAnchor[best]', 'dAnchor[i] >= dAnchor[best]'],
  ];
  let survived = 0;
  muts.forEach(([n, a, b], i) => {
    const c2 = core.replace(a, b);
    if (c2 === core) { console.log(`FAIL mutation anchor missing: ${n}`); survived++; return; }
    const ok = run(c2, `-m${i}`);
    console.log(`${ok ? 'SURVIVED' : 'killed'} mutation: ${n}`);
    if (ok) survived++;
  });
  console.log(`mutations: ${muts.length - survived} killed, ${survived} survived`);
  process.exit(survived ? 1 : 0);
}

if (!run(core, '') || bad) process.exit(1);
console.log(`recloudtrigger source shape ok (${shape.length} checks)`);

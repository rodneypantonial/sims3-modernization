// Offline self-check of the docs/1056 step 1 cost lines and counters (lane T3): the pure text and arithmetic of
// mods/ts3fixes/src/CostLinesCore.cs, and the game-side wiring by text (timing / counting only, lines appended at the end,
// Hook A's own body unchanged). Windows (.NET Framework csc), or TS3_CSC on Linux.
//   node tools/selftest/costlines/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'costlines-test.exe');
const src = (name: string) => join(ROOT, 'mods', 'ts3fixes', 'src', name);
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'CostLinesTest.cs'), src('CostLinesCore.cs'), src('CloudedStepCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

const read = (n: string) => readFileSync(src(n), 'utf8').replace(/\r\n/g, '\n');   // a CRLF checkout reads like LF
const rc = read('CloudedRecloud.cs'), fhs = read('FarHoldSims.cs'), fh = read('FarHold.cs'), born = read('CloudedBorn.cs');
const sa = read('CloudedSaveAll.cs'), csl = read('CloudedSaveLoad.cs'), sm = read('CloudedSecondMark.cs'), ud = read('UnloadDesim.cs'), fpo = read('CloudedFrozenPageOut.cs');
const core = read('CostLinesCore.cs');
const sliced = readFileSync(join(ROOT, 'native', 'ts3native', 'clouded-sliced-ops.inl'), 'utf8').replace(/\r\n/g, '\n');
const cwt = read('CloudedWorldTypes.cs'), sg = read('CloudedSaveGuard.cs'), hold = read('CloudedHolderCheck.cs');
const shape: [string, boolean][] = [
  // freeze limit: each page loop is timed as a whole, not only its lots
  ['page loops: whole loop timed', /int cs = CsBegin\(\);[^\n]*\n\s*try\s*\{\s*foreach \(ulong id in ids\)/.test(cwt) && cwt.includes('try { PickHook_v037(); } finally { CsEnd(cs, CloudedStepCore.kPageAll, 0, 0); }')
    && [sa, csl].every(t => /bool own = CsSaveOpen\(\);[^\n]*\n\s*try\s*\{\s*foreach \(ulong id in ids\)/.test(t)) && /int cs = CsBegin\(\);[^\n]*\n\s*try\s*\{\s*foreach \(ulong id in ids\)/.test(hold)
    && sg.includes('try { return SgRetryRun(travel, paged); } finally { if (own) CsSaveClose(); }') && rc.includes('try { RcSavePageInRun(ids); } finally { if (own) CsSaveClose(); }')],
  // each handler EA or the simulator calls directly is timed at its entry (path event)
  ...([['CloudedBorn.cs', 'CbWorldLoadedTimed', 'CbWorldLoaded(sender, e)'], ['CloudedBornScript.cs', 'BsGroupLoadedTimed', 'BsGroupLoaded(group)'], ['CloudedHbSail.cs', 'HsWorldLoaded', 'HsWorldLoadedRun()'],
    ['CloudedHouseholdMade.cs', 'HmLotChanged', 'HmLotChangedRun(s, from, to)'], ['FarEvent.cs', 'FevWorldLoaded', 'FevScanAll()'],
    ['FarEvent.cs', 'FevScanAll', 'FevScanAllRun()'], ['FarEvent.cs', 'FevDueNow', 'FevEnd(r)'], ['FarHub.cs', 'FarHubMode', 'FarHubEnsure()'], ['FarObj.cs', 'FoStepTimed', 'sFoStep(more)'], ['FarSchoolBus.cs', 'FsbHeldTick', 'FsbHeldTickRun(us)'], ['LostSim.cs', 'LsPass', 'LsPassRun()']] as string[][]).map(([f, m, call]): [string, boolean] => {
    const t = read(f), at = t.indexOf(`static void ${m}(`), b = t.slice(at, t.indexOf('\n        }', at));
    return [`handler timed: ${m}`, at > 0 && /^[^\n]*\n        \{\n            int cs = CsBegin\(\);/.test(b) && b.includes(call + ';') && /finally \{ [^\n]*CsEnd\(cs, CloudedStepCore\.kEvent, 0, 0\); \}$/.test(b)];
  }),
  ['timed handlers are the ones attached', born.includes('OnWorldLoadFinishedEventHandler += CbWorldLoadedTimed;') && !born.includes('Handler += CbWorldLoaded;') && born.includes('ObjectGroupLoaded += BsGroupLoadedTimed;') && read('FarObj.cs').includes('sFoReset, FoStepTimed, sFoLotGone)')],
  ['every slot is the placeholder (names only)', (core.match(/public const int kSlot\w+ = kSlotTbd;/g) || []).length === 8 && core.includes('public const int kSlotTbd = -1;')],
  ['counter writes only through a real slot', /static void CostCounter\(int slot, long v, bool max\)\s*\{\s*if \(!CostLinesCore\.SlotReal\(slot\)\) return;/.test(rc)],
  ['every op end line carries the step fields', !/RcStage\("done"\)/.test(rc + fpo) && (rc.match(/RcStageDone\(\);/g) || []).length === 3 && (fpo.match(/RcStageDone\(\);/g) || []).length === 1],
  ['done line keeps its prefix, fields appended', rc.includes('DiagLine("recloud stage=done ms=" + ((CbNowUs() - sRcT0) / 1000.0).ToString("F1") + CostLinesCore.StepTail(')],
  ['step timed only while an op runs, ended on every path', rc.includes('if (op != null) RcStepBegin();') && rc.includes('{ RcSliceStep(); RcStepEnd(); return; }') && /finally \{ sRcOp = null; if \(sRcSlice == null && sFpoIt == null\) sRcJob = null; RcStepEnd\(\); \}/.test(rc)],
  ['sliced rcwalk-house holds the last slice', rc.includes('long all = SoFar();') && rc.includes('RcCost("rcwalk-house", 0, cur.Count, 0, all);') && !rc.includes('RcCost("rcwalk-house", 0, cur.Count, 0, Us);')],
  ['both walks counted', rc.includes('RcWalkNote(true, all - houseUs0);') && rc.includes('RcWalkNote(false, CbNowUs() - t0);')],
  ['save-complete pass lines end with the walks', (sa.match(/sScRefused\) \+ ScCostLine\(\) \+ ScWalkTail\(\)\);|0, 0\) \+ ScWalkTail\(\)\);/g) || []).length === 2 && sa.includes('sScWalkU0 = sRcWalksUnsliced;')],
  ['mark line ends with ms=', csl.includes('(far gate closed)" : "") + CostLinesCore.MsTail(CbNowUs() - stageT0);')],
  ['second-pass lines end with ms=', (sm.match(/\+ CostLinesCore\.MsTail\(CbNowUs\(\) - passT0\)\);/g) || []).length === 2],
  // Hook A can sleep on a saved lot-task stack (docs/51 I-627-5): its own body stays byte-identical
  ['Hook A body unchanged', /public void SimHook\(\)\s*\{\s*if \(sFhGen != FarSwGen\(\)\) FhRefresh\(\);\s*if \(sFpoId != 0 && FpoSkip\(this\)\) return;[^\n]*\n\s*if \(FarHoldCore\.Lots != 0 && \(sFhOn \|\| sFhShadow\) && FhSkip\(this\)\) return;\s*if \(FhsAny\(\)\) FhsDue\(this\);[^\n]*\n\s*SimOrig\(\);\s*\}/.test(fh)],
  ['FhsDue body untouched by the counts', /static void FhsDue\(object am\)\s*\{\s*if \(!sFhsRead\) return;\s*int\[\] c = PatchCounters\(\);/.test(fhs) && !/sFha/.test(fhs.slice(fhs.indexOf('static void FhsDue('), fhs.indexOf('static string FhsCbName(')))],
  ['Hook A counts', fhs.includes('static bool FhsAny() { sFhaCalls++;') && fhs.includes('if (h.Target == null) sFhaWalks++;') && /h\.Target = s;[^\n]*\n\s*FhsLoad\(h, AlarmManager\.Global\);/.test(fhs)],
  ['farhold read-back keeps its fields, hook-a last', fh.includes('", errors " + FarHoldCore.Errors\n                + ", " + CostLinesCore.HookAText(sFhaCalls, sFhaWalks);')],
  // CbScan's own body stays as it was (rhcloud checks it); the wrapper times it and the one call site uses the wrapper
  ['scan timed around CbScan, cleararea inside the scan only', /long scanT0 = CbNowUs\(\);[^\n]*sCbInScan = true;\s*try \{ CbScan\(\); \} finally \{ sCbInScan = false; CbScanCost\(CbNowUs\(\) - scanT0\); \}/.test(born) && born.includes('sCbNextScan = now + 1000000; CbScanTimed(); SmLateRun(0, "tick"); }') && !/[^d]CbScan\(\); SmLateRun/.test(born) && ud.includes('long t0 = sCbInScan ? CbNowUs() : 0;') && /CxAdd\("scan", [^\n]*\n\s*CxAdd\("cleararea", /.test(born)],
  ['a cost line never throws into the scan', /static void CbScanCost\(long us\)\s*\{\s*try\s*\{[^]*?catch \(Exception\) \{ \}/.test(born)],
  ['ClearArea answer unchanged', ud.includes('bool clear = ClearArea(lot, "born", true, out refs);') && ud.includes('return clear ? CloudedCore.kCloudable : r;')],
  ['native: max-frame-us, then the longest piece, on the done line', sliced.includes('gc-stress=%ld max-frame-us=%lu "') && sliced.includes('"max-req=%s max-req-us=%lu') && sliced.includes('ts3native_counters.spGcStress, L.maxFrameUs, ClSlKindName(')],
  ['native: every sliced call starts the frame clock', sliced.includes('L.frameT0 = t;') && (sliced.match(/L\.frameT0 = ClQpc\(\);/g) || []).length === 2],
];
let bad = 0;
for (const [n, ok] of shape) if (!ok) { console.log('FAIL shape: ' + n); bad++; }
if (bad) process.exit(1);
console.log(`costlines source shape ok (${shape.length} checks)`);

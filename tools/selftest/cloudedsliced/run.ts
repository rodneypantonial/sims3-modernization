// Offline self-check of the sliced page-in P1 / P3 (mods/ts3fixes/src/CloudedSliced*.cs, docs/384). Windows (.NET Framework csc).
//   node tools/selftest/cloudedsliced/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { existsSync, mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'cloudedsliced-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'CloudedSlicedTest.cs'), join(SRC, 'CloudedSlicedCore.cs')], { stdio: 'inherit' });
const text = execFileSync(exe, [], { encoding: 'utf8' });
process.stdout.write(text.split('\n').filter((l) => !l.startsWith('LINE ')).join('\n'));
const lines = text.split(/\r?\n/).filter((l) => l.startsWith('LINE ')).map((l) => l.slice(5));

let bad = 0;
const fail = (m: string) => { console.log('FAIL ' + m); bad++; };
const src = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');
const between = (s: string, a: string, b: string) => { const i = s.indexOf(a); return i < 0 ? '' : s.slice(i, s.indexOf(b, i + a.length)); };

// switches: default off, in the tuning XML, need cloudedborn live
const inst = readFileSync(join(SRC, 'Instantiator.cs'), 'latin1');
const xml = readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8');
for (const k of ['kCloudedSlicedPageIn', 'kCloudedPageInEta']) {
  if (!inst.includes(`[Tunable] public static bool ${k} = false;`)) fail(`${k} must exist, default off`);
  if (!xml.includes(`<${k} value="False" />`)) fail(`${k} missing from TUNING_XML`);
}
if (!inst.includes('[Tunable] public static float kCloudedSliceBudgetMs = 0f;') || !xml.includes('<kCloudedSliceBudgetMs value="0" />')) fail('kCloudedSliceBudgetMs must default 0');
const sl = src('CloudedSliced.cs'), born = src('CloudedBorn.cs');
if (!sl.includes('static bool SpiOn() { return Instantiator.kCloudedSlicedPageIn && ShortcutOn("cloudedborn") && CbLive(); }')) fail('SpiOn: switch + cloudedborn + CbLive');
if (!sl.includes('static bool SpiEtaOn() { return Instantiator.kCloudedPageInEta && SpiOn(); }')) fail('SpiEtaOn needs SpiOn');
// P2 icall only past ic version 5 (3 = M0 PageInCost, 4 = TreeMerge): an unregistered icall jumps to 0 (docs/370 §113)
if (!born.includes('CloudedNative.Version() >= 5 ? CloudedNative.PageInSlice(lo, hi, budgetUs) : CloudedNative.PageIn(lo, hi)')) fail('PageInSlice must be gated on ic version 5 with the single-call fallback');
if ((born.match(/CloudedNative\.PageInSlice\(/g) ?? []).length !== 1 || (sl.split('\n').filter((l) => !l.trim().startsWith('//')).join('\n').match(/CloudedNative\./g) ?? []).length !== 0) fail('only CloudedIc.PageInSlice calls the icall');
// P1 freeze wiring
if (!src('CloudedHousehold.cs').includes('RcSlicing(id) || SpiLoading(id); }')) fail('HpClouded must answer yes for a Loading lot');
if (!between(born, 'static void CbFinish(CbCheck k, Lot lot)', 'if (lot != null)').includes('SpiActivate(id, "check");')) fail('CbFinish must activate the lot first');
const pin = between(born, 'static bool CbPageIn(ulong id, string why)', 'static void CbWbdNote(');
if (!pin.startsWith('static bool CbPageIn(ulong id, string why)\n        {') || pin.indexOf('SpiBeforeSync(id);') < 0 || pin.indexOf('SpiBeforeSync(id);') > pin.indexOf('CloudedIc.PageIn(')) fail('CbPageIn: the flight finishes before any native call');
if (!pin.includes('if (spi) rc = spiRc;') || !pin.includes('if (!spi && sCbChecks.TrueForAll(c => c.Replayed)) CbWbdNote(')) fail('CbPageIn: a sliced rc replaces the native call, its data-object note was taken at the start');
if (!between(born, 'static void CbSaveFlush(bool travel)', 'CtsTick();').includes('SpiFlushAll(travel ? "travel" : "save")')) fail('save / travel flush every loading lot first');
if (!between(born, 'static void CbStep(double tickMs)', 'ScStep();').includes('SpiModeGate();')) fail('CbStep: mode gate first');
const step = between(born, 'static void CbStep(double tickMs)', 'class CbTask');
if (!step.includes('if (SpiOn() && !spiPaused && SpiStep(tickMs)) return;')) fail('CbStep: no slicing while paused');
if (!between(born, 'static void CbFirst(Lot lot, string why)', 'static void CbScan()').includes('SpiActivate(lot.LotId, "sync");')) fail('CbFirst: a sync reader sees the lot whole');
if (!sl.includes('if (!Sims3.SimIFace.Objects.IsValid(g) || GameObject.GetObject<Sim>(g) != null) continue;   // never a Sim')) fail('freeze: never a Sim');
if (!sl.includes('if (v == 0 || (pre != null && pre.ContainsKey(v))) continue;')) fail('freeze: only the page-in\'s new objects');
// household: never refused (IsPlayerSim: selected + unknown scope = player, not lifted by HouseholdToo)
const q = between(sl, 'static bool SpiQueueHook(', 'static bool SpiOwnsDest(');
if (!q.includes('if (!IsPlayerSim(a)) { if (SpiLoading(id)) { PatchCounters()[6024]++;')) fail('queue refusal: NPCs only, Loading lots only');
const r = between(sl, 'static bool SpiRunHook(', 'static void SpiRouteHook(');
if (!r.includes('if (!IsPlayerSim(a)) { if (SpiLoading(lot.LotId)) { PatchCounters()[6024]++;') || !r.includes('SpiWaitLoaded(a, lot.LotId, "run", -1);')) fail('run: NPC refused on a Loading lot, household waits');
if (!between(sl, 'static void SpiRouteHook(', 'static void SpiWaitLoaded(').includes('!IsPlayerSim(s)) return;')) fail('route hook: household only');
const w = between(sl, 'static void SpiWaitLoaded(', 'public static string SlicedPageInCheck(');
if (w.includes('Cancel(') || w.includes('SetPosition') || w.includes('Teleport') || w.includes('return false')) fail('the edge wait never cancels, moves or refuses the Sim');
if (!w.includes('SpiActivate(id, "ceiling"); break;') || !w.includes('if (st == 3) { SpiBeforeSync(id); SpiActivate(id, "hard-cap"); break; }')) fail('edge wait: past the cap the Sim goes on (never stranded)');
const vn = src('CloudedVenues.cs');
if (!vn.includes('if (SpiQueueHook(entry, VnLotOf(entry.Target))) return false;') || !vn.includes('if (!SpiRunHook(ii, VnLotOf(ii.Target))) return false;') || !vn.includes('if (SpiOwnsDest(lot)) return;')) fail('venue hooks: queue / run / dest wiring');
if (!between(src('BlockedUse.cs'), 'public bool RouteHook(Route r)', 'public bool RouteOrig(').includes('SpiRouteHook(OwnerSim, r);')) fail('DoRoute hook: SpiRouteHook before the walk');
if (!between(src('CloudedRecloud.cs'), 'static string RcOut(ulong id)', 'RcStage("census').includes('SpiRecloudRefusal(id)')) fail('RcOut: sliced refusal');
// P4 interface (docs/384 §12.2)
for (const sig of ['public static void SpiRequest(ulong id, int prio, double etaMs, float distM, string why)', 'public static bool SpiCancel(ulong id)', 'public static int SpiState(ulong id)', 'public static long SpiLoadedAtUs(ulong id)'])
  if (!sl.includes(sig)) fail('interface: ' + sig);

// queue regexes match the lines the code writes
const reAct = /^sliced-pagein: activated lot=0x[0-9A-F]{16} ticks=[0-9]+ max-tick-ms=[0-9.]+ hidden=[1-9][0-9]* restored=[0-9]+ total-ms=[0-9]+ path=(single|sliced)$/;
const reCeilAct = /^sliced-pagein: activated lot=0x[0-9A-F]{16} .* path=ceiling$/;
const reWait = /^sliced-pagein: hh-wait lot=0x[0-9A-F]{16} ms=[0-9]+ why=run$/;
const reCeil = /^sliced-pagein: hh-ceiling lot=0x[0-9A-F]{16} left-ms=[0-9]+$/;
const cases: [RegExp, string, boolean][] = [
  [reAct, lines[0], true], [reAct, lines[1], false], [reCeilAct, lines[1], true], [reCeilAct, lines[0], false],
  [reWait, lines[2], true], [reCeil, lines[3], true], [reCeil, lines[2], false],
  [reAct, 'sliced-pagein: activated lot=0x7D6F001A00D62480 ticks=1 max-tick-ms=612.4 hidden=0 restored=0 total-ms=1840 path=single', false],
];
for (const [re, l, want] of cases) if (re.test(l) !== want) fail(`regex ${re} on "${l}" should be ${want}`);
const qf = join(ROOT, 'tools', 'harness', 'queues', 'clouded-sliced-pagein-1207.json');
if (!existsSync(qf)) fail('queue clouded-sliced-pagein-1207 missing');
else {
  const jobs = JSON.parse(readFileSync(qf, 'utf8')).jobs as { id: string; logRequire?: Record<string, number> }[];
  for (const j of jobs) for (const k of Object.keys(j.logRequire ?? {}).filter((k) => /sliced-pagein: (activated|hh-wait|hh-ceiling|p2 missing)/.test(k))) {
    const re = new RegExp(k.replace(/^\^ts3fixes: /, '^'));
    if (!lines.some((l) => re.test(l))) fail(`queue ${j.id}: ${k} matches no line the code writes`);
  }
}
if (bad) process.exit(1);
console.log('cloudedsliced wiring ok');

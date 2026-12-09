// Offline self-check of the frozen re-cloud page-out S1 (mods/ts3fixes/src/CloudedFrozenPageOut*.cs, docs/399). Windows (.NET Framework csc).
//   node tools/selftest/frozenpageout/run.ts [--mutate] [--coverage]
// Always: compile + run the pure core (FrozenTest.cs), wiring pins, queue-regex cases. --mutate: every core / wiring mutant must be caught.
// --coverage: statement coverage of the core (every statement line instrumented, hit counts printed).
import { execFileSync, CSC } from '../csc-shim.ts';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest', 'frozenpageout');
mkdirSync(out, { recursive: true });
const MUTATE = process.argv.includes('--mutate'), COVER = process.argv.includes('--coverage');
const rd = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');
const core = rd('CloudedFrozenPageOutCore.cs');

let bad = 0;
const fail = (m: string) => { console.log('FAIL ' + m); bad++; };

// compile + run the core with the test; returns exit code 0 = pass
function runCore(coreSrc: string, tag: string, quiet: boolean): { ok: boolean; text: string } {
  const cf = join(out, `core-${tag}.cs`), exe = join(out, `test-${tag}.exe`);
  writeFileSync(cf, coreSrc);
  try {
    execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'FrozenTest.cs'), cf], { stdio: quiet ? 'pipe' : 'inherit' });
  } catch { return { ok: false, text: 'compile failed' }; }
  try { return { ok: true, text: execFileSync(exe, [], { encoding: 'utf8' }) }; }
  catch (e) { return { ok: false, text: String((e as { stdout?: string }).stdout ?? e) }; }
}

const base = runCore(core, 'base', false);
process.stdout.write(base.text.split('\n').filter((l) => !l.startsWith('LINE ')).join('\n'));
if (!base.ok) { fail('core test failed'); }
const lines = base.text.split(/\r?\n/).filter((l) => l.startsWith('LINE ')).map((l) => l.slice(5));

// ---- the queue regexes match the lines the code writes ----
const reCheck = /^recloud: frozen-check lot=0x[0-9A-F]{16} census=(\d+) dropped=\1 ok$/;
const reEnd = /^recloud: frozen (cancel|done) lot=0x[0-9A-F]{16} step=[\w-]+ ms=\d+(\.\d)? max-slice-ms=\d+(\.\d)?( why=[\w-]+)?$/;
const reMaxSlice = /max-slice-ms=(\d|1[0-5])\.\d( |$)/;
const rePath = /^recloud: frozen path=(clean|dirty) lot=0x[0-9A-F]{16}$/;
const reFail = /FAIL frozen-check/;
const cases: [RegExp, string, boolean][] = [
  [reCheck, lines[0], true], [reCheck, lines[1], false], [reCheck, 'recloud: frozen-check lot=0x7D6F001A00D62480 census=5 dropped=4 ok', false],
  [reCheck, 'recloud: frozen-check lot=0x7D6F001A00D62480 census=5 dropped=5', false],
  [reFail, lines[1], true], [reFail, lines[0], false],
  [reEnd, lines[4], true], [reEnd, lines[5], true], [reEnd, 'recloud: frozen done lot=0x7D6F001A00D62480 step=drop ms=1', false], [reEnd, lines[0], false],
  [reMaxSlice, lines[4], true], [reMaxSlice, 'recloud: frozen done lot=0x7D6F001A00D62480 step=drop ms=1.0 max-slice-ms=16.0', false], [reMaxSlice, 'max-slice-ms=9.9', true], [reMaxSlice, 'max-slice-ms=19.0', false],
  [rePath, lines[6], true], [rePath, 'recloud: frozen path=wet lot=0x7D6F001A00D62480', false],
];
for (const [re, l, want] of cases) if (re.test(l) !== want) fail(`regex ${re} on "${l}" should be ${want}`);
const qf = join(ROOT, 'tools', 'harness', 'queues', 'clouded-frozen-pageout-s2-1209.json');
if (!existsSync(qf)) fail('queue clouded-frozen-pageout-s2-1209 missing');
else {
  const q = JSON.parse(readFileSync(qf, 'utf8'));
  const emitted = [...lines, 'recloud: frozen refuse lot=0x7D6F001A00D62480 queue'];
  for (const j of q.jobs as { id: string; logRequire?: Record<string, number>; logForbid?: Record<string, number> }[]) {
    if (!(j.logRequire ?? {})['^ts3fixes: settings on: (.*, )?kCloudedFrozenPageOut(, |$)']) fail(`queue ${j.id}: settings read-back of kCloudedFrozenPageOut missing`);
    if (j.logForbid?.['FAIL frozen-check'] !== 0) fail(`queue ${j.id}: FAIL frozen-check must be forbidden`);
    for (const k of Object.keys(j.logRequire ?? {}).filter((k) => /frozen/.test(k) && !/settings on/.test(k))) {
      const re = new RegExp(k.replace(/^\^ts3fixes: /, '^'));
      if (!emitted.some((l) => re.test(l))) fail(`queue ${j.id}: ${k} matches no line the code writes`);
    }
  }
}

// ---- wiring pins (source shape) ----
const SRCS = ['CloudedFrozenPageOut.cs', 'CloudedRecloud.cs', 'CloudedVenues.cs', 'FarHold.cs', 'Instantiator.cs', 'FarObj.cs', 'CloudedSpawnGate.cs'];
function pins(s: Record<string, string>, xml: string): string[] {
  const f: string[] = [];
  const need = (ok: boolean, m: string) => { if (!ok) f.push(m); };
  const fp = s['CloudedFrozenPageOut.cs'], rc = s['CloudedRecloud.cs'], vn = s['CloudedVenues.cs'], fh = s['FarHold.cs'], inst = s['Instantiator.cs'];
  // switch: default off, in the tuning XML, needs kCloudedRecloud's switch
  need(inst.includes('[Tunable] public static bool kCloudedFrozenPageOut = false;'), 'switch must default off');
  need(xml.includes('<kCloudedFrozenPageOut value="False" />'), 'switch missing from TUNING_XML (False)');
  need(fp.includes('static bool FpoOn() { return Instantiator.kCloudedFrozenPageOut && RecloudOn(); }'), 'FpoOn: switch + RecloudOn');
  // Hook A: the frozen lot's manager is read before the farhold switch gate
  const hk = fh.indexOf('if (sFpoId != 0 && FpoSkip(this)) return;'), gate = fh.indexOf('if (FarHoldCore.Lots != 0 && (sFhOn || sFhShadow) && FhSkip(this)) return;');
  need(hk > 0 && gate > hk, 'Hook A: FpoSkip before the farhold switch gate');
  need(/static bool FpoSkip\(object am\)[\s\S]*?FrozenPageOutCore\.SkipManager\(true, true, FarLotExempt\(LotManager\.GetLot\(id\)\)\)/.test(fp), 'FpoSkip re-reads the household exemption on every call');
  // the Vn hooks refuse an NPC before the flush
  const ru = vn.indexOf('FpoGate(vl, ii.InstanceActor as Sim, true)'), ruF = vn.indexOf('RcSliceFlushLot(vl, "run")');
  const qu = vn.indexOf('FpoGate(vl, entry.InstanceActor as Sim, false)'), quF = vn.indexOf('RcSliceFlushLot(vl, "queue")');
  need(ru > 0 && ru < ruF && vn.slice(ru, ruF).includes('return false;'), 'VnInst.RunHook refuses before the flush');
  need(qu > 0 && qu < quF && vn.slice(qu, quF).includes('return false;'), 'VnQueue.InsertHook refuses before the flush');
  need(/static bool FpoGate\(Lot vl, Sim actor, bool run\)[\s\S]*?FrozenPageOutCore\.InsertAct\(FpoOn\(\), true, IsPlayerSim\(actor\)\) != FrozenPageOutCore\.kActRefuse\) return false;/.test(fp), 'FpoGate: household / selected / unknown scope (IsPlayerSim) is never refused');
  // census after the freeze: the wrapper freezes first, then the old body runs
  const w = fp.slice(fp.indexOf('static string RcOut(ulong id, bool sliced)'), fp.indexOf('static bool FpoBegin'));
  need(w.indexOf('FpoBegin(id)') > 0 && w.indexOf('FpoBegin(id)') < w.indexOf('RcOutBody(id, sliced)'), 'RcOut wrapper: freeze before the body (and its census)');
  need(rc.includes('static string RcOutBody(ulong id, bool sliced)') && !/static string RcOut\(ulong id, bool sliced\)/.test(rc), 'RcOutBody is the old body, RcOut only in the wrapper');
  need(rc.indexOf('RcCensus(id, vector)') > rc.indexOf('static string RcOutBody'), 'the census lives in the body');
  need(w.includes('catch (Exception) { if (frozen) FpoCancel(id, "error"); throw; }') && w.includes('sRcSlice == null) FpoCancel('), 'wrapper cancels on an exception and on a refusal');
  need(/static bool FpoBegin\(ulong id\)[\s\S]*?FarLotExempt\(lot\)\) return false;[\s\S]*?sFpoId = id;/.test(fp), 'FpoBegin: an exempt lot is never frozen');
  need(/static bool FpoBegin\(ulong id\)[\s\S]*?!sFhIn[\s\S]*?return false;/.test(fp), 'FpoBegin: no freeze without Hook A');
  // end check + release
  need(rc.includes('fpoBad = FpoEnd(s, left);') && rc.includes('left != 0 || fpoBad)'), 'RcSliceEnd: end check, FAIL on a bad one');
  need(rc.includes('rl2.OutT = FrozenPageOutCore.OutClock(FpoFrozen(id), sFpoTicks,'), 'RcLot.OutT = the freeze clock');
  need(rc.indexOf('FpoDropGate(s)') > 0 && rc.indexOf('FpoDropGate(s)') < rc.indexOf('RcSliceTick(s, RecloudCore.kSliceBudgetUs); return;'), 'RcSliceStep: cap / household gate before a slice');
  need(rc.includes('RcSliceFlush(s.Id, fw)'), 'the gate flushes the drop');
  need(rc.includes('sRcDamaged = true; FpoRelease(id); r = "recloud: FAIL slice flush threw ') && rc.includes('sRcDamaged = true; FpoRelease(s.Id); r = "recloud: FAIL slice threw '), 'a throwing slice releases the freeze');
  need(rc.includes('FpoReset(); sRcLots.Clear();'), 'world reset ends the freeze');
  need(fp.slice(fp.indexOf('static void FpoRelease(ulong id, bool dropped)'), fp.indexOf('static void FpoCancel(')).includes('UpdateAlarmTime((AlarmHandle)h, minutes, TimeUnit.Minutes)') && /static void FpoRelease\(ulong id, bool dropped\)\s*\{\s*if \(!FpoFrozen\(id\)\) return;/.test(fp), 'release shifts the lot timers by the frozen time');
  need(/FpoEnd\(RcSlice s, int left\)[\s\S]*?EndCheck\(id, census, remain\)[\s\S]*?FpoRelease\(id, true\)/.test(fp), 'FpoEnd: end check then release');
  // counters stay inside the reserved block 6113-6124
  const offs = [...fp.matchAll(/\[kFpo \+ ([^\]]*)\]/g)].flatMap((m) => [...m[1].matchAll(/\d+/g)].map((d) => +d[0]));
  need(fp.includes('const int kFpo = 6125;') && offs.length >= 8 && offs.every((n) => n <= 19), 'counters inside 6125-6144');
  // ---- S2 ----
  const fo = s['FarObj.cs'], sg = s['CloudedSpawnGate.cs'];
  const iter = rc.slice(rc.indexOf('static IEnumerator<bool> RcOutIter'), rc.indexOf('// ---- sliced drop (docs/370'));
  need(rc.includes('IEnumerator<bool> it = RcOutIter(id, sliced, ans, false);\n            while (it.MoveNext()) { }') || rc.includes('IEnumerator<bool> it = RcOutIter(id, sliced, ans, false);\r\n            while (it.MoveNext()) { }'), 'RcOutBody drives the iterator to its end (one body for both ways)');
  need((iter.match(/if \(stepped[^\n]*yield return true;/g) ?? []).length >= 4 && !/\breturn\b[^;\n]*;/.test(iter.replace(/yield return true;|yield break;/g, '')), 'RcOutIter: F steps yield only when stepped, no plain return left');
  need(iter.indexOf('FrozenPageOutCore.SameIds(vector, now)') > 0 && iter.indexOf('FrozenPageOutCore.SameIds(vector, now)') < iter.indexOf('RhRecloudGate(lot)') && iter.indexOf('FpoGlobalRelease(id, true)') < iter.indexOf('RhRecloudGate(lot)'), 'census guard and Global release come before the gates that change the world');
  need(iter.indexOf('FpoGlobalHold(vector)') > iter.indexOf('RcCensus(id, vector)') && iter.indexOf('FpoGlobalRelease(id, true)') > 0 && iter.indexOf('FpoGlobalRelease(id, true)') < iter.indexOf('AcCapture(lot, id, vector)'), 'Global hold after the census, release before AcCapture');
  need(iter.slice(iter.indexOf('SameIds(vector, now)'), iter.indexOf('AcCapture(lot, id, vector)')).indexOf('yield return') < 0, 'no yield between the census guard and the drop start (the native write is one step, S7)');
  need(rc.includes('r = inF ? FpoFDrive() : RcRun(op); if (r == null && (sRcSlice != null || sFpoIt != null))') && rc.includes('if (sRcSlice == null && sFpoIt == null) sRcJob = null;'), 'RcStep: F goes on through FpoFDrive, the job stays while F is pending');
  need(rc.includes('FpoFCancel(l.LotId, why); if (sRcSlice != null) RcSliceFlush(l.LotId, why);') && rc.includes('if (sFpoIt != null) FpoFCancel(sFpoItId, why);'), 'a reader flush cancels F (household Sim insert / run, save, quit, travel)');
  const fcw = fp.slice(fp.indexOf('static string FpoFCancelWhy()'), fp.indexOf('static void FpoFCancel('));
  need(fcw.includes('FarLotExempt(lot)) return "household";') && fcw.includes('SaveInProgress()) return "save";') && fcw.includes('TimedOut(sFpoUs, CbNowUs())) return "frozen-timeout";'), 'F cancel check: household exemption re-read, save, cap');
  need(/Drive\(sFpoIt, FrozenPageOutCore\.kFBudgetUs, [\s\S]*?FpoFCancelWhy, out why, out steps\)/.test(fp), 'FpoFDrive: 10 ms budget with the cancel check');
  need(/frozen && sliced\)[\s\S]*?RcOutIter\(id, true, sFpoAns, true\)[\s\S]*?return FpoFDrive\(\);/.test(fp), 'RcOut: a frozen sliced op steps its F');
  need(/if \(sFpoRunning\) \{ sFpoCancelWhy = /.test(fp) && fp.includes('string late = sFpoCancelWhy;'), 'a cancel asked while a step runs waits for the step');
  need(fo.indexOf('public void ReactHook(float timePassed, bool simulateFullLot)') > 0 && /ReactHook\(float timePassed, bool simulateFullLot\)\s*\{ if \(FpoReactSkip\(\(Lot\)\(object\)this\)\) return;/.test(fo), 'FoLotHook.ReactHook skips the frozen lot first (O6: FarObj owns the body)');
  need(fp.slice(fp.indexOf('static bool FpoReactSkip(Lot lot)'), fp.indexOf('static bool FpoReactSkip(Lot lot)') + 260).includes('sFpoId != lot.LotId || FarLotExempt(lot)) return false;'), 'reactions skip only the frozen lot and never an exempt one');
  need(!/HpClouded\(lot\)/.test(sg) && (sg.match(/HpCloudedNpc\(lot\)/g) ?? []).length === 3, 'spawn gate reads HpCloudedNpc (3 sites)');
  need(fp.includes('return FrozenPageOutCore.NpcClouded(cl, fr);'), 'HpCloudedNpc = clouded or frozen');
  need(/static void FpoGlobalHold\(List<ulong> vector\)[\s\S]*?owner is Sim[\s\S]*?0x20\) != 0[\s\S]*?UpdateAlarmTime\(\(AlarmHandle\)h, minutes/.test(fp), 'Global hold: lot objects only, never a Sim, never a cleared timer');
  need(/FpoGlobalEnd\(dt, dropped\);\s*\n\s*if \(dt <= 0\) return;/.test(fp), 'release gives the Global timers back before the dt guard');
  need(fp.includes('sFpoIt = null; sFpoRunning = false; sFpoCancelWhy = null; sFpoHeld.Clear(); sFpoHeldState = 0;'), 'world reset clears the F state');
  need(!/\bFunc<|\bAction</.test(core + fp), 'no Func / Action in game code (no System.Core in the game runtime)');
  need(!/^using Sims3/m.test(core), 'the core has no game types');
  return f;
}
const srcs: Record<string, string> = {};
for (const f of SRCS) srcs[f] = rd(f);
const xml = readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8');
for (const m of pins(srcs, xml)) fail('pin: ' + m);

// ---- coverage: every statement line of the core counted ----
if (COVER) {
  const ls = core.split('\n'); const hits: number[] = []; const stm: number[] = [];
  let prevEnd = true;   // the previous code line closed a statement or a block: this line starts one
  const outL = ls.map((l, i) => {
    const t = l.trim();
    if (t === '' || t.startsWith('//')) return l;
    const starts = prevEnd; prevEnd = /[;{}]$/.test(t.replace(/\s*\/\/.*$/, ''));
    if (!starts || !t.includes(';') || /^(const|using|\[|else\b|namespace|public (class|static class))/.test(t)) return l;
    if (/^(public|static)\b/.test(t)) { const b = l.indexOf('{ '); if (b < 0 || !/\)\s*\{ /.test(l)) return l; stm.push(i); return l.slice(0, b + 2) + `Cov.H(${stm.length - 1}); ` + l.slice(b + 2); }
    stm.push(i); return l.replace(/^(\s*)/, `$1Cov.H(${stm.length - 1}); `);
  });
  const src = outL.join('\n').replace('namespace Ts3Fixes\n{', `namespace Ts3Fixes\n{\n    public static class Cov { public static int[] N = new int[${ls.length + 5}]; public static void H(int i) { N[i]++; } public static string Dump() { System.Text.StringBuilder b = new System.Text.StringBuilder(); for (int i = 0; i < N.Length; i++) b.Append(N[i]).Append(','); return b.ToString(); } }`);
  const cf = join(out, 'core-cov.cs'), exe = join(out, 'test-cov.exe');
  writeFileSync(cf, src);
  const tf = join(out, 'FrozenTestCov.cs');
  writeFileSync(tf, readFileSync(join(import.meta.dirname, 'FrozenTest.cs'), 'utf8').replace('return sFail == 0 ? 0 : 1;', 'Console.WriteLine("COV " + Ts3Fixes.Cov.Dump()); return sFail == 0 ? 0 : 1;'));
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, tf, cf], { stdio: 'pipe' });
  const t = execFileSync(exe, [], { encoding: 'utf8' });
  const arr = (t.split('\n').find((l) => l.startsWith('COV ')) ?? '').slice(4).split(',').map(Number);
  const missed = stm.map((ln, i) => ({ ln, n: arr[i] })).filter((x) => !x.n);
  console.log(`coverage: ${stm.length - missed.length}/${stm.length} statement lines hit (${((100 * (stm.length - missed.length)) / stm.length).toFixed(1)}%)`);
  for (const m of missed) console.log('  not hit: line ' + (m.ln + 1) + ': ' + ls[m.ln].trim().slice(0, 100));
}

// ---- mutants ----
if (MUTATE) {
  const cm: [string, string, string][] = [
    ['end check ignores extra ids', 'r.Ok = r.Missing.Count == 0 && r.Extra.Count == 0;', 'r.Ok = r.Missing.Count == 0;'],
    ['end check ignores missing ids', 'r.Ok = r.Missing.Count == 0 && r.Extra.Count == 0;', 'r.Ok = r.Extra.Count == 0;'],
    ['missing computed from the wrong set', 'foreach (ulong id in c.Keys) if (left.ContainsKey(id)) r.Missing.Add(id);', 'foreach (ulong id in c.Keys) if (!left.ContainsKey(id)) r.Missing.Add(id);'],
    ['extra never listed', 'foreach (ulong id in left.Keys) if (!c.ContainsKey(id)) r.Extra.Add(id);', 'foreach (ulong id in left.Keys) if (false) r.Extra.Add(id);'],
    ['dropped count wrong', 'r.Dropped = c.Count - r.Missing.Count;', 'r.Dropped = c.Count;'],
    ['household refused', 'return actorPlayerScope ? kActFlush : kActRefuse;', 'return actorPlayerScope ? kActRefuse : kActFlush;'],
    ['NPC not refused', 'return actorPlayerScope ? kActFlush : kActRefuse;', 'return actorPlayerScope ? kActFlush : kActNone;'],
    ['refuses with the switch off', 'if (!on || !frozen) return kActNone;', 'if (!frozen) return kActNone;'],
    ['refuses a lot that is not frozen', 'if (!on || !frozen) return kActNone;', 'if (!on) return kActNone;'],
    ['cancel skips the shift', 'return nowTicks > freezeTicks ? nowTicks - freezeTicks : 0;', 'return 0;'],
    ['shift can go negative', 'return nowTicks > freezeTicks ? nowTicks - freezeTicks : 0;', 'return nowTicks - freezeTicks;'],
    ['AcCapture uses now instead of tFreeze', 'dueTicks - (frozen ? freezeTicks : nowTicks)', 'dueTicks - nowTicks'],
    ['OutT uses now when frozen', 'return frozen ? freezeTicks : nowTicks; }\n\n        // the Hook A', 'return nowTicks; }\n\n        // the Hook A'],
    ['manager skipped for a household lot', 'return frozen && thisLot && !lotExempt;', 'return frozen && thisLot;'],
    ['every manager skipped', 'return frozen && thisLot && !lotExempt;', 'return frozen && !lotExempt;'],
    ['freeze survives (not frozen never skips)', 'return frozen && thisLot && !lotExempt;', 'return false;'],
    ['cap too short', 'kCapUs = 30000000L', 'kCapUs = 10000000L'],
    ['cap boundary', 'return nowUs - t0Us > kCapUs;', 'return nowUs - t0Us >= kCapUs;'],
    ['cap never', 'return nowUs - t0Us > kCapUs;', 'return false;'],
    ['line cap ignored', 'sb.Length + t.Length + 1 > kLineMax', 'sb.Length + t.Length + 1 > kLineMax * 4'],
    ['continuation not named', 'name + "+=["', 'name + "=["'],
    ['ids cut', 'sb = new StringBuilder(cont + " " + name + "+=["); n = 0; t = id.ToString("X16"); }', 'sb = new StringBuilder(cont + " " + name + "+=["); n = 0; t = ""; }'],
    ['ok line gets FAIL', '"recloud: frozen-check " + l + counts + " ok"', '"recloud: FAIL frozen-check " + l + counts + " ok"'],
    ['done line says cancel', '"recloud: frozen " + (cancel ? "cancel" : "done")', '"recloud: frozen cancel"'],
    ['why dropped', '(why != null ? " why=" + why : "")', '""'],
    ['path line says clean', 'frozen path=dirty', 'frozen path=clean'],
    ['first step skipped on a tight budget', 'return stepsRun == 0 || elapsedUs < budgetUs;', 'return elapsedUs < budgetUs;'],
    ['budget ignored', 'return stepsRun == 0 || elapsedUs < budgetUs;', 'return true;'],
    ['budget boundary', 'return stepsRun == 0 || elapsedUs < budgetUs;', 'return stepsRun == 0 || elapsedUs <= budgetUs;'],
    ['one step a call', 'return stepsRun == 0 || elapsedUs < budgetUs;', 'return stepsRun == 0;'],
    ['budget 20 ms', 'kFBudgetUs = 10000L', 'kFBudgetUs = 20000L'],
    ['cancel never read', 'cancelWhy = cancel == null ? null : cancel();', 'cancelWhy = null;'],
    ['cancel read after the step', 'cancelWhy = cancel == null ? null : cancel();\n                if (cancelWhy != null) return kRunCancel;\n                steps++;\n                if (!it.MoveNext()) return kRunDone;', 'steps++;\n                if (!it.MoveNext()) return kRunDone;\n                cancelWhy = cancel == null ? null : cancel();\n                if (cancelWhy != null) return kRunCancel;'],
    ['steps not counted', 'steps++;\n                if (!it.MoveNext())', 'if (!it.MoveNext())'],
    ['done reported as more', 'if (!it.MoveNext()) return kRunDone;', 'if (!it.MoveNext()) return kRunMore;'],
    ['count change passes', 'if (census.Count != now.Count) return false;', ''],
    ['id change passes', 'if (census[i] != now[i]) return false;', ''],
    ['global release adds dt to the drop', 'return (toDrop ? 0 : (dtTicks > 0 ? dtTicks : 0)) - holdTicks;', 'return (dtTicks > 0 ? dtTicks : 0) - holdTicks;'],
    ['global cancel loses dt', 'return (toDrop ? 0 : (dtTicks > 0 ? dtTicks : 0)) - holdTicks;', 'return -holdTicks;'],
    ['global negative dt', 'return (toDrop ? 0 : (dtTicks > 0 ? dtTicks : 0)) - holdTicks;', 'return (toDrop ? 0 : dtTicks) - holdTicks;'],
    ['global hold 1 hour', 'kGlobalHoldTicks = 86400000L', 'kGlobalHoldTicks = 3600000L'],
    ['npc reader ignores the freeze', 'return clouded || frozen;', 'return clouded;'],
    ['npc reader only frozen', 'return clouded || frozen;', 'return frozen;'],
  ];
  let caught = 0, total = 0;
  for (const [n, a, b] of cm) {
    total++;
    if (!core.includes(a)) { fail('mutant anchor missing: ' + n); continue; }
    const r = runCore(core.replace(a, b), 'm' + total, true);
    if (r.ok) fail('core mutant survived: ' + n); else { caught++; console.log('mutant caught: ' + n); }
  }
  const wm: [string, string, string, string][] = [
    ['CloudedFrozenPageOut.cs', 'Hook A reads the household exemption never', 'FarLotExempt(LotManager.GetLot(id))', 'false'],
    ['FarHold.cs', 'Hook A after the farhold gate', 'if (sFpoId != 0 && FpoSkip(this)) return;   // docs/399: the frozen re-cloud lot, before the farhold switch gate\n                if (FarHoldCore.Lots != 0 && (sFhOn || sFhShadow) && FhSkip(this)) return;', 'if (FarHoldCore.Lots != 0 && (sFhOn || sFhShadow) && FhSkip(this)) return;\n                if (sFpoId != 0 && FpoSkip(this)) return;'],
    ['CloudedVenues.cs', 'RunHook never refuses', 'if (FpoGate(vl, ii.InstanceActor as Sim, true)) return false; ', ''],
    ['CloudedVenues.cs', 'InsertHook never refuses', 'if (FpoGate(vl, entry.InstanceActor as Sim, false)) return false; ', ''],
    ['CloudedVenues.cs', 'InsertHook refuses after the flush', 'if (FpoGate(vl, entry.InstanceActor as Sim, false)) return false; RcSliceFlushLot(vl, "queue");', 'RcSliceFlushLot(vl, "queue"); if (FpoGate(vl, entry.InstanceActor as Sim, false)) return false;'],
    ['CloudedFrozenPageOut.cs', 'gate refuses household', 'IsPlayerSim(actor)) != FrozenPageOutCore.kActRefuse) return false;', '!IsPlayerSim(actor)) != FrozenPageOutCore.kActRefuse) return false;'],
    ['CloudedFrozenPageOut.cs', 'freeze starts after the body', 'bool frozen = FpoBegin(id);\n            if (frozen && sliced)', 'bool frozen = false;\n            if (frozen && sliced)'],
    ['CloudedFrozenPageOut.cs', 'an exempt lot is frozen', 'if (lot == null || FarLotExempt(lot)) return false;', 'if (lot == null) return false;'],
    ['CloudedFrozenPageOut.cs', 'freeze without Hook A', 'if (!sFhIn) {', 'if (false) {'],
    ['CloudedFrozenPageOut.cs', 'switch alone freezes', 'Instantiator.kCloudedFrozenPageOut && RecloudOn()', 'Instantiator.kCloudedFrozenPageOut'],
    ['CloudedFrozenPageOut.cs', 'release without shift', 'lot.AlarmManager.UpdateAlarmTime((AlarmHandle)h, minutes, TimeUnit.Minutes)', 'minutes++'],
    ['CloudedFrozenPageOut.cs', 'release unguarded', 'if (!FpoFrozen(id)) return;\n            long dt', 'long dt'],
    ['CloudedRecloud.cs', 'end check dropped', 'fpoBad = FpoEnd(s, left);', 'fpoBad = false;'],
    ['CloudedRecloud.cs', 'end check fail ignored', 'left != 0 || fpoBad)', 'left != 0)'],
    ['CloudedRecloud.cs', 'OutT = now', 'FrozenPageOutCore.OutClock(FpoFrozen(id), sFpoTicks,', 'FrozenPageOutCore.OutClock(false, sFpoTicks,'],
    ['CloudedRecloud.cs', 'cap gate removed', 'if (fw != null) { RcSliceFlush(s.Id, fw); return; }', ''],
    ['CloudedRecloud.cs', 'slice throw keeps the freeze', 'sRcDamaged = true; FpoRelease(s.Id); r = "recloud: FAIL slice threw ', 'sRcDamaged = true; r = "recloud: FAIL slice threw '],
    ['CloudedRecloud.cs', 'world reset keeps the freeze', 'FpoReset(); sRcLots.Clear();', 'sRcLots.Clear();'],
    ['Instantiator.cs', 'switch default on', 'kCloudedFrozenPageOut = false;', 'kCloudedFrozenPageOut = true;'],
    ['CloudedRecloud.cs', 'census guard dropped', 'if (!FrozenPageOutCore.SameIds(vector, now))', 'if (false)'],
    ['CloudedRecloud.cs', 'RcStep never drives F', 'r = inF ? FpoFDrive() : RcRun(op);', 'r = RcRun(op);'],
    ['CloudedRecloud.cs', 'job dropped while F pends', 'if (sRcSlice == null && sFpoIt == null) sRcJob = null;', 'if (sRcSlice == null) sRcJob = null;'],
    ['CloudedRecloud.cs', 'flush lot does not cancel F', 'FpoFCancel(l.LotId, why); if (sRcSlice', 'if (sRcSlice'],
    ['CloudedRecloud.cs', 'flush any does not cancel F', 'if (sFpoIt != null) FpoFCancel(sFpoItId, why); if (sRcSlice', 'if (sRcSlice'],
    ['CloudedRecloud.cs', 'Global release after AcCapture', 'FpoGlobalRelease(id, true);\n            }', '}'],
    ['CloudedRecloud.cs', 'Global hold dropped', 'if (stepped) { FpoGlobalHold(vector); yield return true; }', 'if (stepped) { yield return true; }'],
    ['CloudedRecloud.cs', 'RcOutBody steps', 'RcOutIter(id, sliced, ans, false)', 'RcOutIter(id, sliced, ans, true)'],
    ['CloudedFrozenPageOut.cs', 'F cancel ignores the household exemption', 'if (FarLotExempt(lot)) return "household";', ''],
    ['CloudedFrozenPageOut.cs', 'F cancel ignores a save', 'if (sRcSaving || SaveInProgress()) return "save";', ''],
    ['CloudedFrozenPageOut.cs', 'F cancel ignores the cap', 'return "off";\n            if (FrozenPageOutCore.TimedOut(sFpoUs, CbNowUs())) return "frozen-timeout";', 'return "off";'],
    ['CloudedFrozenPageOut.cs', 'F budget 1 s', 'FrozenPageOutCore.kFBudgetUs, ', '1000000L, '],
    ['CloudedFrozenPageOut.cs', 'sliced op not stepped', 'if (frozen && sliced)', 'if (false)'],
    ['CloudedFrozenPageOut.cs', 'reactions skipped for a household lot', 'sFpoId != lot.LotId || FarLotExempt(lot)) return false;', 'sFpoId != lot.LotId) return false;'],
    ['CloudedFrozenPageOut.cs', 'reactions skip every lot', 'sFpoId != lot.LotId || FarLotExempt(lot)) return false;', 'FarLotExempt(lot)) return false;'],
    ['CloudedFrozenPageOut.cs', 'Global hold takes Sims', 'owner == null || owner is Sim || ', 'owner == null || '],
    ['CloudedFrozenPageOut.cs', 'Global hold takes cleared timers', ' || ((byte)sCxData.GetValue(t) & 0x20) != 0', ''],
    ['CloudedFrozenPageOut.cs', 'Global end skipped', 'FpoGlobalEnd(dt, dropped);', ''],
    ['CloudedFrozenPageOut.cs', 'late cancel ignored', 'string late = sFpoCancelWhy; sFpoCancelWhy = null;', 'string late = null; sFpoCancelWhy = null;'],
    ['CloudedFrozenPageOut.cs', 'npc reader plain HpClouded', 'return FrozenPageOutCore.NpcClouded(cl, fr);', 'return cl;'],
    ['FarObj.cs', 'reactions never skipped', '{ if (FpoReactSkip((Lot)(object)this)) return;', '{'],
    ['CloudedSpawnGate.cs', 'spawn gate ignores the freeze', 'HpCloudedNpc(lot)', 'HpClouded(lot)'],
  ];
  for (const [file, n, a, b] of wm) {
    total++;
    if (!srcs[file].includes(a)) { fail('wiring mutant anchor missing: ' + n); continue; }
    const m = { ...srcs, [file]: srcs[file].replace(a, b) };
    if (pins(m, xml).length === 0) fail('wiring mutant survived: ' + n); else { caught++; console.log('mutant caught: ' + n); }
  }
  const xm = pins(srcs, xml.replace('<kCloudedFrozenPageOut value="False" />', '<kCloudedFrozenPageOut value="True" />')); total++;
  if (xm.length === 0) fail('mutant survived: XML default on'); else { caught++; console.log('mutant caught: XML default on'); }
  console.log(`mutants: ${caught}/${total} caught`);
}
if (bad) process.exit(1);
console.log('frozenpageout wiring ok');

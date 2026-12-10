// far-clouding 1208y: fix farstate regexes in repros.json, add save-matrix repros, write the 5 queues pinned to clouded-cost-1208y.
const fs = require('fs'), path = require('path');
const W = process.argv[2]; const H = path.join(W, 'tools/harness'), QD = path.join(H, 'queues');
const SET = 'clouded-cost-1208y', VER = '^ts3native 0[.]36[.]341-cc1208y ';
const rd = f => JSON.parse(fs.readFileSync(f, 'utf8'));
const wr = (f, o) => fs.writeFileSync(f, JSON.stringify(o, null, 2) + '\n');
// farstate line gained gate= save-keep= kept= after on= (FarTake.cs UhState): old "on=True offered=" regexes no longer match
const T = s => s.replace(/far state on=True offered=\[/g, 'far state on=True gate=open save-keep=(?:True|False) kept=[0-9]+ offered=[')
  .replace(/far state on=True offered=(\d)/g, 'far state on=True gate=open save-keep=True kept=0 offered=$1');
const fixText = o => JSON.parse(T(JSON.stringify(o)));

// ---- repros.json
const RF = path.join(H, 'repros.json');
let R = fixText(rd(RF));
const get = id => { const x = R.find(y => y.id === id); if (!x) throw new Error('no repro ' + id); return x; };
const base = get('clouded-desimfar-bp');
const rc = (p, a, extra = {}) => ({ cmd: 'reflect_call', args: { path: 'Ts3Fixes.Fixes.' + p, args: a }, ...extra });
const FARPATCH = { cmd: 'patches', args: { farsim: true, farsimshadow: false, farsimt3: true, farhold: true, farsimt4: true, farsimoneinst: true, farsimnraas: true }, waitS: 2, note: 'far-first gate inputs on again after the load (docs/410 S1)' };
const KEPT = '^clouded-desim: far state on=True gate=open save-keep=True kept=[1-9][0-9]* ';
const LIVE = { cmd: 'game_state', all: [{ path: 'in_world', equals: true }, { path: 'sub_state', equals: 'LiveModeState' }], everyS: 5, maxS: 900 };
const load = (f, note) => ({ cmd: 'load_save', args: { file: f + '.sims3' }, waitS: 10, until: LIVE, note });
const menu = note => ({ cmd: 'main_menu', waitS: 5, until: { cmd: 'game_state', all: [{ path: 'in_world', equals: false }], everyS: 3, maxS: 600 }, note });
const hh = rc('CloudedBornCheck', ['saveload-hh'], { mustMatch: 'cloudedsaveload: household deferred 0 of [1-9][0-9]* ', note: 'household untouched: no deferred lot is a household lot' });
const afterLoad = name => [
  { cmd: 'set_speed', args: { speed: 'pause' }, waitS: 2 },
  rc('CloudedBornCheck', ['status'], { note: 'deferred lots right after the load' }),
  hh, FARPATCH,
  { cmd: 'set_speed', args: { speed: 'normal' }, waitS: 120, note: 'live play: homes page in on demand (docs/410 Q1: residents held far at the save come back)' },
  { cmd: 'set_speed', args: { speed: 'pause' }, waitS: 2 },
  { cmd: 'save_game', args: { name: name + '2' }, waitS: 120, note: 'second save: every deferred lot (the far-held residents\' clouded home too) pages in first' },
  rc('CloudedBornCheck', ['status'], { mustMatch: 'cloudedborn: status left \\d+ .* deferred 0 ', note: 'nothing deferred after the second save' }),
  rc('CloudedBornCheck', ['farstate'], { soft: true, note: 'far counters after the round trip (informational)' }),
];
const mk = (id, note, steps, save = base.save) => ({ id, bug: base.bug, fix: 'docs/410 S1/S2 (unloaddesimfarsave), docs/51 §803', save, note, expect: base.expect, regexCases: base.regexCases, steps });
const NEW = [
  mk('clouded-desimfar-save-bp', 'docs/410 S2 + Q1: far take on a re-clouded Bridgeport NPC home, paused save keeps the take held (counter 6248, no page-in), load reinstates, the home pages in with its residents', [
    ...base.steps,
    { cmd: 'set_speed', args: { speed: 'pause' }, waitS: 2 },
    { cmd: 'save_game', args: { name: 'CloudedFar-bp' }, waitS: 60, note: 'paused save: Ft4Flush(save) skips the clouding takes (kept held)' },
    rc('CloudedBornCheck', ['farstate'], { waitS: 1, mustMatch: KEPT, note: 'kept total > 0 after the save' }),
    menu('quit to the main menu'),
    load('CloudedFar-bp', 'load: desim reinstate of the held residents (why=load)'),
    ...afterLoad('CloudedFar-bp')]),
  mk('clouded-desimfar-quitsave-bp', 'save matrix quit-save: far take held, unpaused save then straight to the main menu, load, residents reinstated', [
    ...base.steps,
    { cmd: 'save_game', args: { name: 'CloudedFarQ-bp' }, waitS: 60, note: 'unpaused save (player Save and Quit order: save, then quit)' },
    menu('quit right after the save'),
    load('CloudedFarQ-bp', 'load after quit-save'),
    ...afterLoad('CloudedFarQ-bp')]),
  mk('clouded-desimfar-travel-bp', 'docs/410 S2 travel: far take held, vacation to France and back; FpUnparkAll(true) keeps the takes held (travel line), residents back after the return', [
    ...base.steps,
    { cmd: 'autopilot', args: { enabled: true, speed: 'none', dialogs: true }, waitS: 2 },
    { cmd: 'set_speed', args: { speed: 'normal' }, waitS: 2 },
    { cmd: 'set_motive', args: { sim: 'household' }, waitS: 2, note: 'needs at max (a tired Sim drops the queued trip)' },
    { cmd: 'travel_vacation', args: { world: 'france', days: 2 }, waitS: 5, until: { cmd: 'travel_state', all: [{ path: 'on_vacation', equals: true }, { path: 'in_travel', equals: false }, { path: 'household' }], everyS: 10, maxS: 600 }, note: 'travel save on the way out' },
    { cmd: 'set_speed', args: { speed: 'normal' }, waitS: 2 },
    { cmd: 'travel_home', waitS: 5, until: { cmd: 'travel_state', all: [{ path: 'on_vacation', equals: false }, { path: 'in_travel', equals: false }, { path: 'household' }], everyS: 10, maxS: 300 }, note: 'back to Bridgeport' },
    { cmd: 'game_state', until: { cmd: 'game_state', all: [{ path: 'sub_state', equals: 'LiveModeState' }], everyS: 5, maxS: 120 } },
    { cmd: 'set_speed', args: { speed: 'pause' }, waitS: 2 },
    rc('CloudedBornCheck', ['farstate'], { waitS: 1, mustMatch: KEPT, note: 'kept total > 0 after the travel flush' }),
    hh,
    { cmd: 'set_speed', args: { speed: 'normal' }, waitS: 60, note: 'the clock runs at home' }]),
  mk('clouded-desimfar-oldsave-bp', 'save matrix old-save load: Baseline-BP (made before 1208y) with the far-first arm on, play, save, load: no errors, residents reinstated, household untouched', [
    { cmd: 'autopilot', args: { enabled: true, speed: 'none', dialogs: true }, waitS: 2 },
    rc('CloudedBornCheck', ['status'], { note: 'old save: born/deferred state at load' }),
    hh, FARPATCH,
    rc('FarSimShadow', ['start'], { waitS: 40, mustMatch: 'farsim: shadow started, model v', note: 'live far driver (sFs) up' }),
    { cmd: 'set_speed', args: { speed: 'normal' }, waitS: 180, note: 'far takes happen on their own on an old save (none forced)' },
    { cmd: 'set_speed', args: { speed: 'pause' }, waitS: 2 },
    rc('CloudedBornCheck', ['farstate'], { waitS: 1, mustMatch: '^clouded-desim: far state on=True gate=open save-keep=True ', note: 'gate open on the old save' }),
    { cmd: 'save_game', args: { name: 'CloudedFarOld-bp' }, waitS: 60 },
    menu('quit to the main menu'),
    load('CloudedFarOld-bp', 'load the resaved old save'),
    ...afterLoad('CloudedFarOld-bp')], 'Baseline-BP'),
];
const ids = new Set(NEW.map(x => x.id)); R = R.filter(x => !ids.has(x.id)).concat(NEW);
fs.writeFileSync(RF, JSON.stringify(R, null, 2) + '\n');

// ---- queues
const RX = {
  open: 'clouded-desim: far gate open$', closed: 'clouded-desim: far gate closed \\(first missing [^)]+\\)$',
  keepOn: '^ts3fixes: settings on: (.*, )?kUnloadDesimFarSave(, |$)',
  keptSave: 'farsimt4: [1-9][0-9]* clouding take\\(s\\) kept held through the save flush',
  keptTravel: 'farsimt4: [1-9][0-9]* clouding take\\(s\\) kept held through the travel flush',
  reinst: 'desim: reinstate sim=.+ lot=0x[0-9A-F]{16} why=load', reinstOk: 'desim: reinstate count made=[1-9][0-9]* failed=0',
  reinstBad: 'desim: reinstate count made=[0-9]+ failed=[1-9]', reinstThrew: 'desim: reinstate (retry )?threw',
  hhTouched: 'clouded-desim: household-touched', mustZero: 'farsimt4: .*must be 0',
};
const CASES = {
  [VER]: { match: ['ts3native 0.36.341-cc1208y 2026-12-11 10:00:00'], noMatch: ['ts3native 0.36.340-cc1208x3 2026-12-10 22:45:42'] },
  [RX.open]: { match: ['ts3fixes: clouded-desim: far gate open'], noMatch: ['ts3fixes: clouded-desim: far gate closed (first missing farhold)'] },
  [RX.closed]: { match: ['ts3fixes: clouded-desim: far gate closed (first missing farhold)', 'clouded-desim: far gate closed (first missing [Far] Surface)'], noMatch: ['ts3fixes: clouded-desim: far gate open'] },
  [RX.keepOn]: { match: ['ts3fixes: settings on: kUnloadDesimFar, kUnloadDesimFarSave, kZ', 'ts3fixes: settings on: kUnloadDesimFarSave'], noMatch: ['ts3fixes: settings on: kUnloadDesimFar, kZ', 'ts3fixes: settings on: kUnloadDesimFarSaveX'] },
  [RX.keptSave]: { match: ['ts3fixes: farsimt4: 2 clouding take(s) kept held through the save flush (unloaddesimfarsave)'], noMatch: ['ts3fixes: farsimt4: 0 clouding take(s) kept held through the save flush', 'ts3fixes: farsimt4: 2 clouding take(s) kept held through the travel flush'] },
  [RX.keptTravel]: { match: ['ts3fixes: farsimt4: 1 clouding take(s) kept held through the travel flush (unloaddesimfarsave)'], noMatch: ['ts3fixes: farsimt4: 1 clouding take(s) kept held through the save flush'] },
  [RX.reinst]: { match: ['ts3fixes: desim: reinstate sim=Ann Lee lot=0x00000000ABCDEF12 why=load'], noMatch: ['ts3fixes: desim: reinstate count made=1 failed=0'] },
  [RX.reinstOk]: { match: ['ts3fixes: desim: reinstate count made=2 failed=0 travel-return=0'], noMatch: ['ts3fixes: desim: reinstate count made=0 failed=0', 'ts3fixes: desim: reinstate count made=2 failed=1'] },
  [RX.reinstBad]: { match: ['ts3fixes: desim: reinstate count made=2 failed=1 travel-return=0'], noMatch: ['ts3fixes: desim: reinstate count made=2 failed=0'] },
  [RX.reinstThrew]: { match: ['ts3fixes: desim: reinstate threw NullReferenceException: x', 'desim: reinstate retry threw X'], noMatch: ['ts3fixes: desim: reinstate count made=1 failed=0'] },
  [KEPT]: { match: ['clouded-desim: far state on=True gate=open save-keep=True kept=2 offered=1'], noMatch: ['clouded-desim: far state on=True gate=open save-keep=True kept=0 offered=1', 'clouded-desim: far state on=False gate=farhold save-keep=True kept=2 offered=0'] },
  '^clouded-desim: far state on=True gate=open save-keep=True ': { match: ['clouded-desim: far state on=True gate=open save-keep=True kept=0 offered=0'], noMatch: ['clouded-desim: far state on=True gate=open save-keep=False kept=0'] },
  'cloudedborn: status left \\d+ .* deferred 0 ': { match: ['cloudedborn: status left 3 marks 1 ok 1 deferred 0 holds 0'], noMatch: ['cloudedborn: status left 3 marks 1 deferred 2 holds 0'] },
};
const isVer = k => /^\^ts3native 0\[\.\]36\[\.\]\d+-[a-z0-9]+ $/.test(k);
const ren = o => { if (!o) return o; const n = {}; for (const [k, v] of Object.entries(o)) n[isVer(k) ? VER : k] = v; return n; };
function pin(j) {
  j.asi = `game-copy/ts3native.asi.${SET}`; j.iniBase = `game-copy/ts3native.ini.${SET}`;
  j.fixesPackage = `game-copy/ts3fixes.package.${SET}`; j.agentPackage = `game-copy/ts3agent.package.${SET}`;
  for (const k of ['fixesBuild', 'pinReason', 'rerunOf', 'retryOf']) delete j[k];
  j.logRequire = ren(j.logRequire); j.logForbid = ren(j.logForbid);
  j.logForbid[RX.hhTouched] = 0; j.logForbid[RX.mustZero] = 0; j.logForbid[RX.reinstBad] = 0; j.logForbid[RX.reinstThrew] = 0;
  j.scriptErrorsMax = 0;
  return j;
}
function queue(name, note, jobs, extra = {}) {
  const regexCases = {};
  const all = new Set();
  for (const j of jobs) for (const k of [...Object.keys(j.logRequire || {}), ...Object.keys(j.logForbid || {})]) all.add(k);
  const old = {}; for (const s of extra.from || []) Object.assign(old, s.regexCases || {});
  for (const [k, v] of Object.entries(old)) if (!isVer(k)) regexCases[k] = v;
  for (const k of all) if (CASES[k]) regexCases[k] = CASES[k];
  for (const k of Object.keys(CASES)) if (R.some(r => (r.steps || []).some(s => s.mustMatch === k))) regexCases[k] = CASES[k];
  const q = { note, rewind: 'auto', stopQueueOnFail: false, agentPackage: `game-copy/ts3agent.package.${SET}`, ...(extra.q || {}), regexCases, jobs };
  wr(path.join(QD, name + '.json'), fixText(q));
  console.log(name, jobs.length, 'jobs');
}
const src = f => fixText(rd(path.join(QD, f + '.json')));
const tp = src('clouded-tpgate-rerun2-1208-cost1208'), df = src('clouded-desimfar-1207-cost1208'), rh = src('far-rh-l1-1210-1208x3'),
  cs = src('clouded-careers-settle-rerun2-1211-1208x'), sl = src('clouded-saveload-source-1209-1208x');
const clone = o => JSON.parse(JSON.stringify(o));
const FAR_INI = { 'Far.Surface': 1 };
const req = (j, ks) => { for (const k of ks) j.logRequire[k] = 1; return j; };
const tag = (j, id, note) => { j.id = id; j.note = note + ' [' + SET + ']'; return j; };

// 1. far gate open/closed (counter 6247)
const gRefuse = req(pin(tag(clone(tp.jobs[0]), 'bp-fargate-closed', 'docs/410 S1 gate truth, far off (RC defaults): teleport gate refuses, gate line says closed and names the first missing input')), [RX.closed, RX.keepOn]);
const gFar = req(pin(tag(clone(tp.jobs[1]), 'bp-fargate-open-tpgate', 'docs/410 S1 gate truth, far-first arm on (farsimoneinst + farsimnraas set by the repro): gate open, trip-start far take')), [RX.open, RX.keepOn]);
const gDf = req(pin(tag(clone(df.jobs[0]), 'bp-fargate-open-desimfar', 'docs/410 S1 gate truth on the re-cloud far hand-off: gate open, far takes')), [RX.open, RX.keepOn]);
for (const j of [gFar, gDf]) j.ini = { ...j.ini, ...FAR_INI };
queue('clouded-far-gate-1208y', 'far-clouding 1208y S1 (docs/410 §6 S1, counter 6247): far-first gate truth. CORRECTNESS, NOT STARTED. Job 1 = RC defaults (gate closed, first missing input named), jobs 2-3 = far-first arm on (gate open). Steam, Apex latest + bridge.', [gRefuse, gFar, gDf], { from: [tp, df] });

// 2. desim reinstate at save and travel (counter 6248)
const dS = req(pin(tag(clone(df.jobs[0]), 'bp-desimsave-save', 'docs/410 S2: far take, paused save keeps the take held (no page-in in the save), load reinstates')), [RX.open, RX.keepOn, RX.keptSave, RX.reinst, RX.reinstOk]);
dS.run = { repro: 'clouded-desimfar-save-bp' }; dS.timeoutMin = 75;
const dT = req(pin(tag(clone(df.jobs[0]), 'bp-desimsave-travel', 'docs/410 S2 travel: far take, vacation and back, takes kept held through the travel flush')), [RX.open, RX.keepOn, RX.keptTravel]);
dT.run = { repro: 'clouded-desimfar-travel-bp' }; dT.timeoutMin = 75;
for (const j of [dS, dT]) j.ini = { ...j.ini, ...FAR_INI };
queue('clouded-desim-save-1208y', 'far-clouding 1208y S2 (docs/410 §4.2, §6 S2, counter 6248): clouding takes kept held through the save and travel flushes, desim reinstate at load. CORRECTNESS, NOT STARTED. Bridgeport, Steam, Apex latest + bridge.', [dS, dT], { from: [df], q: { independentJobs: true } });

// 3. far-rh-l1 still taking with sFt4Desc
const rhJobs = rh.jobs.map(j => { const n = req(pin(clone(j)), [RX.open, RX.keepOn]); n.note += ' [' + SET + ': S1 gate open required, takes still held for sFt4Desc]'; n.ini = { ...n.ini, ...FAR_INI }; return n; });
queue('far-rh-l1-1210-1208y', rh.note.replace(/^/, '[' + SET + ' repin: far-first gate must be open (farsimoneinst + farsimnraas in the repro patch), far-rh-l1 still takes with sFt4Desc] '), rhJobs, { from: [rh] });

// 4. careers-settle door jigs (keep tier) + whole/saveload
const csJobs = cs.jobs.map(j => { const n = pin(clone(j)); n.note += ' [' + SET + ']'; return n; });
queue('clouded-careers-settle-1208y', '[' + SET + ' repin of clouded-careers-settle-rerun2-1211-1208x: careers-settle 1208x (rhjoin location, door jigs load with the rabbit hole) on the folded set] ' + cs.note, csJobs, { from: [cs] });

// 5. save-change matrix
const sm = (id, repro, note, ks, save) => { const n = req(pin(tag(clone(df.jobs[0]), id, note)), ks); n.run = { repro }; n.timeoutMin = 75; n.ini = { ...n.ini, ...FAR_INI }; if (save) n.save = save; return n; };
const smJobs = [
  sm('bp-sm-roundtrip-q1', 'clouded-desimfar-save-bp', 'save matrix: save/load round trip after a far take + docs/410 Q1 (clouded home residents back when the home pages in after the load)', [RX.open, RX.keptSave, RX.reinst, RX.reinstOk]),
  sm('bp-sm-quitsave', 'clouded-desimfar-quitsave-bp', 'save matrix: quit-save (unpaused save, straight to the menu), load', [RX.open, RX.reinst, RX.reinstOk]),
  sm('bp-sm-travel', 'clouded-desimfar-travel-bp', 'save matrix: travel save out and back with takes held', [RX.open, RX.keptTravel]),
  sm('bp-sm-oldsave', 'clouded-desimfar-oldsave-bp', 'save matrix: old save (Baseline-BP, pre-1208y) with the far-first arm on: play, save, load', [RX.open, RX.keepOn], 'Baseline-BP'),
  ...sl.jobs.filter(j => /^(bp|sv)-saveload$/.test(j.id)).map(j => { const n = pin(clone(j)); n.id = 'sm-' + j.id; n.note = 'save matrix: clouded save/load round trip, far off (RC defaults), household untouched (saveload-hh) [' + SET + '] ' + n.note; return n; }),
];
queue('clouded-savematrix-1208y', 'far-clouding 1208y save-change matrix (save path change: unloaddesimfarsave, docs/410 §4.2; memory save-change-test-matrix): round trip + Q1, quit-save, travel save, old-save load, clouded save/load far off on BP and SV; household untouched in every job (saveload-hh steps, logForbid household-touched / must be 0). CORRECTNESS, NOT STARTED. Steam, Apex latest + bridge.', smJobs, { from: [df, sl], q: { independentJobs: true } });

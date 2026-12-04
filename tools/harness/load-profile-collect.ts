// [LoadProfile] collector (docs/371 §6): the `loadphase` lines of a job's ts3native.log -> one row per load in probe-out/load-profile/loads.jsonl.
//   node tools/harness/load-profile-collect.ts --self-check
// queue.ts calls collectLoads() after each job (never fails the job). A job whose log has no loadphase line (native build before
// lpf1204, [LoadProfile] off, EA 1.69 with unresolved sites) writes no row. Opt-in: job key loadProfile true (queue.ts). Pure parsing, no game.
import { appendFileSync, mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import assert from 'node:assert/strict';

export type Load = { n: number; phases: Record<string, number>; windowMs?: number; firstFrameMs?: number; lots?: number; lotMs?: number; startupMs?: number };

// timestamp prefix tolerant: the log line starts at "loadphase"
export const RE_PHASE = /loadphase load (\d+) \d+: (.+?) -> (.+?): wall (\d+) ms, main (?:\d+|-) ms, sim (?:\d+|-) ms\s*$/;
export const RE_WINDOW = /loadphase load (\d+) window: LoadWorld entry -> event 7 (\d+) ms/;
export const RE_FIRST = /loadphase load (\d+) first frame: event 7 -> first frame \d+ ms; total LoadWorld entry -> first frame (\d+) ms/;
export const RE_LOTS = /loadphase load (\d+) lots: (\d+) lots, (\d+) ms in Lot_Load/;
export const RE_STARTUP = /loadphase startup total: process created -> first LoadWorld entry (-?\d+) ms/;
// [LoadProfile] phases 2 (docs/371 "phases 2"): their numbers go into `phases` under the keys below, so the report groups them
export const RE_SITE2 = /loadphase load (\d+) site2 (.+?): load (\d+) calls, (\d+) ms, max [\d.]+ ms; post (\d+) calls, (\d+) ms, max [\d.]+ ms\s*$/;
export const RE_SPLIT = /loadphase load (\d+) loadlots split: LoadLots (\d+) ms = lot loop (\d+) ms \((\d+)\) \+ world lot (\d+) ms \((\d+)\) \+ other Lot_Load (\d+) ms \((\d+)\) \+ script outside lots (\d+) ms \+ rest (-?\d+) ms; script inside lots (\d+) ms/;
export const RE_MINT = /loadphase load (\d+) mint: load (\d+) transforms, (\d+) ms, max [\d.]+ ms; post (\d+) transforms, (\d+) ms, max [\d.]+ ms/;

export function parseLoadPhases(log: string): Load[] {
  const by = new Map<number, Load>();
  const get = (n: number) => by.get(n) ?? (by.set(n, { n, phases: {} }), by.get(n)!);
  let startup: number | undefined;
  for (const l of log.split(/\r?\n/)) {
    let m: RegExpExecArray | null;
    if ((m = RE_PHASE.exec(l))) { const p = get(+m[1]).phases, k = `${m[2]} -> ${m[3]}`; p[k] = (p[k] ?? 0) + +m[4]; }  // a repeated pair (many lots) adds up
    else if ((m = RE_WINDOW.exec(l))) get(+m[1]).windowMs = +m[2];
    else if ((m = RE_FIRST.exec(l))) get(+m[1]).firstFrameMs = +m[2];
    else if ((m = RE_LOTS.exec(l))) Object.assign(get(+m[1]), { lots: +m[2], lotMs: +m[3] });
    else if ((m = RE_STARTUP.exec(l)) && +m[1] >= 0) startup = +m[1];
    else if ((m = RE_SITE2.exec(l))) Object.assign(get(+m[1]).phases, { [`site2 ${m[2]} load`]: +m[4], [`site2 ${m[2]} post`]: +m[6], [`site2 ${m[2]} load calls`]: +m[3], [`site2 ${m[2]} post calls`]: +m[5] });
    else if ((m = RE_SPLIT.exec(l))) Object.assign(get(+m[1]).phases, { 'loadlots: LoadLots': +m[2], 'loadlots: lot loop': +m[3], 'loadlots: world lot': +m[5],
      'loadlots: other Lot_Load': +m[7], 'loadlots: script outside lots': +m[9], 'loadlots: rest': +m[10], 'loadlots: script inside lots': +m[11] });
    else if ((m = RE_MINT.exec(l))) Object.assign(get(+m[1]).phases, { 'mint: load ms': +m[3], 'mint: load transforms': +m[2], 'mint: post ms': +m[5], 'mint: post transforms': +m[4] });
  }
  const out = [...by.values()].sort((a, b) => a.n - b.n);
  if (out.length && startup !== undefined) out[0].startupMs = startup;
  return out;
}

const short = (s: unknown, n: number) => (typeof s === 'string' && s ? s.slice(0, n) : null);
// row = the queue row of the job (fields queue.ts already records); anything missing becomes null
export function loadRows(row: any, log: string): any[] {
  const build = [short(row.asiSha, 12), short(row.fixesSha ?? row.build?.fixesSha, 8), short(row.atlasSha, 12)].filter(Boolean).join('/') || null;
  const loads = parseLoadPhases(log);
  const tags = {
    queue: row.queue ?? null, job: row.job ?? null, build, apex: row.apexAsi ?? null,
    world: row.save ?? (row.run?.loadWorld ? 'new game' : null), modSet: row.modSet ?? row.ccSet ?? null,
    ccCount: row.ccMoved ?? null, machine: row.noise ?? null, time: row.time ?? null,
  };
  if (!loads.length) return [];  // no lines (switch off, build before lpf1204, EA sites unresolved): no row, no warning
  const warmStart = !!row.start && row.start !== 'fresh';  // session reuse / rewind: load 1 is not the first after launch
  return loads.map(l => ({
    ...tags, profile: 'loadphase', load: l.n,
    kind: row.loadKind ?? (l.n === 1 ? (row.save ? 'save' : 'new game') : 'reload'),
    temp: l.n === 1 && !warmStart ? 'cold' : 'warm',
    windowMs: l.windowMs ?? null, firstFrameMs: l.firstFrameMs ?? null, lots: l.lots ?? null, lotMs: l.lotMs ?? null, startupMs: l.startupMs ?? null, phases: l.phases,
  }));
}

export const LOADS = join(import.meta.dirname, '..', '..', 'probe-out', 'load-profile', 'loads.jsonl');
export function collectLoads(row: any, log: string, file = LOADS): number {
  const rows = loadRows(row, log);
  mkdirSync(dirname(file), { recursive: true });
  appendFileSync(file, rows.map(r => JSON.stringify(r) + '\n').join(''));
  return rows.length;
}

if (process.argv[1] && import.meta.filename === process.argv[1] && process.argv[2] === '--self-check') {
  const P = (n: number, a: string, b: string, ms: number) => `[12:00:01] loadphase load ${n} 1: ${a} -> ${b}: wall ${ms} ms, main 5 ms, sim - ms`;
  const log = ['loadphase startup total: process created -> first LoadWorld entry 61234 ms (includes the menu)',
    P(1, 'LoadWorld entry', 'World_LotStreaming (MainLoop)', 1200), P(1, 'World_LotStreaming (MainLoop)', 'LoadLots', 800), P(1, 'a', 'b', 5), P(1, 'a', 'b', 7),
    'loadphase load 1 lots: 12 lots, 3400 ms in Lot_Load, max 900.000 ms', 'x loadphase load 1 window: LoadWorld entry -> event 7 16000 ms',
    'loadphase load 1 first frame: event 7 -> first frame 40 ms; total LoadWorld entry -> first frame 16040 ms',
    P(2, 'LoadWorld entry', 'LoadLots', 900), 'loadphase load 2 window: LoadWorld entry -> event 7 9000 ms',
    'loadphase startup 3: A enter -> B leave: wall 812 ms, main 790 ms, sim - ms', 'loadphase load 1: 2 marks dropped past 64', 'noise'].join('\n');
  const L = parseLoadPhases(log);
  assert.equal(L.length, 2);
  assert.deepEqual(L[0].phases, { 'LoadWorld entry -> World_LotStreaming (MainLoop)': 1200, 'World_LotStreaming (MainLoop) -> LoadLots': 800, 'a -> b': 12 });
  assert.deepEqual([L[0].windowMs, L[0].firstFrameMs, L[0].lots, L[0].lotMs, L[0].startupMs], [16000, 16040, 12, 3400, 61234]);
  assert.equal(L[1].startupMs, undefined); assert.equal(L[1].windowMs, 9000);
  assert.equal(parseLoadPhases('loadphase startup total: process created -> first LoadWorld entry -1 ms').length, 0);
  const row = { queue: 'q', job: 'j', asiSha: 'a'.repeat(64), save: 'SV', noise: 'low', modSet: 'many', ccMoved: 40, apexAsi: 'abc (fork 123)' };
  const r = loadRows(row, log);
  assert.deepEqual(r.map(x => [x.kind, x.temp, x.world, x.build]), [['save', 'cold', 'SV', 'aaaaaaaaaaaa'], ['reload', 'warm', 'SV', 'aaaaaaaaaaaa']]);
  assert.equal(r[0].ccCount, 40); assert.equal(r[0].machine, 'low');
  assert.equal(loadRows({ ...row, start: 'rewind' }, log)[0].temp, 'warm');
  assert.equal(loadRows({ ...row, save: undefined, run: { loadWorld: true } }, log)[0].kind, 'new game');
  assert.deepEqual(loadRows(row, 'no phases here'), []);
  // regex cases: startup block lines and the totals are not load phases; a timestamp prefix is fine; a - cpu column is fine
  assert.ok(!RE_PHASE.test('loadphase startup 3: A enter -> B leave: wall 812 ms, main 790 ms, sim - ms'));
  assert.ok(!RE_PHASE.test('loadphase load 1 3: a -> b: wall x ms, main 1 ms, sim 2 ms'));
  assert.ok(RE_PHASE.test('[2026-12-04 12:00:01.5] loadphase load 12 7: a (x) -> b (y): wall 0 ms, main - ms, sim 2 ms'));
  assert.ok(!RE_WINDOW.test('loadphase load 1 window: event 7 5 ms') && !RE_STARTUP.test('loadphase startup total: x'));
  assert.ok(!RE_LOTS.test('loadphase load 1 lots: many lots') && RE_FIRST.test('loadphase load 2 first frame: event 7 -> first frame 5 ms; total LoadWorld entry -> first frame 90 ms'));
  // phases 2 lines (the shapes TestLoadProfile2 in native/ts3native/loadprofile-test.h asserts on the native side)
  const L2 = parseLoadPhases(['loadphase load 1 site2 ScriptHost BindLoadedObject (slot +0xF0): load 812 calls, 1630 ms, max 40.125 ms; post 3 calls, 2 ms, max 1.000 ms',
    '[t] loadphase load 1 loadlots split: LoadLots 17600 ms = lot loop 9100 ms (91) + world lot 1500 ms (1) + other Lot_Load 0 ms (0) + script outside lots 2100 ms + rest 4900 ms; script inside lots 3000 ms',
    'loadphase load 1 mint: load 5321 transforms, 2400 ms, max 31.500 ms; post 900 transforms, 310 ms, max 4.000 ms',
    'loadphase load 1 mint top 1: 31.500 ms Sims3.Gameplay.Foo.Bar', 'loadphase load 1 window: LoadWorld entry -> event 7 21000 ms'].join('\n'));
  assert.equal(L2.length, 1);
  assert.equal(L2[0].phases['site2 ScriptHost BindLoadedObject (slot +0xF0) load'], 1630);
  assert.equal(L2[0].phases['site2 ScriptHost BindLoadedObject (slot +0xF0) post calls'], 3);
  assert.deepEqual([L2[0].phases['loadlots: world lot'], L2[0].phases['loadlots: rest'], L2[0].phases['loadlots: script inside lots']], [1500, 4900, 3000]);
  assert.deepEqual([L2[0].phases['mint: load ms'], L2[0].phases['mint: load transforms'], L2[0].phases['mint: post ms']], [2400, 5321, 310]);
  // regex cases: a negative rest is kept (nested inclusive times); a v1 lots line or a mint outside line is not a phases 2 line
  assert.ok(RE_SPLIT.test('loadphase load 2 loadlots split: LoadLots 5 ms = lot loop 3 ms (1) + world lot 3 ms (1) + other Lot_Load 0 ms (0) + script outside lots 0 ms + rest -1 ms; script inside lots 0 ms'));
  assert.ok(!RE_SITE2.test('loadphase load 1 site Lot_Load (per lot): 3 calls, 5 ms, max 2.000 ms'));
  assert.ok(!RE_MINT.test('loadphase startup mint outside: 4000 transforms, 1800 ms, max 20.000 ms'));
  assert.ok(!RE_MINT.test('loadphase load 1 mint top 1: 31.500 ms X'));
  console.log('load-profile-collect self-check ok');
}

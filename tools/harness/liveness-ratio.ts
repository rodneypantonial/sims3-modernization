// 1. Visible world (docs/handoff/liveness-release-gate-1212.md): is what the household or the camera sees as busy as in vanilla? READ-ONLY.
//   node tools/harness/liveness-ratio.ts --main <job log>... --vanilla <job log>... [--json <file>] [--repro <id>]
//   (one log per run, live_tour census lines; the places every run must have come from the live_tour step of the repro, default world-liveness-visible-bp)
// Judged: venue, street, guests, near; the live total is shown only. Same places, hours and weekday kind in every run, else "not comparable".
// Unit = one whole run, built from its place visits (samples 20 s apart show the same Sims). Spread = the larger one of "between runs" and
// "between visits of the same place", so places that cancel out cannot hide it. Student's t, not the normal 2.49: a spread guessed from 2-5 runs
// is itself uncertain; the range of the ratio is Fieller's (exact for a ratio of two means). Exit 0 PASS, 1 FAIL, 2 usage, 3 not proven.
// 2. Town counters of the older queues (docs/1002 sec. 4): ON/OFF ratio of the `livecensus` counters over an ABBA queue. READ-ONLY.
//   node tools/harness/liveness-ratio.ts --on <log|dir>... --off <log|dir>...   (ts3native.log copies; a dir = its *ts3native*.log files)
//   node tools/harness/liveness-ratio.ts --dir <result dir>   (files whose name has an -on-/-off- job id, e.g. lv-on-a-ts3native.log)
//   node tools/harness/liveness-ratio.ts --self-check
// Per job the LAST `livecensus (hour|end):` line is taken; per arm the values are averaged; gated metric PASS = ON/OFF >= 0.9
// (OFF 0 passes). Exit 1 on FAIL or when an arm has no line. Gated: near street arrivalsPerDay visitsPerDay venue. Info: nearPeak streetPeak actors.
import assert from 'node:assert/strict';
import { existsSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, join } from 'node:path';

export const GATED = ['near', 'street', 'arrivalsPerDay', 'visitsPerDay', 'venue'];
export const INFO = ['nearPeak', 'streetPeak', 'actors'];
export const MIN_RATIO = 0.9;
// "ts3fixes: livecensus end: days 2.00 samples 3 near 4.00 ..." (the prefix is optional: a bare log line matches too)
export const LINE_RE = /livecensus (?:hour|end): (.*)$/;
const PAIR_RE = /(?:^| )([A-Za-z]+) (-?\d+(?:\.\d+)?)(?= |$)/g;
export const ARM_RE = /(?:^|[-_])(on|off)(?:[-_]|\d|$)/i; // job id in a result file name

export function lastLine(text: string): Record<string, number> | null {
  let last: string | null = null;
  for (const l of text.split(/\r?\n/)) { const m = LINE_RE.exec(l); if (m) last = m[1]; }
  if (last === null) return null;
  const o: Record<string, number> = {};
  for (const m of last.matchAll(PAIR_RE)) o[m[1]] = Number(m[2]);
  return o;
}
const mean = (a: number[]) => a.reduce((s, x) => s + x, 0) / a.length;

export function compare(on: Record<string, number>[], off: Record<string, number>[]) {
  const rows = [...GATED, ...INFO].map(k => {
    const a = on.filter(j => k in j).map(j => j[k]), b = off.filter(j => k in j).map(j => j[k]);
    const onV = a.length ? mean(a) : NaN, offV = b.length ? mean(b) : NaN;
    const ratio = offV === 0 ? Infinity : onV / offV;
    const gated = GATED.includes(k);
    const ok = !gated || (a.length > 0 && b.length > 0 && (offV === 0 || ratio >= MIN_RATIO));
    return { k, onV, offV, ratio, gated, ok };
  });
  return { rows, pass: rows.every(r => r.ok) };
}

function expand(p: string): string[] {
  if (!existsSync(p)) throw new Error('missing path ' + p);
  if (!statSync(p).isDirectory()) return [p];
  return readdirSync(p).filter(f => /ts3native.*\.log$/i.test(f)).map(f => join(p, f));
}
function load(paths: string[]) {
  const jobs: Record<string, number>[] = [];
  for (const f of paths.flatMap(expand)) { const j = lastLine(readFileSync(f, 'utf8')); if (j) jobs.push(j); else console.log(`  no livecensus line in ${f}`); }
  return jobs;
}
export function report(on: Record<string, number>[], off: Record<string, number>[]): { text: string; pass: boolean } {
  if (!on.length || !off.length) return { text: `FAIL: ON jobs ${on.length}, OFF jobs ${off.length} (each arm needs a livecensus line)`, pass: false };
  const c = compare(on, off);
  const f = (x: number) => Number.isNaN(x) ? 'n/a' : x.toFixed(2);
  const lines = c.rows.map(r => `${r.ok ? 'ok  ' : 'FAIL'} ${r.k.padEnd(15)} ON ${f(r.onV).padStart(8)} OFF ${f(r.offV).padStart(8)} ratio ${r.ratio === Infinity ? 'inf' : f(r.ratio)}${r.gated ? '' : ' (info)'}`);
  return { text: `jobs ON ${on.length} OFF ${off.length}, gate ratio >= ${MIN_RATIO}\n${lines.join('\n')}\n${c.pass ? 'PASS' : 'FAIL'}`, pass: c.pass };
}

// ---- visible world ----
export const SIGNS = { venue: 'venue', street: 'street', guests: 'home', near: '' } as const; // sign -> kind of place it is judged at ('' = all)
type Sign = keyof typeof SIGNS;
const SIGN_NAMES = Object.keys(SIGNS) as Sign[];
const COUNTS = [...SIGN_NAMES, 'total'] as const;
export type Sample = { place: string; kind: string; hour: number; day: string } & Record<(typeof COUNTS)[number], number>; // NaN = not measured at this kind of place
export const MAX_DROP = 0.2; // a PASS needs a run set that could show this drop
export const VANILLA_APART = 0.1;
export const MIN_HOUR_SAMPLES = 2;
const MIN_SD = 0.29; // Sims are whole numbers: two visits that agree exactly still hide this much spread (1/sqrt(12))
const MAX_PAIRS = 200;
// one-sided Student quantiles for 1..20 degrees of freedom; more degrees use the last one (slightly too careful)
const T95 = [6.314, 2.92, 2.353, 2.132, 2.015, 1.943, 1.895, 1.86, 1.833, 1.812, 1.796, 1.782, 1.771, 1.761, 1.753, 1.746, 1.74, 1.734, 1.729, 1.725];
const T80 = [1.376, 1.061, 0.978, 0.941, 0.92, 0.906, 0.896, 0.889, 0.883, 0.879, 0.876, 0.873, 0.87, 0.868, 0.866, 0.865, 0.863, 0.862, 0.861, 0.86];
const tq = (q: number[], df: number) => q[Math.min(df, q.length) - 1];

// THE ONLY PLACE that knows the census line (live-tour.ts; "Census line" in the handoff): name=value fields, new ones at the end
export const CENSUS_RE = /livesample: (.*)$/;
export function parseSample(line: string): Sample | null {
  const m = CENSUS_RE.exec(line); if (!m) return null;
  const f = Object.fromEntries([...m[1].matchAll(/(?:^| )([a-z]+)=(\S+)/g)].map(x => [x[1], x[2]]));
  if (f.ok !== '1' || !f.cam || !f.place || !f.day) return null; // ok=0: household or camera was not there; no cam: line cut off by a crash
  const s: Sample = { place: f.place, kind: f.kind, hour: Number(f.hour), day: f.day, venue: Number(f.venue), street: Number(f.street), guests: Number(f.guests), near: Number(f.near), total: Number(f.live) };
  const need = ['hour', 'total', ...SIGN_NAMES.filter(k => !SIGNS[k] || SIGNS[k] === s.kind)] as const;
  return need.every(k => Number.isFinite(s[k as 'hour'])) ? s : null;
}

type Visit = { key: string; kind: string } & Record<(typeof COUNTS)[number], number>;
export type Run = { name: string; visits: Map<string, Visit> };
export function readRun(name: string, text: string): Run {
  const by = new Map<string, Sample[]>();
  for (const l of text.split(/\r?\n/)) { const s = parseSample(l); if (s) by.set(s.place, [...(by.get(s.place) ?? []), s]); }
  const visits = new Map<string, Visit>();
  for (const [place, all] of by) {
    const hours = Map.groupBy(all, s => Math.floor(s.hour));
    for (const [h, a] of hours) if (a.length < MIN_HOUR_SAMPLES) hours.delete(h);
    if (!hours.size) continue;
    const kinds = new Set([...hours.values()].flat().map(s => /^(sat|sun)/i.test(s.day) ? 'weekend' : 'weekday'));
    const key = `${[...hours.keys()].sort((a, b) => a - b).join(',')} h ${[...kinds].sort().join('+')}`;
    const v = { key, kind: all[0].kind } as Visit;
    for (const c of COUNTS) v[c] = mean([...hours.values()].map(a => mean(a.map(s => s[c]))));
    visits.set(place, v);
  }
  return { name, visits };
}

const sumSq = (a: number[]) => { const m = mean(a); return a.reduce((s, x) => s + (x - m) ** 2, 0); };
// smallest number of pairs whose can-show is at most `drop`; null = more than MAX_PAIRS
export function pairsNeeded(c: number, drop: number): number | null {
  for (let n = 2; n <= MAX_PAIRS; n++) if ((tq(T95, 2 * n - 2) + tq(T80, 2 * n - 2)) * c * Math.sqrt(2 / n) <= drop) return n;
  return null;
}
export type Status = 'PASS' | 'FAIL' | 'CAN-ONLY-SHOW' | 'HOLLOW' | 'INCONCLUSIVE' | 'NOT-COMPARABLE';
export type Row = { sign: Sign; status: Status; places: string[]; main?: number; vanilla?: number; ratio?: number; vanillaApart?: number | null; range?: [number, number] | null; canShow?: number | null; morePairs?: number | null; why: string; next: string };

export type Tour = { name: string; kind: string }[];
export function judge(sign: Sign, tour: Tour, main: Run[], van: Run[]): Row {
  const runs = [...main, ...van];
  const places = [...new Set([...tour, ...runs.flatMap(r => [...r.visits].map(([name, v]) => ({ name, kind: v.kind })))].filter(p => !SIGNS[sign] || p.kind === SIGNS[sign]).map(p => p.name))].sort();
  const row = (status: Status, why: string, next: string, more: Partial<Row> = {}): Row => ({ sign, status, places, why, next, ...more });
  if (!main.length || !van.length) return row('HOLLOW', `no ${main.length ? 'vanilla' : 'main'} run`, 'run the missing arm');
  const gaps = places.length ? places.flatMap(p => { const no = runs.filter(r => !r.visits.has(p)); return no.length === runs.length ? [`every run: ${p}`] : no.map(r => `${r.name}: ${p}`); }) : [`the tour has no ${SIGNS[sign]} place`];
  if (gaps.length) return row('HOLLOW', `no samples: ${gaps.join('; ')}`, 'find out why the tour did not count there, then rerun those jobs');
  for (const p of places) {
    const keys = new Set(runs.map(r => r.visits.get(p)!.key));
    if (keys.size > 1) return row('NOT-COMPARABLE', `${p}: ${[...keys].join(' against ')}`, 'rerun the odd job at the same hours and weekday kind');
  }
  const of = (rs: Run[]) => rs.map(r => mean(places.map(p => r.visits.get(p)![sign])));
  const a = of(main), b = of(van), m = mean(a), v = mean(b), nm = a.length, nv = b.length, df = nm + nv - 2;
  if (v === 0) return row('HOLLOW', 'vanilla shows nobody', 'choose another place or hour', { main: m, vanilla: v });
  const ratio = m / v, vanillaApart = nv > 1 ? (Math.max(...b) - Math.min(...b)) / v : null, seen = { main: m, vanilla: v, ratio, vanillaApart };
  if (df === 0) return row('CAN-ONLY-SHOW', 'one run per arm gives no spread: it can show no drop yet', 'run at least 1 more pair', { ...seen, range: null, canShow: null, morePairs: 1 });
  const visitSq = places.reduce((s, p) => s + [main, van].reduce((q, rs) => q + sumSq(rs.map(r => r.visits.get(p)![sign])), 0), 0);
  const sd = Math.max(Math.sqrt((sumSq(a) + sumSq(b)) / df), Math.sqrt(visitSq / df) / places.length, MIN_SD / Math.sqrt(places.length));
  const canShow = (tq(T95, df) + tq(T80, df)) * sd * Math.sqrt(1 / nm + 1 / nv) / v;
  // Fieller, 5 % on each side; q <= 0: vanilla itself is not clearly above 0, so the ratio has no range
  const k = (tq(T95, df) * sd) ** 2, q = v * v - k / nv, root = Math.sqrt(Math.max(0, (m * v) ** 2 - q * (m * m - k / nm)));
  const range: [number, number] | null = q > 0 ? [Math.max(0, (m * v - root) / q), (m * v + root) / q] : null;
  const atLimit = ratio >= MIN_RATIO - 1e-9;
  const need = pairsNeeded(sd / v, canShow > MAX_DROP || atLimit ? MAX_DROP : MIN_RATIO - ratio);
  const morePairs = need === null ? null : Math.max(1, need - Math.min(nm, nv));
  const nums = { ...seen, range, canShow, morePairs };
  // from three vanilla runs on their spread is already in the range, so the range alone decides
  if (nv === 2 && vanillaApart! > VANILLA_APART) return row('INCONCLUSIVE', `the two vanilla runs are ${pct(vanillaApart!)} apart`, 'compare the vanilla logs, then run 1 more pair: from three vanilla runs on the range decides', nums);
  if (range && range[1] < MIN_RATIO) return row('FAIL', `clear drop: at most ${pct(range[1])} of vanilla`, 'find the cause, do not release', { ...nums, morePairs: 0 });
  if (atLimit && canShow <= MAX_DROP && nm > 1 && nv > 1) return row('PASS', `could show a drop of ${pct(canShow)}`, 'none', { ...nums, morePairs: 0 });
  return row('CAN-ONLY-SHOW', canShow >= 1 ? 'can show no drop yet' : `can only show a drop of ${pct(canShow)}`, morePairs === null ? `more than ${MAX_PAIRS} pairs: count longer per visit instead` : `run ${morePairs} more pair(s)`, nums);
}
const pct = (x: number) => `${Math.round(x * 100)}%`;

export function judgeAll(tour: Tour, main: Run[], van: Run[]) {
  const signs = SIGN_NAMES.map(s => judge(s, tour, main, van));
  const exit = signs.some(r => r.status === 'FAIL') ? 1 : signs.every(r => r.status === 'PASS') ? 0 : 3;
  const total = (rs: Run[]) => { const a = rs.flatMap(r => [...r.visits.values()].map(v => v.total)); return a.length ? mean(a) : null; };
  return { verdict: ['PASS', 'FAIL', '', 'NOT-PROVEN'][exit], exit, minRatio: MIN_RATIO, maxDrop: MAX_DROP, runs: { main: main.map(r => r.name), vanilla: van.map(r => r.name) }, signs, info: { liveTotal: { main: total(main), vanilla: total(van) } } };
}
export function table(j: ReturnType<typeof judgeAll>): string {
  const f = (x?: number | null) => x == null ? '-' : x.toFixed(1), p = (x?: number | null) => x == null ? '-' : pct(x);
  const line = (c: string[]) => [6, 14, 7, 7, 6, 9, 8, 9].map((w, i) => c[i].padEnd(w)).join(' ') + ' ' + c[8];
  return [`runs: main ${j.runs.main.length}, vanilla ${j.runs.vanilla.length}; limit ${pct(MIN_RATIO)} of vanilla`,
    line(['sign', 'result', 'main', 'vanilla', 'ratio', 'range', 'can show', 'van apart', 'why / next step']),
    ...j.signs.map(r => line([r.sign, r.status, f(r.main), f(r.vanilla), p(r.ratio), r.range ? `${pct(r.range[0])}-${pct(r.range[1])}` : '-', p(r.canShow), p(r.vanillaApart), `${r.why} / ${r.next}`])),
    `live total (not judged): main ${f(j.info.liveTotal.main)}, vanilla ${f(j.info.liveTotal.vanilla)}`, j.verdict].join('\n');
}

// mutant: ["limit 90 % lowered", "export const MIN_RATIO = 0.9;", "export const MIN_RATIO = 0.6;"]
// mutant: ["PASS without enough power", "canShow <= MAX_DROP && nm > 1", "nm > 1"]
// mutant: ["PASS with one vanilla run", "nm > 1 && nv > 1", "nm > 1"]
// mutant: ["drop called clear by the ratio alone", "range[1] < MIN_RATIO", "ratio < MIN_RATIO"]
// mutant: ["vanilla spread not looked at", "vanillaApart! > VANILLA_APART", "vanillaApart! > 99"]
// mutant: ["two-run rule used for three vanilla runs", "nv === 2 && ", ""]
// mutant: ["place missing in every run not seen", "new Set([...tour, ", "new Set(["]
// mutant: ["missing place passes", "if (gaps.length) return", "if (false) return"]
// mutant: ["other window compared", "if (keys.size > 1) return", "if (false) return"]
// mutant: ["weekday kind ignored", "? 'weekend' : 'weekday'", "? 'weekday' : 'weekday'"]
// mutant: ["spread between runs ignored", "Math.max(Math.sqrt((sumSq(a) + sumSq(b)) / df), ", "Math.max("]
// mutant: ["spread between visits ignored", "Math.sqrt(visitSq / df) / places.length, ", ""]
// mutant: ["normal instead of Student", "q[Math.min(df, q.length) - 1]", "q[19]"]
// mutant: ["one sample makes an hour", "a.length < MIN_HOUR_SAMPLES", "a.length < 1"]
// mutant: ["uncounted sample used", "f.ok !== '1' || ", ""]
// mutant: ["cut-off line used", "!f.cam || ", ""]
// mutant: ["dash read as a number", "need.every(k =>", "need.some(k =>"]
// mutant: ["empty vanilla place passes", "if (v === 0) return", "if (false) return"]
// mutant: ["live total judged", "const SIGN_NAMES = Object.keys(SIGNS) as Sign[];", "const SIGN_NAMES = [...Object.keys(SIGNS), 'total'] as Sign[];"]
// mutant: ["exit 0 when not proven", "? 0 : 3;", "? 0 : 0;"]
// mutant: ["FAIL hidden by another sign", "signs.some(r => r.status === 'FAIL') ? 1", "signs.every(r => r.status === 'FAIL') ? 1"]

const TOUR: Tour = [{ name: 'street', kind: 'street' }, { name: 'venue-a', kind: 'venue' }, { name: 'home', kind: 'home' }, { name: 'venue-b', kind: 'venue' }];
type Fake = { venueB?: number; street?: number; day?: string; start?: number; skip?: string; total?: number; extra?: string };
const OK = { place: 'street', kind: 'street', hour: 10.5, day: 'Monday', venue: '-', street: 3, guests: '-', near: 4, live: 80 };
const L = (o: object) => 'livesample: ' + Object.entries({ ok: 1, why: '-', ...OK, ...o, errors: 0, cam: '600,1550' }).map(([k, v]) => `${k}=${v}`).join(' ');
// a made-up run: venue-a and venue-b, street and home, 2 hours each, 3 samples an hour
function fake(name: string, n: number, o: Fake = {}): Run {
  const out = ['2026-12-12T12:00:00Z some other line'];
  ['street', 'venue-a', 'home', 'venue-b'].forEach((place, i) => {
    if (place === o.skip) return;
    const c = { venue: i % 2 ? (place === 'venue-b' ? o.venueB ?? n : n) : '-', street: i === 0 ? o.street ?? n : '-', guests: i === 2 ? n : '-', near: n, live: o.total ?? 80 };
    for (let s = 0; s < 6; s++) out.push('12:00:00 ' + L({ place, kind: place.split('-')[0], hour: (o.start ?? 10) + 2 * i + s / 3, day: o.day ?? 'Tuesday', ...c }));
  });
  return readRun(name, out.join('\n') + (o.extra ?? ''));
}
function selfCheckVisible() {
  const st = (m: Run[], v: Run[]) => Object.fromEntries(judgeAll(TOUR, m, v).signs.map(r => [r.sign, r.status]));
  const all = (s: Status) => ({ venue: s, street: s, guests: s, near: s });
  const van = [fake('v1', 10), fake('v2', 10.2)];
  // the census line: match, no match, not counted, cut off
  const real = 'livesample: place=venue-a-park kind=venue ok=1 why=- day=Monday hour=12.35 min=741 speed=Normal venue=7 street=- near=9 guests=- arrivals=- live=83 hidden=12 animals=1 errors=0 type=kBigPark lot=0xF5900033BA9E8C60 sel=0xF5900033BA9E8C60 cam=600,1550';
  assert.deepEqual(parseSample('12:00:00 ' + real + ' later=1'), { place: 'venue-a-park', kind: 'venue', hour: 12.35, day: 'Monday', venue: 7, street: NaN, guests: NaN, near: 9, total: 83 });
  for (const s of ['livetour: place=home kind=home samples=9 ok=8', 'livesamples: ' + real.slice(12), real.replace('ok=1', 'ok=0'), real.replace('venue=7', 'venue=-'), real.replace('near=9', 'near=-'), real.slice(0, real.indexOf('3 hidden'))]) assert.equal(parseSample(s), null, s);
  // equal; 10 % drop (the limit itself); 30 % drop; in between: no clear answer, and the step says how many pairs
  const eq = judgeAll(TOUR, [fake('m1', 10.2), fake('m2', 10)], van);
  assert.deepEqual(eq.signs.map(r => r.status), ['PASS', 'PASS', 'PASS', 'PASS']); assert.equal(eq.exit, 0);
  const flat = [fake('v1', 10), fake('v2', 10)];
  assert.deepEqual(st([fake('m1', 9), fake('m2', 9)], flat), all('PASS'));
  const bad = judgeAll(TOUR, [fake('m1', 7), fake('m2', 7.1)], van);
  assert.deepEqual(bad.signs.map(r => r.status), ['FAIL', 'FAIL', 'FAIL', 'FAIL']); assert.equal(bad.exit, 1);
  const mid = judge('street', TOUR, [fake('m1', 8.5), fake('m2', 8.5)], flat);
  assert.equal(mid.status, 'CAN-ONLY-SHOW'); assert.ok(mid.morePairs! > 1 && mid.next.includes(`${mid.morePairs} more`), mid.next);
  // one sign down: the others still pass, the whole verdict is FAIL
  const one = judgeAll(TOUR, [fake('m1', 10, { street: 5 }), fake('m2', 10, { street: 5 })], van);
  assert.deepEqual(one.signs.filter(r => r.status === 'FAIL').map(r => r.sign), ['street']); assert.equal(one.exit, 1);
  // the live total never counts
  assert.equal(judgeAll(TOUR, [fake('m1', 10, { total: 20 }), fake('m2', 10, { total: 20 })], van).exit, 0);
  // empty arm, a run without lines, a missing place, nobody in vanilla
  assert.deepEqual(st([], van), all('HOLLOW')); assert.deepEqual(st([fake('m1', 10), fake('m2', 10)], []), all('HOLLOW'));
  assert.deepEqual(st([fake('m1', 10), readRun('m2', 'nothing')], van), all('HOLLOW')); assert.equal(judgeAll(TOUR, [], []).exit, 3);
  const gone = [fake('m1', 10), fake('m2', 10, { skip: 'venue-b' })];
  assert.deepEqual(st(gone, van), { ...all('PASS'), venue: 'HOLLOW', near: 'HOLLOW' }); assert.match(judge('venue', TOUR, gone, van).why, /m2: venue-b/);
  // a tour place missing in every run is named; a tour without a home place cannot judge guests
  const none = (n: string) => fake(n, 10, { skip: 'venue-b' });
  assert.deepEqual(st([none('m1'), none('m2')], [none('v1'), none('v2')]), { ...all('PASS'), venue: 'HOLLOW', near: 'HOLLOW' });
  assert.match(judge('venue', TOUR, [none('m1')], [none('v1')]).why, /every run: venue-b/);
  assert.match(judge('guests', [TOUR[0]], [], []).why, /no main run/); assert.match(judge('guests', [TOUR[0]], [readRun('m', '')], [readRun('v', '')]).why, /no home place/);
  assert.equal(judge('street', TOUR, van, [fake('v1', 10, { street: 0 }), fake('v2', 10, { street: 0 })]).status, 'HOLLOW');
  // other hours or a weekend day are not compared; another weekday is fine; a lone sample does not open an hour
  assert.deepEqual(st([fake('m1', 10), fake('m2', 10, { start: 11 })], van), all('NOT-COMPARABLE'));
  assert.deepEqual(st([fake('m1', 10), fake('m2', 10, { day: 'Saturday' })], van), all('NOT-COMPARABLE'));
  assert.deepEqual(st([fake('m1', 10), fake('m2', 10, { day: 'Friday' })], van), all('PASS'));
  assert.deepEqual(st([fake('m1', 10), fake('m2', 10, { extra: '\n' + L({ hour: 12.1 }) })], van), all('PASS'));
  // vanilla far apart wins over PASS and over FAIL
  for (const n of [10, 5]) assert.deepEqual(st([fake('m1', n), fake('m2', n)], [fake('v1', 10), fake('v2', 11.5)]), all('INCONCLUSIVE'));
  // three vanilla runs: the range alone decides (12 % apart: PASS, FAIL; far apart: nothing shown), the distance is still reported
  const van3 = [fake('v1', 9.4), fake('v2', 10), fake('v3', 10.6)], main3 = (n: number) => [1, 2, 3].map(i => fake('m' + i, n));
  assert.deepEqual(st(main3(10), van3), all('PASS')); assert.deepEqual(st(main3(6), van3), all('FAIL'));
  assert.ok(Math.abs(judge('street', TOUR, main3(10), van3).vanillaApart! - 0.12) < 1e-9);
  assert.deepEqual(st(main3(10), [fake('v1', 5), fake('v2', 10), fake('v3', 15)]), all('CAN-ONLY-SHOW'));
  // one huge run lifts the mean over the limit: never a PASS; places that cancel out inside a run neither
  assert.deepEqual(st([fake('m1', 7), fake('m2', 100)], van), all('CAN-ONLY-SHOW'));
  assert.equal(judge('venue', TOUR, [fake('m1', 5, { venueB: 15 }), fake('m2', 15, { venueB: 5 })], flat).status, 'CAN-ONLY-SHOW');
  // both venues move together between runs: the visits alone would look precise enough (20 %), the runs say 28 %
  assert.equal(judge('venue', TOUR, [fake('m1', 9.3), fake('m2', 10.7)], flat).status, 'CAN-ONLY-SHOW');
  // two runs per arm need Student: this spread can show 17 % with the last table row, 25 % with the right one
  assert.equal(judge('street', TOUR, [fake('m1', 9.5), fake('m2', 10.5)], [fake('v1', 9.6), fake('v2', 10.4)]).status, 'CAN-ONLY-SHOW');
  // one run per arm, or one vanilla run: no PASS
  assert.equal(judge('street', TOUR, [fake('m1', 10)], [fake('v1', 10)]).canShow, null);
  assert.deepEqual(st([1, 2, 3, 4].map(i => fake('m' + i, 10)), [fake('v1', 10)]), all('CAN-ONLY-SHOW'));
  // pairs: the design's 310 x c^2 (c = 20 %: 13) plus the Student margin, and the cap
  assert.equal(pairsNeeded(0.2, 0.2), 14); assert.equal(pairsNeeded(5, 0.2), null);
  assert.match(table(bad), /venue +FAIL .*do not release/);
}

function selfCheck() {
  selfCheckVisible();
  const end = (n: number, st: number) => `ts3fixes: livecensus end: days 2.00 samples 3 near ${n} nearPeak 6 street ${st} streetPeak 3 arrivals 5 arrivalsPerDay 2.50 visitStarts 1 visitsPerDay 0.50 venue 6.00 venueSamples 2 actors 32.00 farHeld 6.00 errors 0`;
  const hour = 'ts3fixes: livecensus hour: days 0.04 samples 1 near 9.00 street 9.00 arrivalsPerDay 9.00';
  // regex cases: LINE_RE matches hour/end (with or without prefix), not the "on" banner or other lines; ARM_RE picks the arm
  for (const s of [end(4, 1.33), hour, 'livecensus end: days 1']) assert.ok(LINE_RE.test(s), s);
  for (const s of ['ts3fixes: livecensus: on (docs/1002), radius 60 m, sample 10 min, poll 2 min; read-only', 'ts3fixes: livecensus hours: x', 'livecensus end days 1']) assert.ok(!LINE_RE.test(s), s);
  for (const [s, a] of [['lv-on-a-ts3native.log', 'on'], ['lv-off-b-ts3native.log', 'off'], ['on1', 'on'], ['x_OFF_y', 'off']] as const) assert.equal(ARM_RE.exec(s)?.[1].toLowerCase(), a, s);
  for (const s of ['lv-online-ts3native.log', 'lv-offset-a.log', 'monday']) assert.equal(ARM_RE.exec(s), null, s);
  // last line wins, hour then end
  assert.equal(lastLine(hour + '\nnoise\n' + end(4, 1.33) + '\n')?.near, 4);
  assert.equal(lastLine(end(4, 1.33) + '\n' + hour)?.near, 9);
  assert.equal(lastLine('nothing here'), null);
  assert.equal(lastLine(end(4, 1.33))?.arrivalsPerDay, 2.5);
  const J = (n: number, st: number) => lastLine(end(n, st))!;
  // equal passes, exactly 0.9 passes (boundary), below fails (mutant: > instead of >=, or wrong threshold)
  assert.ok(compare([J(4, 1)], [J(4, 1)]).pass);
  assert.ok(compare([J(3.6, 1)], [J(4, 1)]).pass);
  assert.ok(!compare([J(3.59, 1)], [J(4, 1)]).pass);
  assert.ok(compare([J(9, 2)], [J(4, 1)]).pass); // ON above OFF passes
  // averaging per arm (ABBA): ON 3+4.2 = 3.6 vs OFF 4
  assert.ok(compare([J(3, 1), J(4.2, 1)], [J(4, 1), J(4, 1)]).pass);
  // OFF 0 passes even with ON 0 (street 0 in vanilla)
  assert.ok(compare([J(4, 0)], [J(4, 0)]).pass);
  // a failing gated metric is named, an info metric never fails
  const bad = compare([J(4, 0.5)], [J(4, 1)]);
  assert.deepEqual(bad.rows.filter(r => !r.ok).map(r => r.k), ['street']);
  const info = { ...J(4, 1), actors: 1 };
  assert.ok(compare([info], [J(4, 1)]).pass);
  // empty arm FAILs
  assert.ok(!report([], [J(4, 1)]).pass && !report([J(4, 1)], []).pass);
  // files and dirs
  const d = mkdtempSync(join(tmpdir(), 'lvr-'));
  try {
    writeFileSync(join(d, 'lv-on-a-ts3native.log'), end(4, 1)); writeFileSync(join(d, 'lv-off-a-ts3native.log'), end(4, 1)); writeFileSync(join(d, 'other.txt'), end(1, 1));
    assert.equal(expand(d).length, 2);
    assert.equal(main(['--dir', d]), 0);
    writeFileSync(join(d, 'lv-on-a-ts3native.log'), end(1, 1));
    assert.equal(main(['--dir', d]), 1);
    // visible mode: logs in, JSON out, exit 3 without census lines; --json without a file is a usage error
    const o = join(d, 'o.json'), x = join(d, 'other.txt');
    assert.equal(main(['--main', x, '--vanilla', x, '--json', o]), 3);
    assert.equal(JSON.parse(readFileSync(o, 'utf8')).signs[0].status, 'HOLLOW');
    assert.equal(main(['--main', x, '--vanilla', x, '--json']), 2);
    assert.match(JSON.parse(readFileSync(o, 'utf8')).signs[2].why, /every run: home/);
    assert.equal(main(['--main', x, '--vanilla', x, '--repro', 'no-such-repro']), 2);
    assert.equal(main(['--main', join(d, 'gone.log'), '--vanilla', x]), 2);
  } finally { rmSync(d, { recursive: true, force: true }); }
  console.log('liveness-ratio self-check OK');
}

function mainVisible(argv: string[]): number {
  const arm: Record<string, string[]> = { '--main': [], '--vanilla': [], '--json': [], '--repro': [] };
  let cur = ''; for (const a of argv) if (a in arm) cur = a; else if (cur) arm[cur].push(a);
  if (['--json', '--repro'].some(k => argv.includes(k) && arm[k].length !== 1)) { console.log('usage: --main <job log>... --vanilla <job log>... [--json <file>] [--repro <id>]'); return 2; }
  const id = arm['--repro'][0] ?? 'world-liveness-visible-bp';
  const repro = JSON.parse(readFileSync(join(import.meta.dirname, 'repros.json'), 'utf8')).find((r: any) => r.id === id);
  const tour: Tour | undefined = repro?.steps.find((s: any) => s.cmd === 'live_tour')?.args.places;
  if (!tour?.length) { console.log(`no live_tour places in repro ${id}`); return 2; }
  const lost = [...arm['--main'], ...arm['--vanilla']].filter(p => !existsSync(p));
  if (lost.length) { console.log('missing log: ' + lost.join(', ')); return 2; } // a crash would exit 1, which means FAIL
  const runs = (ps: string[]) => ps.map(p => readRun(basename(p), readFileSync(p, 'utf8')));
  const j = judgeAll(tour, runs(arm['--main']), runs(arm['--vanilla']));
  console.log(table(j));
  if (arm['--json'][0]) writeFileSync(arm['--json'][0], JSON.stringify(j, null, 2) + '\n');
  return j.exit;
}

function main(argv: string[]): number {
  if (argv[0]?.match(/^--(main|vanilla|json|repro)$/)) return mainVisible(argv);
  let mode: 'on' | 'off' | 'dir' | null = null; const on: string[] = [], off: string[] = [];
  for (const a of argv) {
    if (a === '--on') mode = 'on'; else if (a === '--off') mode = 'off'; else if (a === '--dir') mode = 'dir';
    else if (mode === 'on') on.push(a); else if (mode === 'off') off.push(a);
    else if (mode === 'dir') for (const f of expand(a)) { const m = ARM_RE.exec(f.split(/[\\/]/).pop()!); if (m) (m[1].toLowerCase() === 'on' ? on : off).push(f); }
    else { console.log('usage: liveness-ratio.ts --main <job log>... --vanilla <job log>... [--json <file>] [--repro <id>] | --on <log|dir>... --off <log|dir>... | --dir <dir> | --self-check'); return 2; }
  }
  const r = report(load(on), load(off));
  console.log(r.text);
  return r.pass ? 0 : 1;
}

if (process.argv.includes('--self-check')) selfCheck();
else if (import.meta.main) process.exit(main(process.argv.slice(2)));

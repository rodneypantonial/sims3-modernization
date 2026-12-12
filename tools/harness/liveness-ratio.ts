// World-liveness verdict (docs/1002 sec. 4): ON/OFF ratio of the `livecensus` counters over an ABBA queue. READ-ONLY.
//   node tools/harness/liveness-ratio.ts --on <log|dir>... --off <log|dir>...   (ts3native.log copies; a dir = its *ts3native*.log files)
//   node tools/harness/liveness-ratio.ts --dir <result dir>   (files whose name has an -on-/-off- job id, e.g. lv-on-a-ts3native.log)
//   node tools/harness/liveness-ratio.ts --self-check
// Per job the LAST `livecensus (hour|end):` line is taken; per arm the values are averaged; gated metric PASS = ON/OFF >= 0.9
// (OFF 0 passes). Exit 1 on FAIL or when an arm has no line. Gated: near street arrivalsPerDay visitsPerDay venue. Info: nearPeak streetPeak actors.
import assert from 'node:assert/strict';
import { existsSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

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

function selfCheck() {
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
  } finally { rmSync(d, { recursive: true, force: true }); }
  console.log('liveness-ratio self-check OK');
}

function main(argv: string[]): number {
  let mode: 'on' | 'off' | 'dir' | null = null; const on: string[] = [], off: string[] = [];
  for (const a of argv) {
    if (a === '--on') mode = 'on'; else if (a === '--off') mode = 'off'; else if (a === '--dir') mode = 'dir';
    else if (mode === 'on') on.push(a); else if (mode === 'off') off.push(a);
    else if (mode === 'dir') for (const f of expand(a)) { const m = ARM_RE.exec(f.split(/[\\/]/).pop()!); if (m) (m[1].toLowerCase() === 'on' ? on : off).push(f); }
    else { console.log('usage: liveness-ratio.ts --on <log|dir>... --off <log|dir>... | --dir <dir> | --self-check'); return 2; }
  }
  const r = report(load(on), load(off));
  console.log(r.text);
  return r.pass ? 0 : 1;
}

if (process.argv.includes('--self-check')) selfCheck();
else if (import.meta.main) process.exit(main(process.argv.slice(2)));

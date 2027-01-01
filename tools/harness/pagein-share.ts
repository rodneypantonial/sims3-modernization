// Verdict of queue clouding-pagein-share-1231-ea (kCloudedReplayShare off against on): per lot page-in ms, restore=, replay ms,
// shared= and longest step, from the "replay-cost", "recloud in lot=" and "pagein-cost" lines of ts3native logs.
//   node tools/harness/pagein-share.ts <log or folder> [...]     exit 0 PASS, 1 FAIL, 2 HOLLOW
//   node tools/harness/pagein-share.ts --self-check
import assert from 'node:assert';
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';

// noise: the on arm's longest step may exceed the off arm's by this much (the larger of the two)
const NOISE_MS = 5, NOISE_PART = 0.25;

type Arm = { n: number; total: number[]; restore: number[]; replay: number[]; shared: number; step: number[]; results: Set<string> };
const kv = (s: string, k: string) => new RegExp(`(?:^| )${k}=(\\S+)`).exec(s)?.[1];

export function judge(text: string) {
  const lots = new Map<string, Arm[]>();
  const open = new Map<string, { share: number; replay: number; shared: number; result?: string }>();
  for (const line of text.split(/\r?\n/)) {
    const lot = /(?:replay-cost|recloud in|pagein-cost) lot=(0x[0-9A-F]{16}) /.exec(line)?.[1];
    if (!lot) continue;
    const o = open.get(lot) ?? { share: -1, replay: 0, shared: 0 };
    open.set(lot, o);
    if (line.includes('replay-cost ')) {
      o.share = Number(kv(line, 'share')); o.replay += Number(kv(line, 'ms')); o.shared += Number(kv(line, 'shared'));
    } else if (line.includes('recloud in ')) {
      o.result = ['census', 'objects', 'same', 'kept', 'pose', 'nulled', 'changed', 'unresolved'].map(k => `${k}=${kv(line, k) ?? '-'}`).join(' ');
    } else if (o.share >= 0 && o.result) {   // pagein-cost closes one page-in
      const arms = lots.get(lot) ?? [0, 1].map((): Arm => ({ n: 0, total: [], restore: [], replay: [], shared: 0, step: [], results: new Set() }));
      lots.set(lot, arms);
      const a = arms[o.share];
      a.n++; a.total.push(Number(kv(line, 'total'))); a.restore.push(Number(kv(line, 'restore'))); a.step.push(Number(kv(line, 'frame-max')));
      a.replay.push(o.replay); a.shared += o.shared; a.results.add(o.result);
      open.delete(lot);
    }
  }
  const mean = (v: number[]) => v.length ? (v.reduce((x, y) => x + y, 0) / v.length).toFixed(1) : '-';
  const rows: string[] = [], fail: string[] = [], hollow: string[] = [];
  let shared = 0;
  for (const [lot, [off, on]] of lots) {
    for (const [name, a] of [['off', off], ['on', on]] as const)
      rows.push(`${lot} ${name} n=${a.n} pagein-ms=${mean(a.total)} restore=${mean(a.restore)} replay-ms=${mean(a.replay)} shared=${a.shared} longest-step=${a.step.length ? Math.max(...a.step).toFixed(1) : '-'}`);
    shared += on.shared;
    if (!off.n || !on.n) { hollow.push(`${lot}: no page-in in the ${off.n ? 'on' : 'off'} arm`); continue; }
    const extra = [...on.results].filter(r => !off.results.has(r));
    if (extra.length) fail.push(`${lot}: result differs: on [${extra.join('; ')}] off [${[...off.results].join('; ')}]`);
    const a = Math.max(...off.step), b = Math.max(...on.step);
    if (b > a + Math.max(NOISE_MS, a * NOISE_PART)) fail.push(`${lot}: longest step ${b.toFixed(1)} ms on, ${a.toFixed(1)} ms off`);
  }
  if (!lots.size) hollow.push('no lot was paged in');
  else if (!shared) hollow.push('shared=0 in the on arm');
  return { rows, fail, hollow, code: fail.length ? 1 : hollow.length ? 2 : 0 };
}

function selfCheck() {
  const L = '0x6C11001BA64BDBA0';
  const one = (share: number, shared: number, step: number, census = 'equal') => [
    `replay-cost lot=${L} ms=2.00 queries=4 shared=${shared} drops=0 share=${share}`,
    `recloud in lot=${L} census=${census} objects=55/55 same=1 kept=3/3 ms=9.0 pose=equal`,
    `pagein-cost lot=${L} objects=55 path=recloud finish=4.00 frame-max=${step} total=30.00 restore=1.00`,
  ].join('\n');
  const run = (...a: string[]) => judge(a.join('\n')).code;
  assert.equal(run(one(0, 0, 20), one(1, 3, 24)), 0);
  assert.equal(run(one(0, 0, 20), one(1, 3, 26)), 1);
  assert.equal(run(one(0, 0, 20), one(1, 3, 20, 'differs')), 1);
  assert.equal(run(one(0, 0, 20), one(1, 0, 20)), 2);
  assert.equal(run(one(0, 0, 20)), 2);
  assert.equal(run(''), 2);
  console.log('pagein-share self-check ok');
}

const args = process.argv.slice(2);
if (args.includes('--self-check')) selfCheck();
else {
  const files = args.flatMap(p => statSync(p).isDirectory()
    ? (readdirSync(p, { recursive: true }) as string[]).filter(f => /ts3native.*\.log$/.test(f)).map(f => join(p, f)) : [p]);
  // one log per job: page-ins never pair across files
  let code = files.length ? 0 : 2;
  for (const f of files) {
    const r = judge(readFileSync(f, 'utf8'));
    console.log([f, ...r.rows, ...r.fail.map(x => 'FAIL ' + x), ...r.hollow.map(x => 'HOLLOW ' + x), ['PASS', 'FAIL', 'HOLLOW'][r.code]].join('\n'));
    if (r.code === 1 || !code) code = r.code;
  }
  process.exit(code);
}

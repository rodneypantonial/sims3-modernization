// [RouteJobPhases] report (docs/150 §7, counters v87): where the route worker's job time goes, ms/s per phase and job kind.
//   node tools/harness/route-phases-report.ts probe-out/queue/route-phases-<date>-<job>-native.json [...] [--seconds 300]
//   node tools/harness/route-phases-report.ts --self-check
// Counters v92 (docs/150 §14) add the allocator call-site table: printed after the phases when present (function names from
// game-copy/analysis/functions.csv when that file exists, --functions to point elsewhere).
// Reads the queue's native dump ({before, after}) and uses after - before over --seconds (the profile length, default 300).
// Pass (verify job): rjpReady 1, phases (self times, rest of the job included) sum to within 10% of asyncUs, every job kind
// that ran has entries > 0 in at least one timed phase.
import { existsSync, readFileSync } from 'node:fs';
import { parseArgs } from 'node:util';

type Counters = Record<string, number>;
// order = RJP_* in native/ts3native/routephases.cpp
export const PHASES = ['plan (own code)', 'cell A*', 'post pass', 'PathNodes_Insert', 'world A*', 'lot legs', 'portal A*',
  'candidate loops', 'LotGraph_Build', 'pending applies', 'water', 'allocator', 'Lock_Acquire', 'host-call wait', 'rest of job'];
const KINDS = ['own START', 'own A10', 'foreign'];

export function report(b: Counters, a: Counters, seconds: number) {
  const d = (k: string) => (a[k] ?? 0) - (b[k] ?? 0);
  const lines: string[] = [];
  const ready = a.rjpReady ?? 0, asyncUs = d('asyncUs');
  lines.push(`rjpReady ${ready}, sites ${a.rjpHooks ?? 0} timed, ${a.rjpSkipped ?? 0} skipped, frames dropped ${d('rjpDropped')}, ` +
    `asyncUs ${(asyncUs / 1000 / seconds).toFixed(1)} ms/s, ${seconds} s`);
  let total = 0, kindsOk = true;
  for (let k = 0; k < KINDS.length; k++) {
    const jobs = d(`rjpJobs_${k}`);
    if (!jobs) continue;
    const us = PHASES.map((_, p) => d(`rjpUs_${k}_${p}`)), n = PHASES.map((_, p) => d(`rjpN_${k}_${p}`));
    const sum = us.reduce((s, x) => s + x, 0);
    total += sum;
    if (!n.slice(0, PHASES.length - 1).some(x => x > 0)) kindsOk = false;
    lines.push(`  ${KINDS[k]}: jobs ${jobs}, ${(d(`rjpJobUs_${k}`) / 1000 / seconds).toFixed(1)} ms/s, mean ${(d(`rjpJobUs_${k}`) / 1000 / jobs).toFixed(2)} ms`);
    PHASES.map((name, p) => ({ name, p }))
      .filter(x => n[x.p] || us[x.p])
      .sort((x, y) => us[y.p] - us[x.p])
      .forEach(({ name, p }) => lines.push(`    ${name.padEnd(17)} ${(us[p] / 1000 / seconds).toFixed(2).padStart(7)} ms/s ` +
        `${(sum ? (100 * us[p]) / sum : 0).toFixed(1).padStart(5)}%  n ${n[p]}  max ${((a[`rjpMaxUs_${p}`] ?? 0) / 1000).toFixed(1)} ms`));
  }
  const ratio = asyncUs > 0 ? total / asyncUs : 0;
  const ok = ready === 1 && total > 0 && Math.abs(ratio - 1) <= 0.1 && kindsOk;
  lines.push(`phases sum ${(total / 1000 / seconds).toFixed(1)} ms/s = ${(100 * ratio).toFixed(1)}% of asyncUs; ` +
    `verdict: ${ok ? 'PASS' : 'FAIL'}${ready !== 1 ? ' (switch off or no site timed)' : ''}${!kindsOk ? ' (a kind without phase entries)' : ''}`);
  return { ok, ratio, lines };
}

// containing function per address from functions.csv (entry,end,name,...; end inclusive): sorted entries, binary search
export function namer(csv: string | null) {
  if (!csv) return (_x: number) => '';
  const rows = csv.split(/\r?\n/).slice(1).map(l => l.split(',')).filter(r => r.length >= 3)
    .map(r => [parseInt(r[0], 16), parseInt(r[1], 16), r[2]] as [number, number, string]).sort((x, y) => x[0] - y[0]);
  return (x: number) => {
    let lo = 0, hi = rows.length - 1, hit = -1;
    while (lo <= hi) { const m = (lo + hi) >> 1; if (rows[m][0] <= x) { hit = m; lo = m + 1; } else hi = m - 1; }
    return hit >= 0 && x <= rows[hit][1] ? rows[hit][2] : '';
  };
}

// v92: allocator rows by self time (raUs = 100 ns units), size / grow / per-job histograms; share = of the timed allocator calls
export function sites(b: Counters, a: Counters, seconds: number, name: (x: number) => string, top = 20) {
  const d = (k: string) => (a[k] ?? 0) - (b[k] ?? 0);
  const hex = (x: number) => '0x' + (x >>> 0).toString(16).toUpperCase();
  const jobs = [0, 1, 2].reduce((s, k) => s + d(`rjpJobs_${k}`), 0);
  const rows = [...Array(64).keys()].map(r => ({ site: a[`raSite_${r}`] ?? 0, parent: a[`raParent_${r}`] ?? 0, n: d(`raN_${r}`),
    hns: d(`raUs_${r}`), bytes: d(`raBytes_${r}`) })).filter(r => r.n > 0).sort((x, y) => y.hns - x.hns);
  const total = rows.reduce((s, r) => s + r.hns, 0);
  const lines = [`allocator sites (v92): allocs ${d('raAllocN')}, frees ${d('raFreeN')}, not in the table ${d('raFull')}, ` +
    `${(total / 1e4 / seconds).toFixed(2)} ms/s over ${rows.length} rows, ${jobs} jobs`];
  for (const r of rows.slice(0, top)) {
    const site = r.site - 5;  // the call instruction (E8 rel32) before the return address
    lines.push(`  ${hex(site)} ${(name(site) || '?').padEnd(28).slice(0, 28)} from ${hex(r.parent)} ` +
      `${(name(r.parent - 5) || '').padEnd(24).slice(0, 24)} ${(r.hns / 1e4 / seconds).toFixed(2).padStart(6)} ms/s ` +
      `${(total ? (100 * r.hns) / total : 0).toFixed(1).padStart(5)}%  n ${r.n} (${jobs ? (r.n / jobs).toFixed(1) : '-'}/job)` +
      `${r.bytes ? `  mean ${Math.round(r.bytes / r.n)} B` : ''}`);
  }
  const two = rows.slice(0, 2).reduce((s, r) => s + r.hns, 0);
  lines.push(`  top 2 rows ${(total ? (100 * two) / total : 0).toFixed(1)}% of allocator time`);
  const hist = (k: string, len: number, label: (i: number) => string) =>
    [...Array(len).keys()].filter(i => d(`${k}_${i}`)).map(i => `${label(i)}:${d(`${k}_${i}`)}`).join(' ');
  lines.push(`  sizes ${hist('raSizeLog2', 16, i => i ? `${2 ** (i + 2)}` : '<8')}`);
  lines.push(`  PathNodes_Insert grows by new capacity ${hist('raInsCap', 16, i => `${2 ** i}`)}; ` +
    `us/10 ${hist('raInsUs', 16, i => `${2 ** i}`)}`);
  lines.push(`  jobs by allocator calls ${hist('raJobHist', 8, i => ['0', '1+', '16+', '64+', '256+', '1K+', '4K+', '16K+'][i])}`);
  return { rows, total, two, lines };
}

if (process.argv[1] && import.meta.filename === process.argv[1]) {
  const { values, positionals } = parseArgs({ allowPositionals: true, options: { 'self-check': { type: 'boolean' }, seconds: { type: 'string', default: '300' },
    functions: { type: 'string', default: 'game-copy/analysis/functions.csv' } } });
  if (values['self-check']) {
    const b: Counters = { asyncUs: 1000 };
    const a: Counters = { version: 87, rjpReady: 1, rjpHooks: 15, asyncUs: 30_001_000, rjpJobs_0: 1000, rjpJobUs_0: 20_000_000,
      rjpUs_0_1: 8_000_000, rjpN_0_1: 3000, rjpUs_0_11: 6_000_000, rjpN_0_11: 90000, rjpUs_0_14: 6_000_000, rjpN_0_14: 1000,
      rjpJobs_2: 10, rjpJobUs_2: 10_000_000, rjpUs_2_4: 9_000_000, rjpN_2_4: 40, rjpUs_2_14: 1_000_000, rjpN_2_14: 10 };
    const r = report(b, a, 300);
    if (!r.ok || Math.abs(r.ratio - 1) > 1e-9 || !r.lines.some(l => l.includes('cell A*') && l.includes('26.67 ms/s') && l.includes('40.0%')))
      throw new Error('route-phases-report self-check failed\n' + r.lines.join('\n'));
    a.rjpUs_0_14 = 1_000_000;  // 5 s missing: 83% of asyncUs
    if (report(b, a, 300).ok) throw new Error('route-phases-report self-check: a 17% gap must fail');
    const fn = namer('entry,end,name\n0x629140,0x629276,PathNodes_Insert\n0x64e380,0x64e63f,PostPass\n');
    if (fn(0x6291de) !== 'PathNodes_Insert' || fn(0x629277) !== '' || fn(0x500000) !== '') throw new Error('namer self-check failed');
    const s = sites({ raN_3: 10, raUs_3: 1000 }, { rjpJobs_0: 100, raAllocN: 500, raSite_3: 0x6291e3, raParent_3: 0x64e400, raN_3: 410,
      raUs_3: 3_001_000, raBytes_3: 26240, raSite_9: 0x64cad9, raN_9: 100, raUs_9: 1_000_000, raInsCap_2: 7 }, 100, fn);
    if (s.rows[0].n !== 400 || s.total !== 4_000_000 || !s.lines.some(l => l.includes('0x6291DE PathNodes_Insert') &&
        l.includes('3.00 ms/s') && l.includes('75.0%') && l.includes('4.0/job')) || !s.lines.some(l => l.includes('4:7')))
      throw new Error('route-phases-report sites self-check failed\n' + s.lines.join('\n'));
    console.log('route-phases-report self-check ok');
  } else {
    if (!positionals.length) { console.error('usage: node tools/harness/route-phases-report.ts <native.json> [...] [--seconds 300] | --self-check'); process.exit(2); }
    let ok = true;
    for (const f of positionals) {
      const j = JSON.parse(readFileSync(f, 'utf8'));
      const r = report(j.before ?? {}, j.after ?? j, Number(values.seconds));
      console.log(`== ${f}\n${r.lines.join('\n')}`);
      if ((j.after ?? j).version >= 92) {
        const name = namer(existsSync(values.functions!) ? readFileSync(values.functions!, 'utf8') : null);
        console.log(sites(j.before ?? {}, j.after ?? j, Number(values.seconds), name).lines.join('\n'));
      }
      ok &&= r.ok;
    }
    process.exitCode = ok ? 0 : 1;
  }
}

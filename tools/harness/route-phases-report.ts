// [RouteJobPhases] report (docs/150 §7, counters v87): where the route worker's job time goes, ms/s per phase and job kind.
//   node tools/harness/route-phases-report.ts probe-out/queue/route-phases-<date>-<job>-native.json [...] [--seconds 300]
//   node tools/harness/route-phases-report.ts --self-check
// Reads the queue's native dump ({before, after}) and uses after - before over --seconds (the profile length, default 300).
// Pass (verify job): rjpReady 1, phases (self times, rest of the job included) sum to within 10% of asyncUs, every job kind
// that ran has entries > 0 in at least one timed phase.
import { readFileSync } from 'node:fs';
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

if (process.argv[1] && import.meta.filename === process.argv[1]) {
  const { values, positionals } = parseArgs({ allowPositionals: true, options: { 'self-check': { type: 'boolean' }, seconds: { type: 'string', default: '300' } } });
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
    console.log('route-phases-report self-check ok');
  } else {
    if (!positionals.length) { console.error('usage: node tools/harness/route-phases-report.ts <native.json> [...] [--seconds 300] | --self-check'); process.exit(2); }
    let ok = true;
    for (const f of positionals) {
      const j = JSON.parse(readFileSync(f, 'utf8'));
      const r = report(j.before ?? {}, j.after ?? j, Number(values.seconds));
      console.log(`== ${f}\n${r.lines.join('\n')}`);
      ok &&= r.ok;
    }
    process.exitCode = ok ? 0 : 1;
  }
}

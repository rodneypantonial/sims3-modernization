// Per frozen-timeout re-cloud: the slow sim-thread sync plans logged in its window, by script caller.
// usage: node tools/harness/census-sync-routes.ts <ts3native log>   |   --self-check
// Needs [RouteJobPhases] SyncPlans=1 and [RouteAsync] LogFallbackCaller; only plans >= LogFallbackMs are logged.
// shortcut: the window starts at the previous freeze's end line (the freeze start is not logged), so it may hold plans from just before the freeze.
import * as fs from 'node:fs';
import assert from 'node:assert';

export function tally(log: string): string[] {
  const out: string[] = [];
  let by = new Map<string, { n: number; ms: number }>();
  for (const l of log.split(/\r?\n/)) {
    const p = /route phases: sync plan caller (\d+) ms, managed caller (.*)$/.exec(l);
    if (p) {
      const c = by.get(p[2]) ?? { n: 0, ms: 0 };
      by.set(p[2], { n: c.n + 1, ms: c.ms + Number(p[1]) });
      continue;
    }
    const e = /recloud: frozen (?:done|cancel) lot=(0x[0-9A-F]+) .*?(why=frozen-timeout)?$/.exec(l);
    if (!e) continue;
    if (e[2]) {
      const all = [...by].sort((a, b) => b[1].ms - a[1].ms);
      out.push(`lot ${e[1]}: ${all.reduce((s, [, c]) => s + c.n, 0)} slow sync plans, ${all.reduce((s, [, c]) => s + c.ms, 0)} ms`,
        ...all.map(([who, c]) => `  ${c.n} x ${c.ms} ms  ${who}`));
    }
    by = new Map();
  }
  return out;
}

if (process.argv[2] === '--self-check') {
  const line = (ms: number, who: string) => `route phases: sync plan caller ${ms} ms, managed caller ${who}`;
  const end = (lot: string, why: string) => `ts3fixes: recloud: frozen cancel lot=${lot} step=pre-write ms=1.0 max-slice-ms=0.0 why=${why}`;
  assert.deepStrictEqual(tally([line(900, 'Old'), end('0x01', 'save'), line(1000, 'A.B'), line(1100, 'A.B'), line(300, 'C'), end('0x02', 'frozen-timeout'), end('0x03', 'frozen-timeout')].join('\n')),
    ['lot 0x02: 3 slow sync plans, 2400 ms', '  2 x 2100 ms  A.B', '  1 x 300 ms  C', 'lot 0x03: 0 slow sync plans, 0 ms']);
  console.log('census-sync-routes self-check OK');
} else if (process.argv[2]) {
  console.log(tally(fs.readFileSync(process.argv[2], 'utf8')).join('\n') || 'no frozen-timeout');
}

// Post-check of repro clouded-alarmcarry-reload-sv: node tools/harness/alarmcarry-check.ts <native log> | --self-check
// Compares the picked lot's last capture before the save with the last one after it. `global` must be equal (those timers are
// persisted and never replayed); `captured` moves with normal play, so it is only printed. Exit 0 equal, 1 differs, 2 lines missing.
// shortcut: a one-time Global alarm that falls due between the two captures reads as a loss; check the callback then.
import { readFileSync } from 'node:fs';
import assert from 'node:assert';

const LOT = '0x0908001D21C2C960';

export function check(log: string): { code: number; line: string } {
  const out = new RegExp(`clouded-alarmcarry: out lot=${LOT} timers=\\d+ captured=(\\d+) global=(\\d+)`);
  let before: RegExpMatchArray | null = null, after: RegExpMatchArray | null = null, saved = false;
  for (const l of log.split('\n')) {
    if (l.includes(`recloud save page-in lot=${LOT} objects=`)) saved = true;
    const m = l.match(out);
    if (m) saved ? (after = m) : (before = m);
  }
  if (!before || !after) return { code: 2, line: `HOLLOW alarmcarry-check: missing capture ${!saved ? '(no save page-in line)' : !before ? 'before the save' : 'after the reload'}` };
  const code = before[2] === after[2] ? 0 : 1;
  return { code, line: `${code ? 'FAIL' : 'PASS'} alarmcarry-check: global ${before[2]} -> ${after[2]}, captured ${before[1]} -> ${after[1]} (not judged)` };
}

if (process.argv[2] === '--self-check') {
  const o = (c: number, g: number) => `ts3fixes: clouded-alarmcarry: out lot=${LOT} timers=900 captured=${c} global=${g} stale-removed=0 left=0`;
  const save = `ts3fixes: recloud save page-in lot=${LOT} objects=153 ms=9.0`;
  assert.equal(check([o(13, 2), save, o(12, 2)].join('\n')).code, 0);
  assert.equal(check([o(13, 2), save, o(13, 1)].join('\n')).code, 1);
  assert.equal(check([o(13, 2), save].join('\n')).code, 2);
  console.log('alarmcarry-check self-check OK');
} else if (process.argv[2]) {
  const r = check(readFileSync(process.argv[2], 'utf8'));
  console.log(r.line);
  process.exitCode = r.code;
} else { console.log('usage: alarmcarry-check.ts <native log> | --self-check'); process.exitCode = 2; }

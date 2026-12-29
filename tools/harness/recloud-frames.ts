// node tools/harness/recloud-frames.ts <ts3native.log>...  (one log = one arm) | --self-check
// Longest sim frame during each re-cloud walk, statics scan and commit. Needs [HitchAttr] HitchMs: the asi then writes
// "stage-frame: N ms" at the end of every sim frame that logged a "recloud stage=" line, so that line follows its stages.
// A stepped walk's frames between two stage lines have no stage-frame line; only their "hitch:" lines (>= HitchMs) count.
import { readFileSync } from 'node:fs';
import assert from 'node:assert';

type Moment = 'walk' | 'statics' | 'commit';
const RANGES: [Moment, RegExp, RegExp][] = [
  ['walk', /^walk-(route|sliced)$/, /^walk-(house-end|sliced-end)$/],
  ['statics', /^statics-scan$/, /^statics-scan$/],
  ['commit', /^ids-walk$/, /^destroy$/],
];

export function frames(log: string): Record<Moment, number[]> {
  const out: Record<Moment, number[]> = { walk: [], statics: [], commit: [] };
  const open = new Map<Moment, number>(); // range in progress: its longest frame so far
  let closing: Moment[] = []; // its end stage is logged, the frame that holds it is not
  for (const line of log.split(/\r?\n/)) {
    const stage = /recloud stage=([a-z-]+) /.exec(line)?.[1];
    if (stage) {
      if (stage === 'begin') { open.clear(); closing = []; }
      for (const [m, first, last] of RANGES) {
        if (first.test(stage) && !open.has(m)) open.set(m, 0);
        if (last.test(stage) && open.has(m)) closing.push(m);
      }
      continue;
    }
    const frame = /^stage-frame: (\d+) ms|^hitch: frame (\d+) ms/.exec(line);
    if (!frame) continue;
    const ms = Number(frame[1] ?? frame[2]);
    for (const [m, max] of open) open.set(m, Math.max(max, ms));
    if (frame[1] === undefined) continue; // the hitch: line of a frame comes before or after its stage-frame: line
    for (const m of closing) { out[m].push(open.get(m)!); open.delete(m); }
    closing = [];
  }
  return out;
}

if (process.argv[2] === '--self-check') {
  const s = (n: string) => `ts3fixes: recloud stage=${n} ms=1.0`;
  const log = [s('begin'), 'hitch: frame 900 ms (#1), cause gc', s('walk-route'), 'stage-frame: 40 ms', 'hitch: frame 300 ms (#2), x',
    s('walk-house-end'), 'stage-frame: 20 ms', s('statics-scan'), s('ids-walk'), 'stage-frame: 506 ms', s('destroy'), 'stage-frame: 7 ms'].join('\n');
  assert.deepStrictEqual(frames(log), { walk: [300], statics: [506], commit: [506] });
  console.log('recloud-frames self-check ok');
} else if (process.argv.length > 2) {
  for (const f of process.argv.slice(2)) {
    console.log(f);
    for (const [m, v] of Object.entries(frames(readFileSync(f, 'utf8'))))
      console.log(`  ${m}: ${v.length ? `n=${v.length} longest=${Math.max(...v)} ms all=${v.join(',')}` : 'no frame logged'}`);
  }
} else console.error('usage: recloud-frames.ts <ts3native.log>... | --self-check');

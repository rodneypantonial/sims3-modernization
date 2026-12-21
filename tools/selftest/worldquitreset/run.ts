// Offline self-check (source text) of the per-world job and queue state that must end at world quit (docs/405 §10.1):
// a save load after a quit runs no new-game mark, so state reset only in CbMark leaked into the next world (lot-limit
// queued-take-out ms=84234, gapb2-generic-decay 1219).
//   node tools/selftest/worldquitreset/run.ts
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const SRC = join(resolve(import.meta.dirname, '..', '..', '..'), 'mods', 'ts3fixes', 'src');
const rd = (f: string) => readFileSync(join(SRC, f), 'utf8');
const body = (src: string, name: string) => { const i = src.indexOf(name); return i < 0 ? '' : src.slice(i, src.indexOf('\n        }', i)); };
const born = rd('CloudedBorn.cs'), rc = rd('CloudedRecloud.cs'), fs = rd('FarSimShadow.cs');
const quit = body(born, 'static void CbWorldQuit('), evr = (born.match(/static void EvrReset\(\) \{[^\n]*\}/) ?? [''])[0];
const checks: [string, boolean][] = [
  ['CbWorldQuit: EvrReset (EP-venue re-cloud queue)', quit.includes('EvrReset();')],
  ['EvrReset: queue, running op, first-hand time, given-back time', ['sEvrQueue.Clear();', 'sEvrRunning = 0;', 'sEvrDue = 0;', 'sEvrFirst = 0;', 'sEvrGiven = 0;', 'sEvrJob = null;'].every((s) => evr.includes(s))],
  ['CbWorldQuit: Cb2Reset (second-pass feed)', quit.includes('Cb2Reset();')],
  ['CbWorldQuit: twin-slot baselines and movie-set parents', quit.includes('sTsHeld.Clear();') && quit.includes('sCbMsPar.Clear();')],
  ['CbWorldQuit: the resets run before the CbLive() return', quit.indexOf('Cb2Reset();') < quit.indexOf('if (!CbLive()) return;') && quit.indexOf('EvrReset();') < quit.indexOf('if (!CbLive()) return;')],
  ['RcWorldQuit: hold start of the take-out wait', body(rc, 'static void RcWorldQuit(').includes('sRcHeldSince = 0;')],
  ['far-shadow quit: T4 due wakes', /sFsQuit = delegate \{ FsReset\(\); sFt4Due\.Clear\(\); sFt4DueCb\.Clear\(\);/.test(fs)],
];
let bad = 0;
for (const [n, ok] of checks) if (!ok) { console.log('FAIL ' + n); bad++; }
console.log(`worldquitreset ${checks.length - bad}/${checks.length} ok`);
process.exit(bad ? 1 : 0);

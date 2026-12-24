// RecordSkip player-path gates: the pure core (cases + mutants) and the hook wiring by text. Windows (.NET Framework csc).
//   node tools/selftest/recskipensure/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const rd = (f: string) => readFileSync(join(SRC, f), 'latin1').replace(/\r\n/g, '\n');
const core = rd('RecSkipEnsureCore.cs');

function run(tag: string, text?: string): boolean {
  let src = join(SRC, 'RecSkipEnsureCore.cs');
  if (text !== undefined) writeFileSync(src = join(out, `recskipensure-${tag}.cs`), text, 'latin1');
  const exe = join(out, `recskipensure-${tag}.exe`);
  const io = text === undefined ? 'inherit' : 'ignore';
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'Test.cs'), src], { stdio: 'inherit' });
  try { execFileSync(exe, [], { stdio: io, timeout: 30000 }); return true; } catch { return false; }
}

let bad = 0;
const fail = (m: string) => { console.log('FAIL ' + m); bad++; };
if (!run('real')) fail('behaviour cases');

const MUTANTS: [string, string][] = [
  ['start - sWaitAt < 2 * TimeoutMs) return false', 'start - sWaitAt < 2 * TimeoutMs) return true'],
  ['start - sWaitAt < 2 * TimeoutMs', 'start - sWaitAt < 2000 * TimeoutMs'],
  ['rc == Busy && canYield()', 'rc == Busy'],
  ['&& clockMs() - start < TimeoutMs', ''],
  ['if (cancelled()) return false;', ''],
  ['if (rc != 0) return false;', 'if (rc > 0) return false;'],
  ['if (rc != 0) return false;', ''],
  ['if (pagedIn() == before) return true;', ''],
  ['if (!canYield()) return false;', 'if (!canYield()) return true;'],
  ['return !cancelled();', 'return true;'],
  ['catch (Exception) { return false; }', 'catch (Exception) { return true; }'],
  ['finally { sWaitAt = -1; }', 'finally { }'],
  ['sWaitAt = start;\n                    yield();', 'yield();'],
];
let killed = 0;
MUTANTS.forEach(([a, b], i) => {
  if (!core.includes(a)) return fail('mutant anchor gone: ' + a);
  if (run('m' + i, core.replace(a, () => b))) fail(`mutant survived: ${a} -> ${b}`); else killed++;
});

const p = rd('CloudedRecSkipPlayer.cs'), sk = rd('CloudedRecSkip.cs');
const hook = (name: string, call: string) => new RegExp(`void ${name}\\([^\\n]*\\) \\{ if \\(RsGate\\([^\\n]*\\)\\) ${call}\\(`).test(p);
const shape: [string, boolean][] = [
  ...['Build', 'BuildLot', 'Buy', 'BuyLot', 'Blueprint'].map((n): [string, boolean] => [`${n}: EA runs only when the gate allows`, hook(n + 'Hook', n + 'Orig')]),
  ['bulldoze: EA runs only when the gate allows', /if \(RsGate\(\(Lot\)\(object\)this, "bulldoze"\)\) BulldozeOrig\(/.test(p)],
  ['six gates are patched', (p.match(/Patch\(typeof\((GameStates|Lot)\), /g) ?? []).length === 6],
  ['the gates are applied with the cloudedborn patches', rd('CloudedBorn.cs').includes('ApplyRecSkipPlayer();')],
  ['no player list without every gate', sk.includes('if (sRsGates && sRsEp != sCbEpoch) { sRsEp = sCbEpoch; RsWritePlayer(); }')],
  ['nothing out: allowed without a page-in', p.includes('if (!RsNative() || RecSkipNative.Stat(2) == 0) return true;')],
  ['a block tells the player', /if \(!allow\) try \{ StyledNotification\.Show\(/.test(p)],
  ['the gate step is op 17', p.includes('return RecSkipNative.Pick(17, Lo(id), Hi(id), 0, 0); },')],
];
for (const [what, ok] of shape) if (!ok) fail(what);

console.log(bad ? `recskipensure FAILED (${bad})` : `recskipensure ok (mutants ${killed}/${MUTANTS.length}, shape ${shape.length})`);
process.exit(bad ? 1 : 0);

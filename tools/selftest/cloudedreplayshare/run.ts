// Offline self-check of kCloudedReplayShare: ReplayShareCore on toy worlds (shared answer == new query) and the glue's source shape.
//   node tools/selftest/cloudedreplayshare/run.ts [--mutate]
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { testPasses, once, killed as isKilled } from '../mutant.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const src = (f: string) => readFileSync(join(SRC, f), 'utf8');

function run(core: string, tag: string): boolean {
  const c = join(out, `cloudedreplayshare-core${tag}.cs`), exe = join(out, `cloudedreplayshare-test${tag}.exe`);
  writeFileSync(c, core);
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'ShareTest.cs'), c], { stdio: tag ? 'ignore' : 'inherit' });
  return testPasses(exe, tag, 60000);
}

const core = src('CloudedReplayShareCore.cs'), replay = src('CloudedReplay.cs'), born = src('CloudedBorn.cs');
const shape: [string, boolean][] = [
  ['switch default off', /bool kCloudedReplayShare = false;/.test(src('Instantiator.cs'))],
  ['no direct world query left in the replays', !/Queries\.GetObjects</.test(replay) && (replay.match(/CrsObjects</g) || []).length === 17],
  ['a replay enters the share before its first step', /int fail = 0;\s*CrsEnter\(lot\);\s*CbReplayStep\(/.test(replay)],
  ['the pass closes in finally', /CrsBegin\(\); sCdOwn\+\+; try \{ CbRunChecks\(\); \} finally \{ sCdOwn--; CrsEnd\(\);/.test(born)],
];
let bad = 0;
for (const [n, ok] of shape) if (!ok) { console.log(`FAIL source shape: ${n}`); bad++; }

if (process.argv.includes('--mutate')) {
  const muts: [string, string, string][] = [
    ['a create drops nothing', 'if (o != null) DropOf(o, id, false); else mBare.Add(id);', 'if (o == null) mBare.Add(id);'],
    ['no-script create forgotten', 'else mBare.Add(id);', ''],
    ['destroyed object given out', 'if (o == null || mGone(o)) continue;', 'if (o == null) continue;'],
    ['object with no script given out', 'if (now == null) continue;', 'if (now == null) now = o;'],
    ['replaced object given out', '{ same = false; break; }', '{ }'],
    ['ring not read at a replay start', 'if (o != null) DropOf(o, id, true);', ''],
    ['lot not read at a replay start', 'if (o != null) DropOf(o, mId(o), true);', ';'],
    ['known object drops its type', '!(onlyMissing && e.Value.Ids.ContainsKey(id))', 'true'],
    ['overwritten record ignored', '{ Clear(); mSeq = head; break; }', 'continue;'],
    ['a closed pass still shares', 'Clear(); Open = false;', 'Open = true;'],
    ['ring off keeps results', 'if (head < 0) { Clear(); return false; }', 'if (head < 0) return true;'],
  ];
  let survived = 0;
  muts.forEach(([n, a, b], i) => {
    if (isKilled(n, () => run(once(core, a, b), `-m${i}`))) console.log(`killed mutation: ${n}`); else { survived++; console.log(`SURVIVED: ${n}`); }
  });
  process.exit(survived ? 1 : 0);
}
if (!run(core, '') || bad) process.exit(1);
console.log(`cloudedreplayshare source shape ok (${shape.length} checks)`);

// Offline test of one take of our own lot page writer (mods/ts3fixes/src/CloudedPwTake.cs, docs/handoff/pw-wp5-1231.md).
//   node tools/selftest/pagewriter/run.ts            every phase with every event and interrupt
//   node tools/selftest/pagewriter/run.ts --mutate   each mutant must FAIL
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { testPasses, once, killed } from '../mutant.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const src = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedPwTake.cs'), 'utf8').replace(/\r\n/g, '\n');

function run(text: string, tag: string): boolean {
  const c = join(out, `pagewriter-core${tag}.cs`), exe = join(out, `pagewriter-test${tag}.exe`);
  writeFileSync(c, text);
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', '/define:TS3_PAGEWRITER', `/out:${exe}`,
    join(import.meta.dirname, 'PwTakeTest.cs'), c], { stdio: tag ? 'ignore' : 'inherit' });
  return testPasses(exe, tag, 60000);
}

const muts: [string, string, string][] = [
  // nothing held at End, and each closer
  ['a failed slice keeps its things', 's.Held = 0;\n            s.TaskHit', 's.TaskHit'],
  ['an interrupt keeps its things', 's.Held &= PwState.Ids;\n            s.Ending = PwEnd.Stopped;', 's.Ending = PwEnd.Stopped;'],
  ['the undo keeps the files', 's.Held &= PwState.Ids;\n            s.TaskHit', 's.TaskHit'],
  ['the compare keeps the files', 'if (e == PwEvent.More) return p;\n                    s.Held = 0;', 'if (e == PwEvent.More) return p;'],
  ['an interrupted compare keeps the files', 'if (p == PwPhase.Compare) { s.Held = 0; ', 'if (p == PwPhase.Compare) { '],
  ['half an open is not closed', 's.Held = PwState.Records | PwState.Native;', 's.Held = PwState.Records;'],
  ['buffers of a refused post leak', 'bool posted = was == PwPhase.Pack && e == PwEvent.More', 'bool posted = was == PwPhase.Pack'],
  ['buffers freed under the worker', 'if ((gone & PwState.Bufs) != 0 && !posted)', 'if ((gone & PwState.Bufs) != 0)'],
  ['slot of a refused post stays', 'if (e == PwEvent.Done) s.Held |= PwState.Job;', 'if (e == PwEvent.Done) s.Held |= 0;'],
  ['shadow keeps the records open', 's.Held &= PwState.Job;', ''],
  ['a closer that throws ends the closing', 'catch (Exception ex) { CloseErrors++; Threw(ex); }', 'catch (Exception ex) { CloseErrors++; Threw(ex); throw; }'],
  // the last good page
  ['the swapped page is deleted', '&& !swapped)', ')'],
  // ids
  ['a half release is not undone', 's.Held |= PwState.Ids;   //', '//'],
  ['a refused release is not undone', 'PwPhase.Confirm : Undo(e, ref s)', 'PwPhase.Confirm : Bad(e, ref s)'],
  ['a refused confirm is not undone', 'PwPhase.Swap : Undo(e, ref s)', 'PwPhase.Swap : Bad(e, ref s)'],
  ['a failed swap is not undone', 'if (e != PwEvent.Done) return Undo(e, ref s);', 'if (e != PwEvent.Done) return Bad(e, ref s);'],
  ['an interrupt forgets the ids', 's.Held != 0 ? PwPhase.Undo : PwPhase.End', 'PwPhase.End'],
  ['a failed undo counts as done', 'if (e == PwEvent.Done) s.Held &= ~PwState.Ids;', 's.Held &= ~PwState.Ids;'],
  ['a failed undo is only a retry', 'if (e != PwEvent.Done) { s.Ending = PwEnd.Ea; return PwPhase.EaWrite; }', ''],
  ['the stopped undo goes on', 'if (s.Ending == PwEnd.Stopped) return PwPhase.End;', ''],
  ['held refs count as undone', 'heldAfter == 0 && lostAfter == lostBefore', 'lostAfter == lostBefore'],
  ['dropped refs count as undone', 'heldAfter == 0 && lostAfter == lostBefore', 'heldAfter == 0'],
  ['owed ids are forgotten', 'if ((mS.Held & PwState.Ids) != 0) mOwed[mLot] = now;', ''],
  ['owed ids are never tried again', 'if (mOwed.Count != 0) PayAll();', ''],
  ['owed ids are tried each step', 'if (now >= mOwed[lot]) PayOwed(lot)', 'PayOwed(lot)'],
  ['refs taken from a lot that is out', 'G.LotOut(lot) || Reattach', 'Reattach'],
  ['a take of a lot that owes ids', 'else if (mOwed.ContainsKey(lot) && !PayOwed(lot)) no = "ids-owed";', ''],
  ["EA's page gives the ids back", 's.Held &= ~PwState.Ids;   // they', '// they'],
  // the player never waits
  ['the release may rest', 'return p == PwPhase.Release || p', 'return p'],
  ['the confirm may rest', '|| p == PwPhase.Confirm ', ''],
  ['the swap may rest', '|| p == PwPhase.Swap ', ''],
  ['the undo may rest', '|| p == PwPhase.Undo\n', '\n'],
  ['an interrupted drop goes on in slices', 's.Finish = true;', ''],
  ['an endless detach in the finishing call', 'e == PwEvent.More && !s.Finish ? p : PwPhase.Drop', 'e == PwEvent.More ? p : PwPhase.End'],
  ['an interrupt inside a step is lost', 'if (mPend == PwEvent.More || why', 'if (why'],
  ['an interrupt inside a step acts at once', 'if (mIn)\n            {', 'if (false)\n            {'],
  ['another lot stops the take', 'if (lot != 0 && lot != mLot) return;', ''],
  ['the poll is not asked', 'e = G.Poll(mLot);', ''],
  // quit and load
  ['a quit goes on destroying', 'if (e == PwEvent.Quit || e == PwEvent.Load) return', 'if (e == PwEvent.Load) return'],
  ['a load goes on destroying', 'if (e == PwEvent.Quit || e == PwEvent.Load) return', 'if (e == PwEvent.Quit) return'],
  ['a load undoes in the new world', 'if (e == PwEvent.Load) { s.Held = 0; s.Ending = PwEnd.Stopped; return PwPhase.End; }', ''],
  ['owed ids go to the next world', 'if (why == PwEvent.Load) Forget();', ''],
  // drops
  ['the third drop is a retry', 'kDropsToEa = 3', 'kDropsToEa = 4'],
  ['the second drop goes to EA', 'kDropsToEa = 3', 'kDropsToEa = 2'],
  ["EA's page does not reset the drops", "s.Drops = s.TaskHits = 0;\n                    if ((s.Held", "if ((s.Held"],
  ['the pause does not grow', '10000 * drops * drops', '10000'],
  ['no pause', 'if (mS.Ending == PwEnd.Retry) w.Until =', 'if (false) w.Until ='],
  ['a differing check goes on', 'if (e != PwEvent.Done) return Bad(e, ref s);\n                    s.Held |= PwState.Ids;', 's.Held |= PwState.Ids;'],
  ['no limit for the worker', '> kTakeMs) return PwEvent.Cap', '> kTakeMs) return PwEvent.More'],
  // script tasks
  ['a task at the start is only a retry', 'if (e == PwEvent.TaskCtx) e = PwEvent.Refused;', ''],
  ['a later task goes to EA at once', ' || e == PwEvent.TaskCtx; }', '; }'],
  ['a task counts as a drop', 'if (!s.Shadow && s.TaskHit)', 'if (false)'],
  ['a task found after the release counts as a drop', 's.TaskHit = e == PwEvent.TaskCtx;\n            s.Ending', 's.Ending'],
  ['the task pause does not grow', 'if (s.TaskHits < 6) s.TaskHits++;', 's.TaskHits = 1;'],
  ['a shadow context is excused', 'taskCtx != 0 || taskEnded != 0', 'taskEnded != 0'],
  ['an ended task is excused', 'taskCtx != 0 || taskEnded != 0', 'taskCtx != 0'],
  ['an endless drop', '> kTakeMs + kDropMs) mS.Finish = true;', '> kTakeMs + kDropMs) { }'],
  // second take, household
  ['a second take starts', 'if (mIn || mP != PwPhase.Idle) no = "busy";', 'if (mIn) no = "busy";'],
  ['a household lot is taken', 'if (G.Exempt(lot)) no = "household";', 'if (false) no = "household";'],
  ['the lot went another way and the take goes on', 'Drive(PwEvent.LotGone);', '{ }'],
  // shadow
  ['shadow swaps its page in', 'if (s.Shadow && (e == PwEvent.Done || e == PwEvent.Differs))', 'if (false)'],
  ['shadow failure keeps the lot in', 'if (!s.Shadow && ++s.Drops', 'if (++s.Drops'],
  ['shadow does not compare', 'if ((s.Held & PwState.Job) != 0) return PwPhase.Compare;', 's.Held = 0;'],
  ['a changed lot counts as a miss', 'if (changed) { Changed++; return; }', ''],
  // counters
  ['a miss keeps the count', 'PagedIn = 0; mLots.Clear(); Resets++;', 'PagedIn = 0; Resets++;'],
  ['a miss is only logged', 'Zero();\n                return;', 'return;'],
  ['a named cause sets to 0', 'if (!string.IsNullOrEmpty(cause)) { Named++; return; }', ''],
  ['a bad page-in is ignored', 'PagedIn++; else Zero();', 'PagedIn++;'],
  ...['Takes >= 500', 'Lots >= 150', 'Big >= 10', 'Animal > 0', 'Nobj > 0', 'ExtSim > 0', 'PagedIn >= 50'].map((c): [string, string, string] => [`ready without ${c}`, c, 'true']),
  ['a cut text counts', '|| l[l.Length - 2] != "end" ', ''],
  ['another version counts', '|| l[0] != kHead ', ''],
  ['a negative number counts', ' || v[i] < 0', ''],
  ['a quiet miss is ignored', 'f.QuietMiss ? 0 : Quiet + 1', 'Quiet + 1'],
];

if (process.argv.includes('--mutate')) {
  if (!run(src, '-ctl')) { console.log('FAIL mutation control'); process.exit(1); }
  const n = muts.filter(([name, a, b]) => killed(name, () => run(once(src, a, b), '-mut'))).length;
  console.log(`mutants: ${n} of ${muts.length} killed`);
  process.exit(n === muts.length ? 0 : 1);
}
if (!run(src, '')) process.exit(1);

// Offline test of one take of our own lot page writer (mods/ts3fixes/src/CloudedPwTake.cs, docs/handoff/pw-wp5-1231.md).
//   node tools/selftest/pagewriter/run.ts            every phase with every event and interrupt
//   node tools/selftest/pagewriter/run.ts --mutate   each mutant must FAIL
//   --mutate --only 0,5,9                             just these entries of muts (0-based); never the full proof
// A kill is kept in build/selftest/pagewriter-killed.json and not run again while the source, the test and run.ts are unchanged, so a
// stopped run goes on where it was. Delete that file to run everything again.
// A mutant counts as killed only when it compiled, its exe started and the test failed on a check (exit 1 with a FAIL line).
// A compile error, start error, crash, time limit or stale anchor is "not proven", counted apart; exit 0 only when every mutant is
// killed or listed in EQUIVALENT with a reason. Before each compile the old exe is removed; a locked exe stops the run and names the file.
// csc and each exe have a time limit; an exe over its limit is ended with its children (proctree spawnSyncTree), and PwTakeTest.cs ends
// itself after kWatchdogMs. One --mutate run per worktree: build/selftest/pagewriter-mutate.lock, taken over when its pid is gone.
import { execFileSync, CSC } from '../csc-shim.ts';
import { spawnSyncTree, alive } from '../../proctree.ts';
import { mkdirSync, readFileSync, rmSync, writeFileSync, existsSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { homedir } from 'node:os';
import { createHash } from 'node:crypto';
import { once } from '../mutant.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const src = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedPwTake.cs'), 'utf8').replace(/\r\n/g, '\n');

const CSC_MS = 180_000;   // one compile; a hung csc is ended (Node's execFileSync timeout)
const EXE_MS = 300_000;   // one test exe; never under 300 s: a busy PC once took over 60 s to start a 0.4 s exe (mutant.ts)
// the exe's own watchdog (PwTakeTest.cs kWatchdogMs = 480 s) is longer, so the runner's limit fires first while the runner lives

type Result = 'pass' | 'killed' | 'notproven';
class Locked extends Error {}

// a shim-built exe runs through dotnet on Linux (csc-shim.ts); spawnSyncTree needs the real command
const exeCmd = (exe: string): [string, string[]] =>
  process.platform !== 'win32' && process.env.TS3_CSC ? [join(process.env.DOTNET_ROOT ?? join(homedir(), '.dotnet'), 'dotnet'), [exe]] : [exe, []];
function removeOld(f: string): void {
  try { rmSync(f, { force: true }); }
  catch (e: any) { throw new Locked(`cannot remove ${f} (${e.code ?? e.message}): another process holds it. End any pagewriter-test*.exe and any other run.ts --mutate of this worktree, then run again`); }
  if (existsSync(f)) throw new Locked(`${f} is still there after removing it: another process holds it`);
}

// pass: compiled, started, exit 0. killed: compiled, started, exit 1 with a FAIL line. Anything else is not proven, with why.
function run(text: string, tag: string): { r: Result; why?: string } {
  const c = join(out, `pagewriter-core${tag}.cs`), exe = join(out, `pagewriter-test${tag}.exe`);
  removeOld(exe); removeOld(exe.replace(/\.exe$/, '.runtimeconfig.json'));
  writeFileSync(c, text);
  try {
    execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', '/define:TS3_PAGEWRITER', `/out:${exe}`,
      join(import.meta.dirname, 'PwTakeTest.cs'), c], { stdio: tag ? 'pipe' : 'inherit', timeout: CSC_MS });
  } catch (e: any) {
    const text = `${e.stdout ?? ''}\n${e.stderr ?? ''}\n${e.message ?? ''}`;
    return { r: 'notproven', why: e.code === 'ETIMEDOUT' || e.signal ? `csc over ${CSC_MS / 1000} s, ended` : `compile: ${(text.split('\n').find(l => /error CS\d+/.test(l)) ?? String(e.message).split('\n')[0]).trim().slice(0, 200)}` };
  }
  if (!existsSync(exe)) return { r: 'notproven', why: 'compile wrote no exe' };
  const [cmd, args] = exeCmd(exe);
  const p = spawnSyncTree(cmd, args, { timeout: EXE_MS, encoding: 'utf8' });
  const so = p.stdout ?? '';
  if (!tag) { process.stdout.write(so); process.stderr.write(p.stderr ?? ''); }
  if (p.status === 124) return { r: 'notproven', why: `exe over ${EXE_MS / 1000} s, tree ended` };
  if (p.status === 3 && /watchdog/.test(so)) return { r: 'notproven', why: 'exe ended by its own watchdog' };
  if (p.status === 0) return { r: 'pass' };
  if (p.status === 1 && /^FAIL /m.test(so)) return { r: 'killed' };
  return { r: 'notproven', why: `exe start or crash: status ${p.status}${p.error ? ' ' + String(p.error.message).split('\n')[0] : ''}${(p.stderr ?? '').trim() ? ': ' + (p.stderr ?? '').trim().split('\n')[0].slice(0, 160) : ''}` };
}

// Mutants that cannot change behaviour, each with its reason; they are not run and count as accounted for.
const EQUIVALENT: Record<string, string> = {};

const muts: [string, string, string][] = [
  ['the wait skips the pause', 'ms = Math.Max(ms, w.Until - now);', 'ms = 0;'],
  ['the wait pauses a shadow take', 'if (!shadow && mWait.TryGetValue', 'if (mWait.TryGetValue'],
  ['the wait skips owed ids', 'if (mOwed.TryGetValue(lot, out at)) ms', 'if (false) ms'],
  ['the wait skips a half-out lot', 'if (mHalf.TryGetValue(lot, out at)) ms', 'if (false) ms'],
  ['the wait skips an open closer', 'if (mUnclosed != 0) ms = Math.Max(ms, mCloseAt - now);', ''],
  ['the wait throws without a clock', 'return kOwedMs; }', 'return 0; }'],
  ['a stop has no pause', 'bool stopped = mS.Ending == PwEnd.Stopped', 'bool stopped = false && mS.Ending == PwEnd.Stopped'],
  ['a save stop pauses', 's.Free |= e == PwEvent.Save ||', 's.Free |= false ||'],
  ['a shadow stop pauses', '&& !mS.Shadow && !mS.Free', '&& !mS.Free'],
  ['a stop cuts a longer pause', 'Math.Max(w.Until, now + PwCore.PauseMs(1))', 'now + PwCore.PauseMs(1)'],
  ['a refused booking is asked every step', '(all || G.LiveMs() >= mHalf[lot])', 'true'],
  ['a save waits for the next booking try', '(all || G.LiveMs()', '(G.LiveMs()'],
  ['a failed booking sets no next try', 'if (!done) mHalf[lot] = G.LiveMs() + Gap(lot);', ''],
  ['a closer is retried every step', 'if (now < mCloseAt) return;', ''],
  ['the close pause stays', 'Math.Min(mCloseGap * 2, kOwedMaxMs)', 'kOwedMs'],
  ['the close pause is kept after success', 'mCloseAt = mCloseGap = 0; return;', 'return;'],
  ['a save inside a step pays nothing', 'else if (save) { PayHalf(true); PayAll(true, true); }', ''],
  ['an undo goes to the writer back in play', 'PwEnd.Retry || !s.EaOk ?', 'PwEnd.Retry ?'],
  // in play EA's writer is never asked, and a failed undo leaves the lot half out
  ['in play a task at the start goes to EA', '(s.Shadow || s.EaOk)) e = PwEvent.Refused;', 'true) e = PwEvent.Refused;'],
  ['in play a refused step goes to EA', 'if (Drops(e) || !s.Shadow && !s.EaOk) return Drop(ref s);', 'if (Drops(e)) return Drop(ref s);'],
  ['in play a refused release goes to EA', 's.Ending = Drops(e) || !s.EaOk ? PwEnd.Retry : PwEnd.Ea;', 's.Ending = Drops(e) ? PwEnd.Retry : PwEnd.Ea;'],
  ['in play the third drop goes to EA', 's.Drops < kDropsToEa || !s.EaOk', 's.Drops < kDropsToEa'],
  ['the drop count runs on', 'if (s.Drops < kCount) s.Drops++;\n                if', 's.Drops++;\n                if'],
  ['the pause grows past 360 s', 'int n = Math.Min(drops, kCount);', 'int n = drops;'],
  ['a state that throws is outside play', 'catch (Exception ex) { Threw(ex); }\n            mP = PwCore.Next', 'catch (Exception ex) { mS.EaOk = true; Threw(ex); }\n            mP = PwCore.Next'],
  ['outside play is never seen', 'mS.EaOk = G.OutOfPlay();', 'G.OutOfPlay();'],
  ['a failed undo is not half out', 's.Ending = PwEnd.Half;\n                        return PwPhase.End;', 's.Ending = PwEnd.Ea;\n                        return PwPhase.EaWrite;'],
  ['a failed undo books the lot', 's.Ending = PwEnd.Half;\n                        return PwPhase.End;', 's.Held |= PwState.Live; s.Ending = PwEnd.Half;\n                        return PwPhase.Half;'],
  ['a lot that is in again is booked', 'bool done = !G.LotOut(lot);', 'bool done = false;'],
  ['a stopped undo that fails is not booked', 'if (e != PwEvent.Done)\n                    {', 'if (e != PwEvent.Done && s.Ending != PwEnd.Stopped)\n                    {'],
  ['a failed undo has no pause', 'if (s.Drops < kCount) s.Drops++;\n                        s.Ending', 's.Ending'],
  ['a booked lot counts as whole', 'paid = Reattach(lot) == PwEvent.Done', 'paid = G.LotOut(lot) || Reattach(lot) == PwEvent.Done'],
  ['a lost ref counts as whole', ' && !mLost.Contains(lot);', ';'],
  ['a page-in mends nothing', 'mLost.Remove(lot); mHalf.Remove(lot); if', 'if'],
  ['a save keeps a lost ref broken', 'paid = true; mLost.Remove(lot); LostRefs++;', ''],
  ['any interrupt mends a lost ref', 'why == PwEvent.Save || why == PwEvent.Travel);', 'true);'],
  ['a trip keeps a lost ref broken', 'why == PwEvent.Save || why == PwEvent.Travel);', 'why == PwEvent.Save);'],
  ['a lost ref mends with ids held', ' && G.IdsHeld(lot) == 0)', ')'],
  ['a mended lost ref is not counted', 'mLost.Remove(lot); LostRefs++;', 'mLost.Remove(lot);'],
  ['a page-in forgets owed ids', 'if (mOwed.ContainsKey(lot)) mOwed[lot] = 0;', 'mOwed.Remove(lot);'],
  ['a page-in does not make owed ids due', 'if (mOwed.ContainsKey(lot)) mOwed[lot] = 0;', ''],
  ['nobody sees a broken lot', 'return mOwed.ContainsKey(lot) || mHalf.ContainsKey(lot) || mP', 'return mP'],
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
  ['a closer that throws ends the closing', 'catch (Exception ex) { CloseErrors++; mUnclosed |= what; Threw(ex); }', 'catch (Exception ex) { CloseErrors++; mUnclosed |= what; Threw(ex); throw; }'],
  // the last good page
  ['the swapped page is deleted', '&& !swapped)', ')'],
  ['a new runner uses the take numbers again', 'mTake = ++sTake;', 'mTake++;'],
  // ids
  ['a half release is not undone', 's.Held |= PwState.Ids;   //', '//'],
  ['a refused release is not undone', 'PwPhase.Confirm : Undo(e, ref s)', 'PwPhase.Confirm : Bad(e, ref s)'],
  ['a refused confirm is not undone', 'PwPhase.Swap : Undo(e, ref s)', 'PwPhase.Swap : Bad(e, ref s)'],
  ['a failed swap is not undone', 'if (e != PwEvent.Done) return Undo(e, ref s);', 'if (e != PwEvent.Done) return Bad(e, ref s);'],
  ['an interrupt forgets the ids', 's.Held != 0 ? PwPhase.Undo : PwPhase.End', 'PwPhase.End'],
  ['a failed undo counts as done', 'if (e == PwEvent.Done) s.Held &= ~PwState.Ids;', 's.Held &= ~PwState.Ids;'],
  ['the stopped undo goes on', 'if (s.Ending == PwEnd.Stopped) return PwPhase.End;', ''],
  ['held refs count as undone', 'heldAfter == 0 && lostAfter == lostBefore', 'lostAfter == lostBefore'],
  ['dropped refs count as undone', 'heldAfter == 0 && lostAfter == lostBefore', 'heldAfter == 0'],
  ['a release that never ran is undone', 'mP == PwPhase.Release) mS.Held &= ~PwState.Ids;', 'false) mS.Held &= ~PwState.Ids;'],
  ['a failed close is forgotten', 'CloseErrors++; mUnclosed |= what;', 'CloseErrors++;'],
  ['a failed close is not tried by a step', 'CloseAgain();\n            PayHalf(false);', 'PayHalf(false);'],
  ['a take over what did not close', 'if (mUnclosed != 0) no = "unclosed";\n                    else if', 'if'],
  ['a quit replaces a save', 'e == PwEvent.Quit ? 1 : 0', 'e == PwEvent.Quit ? 3 : 0'],
  ['EA\'s page inside a step is lost', 'mPend = PwEvent.LotGone;', ';'],
  ['an undo of a lot that is out', 'G.LotOut(mLot) ? PwEvent.Done : Reattach(mLot)', 'Reattach(mLot)'],
  ['the quiet check of the begin is used', 'mFacts.QuietMiss |= G.Facts(mLot).QuietMiss;', ''],
  ['an interrupted compare counts', '&& mPend == PwEvent.More)\n                Counts', ')\n                Counts'],
  ['the compare shares the take\'s time', 'try { mStart = G.LiveMs(); } catch', 'try { } catch'],
  ['owed ids are forgotten', 'if ((mS.Held & PwState.Ids) != 0) mOwed[mLot] = now;', ''],
  ['owed ids are never tried again', 'if (mOwed.Count != 0) PayAll(false);', ''],
  ['owed ids are tried each step', 'if (all || now >= mOwed[lot]) PayOwed(lot, saving)', 'PayOwed(lot, saving)'],
  ['refs taken from a lot that is out', 'G.LotOut(mLot) ? PwEvent.Done : Reattach(mLot)', 'Reattach(mLot)'],
  ['a take of a lot that owes ids', 'else if (mOwed.ContainsKey(lot) && (G.LiveMs() < mOwed[lot] || !PayNow(lot))) no = "ids-owed";', ''],
  ['an interrupt inside a pay call waits for the next take', 'mPend = PwEvent.More;\n            Abort(0, e);\n            return true;', 'return true;'],
  ['bookings go on while the world goes', 'if (WorldGoes()) break;\n                }\n            }\n            finally { mIn = false; }', '}\n            }\n            finally { mIn = false; }'],
  ['a take starts through an interrupt', 'return !Pended() && paid;', 'Pended(); return paid;'],
  ['every take attempt asks for owed ids', 'G.LiveMs() < mOwed[lot] || ', ''],
  ['owed ids stay at one try a second', 'Math.Min(gap * 2, kOwedMaxMs)', 'kOwedMs'],
  ['a save leaves owed ids', 'PayAll(true, why == PwEvent.Save || why == PwEvent.Travel);', ''],
  // the player never waits
  ['the release may rest', 'return p == PwPhase.Release || p', 'return p'],
  ['the confirm may rest', '|| p == PwPhase.Confirm ', ''],
  ['the swap may rest', '|| p == PwPhase.Swap ', ''],
  ['the undo may rest', '|| p == PwPhase.Undo ||', '||'],
  ['an interrupted drop goes on in slices', 's.Finish = true;', ''],
  ['an endless detach in the finishing call', 'if (e == PwEvent.More && !s.Finish) return p;', 'if (e == PwEvent.More) return p;'],
  // after the swap: detach and drop really run, or the lot is booked as half out
  ['a poll answer stands in for the detach or drop', '{ if (!PwCore.IsInterrupt(e)) e = PwEvent.More; }', '{ }'],
  ['a failed detach or drop is not tried again', 'kTries = 3', 'kTries = 1'],
  ['a failed detach is followed by the drop', 's.Ending = PwEnd.Half;\n                    return PwPhase.Half;', 'return p == PwPhase.Detach ? PwPhase.Drop : PwPhase.End;'],
  ['a changed lot is asked again', 'if (e != PwEvent.Differs && ++s.Tries', 'if (++s.Tries'],
  ['the booking may rest', '|| p == PwPhase.Half\n                ||', '\n                ||'],
  ['a failed booking counts as done', 'if (e == PwEvent.Done) s.Held &= ~PwState.Live;', 's.Held &= ~PwState.Live;'],
  ['a failed booking is forgotten', 'mHalf.ContainsKey(mLot)) mHalf.Add(mLot, now + Gap(mLot));', 'mHalf.ContainsKey(mLot)) { }'],
  ['a step does not try the booking', 'PayHalf(false);\n            if (mOwed', 'if (mOwed'],
  ['a save does not try the booking', 'PayHalf(true);   // a save', '{ }   // a save'],
  ['a quit books', 'why != PwEvent.Load && why != PwEvent.Quit)\n            {\n                PayHalf', 'why != PwEvent.Load)\n            {\n                PayHalf'],
  ['a lot that is in is booked', 'if (!done && (all || G.LiveMs()', 'if ((all || G.LiveMs()'],
  ['a take of a lot not booked yet', 'else if (mHalf.ContainsKey(lot)) no = "half-out";', ''],
  ['the booking goes to the next world', 'mHalf.Clear(); mOwed', 'mOwed'],
  ['a clock that throws is waited for', 'bool over = true;', 'bool over = false;'],
  ['a quit leaves a booking', '{ s.Held &= PwState.Row; return PwPhase.End; }', 'return PwPhase.End;'],
  ['an interrupt inside a step is lost', 'if (mPend == PwEvent.More || Rank', 'if (Rank'],
  ['an interrupt inside a step acts at once', 'if (mIn)\n            {', 'if (false)\n            {'],
  ['another lot stops the take', 'if (lot != 0 && lot != mLot) return;', ''],
  ['the poll is not asked', 'e = G.Poll(mLot);', ''],
  // quit and load
  ['a quit goes on destroying', 'if (e == PwEvent.Quit || e == PwEvent.Load) {', 'if (e == PwEvent.Load) {'],
  ['a load goes on destroying', 'if (e == PwEvent.Quit || e == PwEvent.Load) {', 'if (e == PwEvent.Quit) {'],
  ['a load undoes in the new world', 'if (e == PwEvent.Load) { s.Held = 0; s.Ending = PwEnd.Stopped; return PwPhase.End; }', ''],
  ['owed ids go to the next world', 'if (why == PwEvent.Load) Forget();', ''],
  // drops
  ['the third drop is a retry', 'kDropsToEa = 3', 'kDropsToEa = 4'],
  ['the second drop goes to EA', 'kDropsToEa = 3', 'kDropsToEa = 2'],
  ["EA's page does not reset the drops", "s.Drops = s.TaskHits = 0;\n                    if ((s.Held", "if ((s.Held"],
  ['the pause does not grow', 'return 10000 * n * n;', 'return 10000;'],
  ['no pause', 'if (mS.Ending == PwEnd.Retry || mS.Ending == PwEnd.Half) w.Until =', 'if (false) w.Until ='],
  ['a differing check goes on', 'if (e != PwEvent.Done) return Bad(e, ref s);\n                    s.Held |= PwState.Ids;', 's.Held |= PwState.Ids;'],
  ['no limit for the worker', '> kTakeMs) return PwEvent.Cap', '> kTakeMs) return PwEvent.More'],
  // script tasks
  ['a task at the start is only a retry', 'if (e == PwEvent.TaskCtx && (s.Shadow || s.EaOk)) e = PwEvent.Refused;', ''],
  ['a later task goes to EA at once', ' || e == PwEvent.TaskCtx; }', '; }'],
  ['a task counts as a drop', 'if (!s.Shadow && s.TaskHit)', 'if (false)'],
  ['a task found after the release counts as a drop', 's.TaskHit = e == PwEvent.TaskCtx;\n            s.Ending', 's.Ending'],
  ['the task pause does not grow', 'if (s.TaskHits < kCount) s.TaskHits++;', 's.TaskHits = 1;'],
  ['a running take has no wait', 'ms = Math.Max(ms, 1);   // busy', 'ms = Math.Max(ms, 0);   // busy'],
  ['task hits never reach EA', 'if (s.TaskHits < kDropsToEa || !s.EaOk)', 'if (true)'],
  ['task hits reach EA in play', 'if (s.TaskHits < kDropsToEa || !s.EaOk)', 'if (s.TaskHits < kDropsToEa)'],
  ['the first task hit goes to EA', 'if (s.TaskHits < kDropsToEa || !s.EaOk)', 'if (!s.EaOk)'],
  ['a shadow context is excused', 'taskCtx != 0 || taskEnded != 0', 'taskEnded != 0'],
  ['an ended task is excused', 'taskCtx != 0 || taskEnded != 0', 'taskCtx != 0'],
  ['an endless drop', 'if (over) mS.Finish = true;', 'if (over) { }'],
  // second take, household
  ['a second take starts', 'if (mIn || mP != PwPhase.Idle) no = "busy";', 'if (mIn) no = "busy";'],
  ['a household lot is taken', 'if (G.Exempt(lot)) no = "household";', 'if (false) no = "household";'],
  ['the lot went another way and the take goes on', 'Drive(PwEvent.LotGone);', '{ }'],
  // shadow
  ['shadow swaps its page in', 'if (s.Shadow && (e == PwEvent.Done || e == PwEvent.Differs))', 'if (false)'],
  ['shadow failure keeps the lot in', 'if (!s.Shadow)\n            {', 'if (true)\n            {'],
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

// One --mutate run per worktree. The lock names the pid; a lock whose pid is gone (or older than 3 h, pid reuse) is taken over.
const LOCK = join(out, 'pagewriter-mutate.lock'), LOCK_MAX_MS = 3 * 3600_000;
function takeLock(): void {
  for (let tries = 0; tries < 2; tries++) {
    try { writeFileSync(LOCK, JSON.stringify({ pid: process.pid, start: new Date().toISOString() }), { flag: 'wx' }); break; }
    catch (e: any) {
      if (e.code !== 'EEXIST') throw e;
      let o: any = {}; try { o = JSON.parse(readFileSync(LOCK, 'utf8')); } catch { /* half written: treated as dead */ }
      const age = Date.now() - (Date.parse(o.start) || 0);
      if (alive(o.pid) && age < LOCK_MAX_MS) { console.log(`FAIL another --mutate run of this worktree is active: pid ${o.pid} since ${o.start} (${LOCK})`); process.exit(2); }
      console.log(`pagewriter: taking over the lock of a run that died (pid ${o.pid}, ${o.start ?? 'no start'})`);
      rmSync(LOCK, { force: true });
      if (tries === 1) { console.log(`FAIL cannot take ${LOCK}`); process.exit(2); }
    }
  }
  process.on('exit', () => { try { if (JSON.parse(readFileSync(LOCK, 'utf8')).pid === process.pid) rmSync(LOCK, { force: true }); } catch { /* gone */ } });
  for (const s of ['SIGINT', 'SIGTERM', 'SIGHUP', 'SIGBREAK'] as const) try { process.on(s, () => process.exit(130)); } catch { /* not on this platform */ }
}

function guarded(f: () => void): void {
  try { f(); } catch (e: any) { if (e instanceof Locked) { console.log('FAIL ' + e.message); process.exit(2); } throw e; }
}

if (process.argv.includes('--mutate')) guarded(() => {
  takeLock();
  const ctl = run(src, '-ctl');
  if (ctl.r !== 'pass') { console.log(`FAIL mutation control: ${ctl.r}${ctl.why ? ': ' + ctl.why : ''}`); process.exit(1); }
  const unknown = Object.keys(EQUIVALENT).filter(n => !muts.some(([m]) => m === n));
  if (unknown.length) { console.log('FAIL EQUIVALENT names no mutant: ' + unknown.join(', ')); process.exit(1); }
  const at = process.argv.indexOf('--only');
  const only = at < 0 ? null : (process.argv[at + 1] ?? '').split(',').map(x => /^\d+$/.test(x) ? Number(x) : -1);
  if (only && (only.some(i => !muts[i]) || new Set(only).size !== only.length)) { console.log(`FAIL --only takes different numbers 0..${muts.length - 1}`); process.exit(1); }
  const todo = only ? only.map(i => muts[i]) : muts;
  const DONE = join(out, 'pagewriter-killed.json');
  const key = createHash('sha256').update(src).update(readFileSync(join(import.meta.dirname, 'PwTakeTest.cs'))).update(readFileSync(import.meta.filename)).digest('hex');
  let done: string[] = [];
  try { const d = JSON.parse(readFileSync(DONE, 'utf8')); if (d.key === key) done = d.killed; } catch { /* none or half written: run all */ }
  let k = 0, s = 0, np = 0, eq = 0;
  for (const [name, a, b] of todo) {
    if (EQUIVALENT[name]) { eq++; console.log(`EQUIVALENT ${name}: ${EQUIVALENT[name]}`); continue; }
    if (done.includes(name)) { k++; console.log(`KILLED ${name} (earlier run)`); continue; }
    const t0 = Date.now(), sec = () => `(${((Date.now() - t0) / 1000).toFixed(1)} s)`;
    let t: string;
    try { t = once(src, a, b); } catch (e: any) { np++; console.log(`NOT PROVEN ${name}: ${e.message}`); continue; }
    const r = run(t, '-mut');
    if (r.r === 'killed') { k++; console.log(`KILLED ${name} ${sec()}`); done.push(name); writeFileSync(DONE, JSON.stringify({ key, killed: done })); }
    else if (r.r === 'pass') { s++; console.log(`FAIL mutant survived: ${name} ${sec()}`); }
    else { np++; console.log(`NOT PROVEN ${name} ${sec()}: ${r.why}`); }
  }
  console.log(`${only ? 'mutants (--only, not the full set)' : 'mutants'}: ${k} of ${todo.length} killed, ${s} survived, ${np} not proven, ${eq} equivalent`);
  process.exit(k + eq === todo.length ? 0 : 1);
});
else guarded(() => {
  // the save asks the page writer outside SbPass's sFpoIt test, and warns with the previous save kept
  const sb = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedSaveBarrier.cs'), 'utf8');
  if (!/^ {12}int owed = 0; PwSavePass\(travel, ref owed\);/m.test(sb)
    || !/PwSavePass\(travel, ref broken\); PwSaveLost\(ref lost\);[^\n]*\n\s*if \(broken > 0 \|\| lost > 0\) SgNotice\(\(broken > 0 \? kPwBrokenNotice : kPwLostNotice\) \+ SbCopyText\(SbCopyOld\(travel\)\)\)/.test(sb))
    { console.log('FAIL pagewriter: the save hook is not in CloudedSaveBarrier.cs'); process.exit(1); }
  const r = run(src, '');
  if (r.r !== 'pass') { if (r.why) console.log(`FAIL pagewriter test not run: ${r.why}`); process.exit(1); }
});

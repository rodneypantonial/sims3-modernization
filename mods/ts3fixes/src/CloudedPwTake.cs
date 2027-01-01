#if TS3_PAGEWRITER   // off until the managed records (work package 3) are in: the build compiles every .cs in src
using System;
using System.Collections.Generic;
using System.Text;

namespace Ts3Fixes
{
    // Own lot page writer, one take (docs/handoff/pw-wp5-1231.md). Nothing here calls the game: everything outside goes
    // through IPwGame. Offline-tested with source mutants (tools/selftest/pagewriter/run.ts).
    //
    // A take reads a frozen lot in slices (Open..Seal), a worker packs the file (Pack), and one call checks that nothing
    // changed, releases the identity refs and swaps the page row in (Check..Swap). Then the lot is detached and dropped.
    // At the end of a take nothing is held except the page row, or the ids after a failed undo, which are tried again.
    // A detach or drop that cannot be done ends in Half: the lot is booked as half out, what still stands stays, the row stays.
    public enum PwPhase { Idle, Open, Seed, Native, Managed, Seal, Pack, Check, Release, Confirm, Swap, Undo, Detach, Drop, Half, EaWrite, Compare, End }

    public enum PwEvent
    {
        // answers of a step; More from Poll means "nothing happened"
        // TaskCtx: an object of the page has a script task. EA's record function would end it, so our writer never writes such a lot.
        More, Done, Differs, Refused, Fail, Cap, Unknown, TaskCtx,
        // interrupts. Quit: the world still stands. Load: the old world is gone, its objects must not be touched.
        Save, Load, Travel, Arrive, Enter, PageIn, Family, EditTown, Quit, Household, LotGone
    }

    // how a take ends. Kept: our page has the row. Ea: EA's writer. Retry: the lot stays in, next take after a pause.
    // Half: the lot is half out: our page has the row but objects still stand, or an undo failed and the old page has it.
    public enum PwEnd { None, Kept, Ea, Retry, Stopped, Half }

    public struct PwState
    {
        // Bufs: the sealed buffers are ours (the worker owns them once posted). Job: worker slot and files of this take.
        public const int Records = 1, Native = 2, Bufs = 4, Job = 8, Ids = 16, Row = 32, Live = 64;   // Live: the lot is out and its objects still stand
        public int Held;
        public bool Shadow;      // EA's page is kept, ours is only compared
        public int Drops;        // of this lot, over takes; back to 0 with a written page
        public int TaskHits;     // of this lot: they lengthen the pause but are no drops
        public bool TaskHit;     // of this take, until its undo is done
        public bool Free;        // stopped by a save or a quit: no pause
        public PwEvent Answer;   // shadow: what the final check said
        public PwEnd Ending;
        public int Tries;        // failed calls of the running detach or drop
        public bool Finish;      // interrupted after the swap: detach and drop end in this call
        public bool EaOk;        // outside play, asked before each event; false (unknown too) = in play
    }

    public static class PwCore
    {
        // kDropsToEa: outside play only. kCount: the drop and task counts stop here, so the pause stops at 360 s.
        public const int kDropsToEa = 3, kTries = 3, kCount = 6;

        public static bool IsInterrupt(PwEvent e) { return e >= PwEvent.Save; }

        // These phases never give the game a turn between them, so released ids are never seen by a sim step or a save.
        public static bool OneCall(PwPhase p, bool finish)
        {
            return p == PwPhase.Release || p == PwPhase.Confirm || p == PwPhase.Swap || p == PwPhase.Undo || p == PwPhase.Half
                || finish && (p == PwPhase.Detach || p == PwPhase.Drop);
        }

        // CiReattach returns nothing: refs still held are tried again later, a ref that could not attach is dropped and
        // only counted. Both mean that the lot is not as it was.
        public static PwEvent UndoResult(int heldAfter, long lostBefore, long lostAfter)
        {
            return heldAfter == 0 && lostAfter == lostBefore ? PwEvent.Done : PwEvent.Fail;
        }

        public static int PauseMs(int drops) { int n = Math.Min(drops, kCount); return 10000 * n * n; }

        public static PwPhase Next(PwPhase p, PwEvent e, ref PwState s)
        {
            if (p == PwPhase.End) return p;
            if (IsInterrupt(e)) return p == PwPhase.Idle ? p : Interrupt(p, e, ref s);
            switch (p)
            {
                case PwPhase.Idle:
                    if (e != PwEvent.Done) return p;
                    s.Held = PwState.Records | PwState.Native;   // before the step: a failed open can leave half of it
                    s.Ending = PwEnd.None; s.Answer = PwEvent.More; s.Finish = s.TaskHit = false;
                    return PwPhase.Open;
                case PwPhase.Open:
                    if (e == PwEvent.TaskCtx && (s.Shadow || s.EaOk)) e = PwEvent.Refused;   // known at the start: EA's page does this lot
                    return Slice(p, e, PwPhase.Seed, ref s);
                case PwPhase.Seed: return Slice(p, e, PwPhase.Native, ref s);
                case PwPhase.Native: return Slice(p, e, PwPhase.Managed, ref s);
                case PwPhase.Managed:
                    if (e == PwEvent.Done) s.Held |= PwState.Bufs;
                    return Slice(p, e, PwPhase.Seal, ref s);
                case PwPhase.Seal:
                    if (e == PwEvent.Done) s.Held |= PwState.Job;
                    return Slice(p, e, PwPhase.Pack, ref s);
                case PwPhase.Pack:
                    if (e == PwEvent.More) s.Held &= ~PwState.Bufs;   // the first step posts: from here they are the worker's
                    else if (e == PwEvent.Done && (s.Held & PwState.Bufs) != 0) e = PwEvent.Unknown;
                    return Slice(p, e, PwPhase.Check, ref s);
                case PwPhase.Check:
                    if (s.Shadow && (e == PwEvent.Done || e == PwEvent.Differs))
                    {
                        s.Answer = e;
                        s.Held &= PwState.Job;
                        s.Ending = PwEnd.Ea;
                        return PwPhase.EaWrite;
                    }
                    if (e != PwEvent.Done) return Bad(e, ref s);
                    s.Held |= PwState.Ids;   // before the step: a refused release can leave half of it
                    return PwPhase.Release;
                case PwPhase.Release: return e == PwEvent.Done ? PwPhase.Confirm : Undo(e, ref s);
                case PwPhase.Confirm: return e == PwEvent.Done ? PwPhase.Swap : Undo(e, ref s);
                case PwPhase.Swap:
                    if (e != PwEvent.Done) return Undo(e, ref s);
                    s.Held = PwState.Row | PwState.Live;   // the files are the page now, and the released ids belong to it
                    s.Drops = s.TaskHits = 0; s.Ending = PwEnd.Kept;
                    return PwPhase.Detach;
                case PwPhase.Undo:
                    if (e == PwEvent.Done) s.Held &= ~PwState.Ids;
                    // failed: the lot is in and its ids are not. No booking: owed by Finish, written by nobody until they are back.
                    if (e != PwEvent.Done)
                    {
                        if (s.Drops < kCount) s.Drops++;
                        s.Ending = PwEnd.Half;
                        return PwPhase.End;
                    }
                    if (s.Ending == PwEnd.Stopped) return PwPhase.End;
                    return s.Ending == PwEnd.Retry || !s.EaOk ? Drop(ref s) : PwPhase.EaWrite;   // back in play since the undo began
                // The row is in: nothing goes back from here. No drop without the detach: it would destroy the kept objects too.
                case PwPhase.Detach:
                case PwPhase.Drop:
                    if (e == PwEvent.Done)
                    {
                        s.Tries = 0;
                        if (p == PwPhase.Detach) return PwPhase.Drop;
                        s.Held &= ~PwState.Live;
                        return PwPhase.End;
                    }
                    if (e == PwEvent.More && !s.Finish) return p;
                    // Differs: the lot changed after its page, asking again cannot help
                    if (e != PwEvent.Differs && ++s.Tries < kTries) return p;
                    s.Ending = PwEnd.Half;
                    return PwPhase.Half;
                case PwPhase.Half:   // a failed booking keeps Live: the driver asks again
                    if (e == PwEvent.Done) s.Held &= ~PwState.Live;
                    return PwPhase.End;
                case PwPhase.EaWrite:
                    if (e != PwEvent.Done) return Stop(ref s);
                    s.Drops = s.TaskHits = 0;
                    if ((s.Held & PwState.Job) != 0) return PwPhase.Compare;
                    return PwPhase.End;
                default:   // Compare
                    if (e == PwEvent.More) return p;
                    s.Held = 0;
                    return PwPhase.End;
            }
        }

        static PwPhase Slice(PwPhase p, PwEvent e, PwPhase next, ref PwState s)
        {
            return e == PwEvent.More ? p : e == PwEvent.Done ? next : Bad(e, ref s);
        }

        // Before the release: only our own things to close.
        static PwPhase Bad(PwEvent e, ref PwState s)
        {
            s.Held = 0;
            s.TaskHit = e == PwEvent.TaskCtx;
            if (Drops(e) || !s.Shadow && !s.EaOk) return Drop(ref s);   // in play EA's writer is never the way out
            s.Ending = PwEnd.Ea;
            return PwPhase.EaWrite;
        }

        static bool Drops(PwEvent e) { return e == PwEvent.Differs || e == PwEvent.Fail || e == PwEvent.Cap || e == PwEvent.TaskCtx; }

        static PwPhase Drop(ref PwState s)
        {
            // a task is no drop: in play the lot waits it out. Outside play it goes to EA's writer at the next start, and at the third hit
            // for a task that only shows up later.
            if (!s.Shadow && s.TaskHit)
            {
                if (s.TaskHits < kCount) s.TaskHits++;
                if (s.TaskHits < kDropsToEa || !s.EaOk) { s.Ending = PwEnd.Retry; return PwPhase.End; }
            }
            else if (!s.Shadow)
            {
                if (s.Drops < kCount) s.Drops++;
                if (s.Drops < kDropsToEa || !s.EaOk) { s.Ending = PwEnd.Retry; return PwPhase.End; }
            }
            s.Ending = PwEnd.Ea;   // shadow: today's path goes on, our failure must not keep the lot in
            return PwPhase.EaWrite;
        }

        static PwPhase Undo(PwEvent e, ref PwState s)
        {
            s.Held &= PwState.Ids;
            s.TaskHit = e == PwEvent.TaskCtx;
            s.Ending = Drops(e) || !s.EaOk ? PwEnd.Retry : PwEnd.Ea;
            return PwPhase.Undo;
        }

        static PwPhase Stop(ref PwState s)
        {
            s.Held &= PwState.Ids;
            s.Ending = PwEnd.Stopped;
            return s.Held != 0 ? PwPhase.Undo : PwPhase.End;
        }

        static PwPhase Interrupt(PwPhase p, PwEvent e, ref PwState s)
        {
            s.Free |= e == PwEvent.Save || e == PwEvent.Quit;
            if (p == PwPhase.Detach || p == PwPhase.Drop || p == PwPhase.Half)
            {
                if (e == PwEvent.Quit || e == PwEvent.Load) { s.Held &= PwState.Row; return PwPhase.End; }   // no Destroy while the world goes down
                s.Finish = true;
                return p;
            }
            if (e == PwEvent.Load) { s.Held = 0; s.Ending = PwEnd.Stopped; return PwPhase.End; }   // the ids were the old world's
            if (p == PwPhase.Compare) { s.Held = 0; return PwPhase.End; }   // EA's page stays
            return Stop(ref s);
        }
    }

    public struct PwFacts { public int Objects; public bool Animal, Nobj, ExtSim, QuietMiss; }

    // Everything a take needs from outside. Steps answer with a step event; every closer must stand a second call and a
    // half-opened thing. A throw counts as Unknown.
    public interface IPwGame
    {
        long LiveMs();                       // time in which takes could run: not paused, no save
        bool Exempt(ulong lot);              // household, selected or unknown scope
        // true only when the game knows it: loading screen, save, travel, quit. Unknown = false. Only then may EA's writer take over.
        bool OutOfPlay();
        PwEvent Poll(ulong lot);             // More, or what happened to the lot since the last step (household, dirty, gone)
        PwEvent Slice(PwPhase p, ulong lot); // Open, Seed, Native, Managed, Seal
        // take: names the worker slot of a running take, nothing else. It is never used twice in one game process, but starts again
        // with the next one, so it must not be part of a file name: files are named by lot and generation.
        void Named(int take);                // before the first Slice of a take
        bool PackPost(int take);             // false: the buffers are still the take's
        PwEvent PackPoll(int take);
        PwEvent Check(ulong lot);            // commit gates and the final compare
        PwEvent Release(ulong lot);
        PwEvent Confirm(ulong lot);
        PwEvent Swap(int take, ulong lot);
        // Detach, Drop: now = all of it in this call. Anything but Done (and More without now) is a failed try and is asked again, so both
        // go on where they stopped. Differs: the lot is not as its page says, answered on every call, nothing touched.
        PwEvent Detach(ulong lot, bool now);
        PwEvent Drop(ulong lot, bool now);
        // Books the lot as half out (as RcDropThrew does): what stands stays, a page-in brings only what is missing. Stands a second call.
        bool HalfOut(ulong lot);
        PwEvent Compare(int take, out string cause);   // cause: named reason of a difference, else null
        PwFacts Facts(ulong lot);
        void Tasks(ulong lot, out int ctx, out int ended);   // shadow: script tasks of the page's objects before EA's write, and gone after it; below 0 = not known
        void Reattach(ulong lot);
        int IdsHeld(ulong lot);
        long IdsLost();
        bool LotOut(ulong lot);
        void CloseRecords();
        void CloseNative();
        void FreeBuffers();
        void PackCancel(int take);           // slot of that take and the files it wrote itself; a take without a live slot, or one swapped in: nothing
        void Log(string line);
    }

    // Single take driver, sim thread only.
    public sealed class PwTakeRun
    {
        // under the frozen steps' cap (FrozenPageOutCore.kCapUs, 30 s): the take ends as its own Cap and is counted, not as a cancel
        public const int kTakeMs = 25000, kDropMs = 15000, kOwedMs = 1000, kOwedMaxMs = 60000;
        struct Wait { public int Drops, Hits; public long Until; }

        readonly IPwGame G;
        public readonly PwCounts Counts;
        readonly Dictionary<ulong, Wait> mWait = new Dictionary<ulong, Wait>();
        readonly Dictionary<ulong, long> mOwed = new Dictionary<ulong, long>();   // lot, live time of the next try
        readonly Dictionary<ulong, long> mGap = new Dictionary<ulong, long>();    // lot, pause after its last failed try
        readonly Dictionary<ulong, long> mHalf = new Dictionary<ulong, long>();   // half out and not booked yet: live time of the next try
        readonly List<ulong> mLost = new List<ulong>();   // an undo lost a ref: a page-in makes these whole, or a save or trip with no id held
        static int sTake;   // over all runners of the process: the worker slots outlive a runner
        PwPhase mP;
        PwState mS;
        ulong mLot;
        int mTake, mCtx, mEnded;
        long mStart;
        bool mIn;
        int mUnclosed;      // held bits of the last take whose closer threw
        long mCloseAt, mCloseGap;   // next try of those, 0 = at once
        PwEvent mPend;      // interrupt that came from inside a step; More = none
        PwFacts mFacts;
        string mCause, mTakeWhy;          // why the running take left its path
        string mWhy;                      // why the last Begin said no, and for which lot
        ulong mWhyLot;
        public int CloseErrors;
        public int LostRefs;   // lots a save or trip mended with a ref lost: the adapter warns and copies

        public PwTakeRun(IPwGame g, PwCounts counts) { G = g; Counts = counts; }

        public PwPhase Phase { get { return mP; } }
        public ulong Lot { get { return mP == PwPhase.Idle ? 0 : mLot; } }
        public int Held { get { return mS.Held; } }
        public PwEnd LastEnd { get { return mS.Ending; } }
        public string Why { get { return mWhy; } }
        public int Owed { get { return mOwed.Count; } }
        public int HalfOwed { get { return mHalf.Count; } }
        public bool Unclosed { get { return mUnclosed != 0; } }   // something of a take is still open: no writer may start

        // false: no take, Why says the reason and the lot stays in (shadow: the caller runs EA's writer as
        // today, unless Broken(lot): then no writer may write it).
        public bool Begin(ulong lot, bool shadow)
        {
            string no = null;
            if (mIn || mP != PwPhase.Idle) no = "busy";
            else
            {
                Wait w;
                mWait.TryGetValue(lot, out w);
                try
                {
                    CloseAgain();
                    if (mUnclosed != 0) no = "unclosed";
                    else if (G.Exempt(lot)) no = "household";
                    else if (mHalf.ContainsKey(lot)) no = "half-out";
                    else if (mOwed.ContainsKey(lot) && (G.LiveMs() < mOwed[lot] || !PayNow(lot))) no = "ids-owed";
                    else if (!shadow && G.LiveMs() < w.Until) no = "pause";
                    else { mFacts = G.Facts(lot); mStart = G.LiveMs(); }
                }
                catch (Exception ex) { no = "begin-" + ex.GetType().Name; }
                if (no == null)
                {
                    mLot = lot; mTake = ++sTake; G.Named(mTake); mCause = null; mTakeWhy = shadow ? "shadow" : null;
                    mS = new PwState();
                    mS.Shadow = shadow;
                    mS.Drops = w.Drops; mS.TaskHits = w.Hits;
                    mP = PwCore.Next(PwPhase.Idle, PwEvent.Done, ref mS);
                }
            }
            mWhy = no; mWhyLot = lot;
            return no == null;
        }

        // ms until Begin of this lot can say yes, 0 = ask now. Changes nothing: the adapter asks before it freezes the lot.
        public long WaitMs(ulong lot, bool shadow)
        {
            try
            {
                long now = G.LiveMs(), ms = 0, at;
                Wait w;
                if (!shadow && mWait.TryGetValue(lot, out w)) ms = Math.Max(ms, w.Until - now);
                if (mOwed.TryGetValue(lot, out at)) ms = Math.Max(ms, Math.Max(1, at - now));
                if (mHalf.TryGetValue(lot, out at)) ms = Math.Max(ms, Math.Max(1, at - now));
                if (mUnclosed != 0) ms = Math.Max(ms, mCloseAt - now);
                if (mIn || mP != PwPhase.Idle) ms = Math.Max(ms, 1);   // busy: not now
                return ms;
            }
            catch (Exception ex) { Threw(ex); return kOwedMs; }
        }

        // One slice, or the whole final part. In phase EaWrite the caller runs EA's writer from its gates on and calls
        // EaDone in a finally; a Step instead means that it gave up.
        public void Step()
        {
            if (mIn) return;
            CloseAgain();
            PayHalf(false);
            if (mOwed.Count != 0) PayAll(false);
            if (mP == PwPhase.Idle) return;
            PwEvent e = PwEvent.More;
            mIn = true;
            try { e = G.Poll(mLot); } catch (Exception ex) { e = Threw(ex); }
            // after the swap only an interrupt stands in for the step: a detach or drop must really run
            if (mP == PwPhase.Detach || mP == PwPhase.Drop) { if (!PwCore.IsInterrupt(e)) e = PwEvent.More; }
            if (e == PwEvent.More) { try { e = Do(); } catch (Exception ex) { e = Threw(ex); } }
            else if (!PwCore.IsInterrupt(e)) e = PwEvent.Unknown;
            Drive(e);
        }

        // a page-in brought the objects back. Owed ids stay owed, tried at the next step: only IdsHeld 0 ends that.
        public void Whole(ulong lot) { mGap.Remove(lot); mLost.Remove(lot); mHalf.Remove(lot); if (mOwed.ContainsKey(lot)) mOwed[lot] = 0; }
        // true: no writer may write this lot. EA's writer asks this too.
        public bool Broken(ulong lot) { return mOwed.ContainsKey(lot) || mHalf.ContainsKey(lot) || mP == PwPhase.Half && lot == mLot; }

        // lot 0 = every lot. Never waits: when it returns the take is over, or it is when the step it came from returns.
        public void Abort(ulong lot, PwEvent why)
        {
            if (!PwCore.IsInterrupt(why)) return;
            if (lot != 0 && lot != mLot) return;
            if (mIn)
            {
                if (mPend == PwEvent.More || Rank(why) > Rank(mPend)) mPend = why;
                return;
            }
            if (mP != PwPhase.Idle) Drive(why);
            if (why != PwEvent.Load && why != PwEvent.Quit)
            {
                PayHalf(true);   // a save must find the booking
                PayAll(true, why == PwEvent.Save || why == PwEvent.Travel);   // and every id that can be taken back
            }
            if (why == PwEvent.Load) Forget();
        }

        // the freeze ran out of wall time before kTakeMs of live time did (below about 10 fps): the take's own Cap, counted as a drop.
        // false: nothing to end here; after the swap the caller's interrupt finishes the drop
        public bool Expire()
        {
            if (mIn || mP < PwPhase.Open || mP > PwPhase.Check) return false;
            Drive(PwEvent.Cap);
            return true;
        }

        // which of two interrupts from inside one step is kept: a save or a trip finishes the drop, a quit would skip it
        static int Rank(PwEvent e)
        {
            return e == PwEvent.Load ? 3 : e == PwEvent.Save || e == PwEvent.Travel ? 2 : e == PwEvent.Quit ? 1 : 0;
        }

        // Every page that EA's writer wrote or refused, also outside a take.
        public void EaDone(ulong lot, bool ok)
        {
            bool mine = !mIn && mP != PwPhase.Idle && lot == mLot;
            Say("pw-ea lot=0x" + lot.ToString("X16") + " ok=" + (ok ? 1 : 0) + " why=" + ((mine ? mTakeWhy : lot == mWhyLot ? mWhy : null) ?? "not-asked"));
            // inside one of our steps: kept for when it returns
            if (mIn && ok && lot == mLot && mP != PwPhase.Idle && mP != PwPhase.Compare && mPend == PwEvent.More) mPend = PwEvent.LotGone;
            if (!mine) return;
            if (mP == PwPhase.EaWrite) Drive(ok ? PwEvent.Done : PwEvent.Fail);
            else if (ok && mP != PwPhase.Compare) Drive(PwEvent.LotGone);   // another way took the lot out under us
        }

        void Drive(PwEvent e)
        {
            mIn = true;
            bool load = false, save = false;
            try
            {
                for (;;)
                {
                    load |= e == PwEvent.Load;
                    Apply(e);
                    if (mPend != PwEvent.More && mP == PwPhase.Release) mS.Held &= ~PwState.Ids;   // it has not run
                    if (mPend != PwEvent.More) { e = mPend; mPend = PwEvent.More; save |= e == PwEvent.Save || e == PwEvent.Travel; if (mP != PwPhase.Idle) continue; load |= e == PwEvent.Load; }
                    if (mP == PwPhase.Idle || !PwCore.OneCall(mP, mS.Finish)) break;
                    try { e = Do(); } catch (Exception ex) { e = Threw(ex); }
                }
            }
            finally { mIn = false; }
            if (load) Forget();
            // a save from inside a step: Abort returned before it could pay
            else if (save) { PayHalf(true); PayAll(true, true); }
        }

        PwEvent Do()
        {
            if ((mP < PwPhase.Check || mP == PwPhase.Compare) && G.LiveMs() - mStart > kTakeMs) return PwEvent.Cap;
            if (mP == PwPhase.Detach || mP == PwPhase.Drop)
            {
                bool over = true;   // no clock: do not wait for one
                try { over = G.LiveMs() - mStart > kTakeMs + kDropMs; } catch (Exception ex) { Threw(ex); }
                if (over) mS.Finish = true;   // the rest in this call
            }
            PwEvent e;
            switch (mP)
            {
                case PwPhase.Pack:
                    if ((mS.Held & PwState.Bufs) == 0) e = G.PackPoll(mTake);
                    else e = G.PackPost(mTake) ? PwEvent.More : PwEvent.Refused;
                    break;
                case PwPhase.Check: e = G.Check(mLot); break;
                case PwPhase.Release: e = G.Release(mLot); break;
                case PwPhase.Confirm: e = G.Confirm(mLot); break;
                case PwPhase.Swap: e = G.Swap(mTake, mLot); break;
                case PwPhase.Undo: e = G.LotOut(mLot) ? PwEvent.Done : Reattach(mLot); break;   // out: the refs are its page's
                case PwPhase.Detach: e = G.Detach(mLot, mS.Finish); break;
                case PwPhase.Drop: e = G.Drop(mLot, mS.Finish); break;
                case PwPhase.Half: e = G.HalfOut(mLot) ? PwEvent.Done : PwEvent.Fail; break;
                case PwPhase.EaWrite: e = PwEvent.Fail; break;
                case PwPhase.Compare:
                    mFacts.QuietMiss |= G.Facts(mLot).QuietMiss;   // EA's writer ran since the begin
                    G.Tasks(mLot, out mCtx, out mEnded); e = G.Compare(mTake, out mCause); break;
                default: e = G.Slice(mP, mLot); break;
            }
            return PwCore.IsInterrupt(e) ? PwEvent.Unknown : e;
        }

        PwEvent Threw(Exception ex) { Say("pw-throw phase=" + mP + " " + ex.GetType().Name + ": " + ex.Message); return PwEvent.Unknown; }

        void Apply(PwEvent e)
        {
            PwPhase was = mP;
            int had = mS.Held;
            mS.EaOk = false;
            try { mS.EaOk = G.OutOfPlay(); } catch (Exception ex) { Threw(ex); }
            mP = PwCore.Next(was, e, ref mS);
            int gone = had & ~mS.Held;
            bool posted = was == PwPhase.Pack && e == PwEvent.More, swapped = was == PwPhase.Swap && e == PwEvent.Done;
            if ((gone & PwState.Job) != 0 && !swapped) Close(PwState.Job);
            if ((gone & PwState.Bufs) != 0 && !posted) Close(PwState.Bufs);
            if ((gone & PwState.Native) != 0) Close(PwState.Native);
            if ((gone & PwState.Records) != 0) Close(PwState.Records);
            if (mP != was && e != PwEvent.Done) mTakeWhy = was + "-" + e;
            if (was == PwPhase.Compare && (e == PwEvent.Done || e == PwEvent.Differs) && mPend == PwEvent.More)
                Counts.Shadow(mLot, mS.Answer == PwEvent.Differs, e == PwEvent.Done, mCause, mFacts, mCtx, mEnded);
            if (mP == PwPhase.Compare && was != mP) try { mStart = G.LiveMs(); } catch (Exception ex) { Threw(ex); }   // its own kTakeMs
            if (mP == PwPhase.End) Finish(was, e);
        }

        // each on its own: one that throws must not leave the others open
        void Close(int what)
        {
            try
            {
                if (what == PwState.Job) G.PackCancel(mTake);
                else if (what == PwState.Bufs) G.FreeBuffers();
                else if (what == PwState.Native) G.CloseNative();
                else G.CloseRecords();
            }
            catch (Exception ex) { CloseErrors++; mUnclosed |= what; Threw(ex); }
        }

        // only the last take's: Begin refuses until they are closed
        void CloseAgain()
        {
            int left = mUnclosed;
            if (left == 0) return;
            long now = 0;
            try { now = G.LiveMs(); if (now < mCloseAt) return; } catch (Exception ex) { Threw(ex); }   // no clock: try
            mUnclosed = 0;
            for (int bit = 1; left != 0; bit <<= 1)
                if ((left & bit) != 0) { left &= ~bit; Close(bit); }
            if (mUnclosed == 0) { mCloseAt = mCloseGap = 0; return; }
            mCloseGap = Math.Max(kOwedMs, Math.Min(mCloseGap * 2, kOwedMaxMs));
            mCloseAt = now + mCloseGap;
        }

        void Finish(PwPhase was, PwEvent e)
        {
            long now = 0;
            try { now = G.LiveMs(); } catch (Exception ex) { Threw(ex); }
            if ((mS.Held & PwState.Ids) != 0) mOwed[mLot] = now;
            if ((mS.Held & PwState.Live) != 0 && !mHalf.ContainsKey(mLot)) mHalf.Add(mLot, now + Gap(mLot));
            // stopped by the world: the same event is likely to stop the next take too
            bool stopped = mS.Ending == PwEnd.Stopped && !mS.Shadow && !mS.Free;
            if (mS.Drops + mS.TaskHits == 0 && !stopped) mWait.Remove(mLot);
            else
            {
                Wait w;
                mWait.TryGetValue(mLot, out w);
                if (mS.Ending == PwEnd.Retry || mS.Ending == PwEnd.Half) w.Until = now + PwCore.PauseMs(mS.Drops + mS.TaskHits);
                else if (stopped) w.Until = Math.Max(w.Until, now + PwCore.PauseMs(1));
                w.Drops = mS.Drops; w.Hits = mS.TaskHits;
                mWait[mLot] = w;
            }
            Say("pw-take lot=0x" + mLot.ToString("X16") + " take=" + mTake + " objs=" + mFacts.Objects + " shadow=" + (mS.Shadow ? 1 : 0)
                + " end=" + mS.Ending + " at=" + was + " by=" + e + " check=" + mS.Answer + " drops=" + mS.Drops + " held=" + mS.Held
                + (was == PwPhase.Compare ? " equal=" + (e == PwEvent.Done ? "1" : e == PwEvent.Differs ? "0" : "-") + " cause=" + (mCause ?? "-") + " task-ctx=" + mCtx + " task-ended=" + mEnded : ""));
            mP = PwPhase.Idle;
        }

        PwEvent Reattach(ulong lot)
        {
            long lost = G.IdsLost();
            try { G.Reattach(lot); }
            finally { if (G.IdsLost() != lost && !mLost.Contains(lot)) mLost.Add(lot); }
            return PwCore.UndoResult(G.IdsHeld(lot), lost, G.IdsLost());
        }

        // true: whole again. Only a failed undo owes ids.
        bool PayOwed(ulong lot, bool saving)
        {
            bool paid = false;
            try
            {
                paid = Reattach(lot) == PwEvent.Done && !mLost.Contains(lot);
                // a lost ref cannot be attached again: with no id held the save writes the lot rather than leave its page old
                if (!paid && saving && mLost.Contains(lot) && G.IdsHeld(lot) == 0)
                {
                    paid = true; mLost.Remove(lot); LostRefs++;
                    Say("pw-lost-ref lot=0x" + lot.ToString("X16"));
                }
            }
            catch (Exception ex) { paid = false; Threw(ex); }
            if (paid) { mOwed.Remove(lot); mGap.Remove(lot); }
            else
            {
                // no give up and never EA's writer: asked less often
                long gap = Gap(lot);
                mOwed[lot] = G.LiveMs() + gap;
            }
            return paid;
        }

        // the pause after one more failed try of this lot
        long Gap(ulong lot)
        {
            long gap;
            mGap.TryGetValue(lot, out gap);
            return mGap[lot] = Math.Max(kOwedMs, Math.Min(gap * 2, kOwedMaxMs));
        }

        // a lot that is in again needs no booking
        void PayHalf(bool all)
        {
            if (mHalf.Count == 0) return;
            mIn = true;
            try
            {
                foreach (ulong lot in new List<ulong>(mHalf.Keys))
                {
                    try
                    {
                        bool done = !G.LotOut(lot);
                        if (!done && (all || G.LiveMs() >= mHalf[lot]))
                        {
                            try { done = G.HalfOut(lot); } catch (Exception ex) { Threw(ex); }
                            if (!done) mHalf[lot] = G.LiveMs() + Gap(lot);
                        }
                        if (done) { mHalf.Remove(lot); mGap.Remove(lot); }
                    }
                    catch (Exception ex) { Threw(ex); }
                    if (WorldGoes()) break;
                }
            }
            finally { mIn = false; }
            Pended();
        }

        bool WorldGoes() { return mPend == PwEvent.Load || mPend == PwEvent.Quit; }

        // an interrupt that came from inside a pay call: handled now, not by the next take
        bool Pended()
        {
            PwEvent e = mPend;
            if (e == PwEvent.More) return false;
            mPend = PwEvent.More;
            Abort(0, e);
            return true;
        }

        // for Begin: an interrupt refuses the take
        bool PayNow(ulong lot)
        {
            bool paid;
            mIn = true;
            try { paid = PayOwed(lot, false); }
            finally { mIn = false; }
            return !Pended() && paid;
        }

        void PayAll(bool all, bool saving = false)
        {
            mIn = true;
            try
            {
                long now = G.LiveMs();
                foreach (ulong lot in new List<ulong>(mOwed.Keys))
                {
                    if (all || now >= mOwed[lot]) PayOwed(lot, saving);
                    if (WorldGoes()) break;
                }
            }
            catch (Exception ex) { Threw(ex); }
            finally { mIn = false; }
            Pended();
        }

        void Forget() { mHalf.Clear(); mOwed.Clear(); mGap.Clear(); mLost.Clear(); mWait.Clear(); mWhy = null; mWhyLot = 0; }

        void Say(string line) { try { G.Log(line); } catch { } }
    }

    // Numbers that decide when our page may be kept (design section 5). One sidecar text per exe: both must be ready.
    public sealed class PwCounts
    {
        public const string kHead = "pagewriter-counts 1";
        static readonly string[] kNames = { "takes", "big", "animal", "nobj", "extsim", "pagedin", "named", "changed", "resets", "quiet" };
        public int Takes, Big, Animal, Nobj, ExtSim, PagedIn;   // back to 0 by an unequal page without a named cause
        public int Named, Changed, Resets;                      // log only
        public int Quiet;                                       // takes since the last native change with a quiet stamp
        readonly Dictionary<ulong, bool> mLots = new Dictionary<ulong, bool>();
        public int Lots { get { return mLots.Count; } }

        // changed: the final check saw a change, so the page may differ and proves nothing.
        public void Shadow(ulong lot, bool changed, bool equal, string cause, PwFacts f, int taskCtx, int taskEnded)
        {
            if (taskCtx != 0 || taskEnded != 0) { Quiet = 0; Zero(); return; }   // never excused, whatever the pages say
            Quiet = f.QuietMiss ? 0 : Quiet + 1;
            if (changed) { Changed++; return; }
            if (!equal)
            {
                if (!string.IsNullOrEmpty(cause)) { Named++; return; }
                Zero();
                return;
            }
            Takes++;
            mLots[lot] = true;
            if (f.Objects >= 700) Big++;
            if (f.Animal) Animal++;
            if (f.Nobj) Nobj++;
            if (f.ExtSim) ExtSim++;
        }

        // one of our own pages came in again after a restart
        public void Paged(bool equal) { if (equal) PagedIn++; else Zero(); }

        void Zero() { Takes = Big = Animal = Nobj = ExtSim = PagedIn = 0; mLots.Clear(); Resets++; }

        public bool QuietReady() { return Quiet >= 2000; }

        int[] Values() { return new int[] { Takes, Big, Animal, Nobj, ExtSim, PagedIn, Named, Changed, Resets, Quiet }; }

        public string Save()
        {
            StringBuilder b = new StringBuilder(kHead).Append('\n');
            int[] v = Values();
            for (int i = 0; i < v.Length; i++) b.Append(kNames[i]).Append('=').Append(v[i]).Append('\n');
            foreach (ulong lot in mLots.Keys) b.Append("lot=").Append(lot).Append('\n');
            return b.Append("end\n").ToString();
        }

        // Anything damaged, cut off or of another version starts at 0: more shadow runs, never a page kept too early.
        public static PwCounts Parse(string text)
        {
            string[] l = (text ?? "").Replace("\r", "").Split('\n');
            PwCounts c = new PwCounts();
            int n = kNames.Length;
            if (l.Length < n + 3 || l[0] != kHead || l[l.Length - 2] != "end" || l[l.Length - 1] != "") return c;
            int[] v = new int[n];
            for (int i = 0; i < n; i++)
            {
                string k = kNames[i] + "=";
                if (!l[i + 1].StartsWith(k, StringComparison.Ordinal) || !int.TryParse(l[i + 1].Substring(k.Length), out v[i]) || v[i] < 0) return new PwCounts();
            }
            for (int i = n + 1; i < l.Length - 2; i++)
            {
                ulong lot;
                if (!l[i].StartsWith("lot=", StringComparison.Ordinal) || !ulong.TryParse(l[i].Substring(4), out lot)) return new PwCounts();
                c.mLots[lot] = true;
            }
            c.Takes = v[0]; c.Big = v[1]; c.Animal = v[2]; c.Nobj = v[3]; c.ExtSim = v[4]; c.PagedIn = v[5];
            c.Named = v[6]; c.Changed = v[7]; c.Resets = v[8]; c.Quiet = v[9];
            return c;
        }
    }
}
#endif

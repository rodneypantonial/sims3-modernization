using System;
using System.Collections.Generic;
using System.Threading;
using Ts3Fixes;

// A small world behind IPwGame: it notes what is open and shouts when the take breaks a rule.
class World : IPwGame
{
    public PwTakeRun T;
    public Dictionary<PwPhase, PwEvent> Say = new Dictionary<PwPhase, PwEvent>();
    public PwPhase At = PwPhase.End, ThrowAt = PwPhase.End; public PwEvent Inside;   // interrupt from inside that step
    public PwEvent Inside2; public bool EaIn;   // a second one; or EA's writer reports the lot from inside that step
    public bool Rec, Nat, Bufs, Job, Released, Row, OldPage = true, Out, Ex, PostNo, CloseThrow, Slow, Posted, PollThrow, LiveThrow, Live, DetachOk, Down;   // Live: out with objects still standing; Down: quit or load
    public int UndoMode;             // 0 whole, 1 stays held, 2 dropped, 3 throws
    public bool BackInPlay;          // play comes back while the reattach runs
    public bool AwayInUndo;          // play ends while the reattach runs
    public PwEvent InPay;            // interrupt from inside a reattach or a booking
    void Pay() { if (InPay != PwEvent.More) { PwEvent i = InPay; InPay = PwEvent.More; T.Abort(0, i); } }
    public long Now, Lost; public int Polls, Calls, Undos, Detached, Dropped; public int LastTake, JobTake;
    public PwEvent Happened = PwEvent.More; public string Cause; public PwFacts F = new PwFacts();
    public List<string> Lines = new List<string>(), Bad = new List<string>();
    public bool Dead;                // after Load: no old object may be touched
    int mMore; PwPhase mLast = PwPhase.End;

    PwEvent Ans(PwPhase p)
    {
        Calls++;
        if (Calls > 10000) { Console.WriteLine("FAIL a step is asked for ever: " + p); Environment.Exit(1); }   // the loop inside one call has no other end
        if (T.Phase != p) Bad.Add("asked " + p + " in " + T.Phase);
        if (Dead) Bad.Add("old world touched in " + p);
        if (At == p && EaIn) { At = PwPhase.End; Out = true; T.EaDone(0x6C11000000000001UL, true); }
        if (At == p) { PwEvent i = Inside; At = PwPhase.End; T.Abort(0, i); if (Inside2 != PwEvent.More) T.Abort(0, Inside2); if (T.Phase != p) Bad.Add("inner abort changed the phase in " + p); }
        if (ThrowAt == p) throw new InvalidOperationException("planted");
        if (Slow && mLast != p) { mLast = p; mMore++; return PwEvent.More; }
        PwEvent e; return Say.TryGetValue(p, out e) ? e : PwEvent.Done;
    }
    public int HalfMode, Halves;     // 1 refused, 2 throws
    public long LiveMs() { if (LiveThrow) throw new InvalidOperationException("clock"); return Now; }
    public bool Exempt(ulong lot) { return Ex; }
    public bool Away, AwayThrow;     // outside play
    public bool OutOfPlay() { if (AwayThrow) throw new InvalidOperationException("away"); return Away; }
    public PwEvent Poll(ulong lot) { Polls++; if (PollThrow) throw new InvalidOperationException("poll"); return Happened; }
    public void Named(int take) { }
    public PwEvent Slice(PwPhase p, ulong lot)
    {
        if (p == PwPhase.Open) { Rec = Nat = true; Posted = false; }
        if (p == PwPhase.Seal) Bufs = true;
        return Ans(p);
    }
    public bool PackPost(int take)
    {
        JobTake = take; if (Job) Bad.Add("posted twice");
        Job = true; if (PostNo) return false;
        if (!Bufs) Bad.Add("posted without buffers");
        Bufs = false; Posted = true; return true;
    }
    public PwEvent PackPoll(int take) { return Ans(PwPhase.Pack); }
    public PwEvent Check(ulong lot) { if (!Rec || !Nat) Bad.Add("check without records"); return Ans(PwPhase.Check); }
    public PwEvent Release(ulong lot) { Released = true; return Ans(PwPhase.Release); }
    public PwEvent Confirm(ulong lot) { return Ans(PwPhase.Confirm); }
    public PwEvent Swap(int take, ulong lot)
    {
        PwEvent e = Ans(PwPhase.Swap);
        if (e == PwEvent.Done) { if (!Released || !Job) Bad.Add("swap without ids or files"); Row = true; Out = Live = true; DetachOk = false; LastTake = take; }
        return e;
    }
    public PwEvent Detach(ulong lot, bool now) { if (!Row) Bad.Add("detach without row"); Detached++; PwEvent e = Ans(PwPhase.Detach); if (e == PwEvent.Done) DetachOk = true; return e; }
    public PwEvent Drop(ulong lot, bool now) { if (!Row) Bad.Add("drop without row"); if (!DetachOk) Bad.Add("drop without the detach"); Dropped++; PwEvent e = Ans(PwPhase.Drop); if (e == PwEvent.Done) Live = false; return e; }
    public bool HalfOut(ulong lot)
    {
        Pay(); Halves++; if (!(Row && Out)) Bad.Add("booking of a lot that is in"); if (Dead) Bad.Add("booking in a new world");
        if (HalfMode == 2) throw new InvalidOperationException("half"); if (HalfMode == 1) return false;
        Live = false; return true;
    }
    public PwEvent Compare(int take, out string cause) { cause = Cause; if (!Job) Bad.Add("compare without files"); return Ans(PwPhase.Compare); }
    public int Ctx, Ended;
    public void Tasks(ulong lot, out int ctx, out int ended) { ctx = Ctx; ended = Ended; }
    public PwFacts Facts(ulong lot) { return F; }
    public void Reattach(ulong lot)
    {
        Undos++; Pay();
        if (BackInPlay) Away = false;
        if (AwayInUndo) Away = true;
        if (Row) Bad.Add("reattach after the swap");
        if (Dead) Bad.Add("reattach in a new world");
        if (UndoMode == 3) throw new InvalidOperationException("undo");
        if ((UndoMode == 2 || UndoMode == 4) && Released) Lost++;   // 4: a ref lost and ids still held
        if (UndoMode != 1 && UndoMode != 4) Released = false;
    }
    public int IdsHeld(ulong lot) { return Released ? 3 : 0; }
    public long IdsLost() { return Lost; }
    public bool LotOut(ulong lot) { return Out; }
    public int Closes;
    public void CloseRecords() { Closes++; Rec = false; if (CloseThrow) throw new InvalidOperationException("close"); }
    public void CloseNative() { Closes++; Nat = false; if (CloseThrow) throw new InvalidOperationException("close"); }
    public void FreeBuffers() { if (Posted) Bad.Add("freed buffers the worker owns"); Bufs = false; if (CloseThrow) throw new InvalidOperationException("close"); }
    public void PackCancel(int take)
    {
        if (Row && take == LastTake) { OldPage = false; Bad.Add("deleted the page in use"); }
        if (JobTake != 0 && Job && take != JobTake) Bad.Add("cancelled another take");
        Job = false; if (CloseThrow) throw new InvalidOperationException("close");
    }
    public void Log(string line) { Lines.Add(line); }
}

static class PwTakeTest
{
    static int sFail, sChecks;
    static void Ok(bool ok, string what) { sChecks++; if (!ok) { if (sFail++ < 12) Console.WriteLine("FAIL " + what); if (sFail >= 500) Environment.Exit(1); } }   // a broken take can loop for ever
    static readonly PwEvent[] Steps = { PwEvent.More, PwEvent.Done, PwEvent.Differs, PwEvent.Refused, PwEvent.Fail, PwEvent.Cap, PwEvent.Unknown, PwEvent.TaskCtx };
    static readonly PwEvent[] Ints = { PwEvent.Save, PwEvent.Load, PwEvent.Travel, PwEvent.Arrive, PwEvent.Enter, PwEvent.PageIn, PwEvent.Family, PwEvent.EditTown, PwEvent.Quit, PwEvent.Household, PwEvent.LotGone };
    const ulong L = 0x6C11000000000001UL, L2 = 0x6C11000000000002UL;

    static World New() { World w = new World(); w.Away = true; w.T = new PwTakeRun(w, new PwCounts()); return w; }
    static void Clean(World w, string n, bool idsMay, bool worldGone = false)
    {
        Ok(w.T.Phase == PwPhase.Idle, n + ": take over, is " + w.T.Phase);
        Ok(!w.Rec && !w.Nat, n + ": records or native still open");
        Ok(!w.Bufs, n + ": buffers leaked");
        Ok(w.Row || !w.Job, n + ": files or worker slot left");
        Ok(!w.Live || w.Down || w.T.HalfOwed == 1, n + ": out with live objects and nobody knows");
        Ok(w.OldPage, n + ": last good page deleted");
        Ok(!w.Released || w.Row || w.Out || worldGone || idsMay && w.T.Owed == 1, n + ": ids left released, owed=" + w.T.Owed);
        Ok(w.Bad.Count == 0, n + ": " + (w.Bad.Count > 0 ? w.Bad[0] : ""));
    }
    // to the start of phase p, false when the take cannot rest there
    static bool To(World w, PwPhase p)
    {
        for (int i = 0; i < 60 && w.T.Phase != p; i++)
        {
            if (w.T.Phase == PwPhase.Idle) return false;
            if (w.T.Phase == PwPhase.EaWrite) w.T.EaDone(L, true); else w.T.Step();
        }
        return w.T.Phase == p;
    }
    static void Finish(World w, bool ea)
    {
        for (int i = 0; i < 80 && w.T.Phase != PwPhase.Idle; i++)
        {
            if (w.T.Phase == PwPhase.EaWrite && ea) { w.Out = true; w.T.EaDone(L, true); }
            else { w.Now += 1500; w.T.Step(); }
        }
    }

    // one take to its end; true when EA's writer was asked
    static bool RunPlay(World w, bool shadow)
    {
        bool ea = false;
        if (!w.T.Begin(L, shadow)) return false;
        for (int i = 0; i < 80 && w.T.Phase != PwPhase.Idle; i++)
        {
            if (w.T.Phase == PwPhase.EaWrite) { ea = true; w.Out = true; w.T.EaDone(L, true); }
            else { w.Now += 1500; w.T.Step(); }
        }
        return ea;
    }

    // in play no real take hands a lot to EA's writer: undo, the lot stays in, next take after a growing pause
    static void InPlay()
    {
        PwPhase[] at = { PwPhase.Open, PwPhase.Open, PwPhase.Open, PwPhase.Seed, PwPhase.Native, PwPhase.Managed, PwPhase.Seal, PwPhase.Pack, PwPhase.Check, PwPhase.Check, PwPhase.Check, PwPhase.Release, PwPhase.Confirm, PwPhase.Swap };
        PwEvent[] say = { PwEvent.Refused, PwEvent.Unknown, PwEvent.TaskCtx, PwEvent.Refused, PwEvent.Unknown, PwEvent.Fail, PwEvent.Cap, PwEvent.Unknown, PwEvent.Refused, PwEvent.Unknown, PwEvent.Differs, PwEvent.Refused, PwEvent.Unknown, PwEvent.Refused };
        for (int k = 0; k < at.Length; k++)
        {
            string n = "in play " + at[k] + " " + say[k];
            World w = New(); w.Away = false; w.Say[at[k]] = say[k];
            for (int i = 1; i <= 9; i++)
            {
                w.Now += 1000000; long t0 = w.Now; int lines = w.Lines.Count;
                Ok(!RunPlay(w, false), n + " " + i + ": EA's writer");
                Ok(w.T.LastEnd == PwEnd.Retry && !w.Out && !w.Row, n + " " + i + ": end " + w.T.LastEnd);
                Ok(w.Lines.Count == lines + 1 && w.Lines[lines].Contains(" by="), n + " " + i + ": one line with the reason");
                Clean(w, n + " " + i, false);
                long end = w.Now, pause = 10000L * Math.Min(i, 6) * Math.Min(i, 6);
                w.Now = t0 + pause - 1; Ok(!w.T.Begin(L, false) && w.T.Why == "pause", n + " " + i + ": pause too short");
                w.Now = end + pause; Ok(w.T.Begin(L, false), n + " " + i + ": pause too long, or given up");
                w.T.Abort(0, PwEvent.Save);
            }
        }
        // drops and task hits together: the pause still stops at 360 s
        World m = New(); m.Away = false;
        for (int i = 0; i < 14; i++) { m.Say[PwPhase.Check] = i % 2 == 0 ? PwEvent.Fail : PwEvent.TaskCtx; m.Now += 2000000; RunPlay(m, false); }
        long last = m.Now; m.Now = last + 360000; Ok(m.T.Begin(L, false), "longest pause 360 s");
        // a task at the start is no drop
        m = New(); m.Away = false; m.Say[PwPhase.Open] = PwEvent.TaskCtx; RunPlay(m, false);
        Ok(m.Lines[m.Lines.Count - 1].Contains(" drops=0 "), "a task at the start counted as a drop");
        // not known = play
        m = New(); m.Away = true; m.AwayThrow = true; m.Say[PwPhase.Open] = PwEvent.Refused; Ok(!RunPlay(m, false) && m.T.LastEnd == PwEnd.Retry, "a state that throws counts as play");
        // play came back between the refusal and the end of the undo
        m = New(); m.BackInPlay = true; m.Say[PwPhase.Confirm] = PwEvent.Refused;
        Ok(!RunPlay(m, false) && m.T.LastEnd == PwEnd.Retry, "back in play during the undo: EA's writer");
        // refused in play, and play ends before the undo is done: the refusal still never goes to EA's writer
        foreach (PwPhase p in new PwPhase[] { PwPhase.Release, PwPhase.Confirm, PwPhase.Swap })
        {
            m = New(); m.Away = false; m.AwayInUndo = true; m.Say[p] = PwEvent.Refused;
            Ok(!RunPlay(m, false) && m.T.LastEnd == PwEnd.Retry && m.Undos > 0 && !m.Out, "refused in play at " + p + ", play ends during the undo: EA's writer");
        }
        // outside play EA's writer does it, and a shadow take is as before
        m = New(); m.Away = true; m.Say[PwPhase.Open] = PwEvent.Refused; Ok(RunPlay(m, false), "outside play: EA's writer");
        m = New(); m.Away = false; m.Say[PwPhase.Open] = PwEvent.Refused; Ok(RunPlay(m, true), "shadow in play keeps EA's page");
        m = New(); m.Away = false; m.Say[PwPhase.Open] = PwEvent.TaskCtx; Ok(RunPlay(m, true), "shadow with a task keeps EA's page");
    }

    // a failed undo: the lot is in and broken, not booked, written by nobody until it is whole, nothing deleted
    static void FailedUndo()
    {
        for (int away = 0; away < 2; away++) foreach (int mode in new int[] { 1, 2, 3 })
        {
            string n = "failed undo " + mode + " away " + away;
            World w = New(); w.Away = away == 1; w.UndoMode = mode; w.Say[PwPhase.Confirm] = PwEvent.Refused;
            Ok(!RunPlay(w, false), n + ": EA's writer");
            Ok(w.T.LastEnd == PwEnd.Half && w.Halves == 0 && w.T.HalfOwed == 0 && w.T.Broken(L) && !w.T.Broken(L2), n + ": half out, or booked: " + w.T.LastEnd + " " + w.Halves);
            Ok(w.T.Owed == 1 && w.OldPage && !w.Row, n + ": page or ids");
            w.Now += 9999; Ok(!w.T.Begin(L, false) && !w.T.Begin(L, true), n + ": a take of a broken lot");
            int un = w.Undos;
            for (int s = 0; s < 600; s++) { w.Now += 1000; w.T.Step(); }
            Ok(w.Undos - un >= 8 && w.Undos - un <= 20, n + ": asked " + (w.Undos - un) + " times in 600 s");
            Ok(w.T.Broken(L) && w.T.LostRefs == 0, n + ": whole in play");
            w.T.Abort(0, PwEvent.Save);
            Ok(w.T.Broken(L) == (mode != 2) && w.T.LostRefs == (mode == 2 ? 1 : 0), n + ": at a save only a lot with a ref lost and no id held is whole");
            w.UndoMode = 0; w.Now += 60000; w.T.Step();
            Ok(!w.T.Broken(L) && w.T.Owed == 0, n + ": still broken"); w.Say.Clear(); Ok(w.T.Begin(L, false), n + ": no take when whole");
        }
        // Begin on a broken lot, owed or half out, shadow or real: no take, so no step of ours reaches EA's writer
        foreach (bool half in new bool[] { false, true })
        {
            World b = New(); if (half) { b.HalfMode = 1; b.Say[PwPhase.Detach] = PwEvent.Differs; b.T.Begin(L, false); Finish(b, false); }
            else { b.UndoMode = 1; b.Say[PwPhase.Confirm] = PwEvent.Refused; RunPlay(b, false); }
            b.Say.Clear(); b.Away = true;
            foreach (bool shadow in new bool[] { false, true })
            {
                b.Now += 100000;
                Ok(b.T.Broken(L) && !b.T.Begin(L, shadow) && b.T.Phase == PwPhase.Idle && b.T.Why == (half ? "half-out" : "ids-owed"), "begin on a broken lot " + half + " " + shadow);
                b.T.Step(); Ok(b.T.Phase == PwPhase.Idle && b.T.Broken(L), "a broken lot reaches a writer " + half + " " + shadow);
            }
        }
        // a lost ref: a trip ends it like a save, a page-in too, nothing else; never while ids are held
        foreach (PwEvent e in Ints)
        {
            World l = New(); l.UndoMode = 2; l.Say[PwPhase.Confirm] = PwEvent.Refused; RunPlay(l, false);
            if (e == PwEvent.Load || e == PwEvent.Quit) continue;
            l.T.Abort(0, e); Ok(l.T.Broken(L) == (e != PwEvent.Save && e != PwEvent.Travel), "lost ref at " + e);
        }
        World p = New(); p.UndoMode = 2; p.Say[PwPhase.Confirm] = PwEvent.Refused; RunPlay(p, false); p.Now += 60000; p.T.Step();
        Ok(p.T.Broken(L), "a lost ref is whole in play"); p.T.Whole(L); p.T.Step(); Ok(!p.T.Broken(L) && p.T.LostRefs == 0, "a page-in mends a lost ref");
        p = New(); p.UndoMode = 4; p.Say[PwPhase.Confirm] = PwEvent.Refused; RunPlay(p, false); p.T.Abort(0, PwEvent.Save);
        Ok(p.T.Broken(L) && p.T.LostRefs == 0, "a lost ref is whole with ids held");
        // whole again at once: the pause still holds
        World a = New(); a.UndoMode = 1; a.Say[PwPhase.Confirm] = PwEvent.Refused; RunPlay(a, false); a.UndoMode = 0; a.Say.Clear(); a.Now += 1000; a.T.Step();
        Ok(!a.T.Broken(L) && !a.T.Begin(L, false) && a.T.Why == "pause", "a failed undo is followed by a pause");
        // a save inside the release, then the undo fails: the same
        World h = New(); h.UndoMode = 1; h.At = PwPhase.Release; h.Inside = PwEvent.Save; h.T.Begin(L, false); To(h, PwPhase.Idle);
        Ok(h.T.LastEnd == PwEnd.Half && h.Halves == 0 && h.T.Broken(L), "stopped undo that fails is broken, not booked");
        h.T.Abort(0, PwEvent.Load); Ok(!h.T.Broken(L), "a new world has no broken lot");
    }

    // every state that can be reached, with every event
    static void Core()
    {
        Dictionary<string, bool> seen = new Dictionary<string, bool>();
        Queue<KeyValuePair<PwPhase, PwState>> q = new Queue<KeyValuePair<PwPhase, PwState>>();
        bool[] phases = new bool[18];
        for (int sh = 0; sh < 4; sh++) { PwState s = new PwState(); s.Shadow = sh % 2 == 1; s.EaOk = sh > 1; q.Enqueue(new KeyValuePair<PwPhase, PwState>(PwPhase.Idle, s)); }
        while (q.Count > 0)
        {
            KeyValuePair<PwPhase, PwState> kv = q.Dequeue();
            PwPhase p = kv.Key; PwState s0 = kv.Value;
            string key = s0.EaOk + "/" + p + "/" + s0.Held + "/" + s0.Shadow + "/" + s0.Drops + "/" + s0.Answer + "/" + s0.Ending + "/" + s0.Finish + "/" + s0.TaskHits + "/" + s0.TaskHit + "/" + s0.Tries;
            if (seen.ContainsKey(key)) continue;
            seen[key] = true; phases[(int)p] = true;
            Ok(p != PwPhase.EaWrite || (s0.Held & (PwState.Records | PwState.Native | PwState.Bufs)) == 0, key + ": open things beside EA's writer");
            Ok(p != PwPhase.Undo || (s0.Held & ~PwState.Ids) == 0, key + ": undo holds more than ids");
            Ok(s0.Drops <= 6 && s0.TaskHits <= 6, key + ": counts stop");
            if (!s0.Shadow && !s0.EaOk) Ok(p != PwPhase.EaWrite, key + ": EA's writer in play");
            if (p == PwPhase.End)
            {
                // the next take of the lot carries the drops on
                PwState n = new PwState(); n.Shadow = s0.Shadow; n.Drops = s0.Drops; n.EaOk = s0.EaOk; n.TaskHits = s0.TaskHits;
                q.Enqueue(new KeyValuePair<PwPhase, PwState>(PwPhase.Idle, n));
                continue;
            }
            foreach (PwEvent e in Enum.GetValues(typeof(PwEvent)))
            {
                PwState s = s0; PwPhase to = PwCore.Next(p, e, ref s); string n = key + " + " + e;
                int gone = s0.Held & ~s.Held;
                if (to == PwPhase.End)
                {
                    Ok((s.Held & ~(PwState.Row | PwState.Ids | PwState.Live)) == 0, n + ": held at End " + s.Held);
                    Ok((s.Held & PwState.Ids) == 0 || p == PwPhase.Undo && s.Ending == PwEnd.Half, n + ": ids kept without a failed undo");
                    Ok((s.Held & PwState.Live) == 0 || p == PwPhase.Half && e != PwEvent.Done, n + ": live objects without a failed booking");
                    Ok(s.Ending != PwEnd.None, n + ": no ending");
                }
                if (p == PwPhase.Undo && e != PwEvent.Done && !PwCore.IsInterrupt(e)) Ok(to == PwPhase.End && (s.Held & (PwState.Ids | PwState.Live)) == PwState.Ids && s.Ending == PwEnd.Half, n + ": failed undo is booked or forgets its ids");
                if ((gone & PwState.Ids) != 0) Ok(e == PwEvent.Load || e == PwEvent.Done && (p == PwPhase.Undo || p == PwPhase.Swap ), n + ": ids forgotten");
                if ((gone & PwState.Live) != 0) Ok(e == PwEvent.Load || e == PwEvent.Quit || e == PwEvent.Done && (p == PwPhase.Drop || p == PwPhase.Half), n + ": live objects forgotten");
                Ok((gone & PwState.Row) == 0, n + ": row lost");
                Ok((s.Held & PwState.Row) == (s0.Held & PwState.Row) || p == PwPhase.Swap && e == PwEvent.Done, n + ": row from nowhere");
                if (PwCore.OneCall(p, s0.Finish) && !PwCore.IsInterrupt(e)) Ok(to != p || s.Tries > s0.Tries && s.Tries < 3, n + ": stays in a phase that must not rest");
                if (PwCore.IsInterrupt(e) && p != PwPhase.Idle)
                {
                    bool after = p == PwPhase.Detach || p == PwPhase.Drop || p == PwPhase.Half;
                    Ok(to == PwPhase.End || PwCore.OneCall(to, s.Finish) && (after ? to == p : to == PwPhase.Undo && s.Ending == PwEnd.Stopped), n + ": does not end in this call, " + to);
                    Ok(!after || (to == PwPhase.End) == (e == PwEvent.Quit || e == PwEvent.Load), n + ": drop after the swap");
                    if (e == PwEvent.Load) Ok(to == PwPhase.End && (s.Held & PwState.Ids) == 0, n + ": old world");
                }
                if (p == PwPhase.Undo && s0.Ending == PwEnd.Stopped) Ok(to == PwPhase.End || to == p && PwCore.IsInterrupt(e) || to == PwPhase.End && e != PwEvent.Done, n + ": stopped undo goes on");
                q.Enqueue(new KeyValuePair<PwPhase, PwState>(to, s));
            }
        }
        for (int i = 0; i < 18; i++) Ok(phases[i], "phase never reached: " + (PwPhase)i);
        Console.WriteLine("core states: " + seen.Count);
    }

    // the driver: each phase with each answer, each interrupt from outside and from inside, each kind of undo
    static void Drive()
    {
        int runs = 0;
        foreach (PwPhase p in Enum.GetValues(typeof(PwPhase)))
        {
            if (p == PwPhase.Idle || p == PwPhase.End || p == PwPhase.Undo) continue;
            for (int sh = 0; sh < 2; sh++) for (int undo = 0; undo < 4; undo++) for (int mode = 0; mode < 4; mode++)
            {
                bool closeThrow = (mode & 1) != 0, slow = (mode & 2) != 0;
                string b = p + " shadow=" + sh + " undo=" + undo + " mode=" + mode;
                foreach (PwEvent e in Steps)
                {
                    World w = New(); w.UndoMode = undo; w.CloseThrow = closeThrow; w.Slow = slow;
                    if (e != PwEvent.More) w.Say[p] = e;
                    w.T.Begin(L, sh == 1); Finish(w, true); runs++;
                    Clean(w, b + " answer " + e, true);
                    w = New(); w.UndoMode = undo; w.Say[p] = e;
                    w.T.Begin(L, sh == 1); Finish(w, false); runs++;   // More for ever, and EaDone never comes
                    Clean(w, b + " only " + e, true);
                }
                foreach (PwEvent i in Ints)
                {
                    // from inside, first alone and then with a step that also fails
                    for (int f = 0; f < 3; f++)
                    {
                        World w = New(); w.UndoMode = undo; w.CloseThrow = closeThrow; w.Slow = slow; w.At = p; w.Inside = i; w.Down = i == PwEvent.Quit || i == PwEvent.Load;
                        if (f == 1) w.Say[p] = PwEvent.Refused; if (f == 2) w.ThrowAt = p;
                        w.T.Begin(L, sh == 1);
                        for (int k = 0; k < 200 && w.At == p && w.T.Phase != PwPhase.Idle; k++) { if (w.T.Phase == PwPhase.EaWrite) { w.Out = true; w.T.EaDone(L, true); } else w.T.Step(); }
                        runs++;
                        string n = b + " inside " + i + "/" + f;
                        Clean(w, n, i != PwEvent.Load, i == PwEvent.Load);
                        if (i == PwEvent.Load) Ok(w.T.Owed == 0, n + ": owes ids of the old world");
                    }
                    World o = New(); o.UndoMode = undo; o.CloseThrow = closeThrow; o.Slow = slow;
                    o.T.Begin(L, sh == 1);
                    if (!To(o, p)) continue;
                    int calls = o.Calls, polls = o.Polls, det = o.Detached, drops = o.Dropped;
                    if (i == PwEvent.Load) o.Dead = true; o.Down = i == PwEvent.Quit || i == PwEvent.Load;
                    o.T.Abort(L2, i); Ok(o.T.Phase == p, b + " abort of another lot");
                    o.T.Abort(L, i); runs++;
                    string m = b + " outside " + i;
                    Clean(o, m, i != PwEvent.Load);
                    bool after = p == PwPhase.Detach || p == PwPhase.Drop, stop = i == PwEvent.Quit || i == PwEvent.Load;
                    Ok(o.Polls == polls && (after || o.Calls == calls), m + ": waits for a step");
                    if (after && !stop) Ok(o.Dropped > drops && (p == PwPhase.Drop || o.Detached > det), m + ": drop not finished");
                    if (after && stop) Ok(o.Dropped == drops && o.Detached == det, m + ": destroys while the world goes down");
                    // the same interrupt found by the poll
                    World r = New(); r.UndoMode = undo; r.Slow = slow; r.T.Begin(L, sh == 1);
                    if (!To(r, p)) continue;
                    r.Happened = i; if (i == PwEvent.Load) r.Dead = true; r.Down = o.Down; r.T.Step(); runs++;
                    Clean(r, m + " polled", i != PwEvent.Load);
                }
            }
        }
        Console.WriteLine("driver runs: " + runs);
    }

    // review 8254210540, finding 1: after the swap only an interrupt may stand in for the step
    static void AfterSwap()
    {
        foreach (PwPhase p in new PwPhase[] { PwPhase.Detach, PwPhase.Drop })
        {
            World w = New(); w.T.Begin(L, false); Ok(To(w, p), "rests in " + p); w.Happened = PwEvent.Differs; w.T.Step(); Ok((p == PwPhase.Detach ? w.Detached : w.Dropped) == 1, p + " runs in the step of a poll answer"); w.Happened = PwEvent.More; Finish(w, false);
            Ok(w.Detached == 1 && w.Dropped == 1 && w.T.LastEnd == PwEnd.Kept, p + " skipped by a poll answer");
            w = New(); w.T.Begin(L, false); To(w, p); w.PollThrow = true; w.T.Step(); w.PollThrow = false; Finish(w, false);
            Ok(w.Detached == 1 && w.Dropped == 1, p + " skipped by a poll that threw");
            // a try that fails is asked again and the page is kept
            foreach (PwEvent e in new PwEvent[] { PwEvent.Fail, PwEvent.Unknown, PwEvent.Refused })
            {
                w = New(); w.T.Begin(L, false); To(w, p); w.Say[p] = e; w.T.Step(); w.T.Step(); Ok(w.T.Phase == p, p + " asked again after " + e);
                w.Say.Clear(); Finish(w, false); Ok(w.T.LastEnd == PwEnd.Kept && !w.Live && w.Halves == 0, p + " done on the third try"); Clean(w, p + " retried", false);
            }
            // it never works: three tries, then the booking; also in the one call of a save, and with a step that throws or a clock that throws
            for (int m = 0; m < 4; m++)
            {
                w = New(); w.T.Begin(L, false); To(w, p); w.Say[p] = PwEvent.Fail; if (m == 1) w.ThrowAt = p; if (m == 3) w.LiveThrow = true;
                if (m == 2) w.T.Abort(0, PwEvent.Save); else for (int i = 0; i < 3; i++) w.T.Step();
                string n = p + " never works " + m;
                Ok(w.T.Phase == PwPhase.Idle && w.T.LastEnd == PwEnd.Half && w.Halves == 1 && w.Row && (p == PwPhase.Detach ? w.Detached : w.Dropped) == 3, n); Clean(w, n, false);
            }
            w = New(); w.T.Begin(L, false); To(w, p); w.Say[p] = PwEvent.More; w.LiveThrow = true; w.T.Step(); Ok(w.T.LastEnd == PwEnd.Half && w.T.Phase == PwPhase.Idle, p + " without a clock ends in this call");
            // a changed lot is not asked twice
            w = New(); w.Say[p] = PwEvent.Differs; w.T.Begin(L, false); To(w, PwPhase.Idle); Finish(w, false);
            Ok(w.T.LastEnd == PwEnd.Half && (p == PwPhase.Detach ? w.Detached == 1 && w.Dropped == 0 : w.Dropped == 1), p + " of a changed lot");
            // the booking fails too: asked again on the next step or before the next save, no take of that lot until then
            for (int m = 1; m < 3; m++) for (int k = 0; k < 4; k++)
            {
                w = New(); w.HalfMode = m; w.Say[p] = PwEvent.Differs; w.T.Begin(L, false); Finish(w, false); string n = p + " booking " + m + "/" + k; Clean(w, n, false);
                Ok(w.T.HalfOwed == 1 && !w.T.Begin(L, false) && w.T.Why == "half-out", n + ": owed"); int had = w.Halves;
                if (k == 0) { w.Now += 60000; w.T.Step(); } if (k == 1) w.T.Abort(0, PwEvent.Save); if (k < 2) { Ok(w.Halves == had + 1 && w.T.HalfOwed == 1, n + ": tried again"); w.HalfMode = 0; }
                if (k == 0) { w.Now += 60000; w.T.Step(); } if (k == 1) w.T.Abort(0, PwEvent.Save); if (k == 2) { w.Out = false; w.T.Step(); }
                if (k == 3) { w.T.Abort(0, PwEvent.Quit); Ok(w.Halves == had, n + ": quit books nothing"); w.Dead = w.Down = true; w.T.Abort(0, PwEvent.Load); w.T.Step(); }
                Ok(w.T.HalfOwed == 0 && w.Bad.Count == 0 && (k > 1 || !w.Live), n + ": paid");
            }
        }
    }

    // finding 12: a second runner of the process must not cancel the page an earlier one kept
    static void TakeNumbers()
    {
        World w = New(); w.T.Begin(L, false); Finish(w, false); int kept = w.LastTake;
        w.T = new PwTakeRun(w, new PwCounts()); w.PostNo = true; w.Job = false; w.T.Begin(L2, false); To(w, PwPhase.EaWrite);
        Ok(w.OldPage && w.JobTake != kept, "take number used again");
    }

    // finding 5: a lot that owes ids is asked less and less often, not by every take attempt, and a save always asks
    static void OwedLimit()
    {
        World w = New(); w.UndoMode = 1; w.T.Begin(L, false); w.At = PwPhase.Release; w.Inside = PwEvent.Save; To(w, PwPhase.Idle);
        Ok(w.T.Owed == 1 && w.Undos == 2, "owed");
        for (int i = 0; i < 100; i++) w.T.Begin(L, false);
        Ok(w.Undos <= 2, "every take attempt asks for owed ids");
        for (int s = 0; s < 600; s++) { w.Now += 1000; w.T.Step(); }
        Ok(w.Undos >= 8 && w.Undos <= 20, "owed ids asked " + w.Undos + " times in 600 s");
        int n = w.Undos; w.T.Abort(0, PwEvent.Save); Ok(w.Undos == n + 1, "a save asks for owed ids");
        w.T.Abort(0, PwEvent.Quit); Ok(w.Undos == n + 1, "a quit asks for nothing");
        w.UndoMode = 0; w.Now += 60000; w.T.Step(); Ok(w.T.Owed == 0, "owed ids paid at last");
        w = New(); w.UndoMode = 1; w.T.Begin(L, false); w.At = PwPhase.Release; w.Inside = PwEvent.Save; To(w, PwPhase.Idle);
        n = w.Undos; w.UndoMode = 0; w.T.Abort(0, PwEvent.Save); Ok(w.T.Owed == 0 && w.Undos == n + 1, "a save takes owed ids back before they are due");
    }

    // finding 9: an interrupt from inside a pay call is handled when it returns, not by the next take
    static void PayInterrupts()
    {
        foreach (PwEvent e in new PwEvent[] { PwEvent.Load, PwEvent.Save })
        {
            World w = New(); w.UndoMode = 1; w.T.Begin(L, false); w.At = PwPhase.Release; w.Inside = PwEvent.Save; To(w, PwPhase.Idle);
            w.InPay = e; w.Now += 1000; w.T.Step(); Ok(e != PwEvent.Load || w.T.Owed == 0, "load inside a reattach keeps the owed ids");
            w.T.Begin(L2, false); Finish(w, false); Ok(w.T.LastEnd == PwEnd.Kept, e + " inside a reattach cancels the next take");
            w = New(); w.UndoMode = 1; w.T.Begin(L, false); w.At = PwPhase.Release; w.Inside = PwEvent.Save; To(w, PwPhase.Idle);
            w.UndoMode = 0; w.InPay = e; w.Now += 100000; Ok(!w.T.Begin(L, false) && w.T.Phase == PwPhase.Idle, e + " inside the reattach of a begin: no take");
            w = New(); w.HalfMode = 1; w.Say[PwPhase.Detach] = PwEvent.Differs; w.T.Begin(L, false); Finish(w, false); w.T.Begin(L2, false); Finish(w, false);
            Ok(w.T.HalfOwed == 2, "two bookings owed"); w.Say.Clear(); w.InPay = e; int had = w.Halves; w.Now += 100000; w.T.Step();
            if (e == PwEvent.Load) Ok(w.Halves == had + 1 && w.T.HalfOwed == 0, "a load inside a booking: the next lot is not booked");
            w.HalfMode = 0; w.Now += 100000; w.T.Step(); w.Row = w.Released = false; w.Job = false; w.T.Begin(L2 + 1, false); Finish(w, false); Ok(w.T.LastEnd == PwEnd.Kept, e + " inside a booking cancels the next take");
        }
    }

    // finding 5: a take stopped by anything but a save, a quit or a load is not started again at once
    static void StopPause()
    {
        foreach (PwEvent i in Ints) foreach (bool shadow in new bool[] { false, true })
        {
            World w = New(); w.T.Begin(L, shadow); To(w, PwPhase.Check); w.T.Abort(0, i);
            bool free = shadow || i == PwEvent.Save || i == PwEvent.Quit || i == PwEvent.Load;
            Ok(w.T.LastEnd == PwEnd.Stopped && w.T.Begin(L, false) == free, i + " " + shadow + ": pause after a stop " + w.T.Why);
            if (free) continue;
            w.Now += 10000; Ok(w.T.Begin(L, false), i + ": the pause after a stop is too long");
        }
        // a longer pause is not cut short
        World m = New(); m.Away = false; m.Say[PwPhase.Check] = PwEvent.Fail; RunPlay(m, false); m.Now += 1000000; RunPlay(m, false);
        long t = m.Now; m.Say.Clear(); m.Now += 1000000; m.T.Begin(L, false); To(m, PwPhase.Check); m.Now = t; m.T.Abort(0, PwEvent.Enter);
        m.Now = t + 10000; Ok(!m.T.Begin(L, false), "a stop cuts a longer pause short");
    }

    // finding 4: how long until a begin can say yes, asked without changing anything
    static void Waiting()
    {
        World w = New(); Ok(w.T.WaitMs(L, false) == 0, "a new lot waits");
        w.Away = false; w.Say[PwPhase.Check] = PwEvent.Fail; RunPlay(w, false); long left = w.T.WaitMs(L, false);
        Ok(left > 0 && left <= 10000 && w.T.WaitMs(L, true) == 0 && w.T.WaitMs(L2, false) == 0, "the pause, not for shadow: " + left);
        w.Now += left - 1; Ok(w.T.WaitMs(L, false) == 1 && !w.T.Begin(L, false), "one ms left"); w.Now++; Ok(w.T.WaitMs(L, false) == 0 && w.T.Begin(L, false), "no ms left");
        w = New(); w.UndoMode = 1; w.T.Begin(L, false); w.At = PwPhase.Release; w.Inside = PwEvent.Save; To(w, PwPhase.Idle); int undos = w.Undos;
        Ok(w.T.WaitMs(L, true) > 1, "owed ids: " + w.T.WaitMs(L, true)); w.Now += 100000; Ok(w.T.WaitMs(L, true) == 1 && w.Undos == undos, "due owed ids are asked by the step, not here");
        w = New(); w.HalfMode = 1; w.Say[PwPhase.Detach] = PwEvent.Differs; w.T.Begin(L, false); Finish(w, false); int halves = w.Halves;
        Ok(w.T.WaitMs(L, true) > 1, "half out"); w.Now += 100000; Ok(w.T.WaitMs(L, true) == 1 && w.Halves == halves, "a due booking is asked by the step, not here");
        // the lot came in another way: a due booking, or the one a save asks for, is dropped without a try
        foreach (bool save in new bool[] { false, true })
        {
            World b = New(); b.HalfMode = 1; b.Say[PwPhase.Detach] = PwEvent.Differs; b.T.Begin(L, false); Finish(b, false); int tries = b.Halves;
            b.Out = false; b.Now += 100000; if (save) b.T.Abort(0, PwEvent.Save); else b.T.Step();
            Ok(b.Halves == tries && b.T.HalfOwed == 0, "a lot that is in is booked, save " + save);
        }
        w = New(); w.CloseThrow = true; w.Say[PwPhase.Open] = PwEvent.Refused; w.Away = false; RunPlay(w, false); w.T.Step(); int n = w.Closes;
        Ok(w.T.WaitMs(L2, true) == 1000 && w.Closes == n, "unclosed: " + w.T.WaitMs(L2, true));
        w.LiveThrow = true; Ok(w.T.WaitMs(L2, true) == 1000 && w.T.WaitMs(L, false) == 1000, "no clock");
    }

    // finding 9: a refused booking and a closer that throws are asked less and less often
    static void Backoff()
    {
        for (int m = 1; m < 3; m++)
        {
            World w = New(); w.HalfMode = m; w.Say[PwPhase.Detach] = PwEvent.Differs; w.T.Begin(L, false); Finish(w, false); int had = w.Halves;
            for (int s = 0; s < 600; s++) { w.Now += 1000; w.T.Step(); }
            Ok(w.Halves - had >= 8 && w.Halves - had <= 20, "booking " + m + " asked " + (w.Halves - had) + " times in 600 s");
            had = w.Halves; w.T.Abort(0, PwEvent.Save); Ok(w.Halves == had + 1, "a save asks for the booking at once");
            w.Out = false; w.T.Step(); Ok(w.T.HalfOwed == 0, "a lot back in waits for its next try");
        }
        World c = New(); c.CloseThrow = true; c.Say[PwPhase.Open] = PwEvent.Refused; RunPlay(c, false);
        int n = c.Closes; c.T.Step(); Ok(c.Closes > n, "first close retry at once"); n = c.Closes; c.T.Step(); Ok(c.Closes == n, "a closer is retried every step");
        c.Now += 1000; c.T.Step(); Ok(c.Closes > n, "a due close is not retried"); n = c.Closes;
        c.Now += 1000; c.T.Step(); Ok(c.Closes == n, "the close pause does not grow");
        for (int s = 0; s < 600; s++) { c.Now += 1000; c.T.Step(); }
        Ok((c.Closes - n) / 2 <= 20 && c.Closes > n, "closers asked " + (c.Closes - n) + " times in 600 s");
        c.LiveThrow = true; n = c.Closes; c.T.Step(); Ok(c.Closes > n, "no clock, no close retry"); c.LiveThrow = false;
        c.CloseThrow = false; c.Now += 200000; c.T.Step(); c.CloseThrow = true; c.Say[PwPhase.Open] = PwEvent.Refused; c.Now += 2000000; RunPlay(c, false);
        n = c.Closes; c.T.Step(); Ok(c.Closes > n, "no first retry after all closed");
        n = c.Closes; c.Now += 1000; c.T.Step(); Ok(c.Closes > n, "the close pause is kept after all closed");
    }

    // a save or trip from inside a step pays when the step is back
    static void SaveInStep()
    {
        foreach (PwEvent e in new PwEvent[] { PwEvent.Save, PwEvent.Travel })
        {
            World w = New(); w.UndoMode = 1; w.T.Begin(L, false); w.At = PwPhase.Release; w.Inside = PwEvent.Save; To(w, PwPhase.Idle);
            w.UndoMode = 0; w.T.Begin(L2, false); w.At = PwPhase.Check; w.Inside = e; To(w, PwPhase.Idle);
            Ok(w.T.Owed == 0, e + " inside a step leaves owed ids");
            w = New(); w.HalfMode = 1; w.Say[PwPhase.Detach] = PwEvent.Differs; w.T.Begin(L, false); w.At = PwPhase.Detach; w.Inside = e; To(w, PwPhase.Idle);
            Ok(w.Halves == 2, e + " inside a detach does not try the booking: " + w.Halves);
            w = New(); w.UndoMode = 2; w.T.Begin(L, false); w.At = PwPhase.Confirm; w.Inside = e; To(w, PwPhase.Idle);
            Ok(!w.T.Broken(L) && w.T.LostRefs == 1, e + " inside a step leaves a lost ref");
        }
    }

    // finding 8: an interrupt between the check and the release has no release to undo
    static void NoRelease()
    {
        World w = New(); w.UndoMode = 1; w.T.Begin(L, false); w.At = PwPhase.Check; w.Inside = PwEvent.Save; To(w, PwPhase.Idle);
        Ok(!w.Released && w.Undos == 0 && w.T.Owed == 0, "undo of a release that never ran");
    }

    // finding 13: a quit does not take a save's place, and EA's page written inside a step is not lost
    static void InStep()
    {
        foreach (PwEvent e in new PwEvent[] { PwEvent.Save, PwEvent.Travel })
        {
            World w = New(); w.T.Begin(L, false); w.At = PwPhase.Detach; w.Inside = e; w.Inside2 = PwEvent.Quit; To(w, PwPhase.Idle);
            Ok(w.Dropped == 1 && !w.Live, "a quit replaced " + e);
        }
        foreach (PwPhase p in new PwPhase[] { PwPhase.Check, PwPhase.Release, PwPhase.Confirm })
        {
            World w = New(); w.T.Begin(L, false); w.EaIn = true; w.At = p; To(w, PwPhase.Idle);
            Ok(w.T.Phase == PwPhase.Idle && !w.Row && w.Undos == 0 && w.T.Owed == 0, "EA wrote the lot inside " + p);
        }
    }

    // findings 2, 3, 10: what a compare counts
    static void Compared()
    {
        World w = New(); w.T.Begin(L, true); To(w, PwPhase.EaWrite); w.T.EaDone(L, true); w.F.QuietMiss = true; w.T.Step();
        Ok(w.T.Counts.Takes == 1 && w.T.Counts.Quiet == 0, "a native change seen only at the begin counts as quiet");
        w = New(); w.T.Begin(L, true); To(w, PwPhase.EaWrite); w.T.EaDone(L, true); w.At = PwPhase.Compare; w.Inside = PwEvent.Save; w.T.Step();
        Ok(w.T.Counts.Takes == 0, "a compare that a save came into is counted");
        w = New(); w.T.Begin(L, true); To(w, PwPhase.EaWrite); w.Now = 59000; w.T.EaDone(L, true); w.Now = 70000; w.T.Step();
        Ok(w.T.Counts.Takes == 1, "the compare runs on the take's time");
    }

    static void Special()
    {
        // way of a kept page
        World w = New(); Ok(w.T.Begin(L, false), "begin"); Finish(w, false);
        Ok(w.Row && w.T.LastEnd == PwEnd.Kept && w.Detached == 1 && w.Dropped == 1 && w.Undos == 0, "kept page");
        // refused post: the take frees the buffers and gives the slot back
        w = New(); w.PostNo = true; w.T.Begin(L, false); To(w, PwPhase.EaWrite);
        Ok(!w.Bufs && !w.Job && w.T.Phase == PwPhase.EaWrite && w.Bad.Count == 0, "refused post frees the buffers");
        w.T.EaDone(L, true); Ok(w.Lines.Exists(delegate(string s) { return s.StartsWith("pw-ea") && s.EndsWith("why=Pack-Refused"); }), "reason of the fallback");
        w.T.EaDone(L2, true); Ok(w.Lines[w.Lines.Count - 1].EndsWith("why=not-asked"), "page nobody asked us for");
        // third drop to EA once, with growing pauses
        foreach (PwPhase at in new PwPhase[] { PwPhase.Check, PwPhase.Confirm })
        {
            w = New(); w.Say[at] = PwEvent.Differs; int ea = 0; List<long> waits = new List<long>();
            for (int round = 0; round < 2; round++) for (int i = 1; i <= 3; i++)
            {
                long t0 = w.Now; while (!w.T.Begin(L, false)) { Ok(w.T.Why == "pause", "why pause"); w.Now += 1000; }
                waits.Add(w.Now - t0);
                Ok(w.T.Begin(L2, false) == false && w.T.Why == "busy", "second take refused");
                To(w, PwPhase.EaWrite);
                bool inEa = w.T.Phase == PwPhase.EaWrite; if (inEa) { ea++; w.T.EaDone(L, true); }
                Ok(inEa == (i == 3), at + " drop " + i + " to EA=" + inEa);
                Clean(w, at + " drop " + i, false);
            }
            Ok(ea == 2 && waits[0] == 0 && waits[1] == 10000 && waits[2] == 40000 && waits[3] == 0, at + " pauses " + waits[1] + " " + waits[2] + " " + waits[3]);
        }
        // EA's writer failed after the third drop: the count stands, the next drop goes there again
        w = New(); w.Say[PwPhase.Check] = PwEvent.Differs;
        for (int i = 0; i < 3; i++) { w.Now += 100000; w.T.Begin(L, false); To(w, PwPhase.EaWrite); }
        w.T.EaDone(L, false); Ok(w.T.LastEnd == PwEnd.Stopped, "EA refused");
        w.Now += 100000; w.T.Begin(L, false); Ok(To(w, PwPhase.EaWrite), "next drop to EA again");
        // pause belongs to the lot; a new world forgets it
        w = New(); w.Say[PwPhase.Check] = PwEvent.Fail; w.T.Begin(L, false); Finish(w, true);
        w.T.Abort(0, PwEvent.Save); Ok(!w.T.Begin(L, false), "save keeps the pause");
        w.T.Abort(0, PwEvent.Load); Ok(w.T.Begin(L, false), "load forgets the pause");
        w.Say.Clear(); Finish(w, false);
        w = New(); w.Say[PwPhase.Check] = PwEvent.Fail; w.T.Begin(L, false); Finish(w, true); Ok(w.T.Begin(L2, false), "pause of one lot only");
        // second take
        w = New(); w.T.Begin(L, true); w.T.Step(); PwPhase was = w.T.Phase; int held = w.T.Held;
        Ok(!w.T.Begin(L2, true) && w.T.Phase == was && w.T.Held == held && w.T.Lot == L, "second take leaves the first alone");
        w.T.EaDone(L2, true); Ok(w.T.Phase == was && w.Lines[w.Lines.Count - 1].EndsWith("why=busy"), "EA's page of the second lot");
        w.T.EaDone(L, false); Ok(w.T.Phase == was, "EA refused our lot: the take goes on");
        w.T.EaDone(L, true); Clean(w, "lot written by another way", false);
        // household
        w = New(); w.Ex = true; Ok(!w.T.Begin(L, false) && w.T.Why == "household" && w.Calls == 0 && !w.T.Begin(L, true), "household lot");
        // undo: what stays and what is dropped
        Ok(PwCore.UndoResult(0, 5, 5) == PwEvent.Done && PwCore.UndoResult(1, 5, 5) == PwEvent.Fail && PwCore.UndoResult(0, 5, 6) == PwEvent.Fail, "undo result");
        for (int m = 0; m < 4; m++)
        {
            w = New(); w.UndoMode = m; w.Say[PwPhase.Confirm] = PwEvent.Refused; w.T.Begin(L, false); To(w, PwPhase.EaWrite);
            Ok(w.Undos == 1 && w.T.Phase == (m == 0 ? PwPhase.EaWrite : PwPhase.Idle) && w.T.Broken(L) == (m != 0), "refused confirm, undo mode " + m);
            w = New(); w.UndoMode = m; w.Say[PwPhase.Confirm] = PwEvent.Differs; w.T.Begin(L, false); To(w, PwPhase.EaWrite);
            Ok(w.T.LastEnd == (m == 0 ? PwEnd.Retry : PwEnd.Half), "differing confirm, undo mode " + m);
        }
        // owed ids: tried on the next step, then once a second, no take until paid
        w = New(); w.UndoMode = 1; w.At = PwPhase.Release; w.Inside = PwEvent.Save; w.T.Begin(L, false); To(w, PwPhase.EaWrite);
        Ok(w.T.Owed == 1 && w.Undos == 2, "owed after a save inside the release");
        w.Now += 1000; w.T.Step(); Ok(w.Undos == 3, "a due step tries"); w.T.Step(); Ok(w.Undos == 3, "not every step");
        Ok(!w.T.Begin(L, false) && w.T.Why == "ids-owed", "no take of a lot that owes");
        w.UndoMode = 0; w.Now += 2000; w.T.Step(); Ok(w.T.Owed == 0 && !w.Released, "paid");
        w = New(); w.UndoMode = 1; w.At = PwPhase.Release; w.Inside = PwEvent.Save; w.T.Begin(L, false); To(w, PwPhase.EaWrite);
        w.Out = true; int un = w.Undos; w.Now += 1000; w.T.Step(); Ok(w.T.Owed == 1 && w.Undos == un + 1, "a booked lot is reattached, out or not");
        w.T.Whole(L); w.T.Step(); Ok(w.T.Owed == 1 && w.T.Broken(L) && w.Undos == un + 2, "a page-in forgets owed ids, or they are not tried at once");
        w.UndoMode = 0; w.T.Whole(L); w.T.Step(); Ok(w.T.Owed == 0 && !w.T.Broken(L) && !w.Released, "a page-in makes it due");
        w = New(); w.UndoMode = 1; w.At = PwPhase.Release; w.Inside = PwEvent.Save; w.T.Begin(L, false); To(w, PwPhase.EaWrite);
        w.T.Abort(0, PwEvent.Load); w.Dead = true; w.T.Step(); Ok(w.T.Owed == 0 && w.Bad.Count == 0, "new world owes nothing");
        // a pack that never ends
        w = New(); w.Say[PwPhase.Pack] = PwEvent.More; w.T.Begin(L, false); To(w, PwPhase.Pack); w.T.Step(); w.T.Step(); Ok(w.T.Phase == PwPhase.Pack, "waits for the worker");
        w.Now += PwTakeRun.kTakeMs; w.T.Step(); Ok(w.T.Phase == PwPhase.Pack, "limit not reached"); w.Now++; w.T.Step(); Clean(w, "pack over its limit", false); Ok(w.T.LastEnd == PwEnd.Retry, "limit is a drop");
        // Load wins over what was stored before it
        w = New(); w.T.Begin(L, false); To(w, PwPhase.Check); w.UndoMode = 1; w.ThrowAt = PwPhase.Release;
        w.At = PwPhase.Release; w.Inside = PwEvent.Load; w.T.Step(); Ok(w.Undos == 0 && w.T.Owed == 0, "load inside the release: no undo");
        // shadow
        w = New(); w.T.Begin(L, true); To(w, PwPhase.EaWrite); Ok(w.Job && !w.Rec && !w.Nat && !w.Released && !w.Row, "shadow holds only its files");
        w.T.EaDone(L, true); w.T.Step(); Clean(w, "shadow", false); Ok(w.T.Counts.Takes == 1 && w.T.Counts.Lots == 1 && !w.Row && w.Undos == 0, "shadow counted");
        w.Say[PwPhase.Check] = PwEvent.Differs; w.Say[PwPhase.Compare] = PwEvent.Differs; w.T.Begin(L, true); Finish(w, true); Ok(w.T.Counts.Takes == 1 && w.T.Counts.Changed == 1 && w.T.Counts.Resets == 0, "changed lot is no miss");
        w.Say.Remove(PwPhase.Check); w.Cause = "f3"; w.T.Begin(L, true); Finish(w, true); Ok(w.T.Counts.Takes == 1 && w.T.Counts.Named == 1, "named cause");
        w.Cause = null; w.T.Begin(L, true); Finish(w, true); Ok(w.T.Counts.Takes == 0 && w.T.Counts.Lots == 0 && w.T.Counts.Resets == 1, "miss sets the count to 0");
        w.Say.Clear(); w.T.Begin(L, true); To(w, PwPhase.Compare); w.T.Abort(0, PwEvent.Save); Ok(w.T.Counts.Takes == 0 && w.T.LastEnd == PwEnd.Ea, "interrupted compare is not counted");
        w = New(); w.Say[PwPhase.Native] = PwEvent.Fail;
        for (int i = 0; i < 4; i++) { Ok(w.T.Begin(L, true) && To(w, PwPhase.EaWrite), "shadow failure keeps no lot in"); w.T.EaDone(L, true); Ok(w.T.Phase == PwPhase.Idle && w.T.Counts.Takes == 0, "nothing to compare"); }
        // a script task: at the start EA's writer, later a drop outside the count with a growing pause; then EA at the next start
        w = New(); w.Say[PwPhase.Open] = PwEvent.TaskCtx; w.T.Begin(L, false); Ok(To(w, PwPhase.EaWrite), "task at the start goes to EA"); w.T.EaDone(L, true); Clean(w, "task at the start", false);
        foreach (PwPhase at in new PwPhase[] { PwPhase.Seal, PwPhase.Check, PwPhase.Confirm })
        {
            w = New(); w.Away = false; w.Say[at] = PwEvent.TaskCtx; long until = 0;
            for (int i = 1; i <= 5; i++)
            {
                while (!w.T.Begin(L, false) && w.Now < 10000000) w.Now += 1000;
                Ok(w.Now == until, at + " task pause " + i + " at " + w.Now); To(w, PwPhase.EaWrite);
                Ok(w.T.Phase == PwPhase.Idle && w.T.LastEnd == PwEnd.Retry && !w.Row, at + " task hit " + i + " is a retry"); until = w.Now + 10000 * i * i; Ok(w.Lines[w.Lines.Count - 1].Contains(" drops=0 "), at + " task hit counted as a drop");
            }
            w.Say.Clear(); w.Say[PwPhase.Open] = PwEvent.TaskCtx; w.Away = true; w.Now = until; w.T.Begin(L, false); Ok(To(w, PwPhase.EaWrite), at + " next start to EA"); w.T.EaDone(L, true); Ok(w.T.Begin(L, false), "pause gone with the page");
            w = New(); w.Say[at] = PwEvent.TaskCtx; w.T.Begin(L, true); if (at != PwPhase.Confirm) Ok(To(w, PwPhase.EaWrite) && !w.Job, at + " task in shadow: EA, no compare");
        }
        // outside play a task that shows up only after the start must not keep the lot in for ever: the third hit is EA's
        foreach (PwPhase at in new PwPhase[] { PwPhase.Seal, PwPhase.Check, PwPhase.Confirm })
        {
            w = New(); w.Say[at] = PwEvent.TaskCtx; int ea = 0, i = 0;
            for (; i < 10 && ea == 0; i++) { w.Now += 1000000; w.T.Begin(L, false); if (To(w, PwPhase.EaWrite)) ea++; }
            Ok(ea == 1 && i == 3 && !w.Row, at + " task hits outside play: EA at " + i);
            w.T.EaDone(L, true); Clean(w, at + " task hits", false); Ok(w.T.Begin(L, false), "no pause left after EA's page");
        }
        // while a take runs Begin says busy: WaitMs must not say "now", the adapter would freeze the lot for nothing
        w = New(); w.T.Begin(L, false); Ok(w.T.WaitMs(L + 1, false) > 0 && w.T.WaitMs(L, true) > 0, "wait 0 while a take runs"); Finish(w, false); Ok(w.T.WaitMs(L, false) == 0, "wait after the take");
        for (int k = 0; k < 4; k++)
        {
            w = New(); w.T.Begin(L, true); Finish(w, true); Ok(w.T.Counts.Takes == 1, "before the task");
            if (k < 2) w.Ctx = k == 0 ? 1 : -1; else w.Ended = 1;
            w.Cause = "noise"; if (k == 3) w.Say[PwPhase.Check] = PwEvent.Differs; w.T.Begin(L, true); Finish(w, true);
            Ok(w.T.Counts.Takes == 0 && w.T.Counts.Resets == 1 && w.Lines.Exists(delegate(string s) { return s.Contains("task-ctx=" + w.Ctx + " task-ended=" + w.Ended) && s.Contains(" take=" + w.JobTake + " "); }), "task in shadow is never excused " + k);
        }
        // the release never rests between two steps: the ids would stay released over a frame
        w = New(); w.T.Begin(L, false); Ok(!To(w, PwPhase.Release), "release rests");
    }

    // runs before Drive, so a closer's throw that leaves the take is a failed check and not a crash
    static void Closers()
    {
        World w = New(); w.CloseThrow = true; w.PostNo = true;
        try { w.T.Begin(L, false); To(w, PwPhase.EaWrite); } catch (InvalidOperationException) { Ok(false, "a closer threw out of the take"); Environment.Exit(1); }   // Drive would crash on the same throw
        Ok(w.T.CloseErrors == 4 && !w.Rec && !w.Nat && !w.Bufs && !w.Job, "all four closers run");
        // finding 7: a closer that threw is asked again, and no take starts over what is still open
        Finish(w, true); int n = w.T.CloseErrors; w.T.Step(); Ok(w.T.CloseErrors == n + 4, "a failed close is not tried again");
        Ok(!w.T.Begin(L2, false) && w.T.Why == "unclosed", "a take over what did not close");
        w.CloseThrow = false; w.Now += 100000; w.T.Step(); n = w.T.CloseErrors; w.PostNo = false; w.T.Step(); Ok(w.T.CloseErrors == n && w.T.Begin(L2, false), "closed at last");
    }

    static void Count()
    {
        PwFacts f = new PwFacts(); f.Objects = 734; f.Animal = f.Nobj = f.ExtSim = true;
        PwCounts c = new PwCounts();
        for (int i = 0; i < 500; i++) { Ok(!c.KeepReady(), "ready too early"); if (i == 10) f.Objects = 699; c.Shadow((ulong)(i % 150) + 0xF000000000000000UL, false, true, null, f, 0, 0); }
        for (int i = 0; i < 50; i++) { Ok(!c.KeepReady(), "ready without page-ins"); c.Paged(true); }
        Ok(c.KeepReady() && c.Big == 10 && c.Lots == 150, "ready");
        string t = c.Save(); PwCounts d = PwCounts.Parse(t);
        Ok(d.Save() == t && d.KeepReady() && PwCounts.Parse(t.Replace("\n", "\r\n")).Save() == t, "save and parse");
        string[] cond = { "takes=500|takes=499", "big=10|big=9", "animal=500|animal=0", "nobj=500|nobj=0", "extsim=500|extsim=0", "pagedin=50|pagedin=49" };
        foreach (string s in cond) { string[] ab = s.Split('|'); PwCounts x = PwCounts.Parse(t.Replace("\n" + ab[0], "\n" + ab[1])); Ok(x.Lots == 150 && !x.KeepReady(), "not ready with " + ab[1]); }
        int cut = t.IndexOf("lot="); Ok(!PwCounts.Parse(t.Remove(cut, t.IndexOf('\n', cut) + 1 - cut)).KeepReady(), "149 lots");
        string zero = new PwCounts().Save();
        for (int i = 0; i < t.Length; i += 7) Ok(PwCounts.Parse(t.Substring(0, i)).Save() == zero, "cut at " + i);
        Ok(PwCounts.Parse(null).Save() == zero && PwCounts.Parse(t.Replace("counts 1", "counts 2")).Save() == zero && PwCounts.Parse(t.Replace("takes=500", "takes=-5")).Save() == zero
            && PwCounts.Parse(t.Replace("takes=500", "takes=x")).Save() == zero && PwCounts.Parse(t.Replace("lot=17293822569102704640", "lot=zz")).Save() == zero && PwCounts.Parse(t.Replace("big=", "bog=")).Save() == zero, "damaged text is 0");
        c.Paged(false); Ok(!c.KeepReady() && c.Takes == 0 && c.Lots == 0 && c.PagedIn == 0 && c.Resets == 1, "bad page-in sets to 0");
        c = new PwCounts(); f = new PwFacts(); for (int i = 0; i < 1999; i++) c.Shadow(1, false, true, null, f, 0, 0); Ok(!c.QuietReady(), "1999");
        c.Shadow(1, false, true, null, f, 0, 0); Ok(c.QuietReady(), "2000"); f.QuietMiss = true; c.Shadow(1, true, true, null, f, 0, 0); Ok(!c.QuietReady() && c.Quiet == 0, "native change with a quiet stamp");
    }

    // Ends this exe when its runner is gone or the test hangs, so it cannot hold the exe file. Longer than the runner's own limit
    // (run.ts EXE_MS 300 s), so the runner ends it first while it lives. Exit 3 with no FAIL line: run.ts counts it as not proven.
    const int kWatchdogMs = 480000;
    static void Watchdog()
    {
        Thread t = new Thread(delegate () { Thread.Sleep(kWatchdogMs); Console.WriteLine("pagewriter: watchdog ended the test after " + kWatchdogMs / 1000 + " s"); Console.Out.Flush(); Environment.Exit(3); });
        t.IsBackground = true; t.Start();
    }

    static int Main()
    {
        Watchdog();
        Ok(Enum.GetValues(typeof(PwPhase)).Length == 18 && Steps.Length + Ints.Length == Enum.GetValues(typeof(PwEvent)).Length && Ints.Length == 11, "phase and event lists");
        Core(); Closers(); AfterSwap(); TakeNumbers(); OwedLimit(); PayInterrupts(); NoRelease(); SaveInStep(); Backoff(); StopPause(); Waiting(); InStep(); Compared(); Drive(); Special(); InPlay(); FailedUndo(); Count();
        Console.WriteLine(sFail == 0 ? "pagewriter ok (" + sChecks + " checks)" : "FAIL pagewriter: " + sFail + " of " + sChecks);
        return sFail == 0 ? 0 : 1;
    }
}

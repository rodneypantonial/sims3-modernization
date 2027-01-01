#if TS3_PAGEWRITER
// Adapter between the take of our own lot page (CloudedPwTake.cs) and the game: order and rules, no game type.
// Test: tools/selftest/pagewriter/adapter.ts. Game side: CloudedPwAdapter.cs.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Ts3Fixes
{
    public sealed class PwScript { public ulong Id; public string Class = "?", Assembly = "?", Base = "?", Script = "?", Reason = "?"; public bool Ea; }

    public delegate int PwSnapCount();
    public delegate void PwAct();   // the game has no non-generic Action

    // What the adapter needs from the game. A string answer is the reason of a refusal, null = go on.
    public interface IPwPort
    {
        long LiveMs(); long NowUs();
        bool Exempt(ulong lot); bool Gone(ulong lot); bool Dirty(ulong lot);
        string Ready(ulong lot);                    // everything a take needs is built and here; asked first, reads no object
        IPwWorld World(ulong lot, PwSnapCount count);   // of the final check; its RecordCount must answer count()
        object BaseRecord(ulong lot);               // any object of the page: Seal wants one record
        ulong[] PageIds(ulong lot);
        // of ids[from..from+n): those with a script task or context; null = unknown. states (or null) gets TaskStates' pair per id
        PwScript[] Scripts(ulong lot, ulong[] ids, int from, int n, object[] states);
        int Doors(ulong lot, byte[] into);          // 24 bytes of 07CD07EC: 1 taken, 0 none, below 0 unknown
        bool IsDoor(ulong id);
        ulong EaDoor(ulong lot, int at);            // what EA's own getter names for the id at that byte of the record; 0 = none
        int NatOpen(ulong lot); int NatStart(ulong[] ids);   // 0 = done; the seed runs between them
        int NatSlice();                             // 1 more, 0 done, below 0 ended
        int EaQueued();                             // objects and tasks in EA's own writer; -1: not known
        void ProvenPass();                          // before each pass that asks Proven: forgets answers a newly loaded assembly changed
        bool Proven(Type t);                        // compared equal with EA's writer on this edition (PwKeep)
        bool NatHand(int take, ulong lot, byte[] doors);   // once, before the first NatSeal; doors null = the lot has none
        int NatSeal(int take);                      // 1: more steps; 0: the temp is complete, nothing posted yet
        void NatClose();                            // throws an unswapped page away
        string RecOpen(ulong lot, RwsHasher hash);  // the hasher is called in the slice that wrote the records
        bool RecStep(out string refused);           // true: no record left
        // RecSeal and RecStale answer "more" when their time budget ran out: call again in a later step
        string RecSeal(ulong lot); int RecCount(); void RecClose();
        string RecStale(ulong lot);                 // after RecSeal: the named statics against those of the seed; only "same" lets the page be used
        void FreeBuffers();
        bool PackPost(int take); int PackPoll(int take, out int bytes); void PackCancel(int take);
        string Gates(ulong lot);                    // the re-cloud's own gates before anything is released
        string Release(ulong lot); string ConfirmGate(ulong lot);
        bool Swap(int take, ulong lot, PwSnapshot snap);   // our row is in and the drop record of the lot is built
        int Detach(ulong lot);                      // 1 done, 0 the lot changed since its page, below 0 failed
        int Drop(ulong lot, bool now);              // 1 done, 0 more, below 0 failed
        bool HalfOut(ulong lot);
        bool OutOfPlay();                           // true only for a known loading screen, save, travel or quit; unknown = false
        PwEvent Compare(int take, out string cause);
        PwFacts Facts(ulong lot); void Tasks(ulong lot, out int ctx, out int ended);
        void Reattach(ulong lot); int IdsHeld(ulong lot); long IdsLost(); bool LotOut(ulong lot);
        void Log(string line);
    }

    public sealed class PwAdapter : IPwGame
    {
        readonly IPwPort P;
        readonly Dictionary<string, bool> mSaid = new Dictionary<string, bool>();   // refusals already logged: lot and object
        PwSnapshot mSnap;
        Dictionary<object, int> mIndex;
        IPwWorld mWorld;
        byte[] mDoors;
        ulong mLot;
        int mSealed = -1;           // record count of the writer at its seal
        int mTake;                  // the worker slot of the running take
        bool mHanded;               // script, doors and row numbers are with the native side
        public void Named(int take) { mTake = take; mOpening = false; }   // a take stopped in its open leaves no scan behind
        public bool Shadow;         // of the running take: EA's page is the one used, so no type is gated
        bool mStarted, mDetached, mChanged, mSealing, mNamed;   // mNamed: the statics of the sealed records answered "same"
        ulong[] mIds;
        public string Reason;       // first thing that went wrong in this take
        public long Bytes;
        public string At = "-";     // the step that runs now: its phase, and the part of the seal
        public bool Posted;         // the pack job is with the worker
        public int Records, Refused;   // shadow: records sealed, and of them those whose type a real take would have refused
        public readonly List<string> Unproven = new List<string>();   // up to 20 of their type names
        public int Take { get { return mTake; } }

        public PwAdapter(IPwPort p) { P = p; }

        sealed class ByRef : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) { return ReferenceEquals(a, b); }
            int IEqualityComparer<object>.GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); }
        }

        // Which script objects our page may hold: EA BirdCage, EA MinorPet inside a cage or terrarium.
        // shortcut: nobody yet, until feature/recloud-tasklots-1231 is merged and its list answers here
        public static bool ScriptAllowed(PwScript s) { return false; }

        PwEvent No(PwEvent e, string why) { if (Reason == null) Reason = why; return e; }

        // Unknown counts as a script: no page.
        bool ScriptHit(ulong lot, ulong[] ids, int from, int n, object[] states)
        {
            PwScript[] all = P.Scripts(lot, ids, from, n, states);
            if (all == null) { No(PwEvent.TaskCtx, "script-unknown"); return true; }
            bool hit = false;
            foreach (PwScript s in all)
            {
                if (ScriptAllowed(s)) continue;
                hit = true;
                No(PwEvent.TaskCtx, "script class=" + s.Class);
                string key = lot + "/" + s.Id;
                if (mSaid.ContainsKey(key)) continue;
                mSaid[key] = true;
                P.Log("recloud-script-refusal lot=0x" + lot.ToString("X16") + " reason=" + s.Reason + " object=0x" + s.Id.ToString("X16") + " class=" + s.Class
                    + " assembly=" + s.Assembly + " origin=" + (s.Ea ? "EA" : "mod") + " base=" + s.Base + " script=" + s.Script);
            }
            return hit;
        }

        public void WorldGone() { mSaid.Clear(); Clear(0); }

        void Clear(ulong lot)
        {
            mSnap = null; mIndex = null; mWorld = null; mDoors = null; mLot = lot; mIds = null; mSealed = -1; mStarted = mDetached = mChanged = mSealing = mNamed = mHanded = false; Reason = null; Bytes = 0;
            Posted = false; Records = Refused = 0; Unproven.Clear();
        }

        // Seal of the check takes one stand-in record. Hashed records replace it; a writer that took more since its seal does not count the same.
        int SnapCount() { return mSnap == null ? 1 : mSealed < 0 ? -1 : mSnap.Records.Length + P.RecCount() - mSealed; }

        const int kOpenChunk = 8;
        const long kOpenSliceUs = 5000;
        bool mOpening, mScriptHit;
        int mAt, mSlices;
        object[] mScan;   // type and task-context count of each page object, read once
        long mOpenMax, mOpenUs;

        // Open in slices: the script scan, then the seal, then the children per object. Nothing is frozen or open natively before the
        // last slice, which rechecks what the game may have changed in between. A shadow take has one sim step: one call.
        PwEvent Open(ulong lot)
        {
            long t = P.NowUs();
            if (!mOpening || mLot != lot) { Clear(lot); mScriptHit = false; mAt = mSlices = 0; mScan = null; mOpenMax = mOpenUs = 0; }
            mSlices++;
            mOpening = false;   // stays so when the slice refuses or throws
            PwEvent e = OpenSlice(lot, Shadow ? long.MaxValue : t + kOpenSliceUs);
            mOpening = e == PwEvent.More;
            long us = P.NowUs() - t;
            mOpenUs += us;
            if (us > mOpenMax) mOpenMax = us;
            if (e == PwEvent.Done && !Shadow) SliceLog("open", lot, mSlices, mOpenMax, mOpenUs);
            return e;
        }

        void SliceLog(string what, ulong lot, int slices, long longest, long total)
        {
            P.Log("pw-own " + what + " lot=0x" + lot.ToString("X16") + " objects=" + (mIds == null ? 0 : mIds.Length) + " slices=" + slices
                + " longest=" + (longest / 1000.0).ToString("F1") + " total=" + (total / 1000.0).ToString("F1"));
        }

        PwEvent OpenSlice(ulong lot, long until)
        {
            if (mScan == null)
            {
                string no = P.Ready(lot);
                if (no != null) return No(PwEvent.Refused, no);
                mIds = P.PageIds(lot);
                mScan = new object[2 * mIds.Length];
            }
            ulong[] ids = mIds;
            if (mSnap == null)
            {
                while (mAt < ids.Length)
                {
                    int n = Math.Min(kOpenChunk, ids.Length - mAt);
                    if (ScriptHit(lot, ids, mAt, n, mScan)) mScriptHit = true;
                    mAt += n;
                    if (mAt < ids.Length && P.NowUs() >= until) return PwEvent.More;
                }
                if (mScriptHit) return PwEvent.TaskCtx;
                // the baseline of the final check comes before the first read of the page
                mWorld = P.World(lot, SnapCount);
                PwVerdict v = new PwVerdict();
                PwSnapshot s = PwCheckCore.Seal(mWorld, new object[] { P.BaseRecord(lot) }, new byte[1], ids, v, mScan);
                if (s == null) return No(v.Answer == PwResult.TaskHit ? PwEvent.TaskCtx : PwEvent.Refused, "baseline " + v.Reason);
                s.Records = new object[0]; s.Fmts = new byte[0]; s.Was = new ulong[0]; s.Loc = new ulong[0];
                mSnap = s;
                mAt = 0;
            }
            // the children of every page object, before any of them is read. Counted in the check's budget.
            while (mAt < ids.Length)
            {
                if (P.NowUs() >= until) return PwEvent.More;
                int n = Math.Min(kOpenChunk, ids.Length - mAt);
                if (!PwCheckCore.Hold(mWorld, mSnap, mAt, n)) return No(PwEvent.Refused, "hold");
                mAt += n;
            }
            if (mSlices > 1)
            {
                if (!SameIds(P.PageIds(lot), ids) || !SameIds(mWorld.LotIds(), mSnap.LotIds)) return No(PwEvent.Refused, "open-changed objects");
                if (mWorld.TaskContexts(ids) != 0) return No(PwEvent.TaskCtx, "open-changed task-contexts");
            }
            mIndex = new Dictionary<object, int>(new ByRef());
            byte[] doors = new byte[24];
            int d = P.Doors(lot, doors);
            if (d < 0) return No(PwEvent.Refused, "doors-unknown");
            if (d == 0) doors = null;
            // a nonzero id must be a door among the page's objects, else the record is not this lot's
            for (int at = 8; doors != null && at < 24; at += 8)
            {
                ulong door = BitConverter.ToUInt64(doors, at);
                if (door != 0 && (Array.IndexOf(ids, door) < 0 || !P.IsDoor(door))) return No(PwEvent.Refused, "doors-not-a-door");
            }
            if (!DoorsAsEa(lot, doors)) return No(PwEvent.Refused, "doors-other-door");
            mDoors = doors;
            int rc = P.NatOpen(lot);
            return rc == 0 ? PwEvent.Done : No(PwEvent.Refused, "native-open " + rc);
        }

        static bool SameIds(ulong[] a, ulong[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            ulong[] x = (ulong[])a.Clone(), y = (ulong[])b.Clone();
            Array.Sort(x); Array.Sort(y);
            for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
            return true;
        }

        // Swapped slots or a wrong offset can name another real door of the lot: each id must be the one EA's getter gives for its slot.
        bool DoorsAsEa(ulong lot, byte[] doors)
        {
            for (int at = 8; at < 24; at += 8) if (P.EaDoor(lot, at) != (doors == null ? 0 : BitConverter.ToUInt64(doors, at))) return false;
            return true;
        }

        static T[] Grow<T>(T[] a, int n) { T[] b = new T[a.Length + n]; a.CopyTo(b, 0); return b; }

        // Hasher of the record writer, called in the slice that wrote the records: new ones are stamped into the snapshot, known ones hashed again.
        int Hash(object[] objs, int[] fmts, long[] hashes, int[] status, int[] bytes, int[] arrlen, int from, int to, int threads)
        {
            int n = to - from;
            if (mSnap == null || n <= 0) return -1;
            int at;
            if (mIndex.TryGetValue(objs[from], out at))
            {
                object[] o = new object[n]; byte[] f = new byte[n]; ulong[] was = new ulong[n], loc = new ulong[n];
                for (int i = 0; i < n; i++) { o[i] = objs[from + i]; f[i] = (byte)fmts[from + i]; if (!mIndex.ContainsKey(o[i])) return -2; }
                if (mWorld.Stamp(o, f, was, loc, 0, n) != 0) return -3;
                for (int i = 0; i < n; i++) { hashes[from + i] = (long)was[i]; status[from + i] = 0; }
                // one alone: a PersistPreSave record written a second time. Was it only read again, the writer's own compare still sees the change.
                if (n == 1) { mSnap.Was[at] = was[0]; mSnap.Loc[at] = loc[0]; }
                return 0;
            }
            int first = mSnap.Records.Length;
            mSnap.Records = Grow(mSnap.Records, n); mSnap.Fmts = Grow(mSnap.Fmts, n); mSnap.Was = Grow(mSnap.Was, n); mSnap.Loc = Grow(mSnap.Loc, n);
            for (int i = 0; i < n; i++)
            {
                object o = objs[from + i];
                if (mIndex.ContainsKey(o)) return -2;
                mIndex[o] = first + i;
                mSnap.Records[first + i] = o; mSnap.Fmts[first + i] = (byte)fmts[from + i];
            }
            if (!PwCheckCore.Stamp(mWorld, mSnap, first, n)) return -3;
            for (int i = 0; i < n; i++) { hashes[from + i] = (long)mSnap.Was[first + i]; status[from + i] = 0; }
            return 0;
        }

        public PwEvent Slice(PwPhase p, ulong lot)
        {
            if (p == PwPhase.Open) return Open(lot);
            if (lot != mLot || mSnap == null) return No(PwEvent.Unknown, "no-take");
            PwCheckCore.Drain(mWorld, mSnap);   // every slice: the rings overflow. A loss is kept and Check refuses.
            string no;
            int rc;
            switch (p)
            {
                case PwPhase.Seed:
                    no = P.RecOpen(lot, Hash);
                    return no == null ? PwEvent.Done : no == "more" ? PwEvent.More : No(PwEvent.Refused, no);
                case PwPhase.Native:
                    if (!mStarted)
                    {
                        rc = P.NatStart(mIds);
                        if (rc != 0) return No(PwEvent.Fail, "native-start " + rc);
                        mStarted = true;
                    }
                    rc = P.NatSlice();
                    return rc == 0 ? PwEvent.Done : rc == 1 ? PwEvent.More : No(PwEvent.Fail, "native-slice " + rc);
                case PwPhase.Managed:
                    bool all = P.RecStep(out no);
                    return no != null ? No(PwEvent.Refused, no) : all ? PwEvent.Done : PwEvent.More;
                case PwPhase.Seal:
                    if (ScriptHit(lot, mIds, 0, mIds.Length, null)) return PwEvent.TaskCtx;
                    if (mSealed < 0)        // a split native seal comes here again: the records are sealed once
                    {
                        // a shadow take passes: comparing is how a type gets proven
                        if (!mSealing && !Shadow && (no = Untyped()) != null) return No(PwEvent.Refused, no);
                        At = "Seal-records";
                        no = P.RecSeal(lot);
                        if (no == "more") { mSealing = true; return PwEvent.More; }
                        if (Shadow) Note(); else if (no == null) no = Untyped();   // the seal writes records of its own
                        if (no != null) return No(no == "changed" ? PwEvent.Differs : no == "task-body" ? PwEvent.TaskCtx : PwEvent.Refused, no);
                        mSealed = Records = P.RecCount();
                        return PwEvent.More;
                    }
                    if (!mNamed)
                    {
                        At = "Seal-statics";
                        long t = P.NowUs();
                        no = P.RecStale(lot);
                        mSnap.UsNamed += P.NowUs() - t;   // all its parts: the first check repeats this compare: its budget must know the cost
                        if (no == "more") return PwEvent.More;
                        if (no != "same") return No(PwEvent.Refused, "statics");
                        mNamed = true;
                        return PwEvent.More;
                    }
                    rc = P.EaQueued();      // queued outside our calls: the page would lack it
                    if (rc != 0) return No(PwEvent.Refused, rc < 0 ? "ea-writer-unknown" : "ea-writer-used");
                    if (!mHanded)
                    {
                        At = "Seal-hand";
                        if (!P.NatHand(mTake, lot, mDoors)) return No(PwEvent.Fail, "native-hand");
                        mHanded = true;
                        return PwEvent.More;
                    }
                    At = "Seal-native";
                    rc = P.NatSeal(mTake);
                    return rc == 0 ? PwEvent.Done : rc == 1 ? PwEvent.More : No(PwEvent.Fail, "native-seal " + rc);
                default: return No(PwEvent.Unknown, "phase " + p);
            }
        }

        string Untyped()
        {
            P.ProvenPass();
            foreach (object o in mSnap.Records) if (!P.Proven(o.GetType())) return "type-unproven " + PwKeep.Name(o.GetType());
            return null;
        }

        void Note()
        {
            foreach (object o in mSnap.Records)
            {
                if (P.Proven(o.GetType())) continue;
                Refused++;
                string n = PwKeep.Name(o.GetType());
                if (Unproven.Count < 20 && !Unproven.Contains(n)) Unproven.Add(n);
            }
        }

        public bool PackPost(int take) { Posted = P.PackPost(take); if (Posted) return true; No(PwEvent.Refused, "pack-post"); return false; }

        public PwEvent PackPoll(int take)
        {
            if (Shadow) return PwEvent.Done;   // not waited for in the step: PwShadow collects the answer on a later tick
            int bytes, rc = P.PackPoll(take, out bytes);
            if (rc == 0) { PwCheckCore.Drain(mWorld, mSnap); return PwEvent.More; }
            if (rc != 1) return No(PwEvent.Fail, "pack " + rc);
            Bytes = bytes;
            return PwEvent.Done;
        }

        // An unknown answer counts as changed.
        PwEvent Final(ulong lot, bool again)
        {
            if (lot != mLot || mSnap == null || mSealed < 0) return No(PwEvent.Differs, "check no-snapshot");
            if (!mNamed) return No(PwEvent.Differs, "check statics-not-compared");
            PwVerdict v = again ? PwCheckCore.Again(mWorld, mSnap) : PwCheckCore.Check(mWorld, mSnap, 8);
            P.Log("clouded: pw-check lot=0x" + lot.ToString("X") + " " + v);
            return v.Answer == PwResult.Same ? PwEvent.Done : No(v.Answer == PwResult.TaskHit ? PwEvent.TaskCtx : PwEvent.Differs, "check " + v.Reason);
        }

        public PwEvent Check(ulong lot)
        {
            string no = P.Gates(lot);
            if (no != null) return No(PwEvent.Refused, no);
            return Final(lot, false);   // last: the gates run game code
        }

        public bool Released;   // this take got to its release step, whatever that answered
        public PwEvent Release(ulong lot) { Released = true; string no = P.Release(lot); return no == null ? PwEvent.Done : No(PwEvent.Refused, no); }

        public PwEvent Confirm(ulong lot)
        {
            string no = P.ConfirmGate(lot);
            if (no != null) return No(PwEvent.Refused, no);
            byte[] doors = new byte[24];   // read at the open, many frames ago
            int d = P.Doors(lot, doors);
            if (d < 0 || BitConverter.ToString(d == 0 ? new byte[0] : doors) != BitConverter.ToString(mDoors ?? new byte[0])) return No(PwEvent.Differs, "doors-changed");
            if (!DoorsAsEa(lot, mDoors)) return No(PwEvent.Differs, "doors-other-door");
            return Final(lot, true);   // same call as Check (PwCore.OneCall): nothing yields between them
        }

        public PwEvent Swap(int take, ulong lot) { return P.Swap(take, lot, mSnap) ? PwEvent.Done : No(PwEvent.Fail, "swap"); }

        public PwEvent Detach(ulong lot, bool now)
        {
            if (mChanged) return PwEvent.Differs;   // the re-cloud forgets its list before it compares: a second call would skip it
            if (mDetached) return PwEvent.Done;
            mChanged = true;                        // stays so when the call throws: its list may be gone
            long t = P.NowUs();
            int rc = P.Detach(lot);
            long us = P.NowUs() - t;
            mChanged = rc == 0;
            if (rc == 0) { return No(PwEvent.Differs, "changed-before-detach"); }
            if (rc != 1) return No(PwEvent.Fail, "detach " + rc);
            mDetached = true;
            SliceLog("detach", lot, 1, us, us);
            return PwEvent.Done;
        }

        public PwEvent Drop(ulong lot, bool now)
        {
            if (mChanged) return PwEvent.Differs;
            if (!mDetached) return No(PwEvent.Fail, "drop-before-detach");
            int rc = P.Drop(lot, now);
            return rc == 1 ? PwEvent.Done : rc == 0 ? PwEvent.More : No(PwEvent.Fail, "drop " + rc);
        }

        public PwEvent Poll(ulong lot)
        {
            return P.Gone(lot) ? PwEvent.LotGone : P.Exempt(lot) ? PwEvent.Household : P.Dirty(lot) ? PwEvent.EditTown : PwEvent.More;
        }

        public long LiveMs() { return P.LiveMs(); }
        public bool Exempt(ulong lot) { return P.Exempt(lot); }
        public bool HalfOut(ulong lot) { return P.HalfOut(lot); }
        public bool OutOfPlay() { return P.OutOfPlay(); }
        public PwEvent Compare(int take, out string cause) { return P.Compare(take, out cause); }
        public PwFacts Facts(ulong lot) { return P.Facts(lot); }
        public void Tasks(ulong lot, out int ctx, out int ended) { P.Tasks(lot, out ctx, out ended); }
        public void Reattach(ulong lot) { P.Reattach(lot); }
        public int IdsHeld(ulong lot) { return P.IdsHeld(lot); }
        public long IdsLost() { return P.IdsLost(); }
        public bool LotOut(ulong lot) { return P.LotOut(lot); }
        public void CloseRecords() { P.RecClose(); }
        // a posted shadow job outlives the take: PwShadow closes and cancels once the worker has answered
        public void CloseNative() { if (!(Shadow && Posted)) P.NatClose(); }
        public void FreeBuffers() { P.FreeBuffers(); }
        public void PackCancel(int take) { if (!(Shadow && Posted)) P.PackCancel(take); }
        public void Log(string line) { P.Log(line); }
    }

    // One take in play. Where the take asks for EA's writer ToEa says whether EA's may take the lot now, else it stays loaded for another try after a pause.
    public sealed class PwPlay
    {
        struct Hold { public int N; public long Until; }
        public const int kPauseMs = 40000, kPauseMaxMs = 640000;
        readonly IPwPort P;
        public readonly PwAdapter A;
        public readonly PwTakeRun Run;
        readonly Dictionary<ulong, Hold> mHold = new Dictionary<ulong, Hold>();
        readonly List<ulong> mAfter = new List<ulong>();   // the last take ended after its release began and left the lot in: only our writer tries again
        ulong mLot;                 // 0 = no take of ours is open
        long mT0, mLongest;
        string mLongestAt = "-";
        bool mToEa;
        public string Result = "-";     // of the last take: written, half, stays

        public PwPlay(IPwPort p) { P = p; A = new PwAdapter(p); Run = new PwTakeRun(A, new PwCounts()); mDangleSeen = p.IdsLost(); }

        int mLostSeen; long mDangleSeen;
        // refs lost since last asked: by a take that was mended at a save, or at any attach (a later page-in too)
        public int TakeLost()
        {
            long d = P.IdsLost();
            int n = Run.LostRefs - mLostSeen + (int)Math.Max(0, d - mDangleSeen);
            mLostSeen = Run.LostRefs; mDangleSeen = d;
            return n;
        }

        public bool Open { get { return mLot != 0; } }

        // null: the take runs. Else why not; the lot stays loaded.
        public string Begin(ulong lot, bool shadow = false)
        {
            Hold h;
            if (mLot != 0) return "busy";
            if (mHold.TryGetValue(lot, out h) && P.LiveMs() < h.Until) return "pause";
            A.Shadow = shadow; A.Released = false;
            if (!Run.Begin(lot, shadow)) return Run.Why;
            mLot = lot; mT0 = P.NowUs(); mLongest = 0; mLongestAt = "-"; mToEa = false;
            return null;
        }

        // ms until a take of this lot can start: the take's own waits and the pause held here
        public long WaitMs(ulong lot)
        {
            Hold h;
            long ms = Run.WaitMs(lot, false);
            if (mHold.TryGetValue(lot, out h)) ms = Math.Max(ms, h.Until - P.LiveMs());
            return ms;
        }

        // as WaitMs, but 0 when EA's writer may take the lot during our pause
        // Open or unclosed: at least 1, no writer starts while something of a take is open
        public long HoldMs(ulong lot) { return Open || Run.Unclosed ? Math.Max(1, WaitMs(lot)) : Broken(lot) || mAfter.Contains(lot) ? WaitMs(lot) : 0; }

        // May EA's writer take this lot now, in the step in which Begin said no or the take ended? begun: what Begin answered.
        // Only if nothing of ours is open and the take never got to its release. Not after a stop: the lot, a save or a trip wants it in.
        public bool ToEa(ulong lot, string begun)
        {
            if (Open || Run.Unclosed || Broken(lot) || mAfter.Contains(lot) || P.LotOut(lot)) return false;
            return begun == "pause" || begun == null && Run.LastEnd == PwEnd.Retry;
        }

        public bool Broken(ulong lot) { return Run.Broken(lot); }   // no writer, EA's included

        // a page-in of the lot whose own drop is running: the rest of it now. A paused game gives the take no step, the page-in would wait on it
        public bool Flush(ulong lot)
        {
            if (mLot == 0 || lot != mLot || Run.Phase != PwPhase.Detach && Run.Phase != PwPhase.Drop) return false;
            Abort(lot, PwEvent.PageIn, "page-in");
            return true;
        }
        public void Whole(ulong lot) { Run.Whole(lot); }             // a page-in brought the lot back whole

        public void Step() { long t = P.NowUs(); A.At = Run.Phase.ToString(); Run.Step(); After(t); }
        public void EaDone() { long t = P.NowUs(); A.At = Run.Phase.ToString(); Run.EaDone(mLot, true); After(t); }   // shadow: EA's page is written

        // a page-in ends with the token maps our records read. After the swap the take goes on: finishing it here would hold the page-in up
        public void PageIn()
        {
            if (mLot != 0 && Run.Phase != PwPhase.Detach && Run.Phase != PwPhase.Drop) Abort(0, PwEvent.PageIn, "page-in");
        }

        public void Abort(ulong lot, PwEvent why, string name)
        {
            long t = P.NowUs();
            A.At = "Abort-" + Run.Phase;
            if (mLot != 0 && (lot == 0 || lot == mLot) && A.Reason == null) A.Reason = name;
            Run.Abort(lot, why);
            if (why == PwEvent.Load) { mHold.Clear(); mAfter.Clear(); mDangleSeen = 0; }   // the game clears its count at a load
            After(t);
            if (why == PwEvent.Load) A.WorldGone();
        }

        // the freeze timed out: a failed take with its growing pause, in which EA's writer may have the lot; not a stop
        public bool Expire(string name)
        {
            long t = P.NowUs();
            A.At = "Expire-" + Run.Phase;
            if (mLot == 0 || !Run.Expire()) return false;
            if (A.Reason == null) A.Reason = name;
            After(t);
            return true;
        }

        void After(long t)
        {
            if (mLot == 0) return;
            // EA's writer is never run from here; back in play a Step ends the take
            if (Run.Phase == PwPhase.EaWrite && !A.Shadow) { mToEa = true; if (A.OutOfPlay()) Run.EaDone(mLot, false); else Run.Step(); }
            long now = P.NowUs();
            if (now - t > mLongest) { mLongest = now - t; mLongestAt = A.At; }
            if (Run.Phase != PwPhase.Idle) return;
            PwEnd end = Run.LastEnd;
            Result = end == PwEnd.Kept ? "written" : end == PwEnd.Half ? "half" : "stays";
            mAfter.Remove(mLot);
            if (A.Released && end != PwEnd.Kept) mAfter.Add(mLot);
            if (end == PwEnd.Kept || end == PwEnd.Half) mHold.Remove(mLot);
            else if (mToEa)
            {
                Hold h;
                mHold.TryGetValue(mLot, out h);
                h.Until = P.LiveMs() + Math.Min(kPauseMaxMs, (long)kPauseMs << Math.Min(h.N, 4)); h.N++;
                mHold[mLot] = h;
            }
            if (!A.Shadow) P.Log("pw-own lot=0x" + mLot.ToString("X16") + " result=" + Result + " reason=" + (A.Reason ?? (end == PwEnd.Kept ? "-" : end.ToString()))
                + " longest=" + (mLongest / 1000.0).ToString("F1") + " total=" + ((now - mT0) / 1000.0).ToString("F1") + " step=" + mLongestAt + " bytes=" + A.Bytes);
            mLot = 0;
        }
    }

    // Shadow run: EA's page stays the one in use, ours is a file nothing reads. The take runs in one sim step, the worker's
    // answer is collected on a later tick. Nothing here returns anything to the caller.
    public sealed class PwShadow
    {
        public const long kBoundUs = 20000000;   // of the wait for the worker, no step waits on it
        public long BoundUs = 150000;   // of the steps in the one sim step (kCloudedOwnPageShadowMs); asked between two steps
        readonly IPwPort P;
        public readonly PwPlay Play;
        ulong mLot;
        int mTake, mObjects;        // mTake: the posted job not yet answered, 0 = none
        long mT0, mPosted, mLongest;

        public PwShadow(IPwPort p) { P = p; Play = new PwPlay(p); }
        public bool Pending { get { return mTake != 0; } }

        public void Run(ulong lot, bool partial)
        {
            try
            {
                if (partial || mTake != 0) { P.Log(Line(lot, partial ? "partial-lot" : "busy", 0, 0, 0, 0, 0)); return; }
                Take(lot);
            }
            catch (Exception x)
            {
                if (x.GetType().Name == "ResetException") throw;   // the caller books the lot first
                Quiet(delegate { P.Log(Line(lot, "threw-" + x.GetType().Name, 0, 0, 0, 0, 0)); });
            }
        }

        void Take(ulong lot)
        {
            mLot = lot; mT0 = P.NowUs(); mLongest = 0; mObjects = 0;
            string no = Play.Begin(lot, true), late = null;
            if (no != null) { P.Log(Line(lot, no, 0, 0, 0, 0, P.NowUs() - mT0)); return; }
            bool through = false;
            try
            {
                mObjects = P.Facts(lot).Objects;
                for (int after = 0; Play.Open && after < 8; )
                {
                    if (late != null) after++;   // an ended take needs a step or two; a bound all the same
                    else if (P.NowUs() - mT0 > BoundUs) { late = "timeout-over-" + BoundUs / 1000 + "ms"; Play.Abort(0, PwEvent.PageIn, late); continue; }
                    long t = P.NowUs();
                    if (Play.Run.Phase == PwPhase.EaWrite) Play.EaDone(); else Play.Step();
                    mLongest = Math.Max(mLongest, P.NowUs() - t);
                }
                through = true;
            }
            finally
            {
                if (Play.Open) Quiet(delegate { Play.Abort(0, PwEvent.Load, "stuck"); });
                if (!through || !Play.A.Posted || late != null) Close(Play.A.Take);
            }
            if (Play.A.Posted && late == null) { mTake = Play.A.Take; mPosted = P.NowUs(); return; }
            Report(late ?? Play.A.Reason ?? "not-posted");
        }

        // every tick in which the game runs
        public void Tick()
        {
            if (mTake == 0) return;
            string result;
            try
            {
                int bytes, rc = P.PackPoll(mTake, out bytes);
                if (rc == 0 && P.NowUs() - mPosted <= kBoundUs) return;
                result = rc == 1 ? "ok" : rc == 0 ? "timeout" : "pack " + rc;
            }
            catch (Exception x) { result = "threw-" + x.GetType().Name; }
            End(result);
        }

        public void WorldLoad() { Quiet(delegate { Play.Abort(0, PwEvent.Load, "load"); }); if (mTake != 0) End("world-load"); }

        void End(string result)
        {
            int take = mTake;
            mTake = 0;
            Close(take);
            Quiet(delegate { Report(result); });
        }

        // the writer first: after a good answer the cancel deletes nothing
        void Close(int take) { Quiet(delegate { P.NatClose(); }); Quiet(delegate { P.PackCancel(take); }); }

        void Quiet(PwAct a)
        {
            try { a(); }
            catch (Exception x) { try { P.Log("pw-shadow lot=0x" + mLot.ToString("X16") + " threw " + x.GetType().Name + ": " + x.Message); } catch (Exception) { } }
        }

        void Report(string result)
        {
            P.Log(Line(mLot, result, Play.A.Records, mObjects, Play.A.Refused, mLongest, P.NowUs() - mT0));
            if (Play.A.Unproven.Count > 0) P.Log("pw-shadow types lot=0x" + mLot.ToString("X16") + " " + string.Join(" ", Play.A.Unproven.ToArray()));
        }

        // gen: the managed side has no reader of the row's gen; the native "pwnat pair" line has it
        static string Line(ulong lot, string result, int records, int objects, int refused, long longestUs, long totalUs)
        {
            return "pw-shadow lot=0x" + lot.ToString("X16") + " gen=- result=" + result.Replace(' ', '-') + " records=" + records + " objects=" + objects
                + " refused=" + refused + " longest=" + (longestUs / 1000.0).ToString("F1") + " total=" + (totalUs / 1000.0).ToString("F1");
        }
    }
}
#endif

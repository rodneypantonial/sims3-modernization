using System;

namespace Ts3Fixes
{
    // Pure half of the sliced lot write (docs/12390 jobs 2 and 3): no game types, tools/selftest/recloudwriteslice.
    public static class RecloudWriteSliceCore
    {
        public const int kEndNormal = 0, kEndOurs = 1, kEndAbort = 2;
        public const int kSamePreset = 4;   // OutWrite's `same` word: preset set+0x19 before the lot save

        public static string EndName(int kind)
        {
            return kind == kEndNormal ? "normal" : kind == kEndOurs ? "ours" : kind == kEndAbort ? "ours-abort" : "unknown";
        }

        // the world lot keeps the whole path: its save begins the script save again (design doc check 4). The re-cloud itself goes on.
        public static bool UseSlice(bool on, bool hooked, bool worldLot) { return on && hooked && !worldLot; }

        // why a parked write ends early. The lot stays loaded and is tried again later; the player's action never waits.
        public const int kWhyAnotherWrite = 1, kWhySave = 2, kWhyLoad = 4, kWhyTravel = 8, kWhyQuit = 16, kWhyEditTown = 32,
            kWhyLotEdit = 64, kWhyFamily = 128, kWhyEntered = 256, kWhyLotGone = 512, kWhyRounds = 1024, kWhyThrow = 2048;
        static readonly string[] kWhyNames = { "another-write", "save", "load", "travel", "quit", "edit-town", "lot-edit",
            "family-switch", "lot-entered", "lot-gone", "rounds", "throw" };

        public static string AbortWhy(int flags)
        {
            for (int i = 0; i < kWhyNames.Length; i++) if ((flags & (1 << i)) != 0) return kWhyNames[i];
            return null;
        }
    }

    public delegate long RwsClock();
    public delegate bool RwsStale();

    public delegate object[] RwsWorld();     // every object there is now
    public delegate void RwsSeedName(object o);  // gives it its page name if it needs one
    public delegate void RwsRest();

    // The page writer's seed in parts (docs/handoff/pw-seed-slices-0101.md). Invariant: when it ends, every object that is in the
    // world in that call has been given to name(), as by a one-call seed. Kept by a last part with no yield: it reads the world
    // again, names what is new, hands every object named before to gone() (which drops the name of a destroyed one), then runs rest().
    public static class RwsSeed
    {
        sealed class ByRef : System.Collections.Generic.IEqualityComparer<object>
        {
            bool System.Collections.Generic.IEqualityComparer<object>.Equals(object a, object b) { return ReferenceEquals(a, b); }
            int System.Collections.Generic.IEqualityComparer<object>.GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
        }

        // before: work that reads nothing of the world list. budgetUs long.MaxValue: one call.
        public static System.Collections.Generic.IEnumerator<bool> Steps(System.Collections.Generic.IEnumerator<int> before, RwsWorld world, RwsSeedName name, RwsSeedName gone, RwsRest rest, RwsClock us, long budgetUs)
        {
            long t0 = us();
            while (before.MoveNext()) if (us() - t0 >= budgetUs) { yield return true; t0 = us(); }
            System.Collections.Generic.Dictionary<object, bool> seen = budgetUs == long.MaxValue ? null : new System.Collections.Generic.Dictionary<object, bool>(new ByRef());
            bool cut = false;
            foreach (object o in world())
            {
                name(o);
                if (seen != null && o != null) seen[o] = true;
                if (us() - t0 >= budgetUs) { yield return true; cut = true; t0 = us(); }
            }
            if (cut)
            {
                foreach (object o in world()) if (o != null && !seen.ContainsKey(o)) name(o);
                foreach (object o in seen.Keys) gone(o);   // destroyed between two slices
            }
            rest();
        }
    }

    // The stream and object list behind EA's PersistWriter.End record loop. The header is written by the caller before the
    // first Step, the tables by WriteTables.
    public interface IRwsRecords
    {
        int Count { get; }              // mObjectsInOrder.Count; grows while records are written
        int Written { get; }            // mObjectTable.Count
        int Position { get; }
        void AddPosition(int pos);
        void SetPosition(int i, int pos);   // the table entry of record i now points at pos
        bool PreSave(int i);            // the object's own PersistPreSave, again; false when it has none
        int Reference(int i);           // mReference, negative: the record is the object itself
        void WriteReference(int reference);
        void Save(int i);               // SaveBaseObject(i + 1, entry)
        void SaveNull(int i);           // SaveBaseObject(i + 1, null, null, null)
        void Rewind(int pos);           // flush, seek back
        void WriteTables();
        // one hash per record from `first` on, over everything that record's bytes are made of. False: one of them cannot
        // be hashed. A batch, so the re-hash at the end can use threads.
        bool Hashes(int first, ulong[] into);
    }

    // docs/12390 driver: EA's record loop, resumable between two records and nowhere else. One Step per frame; Finish inside
    // EA's EndSaveObjects. Nothing counts as the lot's page unless Finish returned true.
    public sealed class RwsDriver
    {
        const int kIdle = 0, kRecords = 1, kDone = 2, kAborted = 3, kSealing = 4;
        readonly IRwsRecords r;
        readonly RwsClock clock;
        int state, next;
        int checkedTo = -1;                     // records compared by the seal so far; -1: its own records are not written yet
        bool compared;
        readonly System.Collections.Generic.List<ulong> written = new System.Collections.Generic.List<ulong>();
        public int Late = -1;                   // the task states: they keep their number, their record is written in Finish
        public bool Strict;                     // a throwing record ends the write (EA's writer takes the lot), not a null record
        bool blind;                             // a record without a hash: this write can never be checked
        public int Slices;
        public long LongestUs, TotalUs;         // with HashUs, the hash part of the slices
        public long HashUs, FinishHashUs;

        public RwsDriver(IRwsRecords records, RwsClock us) { r = records; clock = us; }

        public bool IsOpen { get { return state == kRecords; } }
        public bool Sealing { get { return state == kSealing; } }     // Finish wants another call
        public bool AllWritten { get { return state == kRecords && next >= r.Count; } }

        public bool Begin()
        {
            if (state != kIdle) return false;   // one write per driver: a failed one leaves a stream nobody may continue
            state = kRecords;
            return true;
        }

        // one frame's share: at least one record, so a small budget still ends. True: no record left.
        public bool Step(long budgetUs)
        {
            if (state != kRecords) return false;
            long t0 = clock(), now = t0;
            int first = next;
            try
            {
                while (next < r.Count && (now == t0 || now - t0 < budgetUs))
                {
                    Record();
                    now = clock();
                }
                // one call for the whole slice: each call reads the memory regions again (up to about 1 ms)
                HashTo(first);
                long hashed = clock();
                HashUs += hashed - now;
                now = hashed;
            }
            catch { state = kAborted; throw; }
            Slices++;
            TotalUs += now - t0;
            if (now - t0 > LongestUs) LongestUs = now - t0;
            return next >= r.Count;
        }

        // the rest of the records (the task states are added last) and the tables, in one go. stale: did anything written in an
        // earlier frame change since that the record hashes cannot see
        // (objects made or destroyed, static references)? Unknown counts as yes, so null refuses.
        public bool Finish(RwsStale stale) { return Finish(stale, null); }

        // again: records of PersistPreSave types only, they change themselves when saved. Any other record here is refused.
        // Each is written once more at the end, its table entry moves, the old bytes stay dead.
        // With a budget the compare may take more calls: false and Sealing. A record that changes after its compare is not seen here,
        // the final check of the page hashes all of them again.
        public bool Finish(RwsStale stale, int[] again, long budgetUs = long.MaxValue)
        {
            if (state != kRecords && state != kSealing) return false;
            if (state == kSealing || Late >= 0 || again != null) return Seal(stale, again ?? new int[0], budgetUs);
            state = kAborted;                   // until complete
            if (stale == null || stale() || !Unchanged(0, long.MaxValue)) return false;
            while (next < r.Count) Record();
            if (r.Written != r.Count) return false;
            r.WriteTables();
            state = kDone;
            return true;
        }

        // As Finish, but game code runs in here (PersistPreSave, task states), so every record is checked after all of it.
        bool Seal(RwsStale stale, int[] again, long budgetUs)
        {
            long t0 = clock();
            state = kAborted;                   // until complete
            if (checkedTo < 0 && !Last(stale, again)) return false;
            if (r.Written != r.Count || !Unchanged(t0, budgetUs)) return false;
            // the tables get a call of their own
            if (checkedTo < written.Count || budgetUs != long.MaxValue && !compared) { compared = checkedTo >= written.Count; state = kSealing; return false; }
            r.WriteTables();
            state = kDone;
            return true;
        }

        // the records the seal writes itself, in one call
        bool Last(RwsStale stale, int[] again)
        {
            if (stale == null || blind || Late >= r.Count) return false;
            Rest();
            foreach (int i in again)
            {
                if (i < 0 || i >= written.Count || i == Late || r.Reference(i) >= 0) return false;
                if (!r.PreSave(i)) return false;
                r.SetPosition(i, r.Position);
                r.Save(i);                      // a throw here ends the write: the old bytes are out of date
                ulong[] h = new ulong[1];
                if (!r.Hashes(i, h)) return false;
                written[i] = h[0];
            }
            Rest();                             // objects first seen in a second write
            if (Late >= 0)
            {
                r.SetPosition(Late, r.Position);
                r.Save(Late);
                Rest();
            }
            return !blind && !stale();
        }

        void Rest()
        {
            int first = next;
            while (next < r.Count) Record();
            HashTo(first);
        }

        // hashes of records [first, next); the late record has none, it is written in the frame of the check
        void HashTo(int first)
        {
            if (Late >= first && Late < next) { HashRange(first, Late); if (!blind) written.Add(0); first = Late + 1; }
            HashRange(first, next);
        }

        void HashRange(int first, int end)
        {
            if (end <= first || blind) return;
            ulong[] h = new ulong[end - first];
            if (r.Hashes(first, h)) written.AddRange(h); else blind = true;
        }

        // the records of earlier frames against their hashes. Those written from here on share the frame with the check.
        bool Unchanged(long t0, long budgetUs)
        {
            if (blind) return false;
            if (checkedTo < 0) checkedTo = 0;
            int chunk = budgetUs == long.MaxValue ? Math.Max(1, written.Count) : 256;   // each Hashes call reads the memory regions again
            while (checkedTo < written.Count)
            {
                if (checkedTo == Late) { checkedTo++; continue; }
                int end = Math.Min(written.Count, checkedTo + chunk);
                if (checkedTo < Late && end > Late) end = Late;
                ulong[] now = new ulong[end - checkedTo];
                long h0 = clock();
                bool read = r.Hashes(checkedTo, now);
                long h1 = clock();
                FinishHashUs += h1 - h0;
                if (!read) return false;
                for (int i = 0; i < now.Length; i++) if (now[i] != written[checkedTo + i]) return false;
                checkedTo = end;
                if (h1 - t0 >= budgetUs) break;
                if (h1 - h0 < budgetUs / 8 && chunk < 65536) chunk *= 2;
            }
            return true;
        }

        public string Abort(int flags)
        {
            string why = RecloudWriteSliceCore.AbortWhy(flags);
            if (why == null || state != kRecords && state != kSealing) return null;
            state = kAborted;
            return why;
        }

        void Record()
        {
            if (next == Late) { r.AddPosition(0); next++; return; }
            int pos = r.Position;
            r.AddPosition(pos);
            int reference = r.Reference(next);
            if (reference >= 0) r.WriteReference(reference);
            else
            {
                try { r.Save(next); }
                catch (Exception) { if (Strict) throw; r.Rewind(pos); r.SaveNull(next); }
            }
            next++;
        }
    }

    public delegate void RwsCancel();
    public delegate void RwsRelease(uint handle);
    public delegate object RwsGet(int i);
    public delegate void RwsSet(int i, object value);

    // LoadSaveManager's three save statics (0 sNativeWriter, 1 mObjectGroupWriter, 2 sTaskStates): ours are in them only
    // between Enter and Leave, theirs otherwise. Begin..End is one sliced write.
    public sealed class RwsStatics
    {
        public const int kCount = 3;
        readonly RwsGet get;
        readonly RwsSet set;
        readonly object[] ours = new object[kCount], theirs = new object[kCount];
        int depth;
        bool open, released, ending;

        public RwsStatics(RwsGet g, RwsSet s) { get = g; set = s; }

        public bool IsOpen { get { return open; } }

        // only between Enter and Leave: are these three still the ones in the statics
        public bool Holds(object[] mine)
        {
            for (int i = 0; i < kCount; i++) if (!ReferenceEquals(get(i), mine[i])) return false;
            return true;
        }

        // false: a write is already open, only one at a time
        public bool Begin()
        {
            if (open) return false;
            open = true;
            released = false;
            Enter();
            return true;
        }

        // ends the open write before an event's own code runs: cancel ends EA's cycle (our abort, nothing written), then theirs
        // are in the statics. Returns the reason, null when there was nothing to end.
        public string AbortIf(int flags, RwsCancel cancel)
        {
            string why = RecloudWriteSliceCore.AbortWhy(flags);
            if (why == null || !open || ending) return null;
            ending = true;
            try { cancel(); }
            catch (Exception x) { why += " cancel-threw " + x.GetType().Name; }
            finally { End(); ending = false; }
            return why;
        }

        public void Enter()
        {
            if (depth++ > 0) return;
            int done = 0;
            try
            {
                for (int i = 0; i < kCount; i++) theirs[i] = get(i);
                while (done < kCount) { set(done, ours[done]); done++; }
            }
            catch
            {
                depth = 0;                      // nobody will call Leave: theirs go back here
                while (done-- > 0) set(done, theirs[done]);
                throw;
            }
        }

        public void Leave()
        {
            if (depth == 0 || --depth > 0) return;
            for (int i = 0; i < kCount; i++) { ours[i] = get(i); set(i, theirs[i]); theirs[i] = null; }
        }

        public void End()
        {
            if (depth > 1) depth = 1;   // whatever is still entered, theirs go back
            Leave();
            Array.Clear(ours, 0, kCount);
            open = false;
        }

        // EA's script save cycle is ending. True: it was our abort, handled here (nothing written), EA's body must not run.
        // handle: the stream handle EA's body would have closed; released at most once per write.
        public bool Abort(int kind, uint handle, RwsRelease release)
        {
            if (!open || kind != RecloudWriteSliceCore.kEndAbort) return false;
            Enter();
            try
            {
                for (int i = 0; i < kCount; i++)
                {
                    IDisposable d = i == 0 ? null : get(i) as IDisposable;   // EA never disposes the native writer
                    set(i, null);
                    if (d != null) try { d.Dispose(); } catch (Exception) { }
                }
                if (handle != 0 && !released)   // 0 would make the writer create a new stream
                {
                    released = true;
                    try { release(handle); } catch (Exception) { }
                }
            }
            finally { Leave(); }
            return true;
        }
    }
}

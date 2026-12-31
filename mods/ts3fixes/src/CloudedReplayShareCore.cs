using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // Shares the typed world queries of the world-start replays inside one CbRunChecks pass (kCloudedReplayShare). No game types
    // (offline selftest: tools/selftest/cloudedreplayshare). A shared result is given out only while it equals a new query:
    // - every create since the result was read is in ts3native's create ring (docs/389 N2, object event 4): a create of a cached
    //   type drops that type; one with no script object yet is asked again at every lookup (a typed query cannot return it either)
    // - an object made before the read whose script object came later (another task ran in a yield) has no new ring record: Enter,
    //   at each replay start, looks at the lot's own objects and at the whole ring for one that a result of its type lacks
    // - an object destroyed since is left out; an id that now has another script object drops the type
    // Ring off, a record overwritten, or no pass open: a query every time, as without the switch.
    public class ReplayShareCore
    {
        public delegate ulong IdAt(int seq);         // the game's mscorlib has no Func
        public delegate object TargetOf(ulong id);   // the script object of an id, null = none
        public delegate ulong IdOf(object o);
        public delegate bool GoneOf(object o);
        public delegate T[] QueryOf<T>();

        abstract class Entry { public readonly Dictionary<ulong, bool> Ids = new Dictionary<ulong, bool>(); public abstract bool Is(object o); }
        class Entry<T> : Entry { public T[] Items; public override bool Is(object o) { return o is T; } }

        readonly IdAt mIdAt; readonly TargetOf mTarget; readonly IdOf mId; readonly GoneOf mGone;
        readonly Dictionary<Type, Entry> mBy = new Dictionary<Type, Entry>();
        readonly List<ulong> mBare = new List<ulong>();   // created in this pass, no script object yet
        int mSeq = -1;
        public bool Open;
        public bool Any { get { return mBy.Count > 0; } }
        public int Queries, Shared, Drops;   // cost line; the caller clears them

        public ReplayShareCore(IdAt idAt, TargetOf target, IdOf id, GoneOf gone) { mIdAt = idAt; mTarget = target; mId = id; mGone = gone; }

        public void Begin() { Clear(); Open = true; }
        public void End() { Clear(); Open = false; }   // no script object is held after the pass
        void Clear() { mBy.Clear(); mBare.Clear(); mSeq = -1; }

        void DropOf(object o, ulong id, bool onlyMissing)
        {
            List<Type> gone = null;
            foreach (KeyValuePair<Type, Entry> e in mBy)
                if (e.Value.Is(o) && !(onlyMissing && e.Value.Ids.ContainsKey(id))) { if (gone == null) gone = new List<Type>(); gone.Add(e.Key); }
            if (gone != null) foreach (Type t in gone) { mBy.Remove(t); Drops++; }
        }

        // creates since the last look; false = the ring cannot answer
        bool Read(int head)
        {
            if (head < 0) { Clear(); return false; }
            if (mSeq < 0) mSeq = head;
            if (head < mSeq) { Clear(); mSeq = head; }
            for (int i = mBare.Count - 1; i >= 0; i--)
            {
                object o = mTarget(mBare[i]);
                if (o != null) { DropOf(o, mBare[i], false); mBare.RemoveAt(i); }
            }
            for (; mSeq < head; mSeq++)
            {
                ulong id = mIdAt(mSeq);
                if (id == 0) { Clear(); mSeq = head; break; }   // overwritten: more creates than the ring holds
                object o = mTarget(id);
                if (o != null) DropOf(o, id, false); else mBare.Add(id);
            }
            return true;
        }

        // a lot's replay starts: lotObjects = its objects now
        public void Enter(int head, int cap, object[] lotObjects)
        {
            if (!Open || mBy.Count == 0 || !Read(head)) return;
            foreach (object o in lotObjects) if (o != null) DropOf(o, mId(o), true);
            for (int s = Math.Max(0, head - cap); s < head && mBy.Count > 0; s++)
            {
                ulong id = mIdAt(s);
                object o = id == 0 ? null : mTarget(id);
                if (o != null) DropOf(o, id, true);
            }
        }

        public T[] Get<T>(int head, QueryOf<T> query)
        {
            if (!Open || !Read(head)) { Queries++; return query(); }
            Entry x;
            if (mBy.TryGetValue(typeof(T), out x))
            {
                List<T> live = new List<T>();
                bool same = true;
                foreach (T o in ((Entry<T>)x).Items)
                {
                    if (o == null || mGone(o)) continue;
                    object now = mTarget(mId(o));
                    if (now == null) continue;
                    if (!ReferenceEquals(now, o)) { same = false; break; }
                    live.Add(o);
                }
                if (same) { Shared++; return live.ToArray(); }
                mBy.Remove(typeof(T)); Drops++;
            }
            Queries++;
            Entry<T> e = new Entry<T>();
            e.Items = query();
            foreach (T o in e.Items) if (o != null) e.Ids[mId(o)] = true;
            mBy[typeof(T)] = e;
            return e.Items;
        }
    }
}

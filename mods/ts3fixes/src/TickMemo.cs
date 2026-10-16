using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // Game-independent parts of the docs/74 hot-spot fixes (ScriptHotSpots.cs), kept free of game types so the offline
    // self-test (tools/selftest/hotspots) compiles them alone.

    // When data kept for "this sim tick" must be rebuilt: another Simulator tick, another owner (e.g. the active
    // household), or more than kMaxAgeMs of wall time since it was built (modes where ticks stop), as SpatialCache.cs.
    public sealed class TickStamp
    {
        public const int kMaxAgeMs = 100;
        long mTick = -1;
        object mOwner;
        int mStampMs;
        bool mValid;

        // True = stale: the caller rebuilds its data, and the stamp now names (tick, owner, nowMs).
        public bool Renew(long tick, object owner, int nowMs)
        {
            int age = unchecked(nowMs - mStampMs);
            if (mValid && tick == mTick && ReferenceEquals(owner, mOwner) && age >= 0 && age <= kMaxAgeMs) return false;
            mValid = true; mTick = tick; mOwner = owner; mStampMs = nowMs;
            return true;
        }

        public void Reset() { mValid = false; mOwner = null; }
    }

    // A handful of objects compared by reference (the lots the active household's Sims stand on: at most a few).
    public sealed class RefSet
    {
        object[] mItems = new object[8];
        int mCount;

        public int Count { get { return mCount; } }
        public void Clear() { Array.Clear(mItems, 0, mCount); mCount = 0; }
        public bool Contains(object o)
        {
            for (int i = 0; i < mCount; i++) if (ReferenceEquals(mItems[i], o)) return true;
            return false;
        }
        public void Add(object o)
        {
            if (o == null || Contains(o)) return;
            if (mCount == mItems.Length) Array.Resize(ref mItems, mCount * 2);
            mItems[mCount++] = o;
        }
    }
}

using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // The game's mscorlib (.NET 2.0) has no Func or plain Action.
    public delegate long ElapsedUs();
    public delegate void Job();

    // Game-independent parts of EaSpread.cs (docs/147), kept apart for the offline self-check (tools/selftest/easpread).
    public static class EaSpreadCore
    {
        public const int kSliceUs = 2000;    // a slice ends after this much work...
        public const int kMaxLots = 4;       // ...or after this many lots,
        public const int kMaxActors = 16;    // Sims (nightly NPC inventory seeding + stuck-check alarms),
        public const int kMaxDecayKeys = 64; // or Sims whose relationships decay, whichever comes first

        public static bool SliceFull(int items, long elapsedUs, int maxItems, long maxUs) { return items >= maxItems || elapsedUs >= maxUs; }

        // The pet pool keeps one alarm handle. EA's callback clears it without removing a pending alarm, so a fire while the
        // stored alarm is still due later comes from a second chain; running it would keep both chains alive (docs/147 §3.1).
        public static bool ExtraPoolFire(float storedAlarmMinutesLeft) { return storedAlarmMinutesLeft > 0f; }

        // EA's Relationship.DecayAll handles each pair once, under the Sim with the lower id.
        public static bool OwnsPair(ulong keyId, ulong otherId) { return keyId < otherId; }
    }

    // A one-shot pass over a snapshot of items, a slice at a time. Each item is handed out exactly once, in order; a slice
    // runs at least one item, so every pass ends.
    public sealed class SlicedPass<T>
    {
        readonly List<T> mItems;
        int mNext;

        public SlicedPass(IEnumerable<T> items) { mItems = new List<T>(items); }

        public int Count { get { return mItems.Count; } }
        public bool Done { get { return mNext >= mItems.Count; } }

        // elapsedUs: microseconds since the slice started.
        public int RunSlice(Action<T> work, int maxItems, long maxUs, ElapsedUs elapsedUs)
        {
            int n = 0;
            while (mNext < mItems.Count && (n == 0 || !EaSpreadCore.SliceFull(n, elapsedUs(), maxItems, maxUs)))
            {
                work(mItems[mNext++]);
                n++;
            }
            return n;
        }

        public int RunRest(Action<T> work)
        {
            int n = 0;
            while (mNext < mItems.Count) { work(mItems[mNext++]); n++; }
            return n;
        }
    }

    // A daily pass (one step per item per alarm) spread over ticks. A pass still running when the next alarm fires is
    // finished first, so no item misses a day or gets two steps for one day.
    public sealed class DailyPass<T>
    {
        SlicedPass<T> mPass;
        Action<T> mWork;
        Job mEnd;

        public bool Running { get { return mPass != null; } }

        // True when the previous day's pass had to be finished first.
        public bool Begin(IEnumerable<T> items, Action<T> work, Job end)
        {
            bool finishedOld = Running;
            Finish();
            mPass = new SlicedPass<T>(items);
            mWork = work;
            mEnd = end;
            return finishedOld;
        }

        // One slice; true when the pass is over (its end step has run).
        public bool Slice(int maxItems, long maxUs, ElapsedUs elapsedUs)
        {
            if (mPass == null) return true;
            mPass.RunSlice(mWork, maxItems, maxUs, elapsedUs);
            if (!mPass.Done) return false;
            Finish();
            return true;
        }

        public void Finish()
        {
            if (mPass == null) return;
            SlicedPass<T> pass = mPass;
            mPass = null;
            pass.RunRest(mWork);
            mEnd();
        }

        // The world the pass belongs to is gone: drop it without running the rest.
        public void Abandon() { mPass = null; }
    }
}

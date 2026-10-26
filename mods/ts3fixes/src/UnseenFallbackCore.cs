using System.Collections.Generic;

namespace Ts3Fixes
{
    // Game-independent parts of the docs/202 unseen-Sim fallback (UnseenFallback.cs), checked offline by tools/selftest/unseenfb.
    public static class UnseenFallbackCore
    {
        // docs/202 §2: the first failing test of the scope rule, 0 = unseen (act). Order = the doc's table, so counters and
        // logs name the cheapest reason first.
        public const int kSeen = 0, kNotLive = 1, kGone = 2, kHousehold = 3, kActiveLot = 4, kOnScreen = 5, kNearViewers = 6, kHeld = 7, kSocialSeen = 8;
        public static int Why(bool live, bool exists, bool household, bool activeLot, bool onScreen, bool far, bool held, bool targetSeen)
        {
            if (!live) return kNotLive;
            if (!exists) return kGone;
            if (household) return kHousehold;
            if (activeLot) return kActiveLot;
            if (onScreen) return kOnScreen;
            if (!far) return kNearViewers;
            if (held) return kHeld;
            return targetSeen ? kSocialSeen : kSeen;
        }

        // 1 m destination cell, as RouteBackoff's BackoffKey
        public static int Cell(float f) { return (int)System.Math.Floor(f); }
    }

    // docs/202 §2/§3.2 per-Sim limits. Ticks are Environment.TickCount (ms, wraps; NoStartCore.Within handles that).
    //   NoRetry: a cut plan of this Sim to the same 1 m cell inside kNoRetryMs answers with the recorded result, no search.
    //   MayMark: a Sim cut kMaxCuts times inside kWindowMs is not marked again until the window ends (its plans run uncut,
    //            as without the switch), so a route the Sim must take is never failed for time forever.
    public sealed class UfLimiter
    {
        public const int kNoRetryMs = 1500, kWindowMs = 10000, kMaxCuts = 4, kMaxSims = 512;
        struct E { public int First, Cuts, CutTick, X, Y, Z; public object Result; }
        readonly Dictionary<ulong, E> mSims = new Dictionary<ulong, E>();

        public int Count { get { return mSims.Count; } }

        public bool MayMark(ulong sim, int now)
        {
            E e;
            return !mSims.TryGetValue(sim, out e) || !NoStartCore.Within(now, e.First, kWindowMs) || e.Cuts < kMaxCuts;
        }

        public bool NoRetry(ulong sim, int x, int y, int z, int now, out object result)
        {
            E e;
            result = null;
            if (!mSims.TryGetValue(sim, out e) || e.Result == null || e.X != x || e.Y != y || e.Z != z || !NoStartCore.Within(now, e.CutTick, kNoRetryMs)) return false;
            result = e.Result;
            return true;
        }

        public void Cut(ulong sim, int x, int y, int z, int now, object result)
        {
            E e;
            if (!mSims.TryGetValue(sim, out e))
            {
                if (mSims.Count >= kMaxSims) mSims.Clear(); // shortcut: a burst of distinct Sims starts over; entries are short-lived anyway
                e = new E();
                e.First = now;
            }
            else if (!NoStartCore.Within(now, e.First, kWindowMs)) { e.First = now; e.Cuts = 0; }
            e.Cuts++;
            e.CutTick = now;
            e.X = x; e.Y = y; e.Z = z;
            e.Result = result;
            mSims[sim] = e;
        }

        public void Clear() { mSims.Clear(); }
    }
}

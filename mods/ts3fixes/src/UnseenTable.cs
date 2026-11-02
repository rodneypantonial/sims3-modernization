using System;
using System.Runtime.CompilerServices;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Utilities;

namespace Ts3Fixes
{
    // ts3native's [UnseenTable] internal call (docs/227 §6, unseentable.cpp). ts3native registers it at its first sim pump and
    // answers viewer-channel code 25 with 1 from then on; ts3fixes calls Fetch only after that answer (no MissingMethodException).
    public static class UnseenTableNative
    {
        // the table's rows sorted by object id: ids[i] and bits[i] (unseentable.cpp UTB_*); -1 = no table (switch off)
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Fetch(ulong[] ids, int[] bits);
        // unseenfb.cpp's camera query in one call (q = x, y, z, radius): the answer of viewer codes 3-6 (1 = unseen for sure)
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int PosUnseen(float[] q);
    }

    // The central per-tick unseen table, script side (docs/227 §6): one Fetch per sim tick, and the Sim checks (SimUnseen,
    // TownieUnseen, UfWhy, DisposeSpreadUnseen) read the Sim's row instead of World.IsObjectOnScreen + FarFromViewers (+ the
    // UfCamAsk camera query). Each check keeps its own rules (household, posture, followers, lots, tomb rooms). No table (no
    // ts3native, [UnseenTable] off, --ab unseentable off), no row or a stale household table = the old rule. Position checks
    // (FarFromViewers of a lot or a door, UfPosUnseen of a goal) keep their point test.
    // When ts3native's Check is on (code 26), every table answer is also compared with the old answer.
    // Counters: [744] ticks with a table, [745] answers from it, [746] no row / stale (old rule), [747] compared: table unseen,
    // old seen (unsafe), [748] table seen, old unseen, [749] compared.
    public static partial class Fixes
    {
        const int kUtbOnScreen = 2, kUtbReach = 4, kUtbViewer = 8, kUtbFresh = 16, kUtbValid = 128;
        const int kUtbTicks = 744, kUtbAnswers = 745, kUtbNoRow = 746, kUtbMisUnsafe = 747, kUtbMisSafe = 748, kUtbCompared = 749;
        static readonly ulong[] sUtbIds = new ulong[1024];  // ts3native's row cap
        static readonly int[] sUtbBits = new int[1024];
        static int sUtbN = -1;        // rows this tick; -1 = no table
        static long sUtbTick = long.MinValue;
        static int sUtbState;         // 0 = not asked since the world load, 1 = ICs ready, -1 = none this load
        static bool sUtbCheck;

        internal static void UtbWorldLoad() { sUtbState = 0; sUtbTick = long.MinValue; sUtbN = -1; sUtbPosIc = 0; sUfLotGeo.Clear(); }

        // ts3native's ICs are registered (code 25), asked once per world load
        static bool UtbIcReady()
        {
            if (sUtbState == 0)
            {
                sUtbState = ViewerSend(25, 0) ? 1 : -1;
                sUtbCheck = sUtbState == 1 && ViewerSend(26, 0);
            }
            return sUtbState == 1;
        }

        // UfPosUnseen's camera query: one PosUnseen IC instead of four UfCamAsk (codes 3-6), same answer. 0 / 1, or -1 = no IC
        // (no [UnseenTable], or an older ts3native that registers Fetch only: then the old four calls for the rest of the load)
        static readonly float[] sUtbQ = new float[4];
        static int sUtbPosIc;  // 0 = untried this load, 1 = works, -1 = missing
        static int UtbPosUnseen(float x, float y, float z, float r)
        {
            if (sUtbPosIc < 0 || !UtbIcReady()) return -1;
            sUtbQ[0] = x; sUtbQ[1] = y; sUtbQ[2] = z; sUtbQ[3] = r;
            try { int a = UtbPosIcCall(sUtbQ); sUtbPosIc = 1; return a != 0 ? 1 : 0; }
            catch (Exception) { sUtbPosIc = -1; return -1; }
        }
        // own method: a missing IC throws when this one is compiled, so the caller can catch it
        [MethodImpl(MethodImplOptions.NoInlining)] static int UtbPosIcCall(float[] q) { return UnseenTableNative.PosUnseen(q); }

        // switch for the per-tick answer caches that can differ from the old code within one tick (UfPosUnseen, UfGoalUnseen:
        // ts3native's camera may refresh mid-tick; UfLotSeen's lot shapes); read once per tick. "unseenposcache" off = old code
        static long sUpcTick = long.MinValue;
        static bool sUpcOn;
        static bool UpcOn(long now)
        {
            if (now != sUpcTick) { sUpcTick = now; sUpcOn = ShortcutOn("unseenposcache"); }
            return sUpcOn;
        }

        static bool UtbFetch()
        {
            long now = SimClock.CurrentTicks;
            if (now == sUtbTick) return sUtbN >= 0;
            sUtbTick = now;
            sUtbN = -1;
            if (!UtbIcReady()) return false;
            try { sUtbN = UnseenTableNative.Fetch(sUtbIds, sUtbBits); }
            catch (Exception) { sUtbState = -1; return false; }
            if (sUtbN >= 0) PatchCounters()[kUtbTicks]++;
            return sUtbN >= 0;
        }

        // the object's row bits, or -1: no table, no row, or the household part unknown (stale viewer push)
        static int UtbBits(GameObject o)
        {
            if (o == null || !UtbFetch()) return -1;
            int i = Array.BinarySearch<ulong>(sUtbIds, 0, sUtbN, o.ObjectId.Value);
            int[] c = PatchCounters();
            if (i < 0 || (sUtbBits[i] & (kUtbValid | kUtbFresh)) != (kUtbValid | kUtbFresh)) { c[kUtbNoRow]++; return -1; }
            c[kUtbAnswers]++;
            return sUtbBits[i];
        }

        // FarFromViewers(position) && !IsObjectOnScreen, from the row
        static bool UtbUnseen(int b) { return (b & (kUtbOnScreen | kUtbReach | kUtbViewer)) == 0; }

        // Check on: count a different old answer (unseen = true); returns the table's answer
        static bool UtbCompare(bool table, bool old)
        {
            int[] c = PatchCounters();
            c[kUtbCompared]++;
            if (table != old) c[table ? kUtbMisUnsafe : kUtbMisSafe]++;
            return table;
        }
    }

    // docs/227: per-tick answers of a position test, direct-mapped by the exact float bits (a hit = the same x, y, z, r this
    // tick; another point in the slot is a miss and overwrites it). Entries carry their tick, so a new tick empties it.
    sealed class UcPosCache
    {
        const int kN = 256;
        readonly long[] mTick = new long[kN];
        readonly uint[] mKey = new uint[kN * 4];
        readonly bool[] mVal = new bool[kN];
        int mAt;

        public UcPosCache() { for (int i = 0; i < kN; i++) mTick[i] = long.MinValue; }

        public bool Get(long now, uint x, uint y, uint z, uint r, out bool v)
        {
            int i = mAt = (int)(unchecked(x * 73856093u ^ y * 19349663u ^ z * 83492791u ^ r * 2654435761u) >> 24);
            int k = i * 4;
            v = mVal[i];
            return mTick[i] == now && mKey[k] == x && mKey[k + 1] == y && mKey[k + 2] == z && mKey[k + 3] == r;
        }

        // right after a Get miss with the same key
        public void Put(long now, uint x, uint y, uint z, uint r, bool v)
        {
            int i = mAt, k = i * 4;
            mTick[i] = now; mKey[k] = x; mKey[k + 1] = y; mKey[k + 2] = z; mKey[k + 3] = r; mVal[i] = v;
        }
    }
}

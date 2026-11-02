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

        internal static void UtbWorldLoad() { sUtbState = 0; sUtbTick = long.MinValue; sUtbN = -1; }

        static bool UtbFetch()
        {
            long now = SimClock.CurrentTicks;
            if (now == sUtbTick) return sUtbN >= 0;
            sUtbTick = now;
            sUtbN = -1;
            if (sUtbState == 0)
            {
                sUtbState = ViewerSend(25, 0) ? 1 : -1;
                sUtbCheck = sUtbState == 1 && ViewerSend(26, 0);
            }
            if (sUtbState != 1) return false;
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
}

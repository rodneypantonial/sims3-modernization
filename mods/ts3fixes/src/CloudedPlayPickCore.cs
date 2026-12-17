using System;

namespace Ts3Fixes
{
    // RC 12-19 lane B bug 1 (docs/handoff/rc1219-golive-hold.md Pass 2): Play on a picked family whose home lot is born (clouded at
    // load) or whose residents are held far / queued. EA's PlayExisting needs a Sim object per member to activate; without one the
    // flow sits in ChosenState ("active none"). Pure decisions, offline-tested (tools/selftest/playpick).
    public static class CloudedPlayPickCore
    {
        public const int kNone = 0, kWake = 1, kMake = 2;

        // One resident of the picked lot, after the lot was paged in. hasSim: nothing to do. farHeld: a far record or a stub take
        // holds it (Ft4Wake rebuilds it). Else eligible (UnloadDesimCore.Reinstate == kRsYes with the picked household taken as played:
        // not away, not dead, not odd, lot paged in) -> make it. Not eligible and no Sim: nothing we may make.
        public static int Action(bool hasSim, bool farHeld, bool eligible)
        {
            if (hasSim) return kNone;
            if (farHeld) return kWake;
            return eligible ? kMake : kNone;
        }

        // After a wake: still no Sim and eligible -> make it (record gone, Ft4Wake queued it as later).
        public static bool MakeAfterWake(bool hasSim, bool eligible) { return !hasSim && eligible; }

        // Sims we owed (eligible, no Sim) and still have none for. Away / dead / odd residents are not owed.
        public static bool Owed(bool hasSim, bool eligible) { return !hasSim && eligible; }

        // The page-in may defer (flush settle, nested load): the pick waits and retries until the lot is in, hard ceiling 60 s.
        // A late landing past the ceiling is left>0 in the queue line (FAIL); a player never gets Play with a deferred page-in pending.
        public const long kCeilingMs = 60000, kStepMs = 20;
        public static bool WaitMore(bool born, long elapsedMs) { return born && elapsedMs < kCeilingMs; }

        // Runs at all: switch, native live, a known lot.
        public static bool On(bool sw, bool cloudedBorn, bool live, bool lot) { return sw && cloudedBorn && live && lot; }

        // queue regex line; left > 0 = FAIL
        public static string Line(ulong lot, bool born, bool paged, int made, int left)
        {
            return "cloudedborn: play pick lot=0x" + lot.ToString("X16") + " born=" + (born ? 1 : 0) + " paged=" + (paged ? 1 : 0) + " made=" + made + " left=" + left;
        }
    }
}

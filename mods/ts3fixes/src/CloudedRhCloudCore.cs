using System;

namespace Ts3Fixes
{
    // docs/1003 RabbitHoleCloud (switch cloudedrhcloud, default OFF; WIP, not wired yet): re-cloud a rabbit-hole lot by far-simming
    // the Sims inside first. Pure rules, no game types (selftest to come: tools/selftest/rhcloud).
    // Inside = RabbitHole.RabbitHoleProxy.ActorsUsingMe [verified RabbitHole.cs:5303 AddToUseList on entry, :5436 RemoveFromUseList on exit].
    public static class CloudedRhCloudCore
    {
        public const int kOff = 0, kKeep = 1, kFarFirst = 2, kCloud = 3;

        // off: the docs/370 sec. 201 refusal stays. Any household / selected / unknown-scope Sim inside, any household-scope job or
        // school bound to the lot, any EA state we cannot carry, or any unknown fact keeps the lot. NPCs inside go far first.
        public static int Decide(bool on, bool known, int playerInside, int playerBound, int carryBlockers, int takeRefused, int npcInside, int farPending)
        {
            if (!on) return kOff;
            if (!known) return kKeep;
            if (playerInside > 0 || playerBound > 0 || carryBlockers > 0 || takeRefused > 0) return kKeep;
            if (npcInside > 0 || farPending > 0) return kFarFirst;
            return kCloud;
        }

        // exit of a Sim taken from a rabbit hole: stay far until due out; then go live at the exit when its destination is seen
        // (or unknown), else the hold moves to its home in the far model
        public const int kExitStay = 0, kExitLive = 1, kExitHome = 2;
        public static int ExitRule(double nowAbsH, double dueOutAbsH, bool homeKnown, bool homeSeen)
        {
            if (nowAbsH < dueOutAbsH) return kExitStay;
            if (!homeKnown || homeSeen) return kExitLive;
            return kExitHome;
        }

        // due out: the end of the shift running now (an overnight shift started yesterday counts); no shift = due now
        public static double DueOutH(bool hasShift, double nowAbsH, float startH, float lenH)
        {
            if (!hasShift || lenH <= 0f) return nowAbsH;
            double hod = nowAbsH % 24.0, day = Math.Floor(nowAbsH / 24.0) * 24.0;
            double start = day + startH;
            if (hod < startH) start -= 24.0;
            double end = start + lenH;
            return end > nowAbsH ? end : nowAbsH;
        }

        // the T4 frame's near wake of a tracked take waits while it is not due out (the far career step runs its shift)
        public static bool WakeVeto(bool tracked, int exitRule, bool nearWake) { return tracked && nearWake && exitRule == kExitStay; }
    }
}

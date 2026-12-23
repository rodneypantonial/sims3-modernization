using System;

namespace Ts3Fixes
{
    // Game-independent decision of ageupabort (AgeUpAbort.cs, issue #166 build 32, docs/512). Self-check: tools/selftest/ageupabort.
    public static class AgeUpAbortCore
    {
        public const int kPass = 0, kSeen = 1, kCaught = 2;

        // What the hook does with an exception from AgingState.PreInstantiateSim: only a NullReferenceException after the
        // builder was aborted (the task field is null) while the age-up is still deferred is ours. kPass: rethrow, not
        // counted. kSeen: counted, rethrown (switch off). kCaught: counted, caught.
        public static int Decide(Exception e, bool taskNull, bool stillDeferred, bool on)
        {
            if (!(e is NullReferenceException) || !taskNull || !stillDeferred) return kPass;
            return on ? kCaught : kSeen;
        }

        // A caught Sim is made at its old age. EA clears the deferred flag only in PreInstantiateSim and has no age check there,
        // so a flag left on ages the Sim again at its next creation, after the regular age-up.
        // Counters per fault: [first] path ran, [first+1] acted on a household, selected or unknown-scope Sim, [first+2] on an NPC.
        public const int kAbortSlots = 9845, kDropSlots = 9848;
        public static int ActedSlot(int first, bool player) { return first + (player ? 1 : 2); }

        public static bool ClearDeferred(int decision) { return decision == kCaught; }

        // ageupkeepoutfits kept the old outfits of a failed build. PreInstantiateSim does not read Failed: with a new Everyday
        // outfit in NewOutfits it sets the next age. Dropping the partial outfits makes it throw before that, as after an early failure.
        public static bool DropPartial(bool failed, bool hasSim) { return failed && !hasSim; }
    }
}

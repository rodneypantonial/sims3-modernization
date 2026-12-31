namespace Ts3Fixes
{
    // Pure rules of FarBuff.cs (switch farsimbuffs, docs/handoff/far-buff-rule-1212.md). No game types.
    public static class FarBuffCore
    {
        public const int kNone = 0, kCarry = 1, kOther = 2, kEnd = 3;   // the worst buff of a Sim names it
        // longer than any tuned moodlet: EA marks "until something else ends it" with float.MaxValue (BuffManager.AddTransformationElement)
        public const float kMaxMin = 100000f;

        // known: the overrides could be read. endFx: the buff class overrides OnTimeout or OnRemoval. otherFx: it overrides OnAddition
        // or OnPostAddition (EA's put-back runs OnAddition again), or the instance class overrides OnTimeOutUpdated or Dispose.
        public static int One(float timeout, bool known, bool endFx, bool otherFx)
        {
            if (timeout <= 0f) return kNone;   // untimed: not part of this rule, as before
            if (!known) return kOther;
            if (endFx) return kEnd;
            return otherFx || !(timeout <= kMaxMin) ? kOther : kCarry;
        }
        // Untimed (-1) moodlets worth carrying: an allowlist, because nearly every untimed one of EA's belongs to a system that adds it again
        // and ends it on a change it watches itself (motives, temperature, room, surroundings, traits, objects, postures, managers).
        // Carried: nothing adds these again by itself, they point at no object, lot or situation, and they end never (StylinPermanent,
        // WishHappiness) or by a later action of the Sim that removes them by name (CleanSheets: next sleep; WishForLargeFamily: next baby).
        public static bool CarryEndless(float timeout, string name)
        {
            return timeout == -1f && (name == "StylinPermanent" || name == "WishHappiness" || name == "WishForLargeFamily" || name == "CleanSheets");
        }
        public static bool Refuse(int worst, bool on) { return worst > kCarry || (worst == kCarry && !on); }

        // minutes left now: EA lowers the count only in Autonomy.Update (since = minutes after the last one), never while paused
        public static float LeftAtTake(float timeout, bool paused, float since) { return paused || !(since > 0f) ? timeout : timeout - since; }
        // minutes left at the go-live; 0 or less = it ran out while away
        // proof line for game tests: the first put-back, then at most one per sim hour (n = total so far); a clock that went back logs
        public static bool LogDue(float now, float last) { return last < 0f || !(now - last >= 0f && now - last < 60f); }
        public static string AppliedLine(int n) { return "farsimbuffs: applied=" + n; }

        public static float LeftAtBack(float left, float away) { return away > 0f ? left - away : left; }

        // mutant: ["unknown class carried", "if (!known) return kOther;", ""]
        // mutant: ["end effect carried", "if (endFx) return kEnd;", ""]
        // mutant: ["other effect carried", "otherFx || !(timeout <= kMaxMin)", "!(timeout <= kMaxMin)"]
        // mutant: ["endless buff carried", "otherFx || !(timeout <= kMaxMin)", "otherFx"]
        // mutant: ["untimed refused", "if (timeout <= 0f) return kNone;", ""]
        // mutant: ["switch ignored", "(worst == kCarry && !on)", "false"]
        // mutant: ["effect let through with the switch", "worst > kCarry || ", ""]
        // mutant: ["paused buff runs down", "paused || !(since > 0f)", "!(since > 0f)"]
        // mutant: ["timed one carried as untimed", "timeout == -1f && (", "("]
        // mutant: ["any untimed one carried", "(name == \"StylinPermanent\" ||", "(true ||"]
        // mutant: ["away time free", "away > 0f ? left - away : left", "left"]
    }
}

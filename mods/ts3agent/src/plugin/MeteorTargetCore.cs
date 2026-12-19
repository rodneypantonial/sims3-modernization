using System;

namespace Ts3Agent
{
    // docs/1036: the pure rules of the test-only meteor_lot command (MeteorLotHandlers.cs), offline-testable. Plain C# 2.
    // Every tunable of the design lives here, so a correction from the REA read is one edit: margin, timing, filter, counts.
    public static class MeteorTargetCore
    {
        public const float MarginM = 40f;          // docs/1036 s5: 21.3 m blast diagonal + placement shift [I-1036-1]
        public const int GuardMinuteFrom = 29;     // guard checks every tick from this sim minute (fall effect at 30)
        public const int ImpactMinute = 33;        // impact, sim minutes after creation
        public const int GuardDeadlineMinute = 36; // no impact by now: the guard gives up and reports "no-impact"
        public const int DecoysDefault = 8;
        public const int DecoysMax = 20;
        public const int ProbeDraws = 50;          // draws with no predicate to prove the filter is live
        public const float RockRadiusM = 15f;      // the new large space rock must lie within this of the meteor
        public const int OffArmFiresMax = 5;

        // the margin rule: a Sim or household lot edge at exactly the margin is outside
        public static bool OutsideMargin(float meters) { return !float.IsNaN(meters) && meters >= MarginM; }

        // the candidate filter of the narrowed draw: armed = only the set; disarmed = EA's own (any lot)
        public static bool FilterPass(bool armed, bool inSet) { return !armed || inSet; }

        // guard cadence: per sim minute until GuardMinuteFrom, then per tick
        public static bool GuardDue(int minute, int lastMinute) { return minute >= GuardMinuteFrom || minute != lastMinute; }

        // the hollow/pass/fail row of docs/1036 s6. drawn: "target", "decoy" or "none"; switchOn: the arm
        public static string Verdict(bool pickOk, bool probeLive, string drawn, bool switchOn, int counterRise, bool landedShadow, bool aborted, bool impacted, bool newRock, bool impactWanted)
        {
            if (!pickOk) return "HOLLOW pick";
            if (!probeLive) return "HOLLOW filter not live";
            if (switchOn)
            {
                if (drawn == "decoy") return "FAIL decoy drawn with the switch on";
                if (counterRise != 1 || drawn != "target") return "HOLLOW no draw line or counter rise";
            }
            else
            {
                return drawn == "decoy" ? "PASS off arm drew a decoy" : "NOTE off arm drew " + drawn;
            }
            if (!landedShadow) return "HOLLOW no meteor on the target lot";
            if (!impactWanted) return "PASS draw only";
            if (aborted) return "HOLLOW aborted by guard";
            if (!impacted || !newRock) return "HOLLOW not landed";
            return "PASS";
        }
    }
}

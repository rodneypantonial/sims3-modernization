using System;

namespace Ts3Fixes
{
    // Game-independent rules of the far child / beeper census (FarCbCensus.cs, docs/1041 §16). Checked offline by
    // tools/selftest/farcbcensus. Census only: nothing here changes what the game does.
    public static class FarCbCensusCore
    {
        public const double kMinDays = 0.05;   // a grade read closer than this to the first one says nothing about drift

        public struct DriftSum { public int N; public double Signed, Abs; }

        // School grade drift of one live child between two census calls, as performance points per sim day.
        // mutant: ["drift: short gaps counted","if (!(dd >= kMinDays)) return false;","if (!(dd >= 0)) return false;"]
        public static bool Drift(double prevPerf, double prevDay, double perf, double day, ref DriftSum s)
        {
            double dd = day - prevDay;
            if (!(dd >= kMinDays)) return false;   // also NaN and a clock that went back
            double r = (perf - prevPerf) / dd;
            s.N++; s.Signed += r; s.Abs += Math.Abs(r);
            return true;
        }

        public static double Mean(double sum, int n) { return n <= 0 ? 0 : sum / n; }

        // Fire-without-Sim list (docs/1041 B4, C1), exact names as the delegate reports them on EA 1.69 [verified IL]:
        // LawEnforcement.ReportsCallback, and School's three work-day handlers, which School inherits from
        // Occupation / Career (School and SchoolElementary override none of them), so they count only with a School owner.
        public static bool NoSim(string cb, bool schoolOwner)
        {
            if (cb == "LawEnforcement.ReportsCallback") return true;
            if (!schoolOwner) return false;
            return cb == "Occupation.RegularWorkDayTwoHourBeforeStartAlarmHandler" || cb == "Career.RegularWorkDayStartAlarmHandler"
                || cb == "Career.RegularWorkDayEndAlarmHandler";
        }

        // Microsecond sums in int counter slots: saturate instead of wrapping; a negative step (clock reset) adds nothing.
        public static int AddSat(int sum, long add)
        {
            if (add <= 0) return sum;
            long r = (long)sum + add;
            return r > int.MaxValue ? int.MaxValue : (int)r;
        }

        // ms of work per real second since the first measured frame.
        public static double MsPerS(long us, long elapsedUs) { return elapsedUs <= 0 ? 0 : us * 1000.0 / elapsedUs; }
    }
}

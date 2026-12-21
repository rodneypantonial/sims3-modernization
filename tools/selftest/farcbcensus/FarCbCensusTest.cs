// Offline self-check of the far child / beeper census rules (mods/ts3fixes/src/FarCbCensusCore.cs, docs/1041 §16).
using System;
using Ts3Fixes;

static class FarCbCensusTest
{
    static int fails, n;
    static void Check(bool ok, string what) { n++; if (!ok) { fails++; Console.WriteLine("FAIL " + what); } }

    static int Main()
    {
        FarCbCensusCore.DriftSum s = new FarCbCensusCore.DriftSum();
        Check(!FarCbCensusCore.Drift(10, 1.0, 20, 1.04, ref s) && s.N == 0, "gap under 0.05 day: not counted");
        Check(!FarCbCensusCore.Drift(10, 2.0, 20, 1.0, ref s) && s.N == 0, "clock went back: not counted");
        Check(!FarCbCensusCore.Drift(10, double.NaN, 20, 1.0, ref s) && s.N == 0, "NaN day: not counted");
        Check(FarCbCensusCore.Drift(10, 1.0, 20, 1.05, ref s) && s.N == 1, "gap of exactly 0.05 day counts");
        s = new FarCbCensusCore.DriftSum();
        FarCbCensusCore.Drift(10, 1, 14, 3, ref s);    // +2 / day
        FarCbCensusCore.Drift(50, 1, 44, 3, ref s);    // -3 / day
        Check(s.N == 2 && Math.Abs(s.Signed + 1) < 1e-9 && Math.Abs(s.Abs - 5) < 1e-9, "signed and absolute sums");
        Check(Math.Abs(FarCbCensusCore.Mean(s.Abs, s.N) - 2.5) < 1e-9 && FarCbCensusCore.Mean(5, 0) == 0, "mean, empty mean 0");

        Check(FarCbCensusCore.NoSim("LawEnforcement.ReportsCallback", false), "reports callback, any owner");
        Check(FarCbCensusCore.NoSim("Occupation.RegularWorkDayTwoHourBeforeStartAlarmHandler", true), "school: two hours before");
        Check(FarCbCensusCore.NoSim("Career.RegularWorkDayStartAlarmHandler", true), "school: start");
        Check(FarCbCensusCore.NoSim("Career.RegularWorkDayEndAlarmHandler", true), "school: end");
        Check(FarCbCensusCore.NoSim("School.RegularWorkDayStartAlarmHandler", true) && FarCbCensusCore.NoSim("School.RegularWorkDayEndAlarmHandler", true)
            && FarCbCensusCore.NoSim("School.RegularWorkDayTwoHourBeforeStartAlarmHandler", true), "school: School's own overrides (ldvirtftn)");
        Check(!FarCbCensusCore.NoSim("School.RegularWorkDayStartAlarmHandler", false), "School name without a School owner wakes");
        Check(!FarCbCensusCore.NoSim("Career.RegularWorkDayStartAlarmHandler", false), "a job's start handler wakes");
        Check(!FarCbCensusCore.NoSim("Career.RegularWorkDayEndAlarmHandler", false), "a job's end handler wakes");
        Check(!FarCbCensusCore.NoSim("Occupation.RegularWorkDayTwoHourBeforeStartAlarmHandler", false), "a job's two hours before wakes");
        Check(!FarCbCensusCore.NoSim("Career.RegularWorkDayHourAfterStartAlarmHandler", true), "hour-after is not on the list");
        Check(!FarCbCensusCore.NoSim("LawEnforcement.RegularWorkDayEndAlarmHandler", false), "cop shift end wakes");
        Check(!FarCbCensusCore.NoSim("lawenforcement.reportscallback", false) && !FarCbCensusCore.NoSim(null, true) && !FarCbCensusCore.NoSim("?", true),
            "exact match only, null and unknown wake");

        Check(FarCbCensusCore.AddSat(5, 7) == 12, "plain add");
        Check(FarCbCensusCore.AddSat(5, -3) == 5 && FarCbCensusCore.AddSat(5, 0) == 5, "negative or zero step adds nothing");
        Check(FarCbCensusCore.AddSat(int.MaxValue - 1, 5) == int.MaxValue && FarCbCensusCore.AddSat(0, long.MaxValue) == int.MaxValue, "saturates");

        Check(Math.Abs(FarCbCensusCore.MsPerS(2000, 1000000) - 2.0) < 1e-9, "2000 us in 1 s = 2 ms/s");
        Check(FarCbCensusCore.MsPerS(2000, 0) == 0 && FarCbCensusCore.MsPerS(2000, -5) == 0, "no elapsed time: 0");

        Console.WriteLine(fails == 0 ? "farcbcensus: " + n + " checks OK" : "farcbcensus: " + fails + " of " + n + " FAILED");
        return fails == 0 ? 0 : 1;
    }
}

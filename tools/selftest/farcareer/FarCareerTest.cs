// Offline self-check of the far-Sim career step rules (mods/ts3fixes/src/FarCareerCore.cs, docs/406 §8.8).
// Built and run by run.ts (also once per mutant: every mutant must make this exit non-zero).
using System;
using Ts3Fixes;
using FC = Ts3Fixes.FarCareerCore;

static class FarCareerTest
{
    static int sFail, sPass;
    static void Ok(bool c, string what) { if (c) sPass++; else { sFail++; Console.WriteLine("FAIL " + what); } }

    // Mon-Fri 9:00-17:00, 20 / hour: DaysOfTheWeek Monday..Friday = bits 1-5
    static FC.Job Office(int up, int down)
    {
        FC.Job j = new FC.Job(); j.Start = 9f; j.Length = 8f; j.Pay = 20f; j.Days = 0x3E; j.MaxUp = up; j.MaxDown = down; return j;
    }
    static FC.Rec Rec(double fromH, float perf) { FC.Rec r = new FC.Rec(); r.Id = 0x1234ABCDUL; r.FromH = fromH; r.Perf = perf; return r; }
    static FC.Tune Fixed(float step) { FC.Tune t = new FC.Tune(); t.PerfLo = step; t.PerfHi = step; return t; }

    static int Main()
    {
        // detach rule: player first (even with the switch off), then off, no career, has a Sim, at work
        Ok(FC.DetachRule(true, false, false, true, true) == FC.RPlayer, "detach: player before every other refusal");
        Ok(FC.DetachRule(true, true, true, false, false) == FC.RPlayer, "detach: player refused when eligible otherwise");
        Ok(FC.DetachRule(false, false, true, false, false) == FC.ROff, "detach: switch off");
        Ok(FC.DetachRule(false, true, false, false, false) == FC.RNoCareer, "detach: no career");
        Ok(FC.DetachRule(false, true, true, true, false) == FC.RHasSim, "detach: has a Sim (not far)");
        Ok(FC.DetachRule(false, true, true, false, true) == FC.RAtWork, "detach: at work");
        Ok(FC.DetachRule(false, true, true, false, false) == FC.ROk, "detach: eligible");
        Ok(FC.kRName.Length == FC.kR && FC.kAName.Length == FC.kA, "name tables complete");

        // reattach rule: gone, player, live, released, off, stay
        Ok(FC.ReattachRule(false, true, false, false, true, true) == FC.AGone, "reattach: description gone");
        Ok(FC.ReattachRule(true, false, false, false, true, true) == FC.AGone, "reattach: job changed");
        Ok(FC.ReattachRule(true, true, true, true, true, true) == FC.APlayer, "reattach: player before live");
        Ok(FC.ReattachRule(true, true, false, true, true, true) == FC.ALive, "reattach: go-live");
        Ok(FC.ReattachRule(true, true, false, true, false, false) == FC.ALive, "reattach: live before released/off");
        Ok(FC.ReattachRule(true, true, false, false, false, true) == FC.AReleased, "reattach: left FS-16 without a Sim");
        Ok(FC.ReattachRule(true, true, false, false, true, false) == FC.AOff, "reattach: kill switch");
        Ok(FC.ReattachRule(true, true, false, false, true, true) == FC.AStay, "reattach: stays far");

        // weekday mapping: day 0 = Sunday (EA SimClock.IntToDay), Monday = bit 1
        Ok(!FC.WorksOn(0x3E, 0) && FC.WorksOn(0x3E, 1) && FC.WorksOn(0x3E, 5) && !FC.WorksOn(0x3E, 6) && !FC.WorksOn(0x3E, 7) && FC.WorksOn(0x3E, 8), "weekday mask");

        // pay over N days: one week from Sunday 0:00 = 5 shifts x 8 h x 20
        FC.Rec r = Rec(7 * 24, 0f);
        FC.Settle s = FC.Run(r, Office(9, 0), Fixed(0f), 14 * 24, false);
        Ok(s.Shifts == 5 && s.Pay == 800 && r.Shifts == 5 && r.Paid == 800, "one week: 5 shifts, 800 (got " + s.Shifts + ", " + s.Pay + ")");
        Ok(r.FromH == 14 * 24, "settled up to now");
        s = FC.Run(Rec(7 * 24, 0f), Office(9, 0), Fixed(0f), 7 * 24 + 4 * 7 * 24, false);
        Ok(s.Shifts == 20 && s.Pay == 3200, "four weeks: 20 shifts, 3200");
        Ok(FC.Run(r, Office(9, 0), Fixed(0f), 14 * 24, false).Shifts == 0, "settling the same window twice pays nothing");

        // hourly settles equal one settle (pay, shifts, performance, pending): the model does not depend on the tick rate
        FC.Tune t = new FC.Tune();
        FC.Rec a = Rec(30 * 24 + 5.5, 40f), b = Rec(30 * 24 + 5.5, 40f);
        FC.Run(a, Office(9, 0), t, 30 * 24 + 5.5 + 400 * 24, false);
        for (double h = 30 * 24 + 6.5; h <= 30 * 24 + 5.5 + 400 * 24; h += 1.0) FC.Run(b, Office(9, 0), t, h, false);
        Ok(a.Paid == b.Paid && a.Shifts == b.Shifts && a.Pending == b.Pending && Math.Abs(a.Perf - b.Perf) < 0.01f,
            "hourly settles == one settle (paid " + a.Paid + "/" + b.Paid + ", pending " + a.Pending + "/" + b.Pending + ")");
        Ok(a.Pending >= 1 && a.Pending <= 9, "400 days of plausible drift promotes at least once, within headroom (" + a.Pending + ")");

        // a running shift: waits (not paid) unless closed; closing pays pro rata and leaves FromH = now
        r = Rec(8 * 24, 10f);   // Monday 0:00
        s = FC.Run(r, Office(9, 0), Fixed(5f), 8 * 24 + 13, false);
        Ok(s.Shifts == 0 && s.Pay == 0 && r.FromH == 8 * 24 + 9, "open shift waits, FromH = its start");
        FC.Rec r2 = Rec(8 * 24, 10f);
        s = FC.Run(r2, Office(9, 0), Fixed(5f), 8 * 24 + 13, true);
        Ok(s.Partial && s.Pay == 80 && s.Shifts == 0 && r2.Perf == 10f && r2.FromH == 8 * 24 + 13, "closed shift: pro rata 4 h = 80, no performance step");
        s = FC.Run(r, Office(9, 0), Fixed(5f), 8 * 24 + 17, false);
        Ok(s.Shifts == 1 && s.Pay == 160 && r.Perf == 15f, "the waiting shift is paid in full once it ends");

        // a shift that began before the detach is EA's: not paid by the model
        r = Rec(8 * 24 + 10, 0f);
        s = FC.Run(r, Office(9, 0), Fixed(0f), 9 * 24, false);
        Ok(s.Shifts == 0 && s.Pay == 0, "shift started before the detach is not paid");

        // overnight shift (22:00 + 8 h) of the day before the window start
        FC.Job night = Office(9, 0); night.Start = 22f; night.Days = 0x7F;
        r = Rec(8 * 24 + 22, 0f);
        s = FC.Run(r, night, Fixed(0f), 9 * 24 + 5, false);
        Ok(s.Shifts == 0 && r.FromH == 8 * 24 + 22, "overnight shift open across midnight waits");
        s = FC.Run(r, night, Fixed(0f), 9 * 24 + 7, false);
        Ok(s.Shifts == 1 && s.Pay == 160, "overnight shift paid once it ends the next morning");

        // promotion threshold: >= 100 promotes, performance back to 0; no headroom caps at 100
        r = Rec(8 * 24, 98f);
        FC.Run(r, Office(1, 0), Fixed(2f), 8 * 24 + 17, false);
        Ok(r.Pending == 1 && r.Perf == 0f, "perf reaching exactly 100 promotes, perf 0");
        r = Rec(8 * 24, 97f);
        FC.Run(r, Office(1, 0), Fixed(2f), 8 * 24 + 17, false);
        Ok(r.Pending == 0 && r.Perf == 99f, "perf 99 does not promote");
        r = Rec(8 * 24, 99f);
        s = FC.Run(r, Office(0, 0), Fixed(5f), 8 * 24 + 17, false);
        Ok(r.Pending == 0 && r.Perf == 100f && s.Promotes == 0, "top level: perf capped at 100");
        r = Rec(8 * 24, 0f);
        FC.Run(r, Office(2, 0), Fixed(60f), 8 * 24 + 13 * 24, false);
        Ok(r.Pending == 2 && r.Perf == 100f, "headroom 2: at most 2 promotions, then capped");

        // demotion threshold: <= -100 demotes, never below level 1 (a far Sim never loses its job)
        r = Rec(8 * 24, -98f);
        FC.Run(r, Office(0, 1), Fixed(-2f), 8 * 24 + 17, false);
        Ok(r.Pending == -1 && r.Perf == 0f, "perf reaching exactly -100 demotes, perf 0");
        r = Rec(8 * 24, -97f);
        FC.Run(r, Office(0, 1), Fixed(-2f), 8 * 24 + 17, false);
        Ok(r.Pending == 0 && r.Perf == -99f, "perf -99 does not demote");
        r = Rec(8 * 24, -99f);
        s = FC.Run(r, Office(0, 0), Fixed(-5f), 8 * 24 + 17, false);
        Ok(r.Pending == 0 && r.Perf == -100f && s.Demotes == 0, "level 1: no demotion (no firing), perf floor -100");
        r = Rec(8 * 24, 0f);
        FC.Run(r, Office(0, 3), Fixed(-60f), 8 * 24 + 30 * 24, false);
        Ok(r.Pending == -3 && r.Perf == -100f, "down headroom 3: at most 3 demotions");

        // empty job, reversed window, bound
        Ok(FC.Run(Rec(0, 0f), new FC.Job(), t, 100, false).Shifts == 0, "no schedule: nothing");
        r = Rec(200, 0f);
        Ok(FC.Run(r, Office(0, 0), t, 100, false).Shifts == 0 && r.FromH == 200, "toH before FromH: nothing, FromH kept");
        FC.Tune small = Fixed(0f); small.MaxDays = 7;
        r = Rec(7 * 24, 0f);
        s = FC.Run(r, Office(0, 0), small, 7 * 24 + 60 * 24, false);
        Ok(s.Cut && s.Shifts <= 6 && r.FromH < 7 * 24 + 60 * 24, "bound: a long stretch is cut and continues next settle");
        Ok(FC.Run(null, Office(0, 0), t, 10, false).Shifts == 0, "null record");

        // draws: deterministic, in range, per Sim and day
        Ok(FC.U(1, 5) == FC.U(1, 5) && FC.U(1, 5) != FC.U(2, 5) && FC.U(1, 5) != FC.U(1, 6), "draws deterministic and distinct");
        double lo = 1, hi = 0, sum = 0;
        for (long d = 0; d < 2000; d++) { double u = FC.U(77, d); lo = Math.Min(lo, u); hi = Math.Max(hi, u); sum += u; }
        Ok(lo >= 0 && hi < 1 && Math.Abs(sum / 2000 - 0.5) < 0.05, "draws uniform in [0,1)");

        // reattach state equality: the record handed back equals the settle sums, and performance stays in EA's range
        r = Rec(10 * 24, 50f);
        long paid = 0; int shifts = 0;
        for (int k = 1; k <= 10; k++) { s = FC.Run(r, Office(5, 4), t, 10 * 24 + k * 24, false); paid += s.Pay; shifts += s.Shifts; }
        s = FC.Run(r, Office(5, 4), t, 20 * 24 + 12, true); paid += s.Pay; shifts += s.Shifts;
        Ok(r.Paid == paid && r.Shifts == shifts && r.Perf >= -100f && r.Perf <= 100f && r.Pending >= -4 && r.Pending <= 5, "record = sum of settles, perf in range");
        Ok(FC.Line(r).Contains("pending=" + r.Pending) && FC.Line(r).StartsWith("id=0x"), "log line");

        Console.WriteLine("farcareer selftest: " + sPass + " passed, " + sFail + " failed");
        return sFail == 0 ? 0 : 1;
    }
}

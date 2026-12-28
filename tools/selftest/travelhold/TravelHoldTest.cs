using System;
using Ts3Fixes;
static class TravelHoldTest
{
    static int sBad, sN;
    static void Ok(bool c, string s) { sN++; if (!c) { sBad++; Console.WriteLine("FAIL " + s); } }
    // steps of one hold until it ends; -1 = it never ended
    static int Run(Func<int, int> left, out int tries)
    {
        CloudedTravelHoldCore c = new CloudedTravelHoldCore();
        for (tries = 1; tries <= 1000; tries++) { int l = left(tries), s = c.Step(l == 0, l); if (s != CloudedTravelHoldCore.kAgain) return s; }
        return -1;
    }
    static int Main()
    {
        int n;
        Ok(Run(t => 0, out n) == CloudedTravelHoldCore.kGo && n == 1, "nothing out: one attempt");
        Ok(Run(t => 5 - t, out n) == CloudedTravelHoldCore.kGo && n == 5, "one lot per attempt: goes when all are in");
        Ok(Run(t => t == 1 ? 1 : 0, out n) == CloudedTravelHoldCore.kGo && n == 2, "in at the retry: goes");
        Ok(Run(t => 1, out n) == CloudedTravelHoldCore.kStuck && n == 2, "a stuck lot: one attempt, one retry");
        Ok(Run(t => t < 3 ? 3 - t : 1, out n) == CloudedTravelHoldCore.kStuck && n == 3, "progress first, then one retry");
        Ok(Run(t => -1, out n) == CloudedTravelHoldCore.kStuck && n == 1, "unknown count: stuck, never go");
        Ok(Run(t => t % 2 == 0 ? 2 : 3, out n) == CloudedTravelHoldCore.kStuck, "a lot that goes in and out again is no progress");
        Ok(CloudedTravelHoldCore.kRetryGapUs / 1000 + CloudedCore.kTripStuckMs < 1500, "stuck lots add under 1.5 s");
        CloudedCore.TripStart();
        Ok(CloudedCore.TripMore(2, -500) && CloudedCore.TripMore(2, 599) && !CloudedCore.TripMore(2, 600), "no lot in for 1100 ms: ends");
        Ok(CloudedCore.TripMore(1, 5000) && CloudedCore.TripMore(1, 6099), "a lot came in: the time starts again");
        Ok(!CloudedCore.TripMore(1, 6100) && !CloudedCore.TripMore(2, 6200), "the retry and the trip's save do not wait again");
        Ok(!CloudedCore.SaveRetry(1, true, 0) || CloudedCore.TripMore(1, Environment.TickCount), "trip wait asked by SaveRetry");
        CloudedCore.TripStart();
        Ok(CloudedCore.SaveRetry(1, true, 0), "a new trip waits again");
        CloudedCore.TripWait = false;
        Ok(CloudedCore.SaveRetry(1, true, CloudedCore.kSaveRetryTravelMs - 1), "no trip: the save's own ceiling");
        Console.WriteLine("travelhold " + (sN - sBad) + "/" + sN + (sBad == 0 ? " ok" : ""));
        return sBad == 0 ? 0 : 1;
    }
}

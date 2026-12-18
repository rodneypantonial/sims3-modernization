using System;
using Ts3Fixes;

// Offline self-check of FarViewCore (F1) and, once built, FarSceneCore (F2) of the far-Sim liveness design 2026-12-18.
static partial class FarViewTest
{
    static int sFail;
    static void Eq(string what, object want, object got)
    {
        if (!Equals(want, got)) { sFail++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); }
    }

    static int Main()
    {
        View();
#if SCENE
        Scene();
#endif
        Console.WriteLine(sFail == 0 ? "farview selftest: PASS" : "farview selftest: FAIL " + sFail);
        return sFail == 0 ? 0 : 1;
    }

    const long S = 1000000;   // one real second in us

    static void View()
    {
        // once a real second
        FarViewCore v = new FarViewCore();
        Eq("first due", true, v.Due(5 * S));
        Eq("same second", false, v.Due(5 * S + S / 2));
        Eq("next second", true, v.Due(6 * S));
        Eq("clear: due again", true, Cleared(v).Due(6 * S));

        // settled: < 15 m for 2 s; close: height under the limit
        v = new FarViewCore();
        v.Sample(0, 0, 0, 3000, 6000, false);
        Eq("first sample not settled", false, v.Settled);
        Eq("close at 30 m", true, v.Close);
        v.Sample(1 * S, 1000, 0, 3000, 6000, false);    // 10 m: still the same anchor
        Eq("1 s not settled", false, v.Settled);
        v.Sample(2 * S, 1400, 0, 3000, 6000, false);    // 14 m from the anchor
        Eq("2 s within 15 m settled", true, v.Settled);
        Eq("settled-close counted", 1L, v.K[FarViewCore.SettledClose]);
        v.Sample(3 * S, 1500, 0, 3000, 6000, false);    // exactly 15 m: a move
        Eq("15 m move restarts", false, v.Settled);
        v.Sample(4 * S, 1500, 1499, 3000, 6000, false);
        Eq("1 s after the move", false, v.Settled);
        v.Sample(5 * S, 1500, 1499, 3000, 6000, false);
        Eq("2 s after the move", true, v.Settled);
        v.Sample(6 * S, 1500, 1499, 6000, 6000, false);
        Eq("60 m above is not close", false, v.Close);
        Eq("still settled when high", true, v.Settled);
        v.Sample(7 * S, 1500, 1499, 5999, 6000, false);
        Eq("just under 60 m close", true, v.Close);
        v.Sample(8 * S, 1500, 1499, 3000, 6000, true);
        Eq("map view not settled", false, v.Settled);
        Eq("map view not close", false, v.Close);
        v.Sample(9 * S, 1500, 1499, 3000, 6000, false);
        Eq("after map view the clock restarts", false, v.Settled);
        v.Sample(11 * S, 1500, 1499, 3000, 6000, false);
        Eq("settled 2 s after map view", true, v.Settled);
        // a slow pan of 10 m a second never settles... until it stops
        v = new FarViewCore();
        for (int i = 0; i < 6; i++) v.Sample(i * S, i * 1000, 0, 3000, 6000, false);
        Eq("slow pan: anchor moves at 15 m", false, v.Settled);

        // near the view centre: 80 m
        Eq("near 80 m", true, FarViewCore.Near(8000, 0));
        Eq("near diagonal", true, FarViewCore.Near(5600, 5600));
        Eq("not near 80.01 m", false, FarViewCore.Near(8001, 0));
        Eq("not near diagonal", false, FarViewCore.Near(5700, 5700));
        Eq("near large values no overflow", false, FarViewCore.Near(int.MaxValue / 2, int.MaxValue / 2));

        // road probes: centre, 8 at 30 m, 8 at 60 m
        int dx, dz;
        FarViewCore.Probe(0, out dx, out dz); Eq("probe 0", "0,0", dx + "," + dz);
        FarViewCore.Probe(1, out dx, out dz); Eq("probe 1", "3000,0", dx + "," + dz);
        FarViewCore.Probe(3, out dx, out dz); Eq("probe 3", "0,3000", dx + "," + dz);
        FarViewCore.Probe(9, out dx, out dz); Eq("probe 9", "6000,0", dx + "," + dz);
        FarViewCore.Probe(16, out dx, out dz); Eq("probe 16 within 80 m", true, FarViewCore.Near(dx, dz) && Math.Abs(dx * dx + dz * dz - 36000000) < 20000);
        Eq("17 probes", 17, FarViewCore.kRoadProbes);

        // empty seconds: settled, close, an open place, nobody on screen
        v = new FarViewCore();
        v.Sample(0, 0, 0, 3000, 6000, false);
        v.Counts(1, 2, 0, 0, true);
        Eq("not settled: no empty second", 0L, v.K[FarViewCore.EmptyS]);
        v.Sample(2 * S, 0, 0, 3000, 6000, false);
        v.Counts(1, 2, 0, 1, true);
        Eq("empty second", 1L, v.K[FarViewCore.EmptyS]);
        v.Counts(1, 2, 1, 1, true);
        Eq("a Sim on screen", 1L, v.K[FarViewCore.EmptyS]);
        v.Counts(0, 2, 0, 1, false);
        Eq("no open place", 1L, v.K[FarViewCore.EmptyS]);
        v.Sample(3 * S, 0, 0, 7000, 6000, false);
        v.Counts(1, 2, 0, 1, true);
        Eq("not close: no empty second", 1L, v.K[FarViewCore.EmptyS]);
        Eq("cars kept", 1L, v.K[FarViewCore.Cars]);
        Eq("line", "farview: view settled=1 close=0 settled-s=1 lots=1 roads=2 sims=0 cars=1 empty-s=1", v.Line("view"));
        v.Clear();
        Eq("clear", "farview: x settled=0 close=0 settled-s=0 lots=0 roads=0 sims=0 cars=0 empty-s=0", v.Line("x"));
    }

    static FarViewCore Cleared(FarViewCore v) { v.Clear(); return v; }
}

using System;
using Ts3Fixes;

static class NpcRulesTest
{
    static int sFails;
    static void T(string what, bool want, FevPhase ph, bool hh, bool shown, bool far, long now)
    {
        if (FevNpcRules.Stopped(ph, hh, shown, far, now, 100) != want) { Console.WriteLine("FAIL npc rules: " + what); sFails++; }
    }

    static int Main()
    {
        T("held, clouded", true, FevPhase.Held, false, false, false, 0);
        T("being built", true, FevPhase.Staging, false, true, false, 0);
        T("held, loaded lot after a load", true, FevPhase.Held, false, true, true, 0);
        T("held, lot shown", false, FevPhase.Held, false, true, false, 0);
        T("resumed", false, FevPhase.Live, false, false, false, 0);
        T("ended", false, FevPhase.Ended, false, false, false, 0);
        T("household", false, FevPhase.Held, true, false, false, 0);
        T("past the ceiling", false, FevPhase.Held, false, false, false, 100);
        return sFails;
    }
}

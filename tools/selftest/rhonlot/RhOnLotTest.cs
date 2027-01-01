using System;
using Ts3Agent;

class RhOnLotTest
{
    static int sFail;
    static void Is(string want, string got, string name) { if (want != got) { sFail++; Console.WriteLine("FAIL " + name + ": " + got); } }

    static int Main()
    {
        Is("", RhOnLotCore.Refuse(true, false, false, false), "npc");
        Is("unknown", RhOnLotCore.Refuse(false, false, false, false), "no household");
        Is("household", RhOnLotCore.Refuse(true, true, false, false), "household");
        Is("selectable", RhOnLotCore.Refuse(true, false, true, false), "selectable");
        Is("hidden", RhOnLotCore.Refuse(true, false, false, true), "hidden npc");
        Is("on", RhOnLotCore.Verdict(true, 5, 5, false), "on");
        Is("off", RhOnLotCore.Verdict(true, 6, 5, false), "off");
        Is("hidden", RhOnLotCore.Verdict(true, 5, 5, true), "hidden on lot");
        Is("lost", RhOnLotCore.Verdict(false, 5, 5, false), "lost");
        Console.WriteLine(sFail == 0 ? "rhonlot: PASS" : "rhonlot: " + sFail + " FAIL");
        return sFail == 0 ? 0 : 1;
    }
}

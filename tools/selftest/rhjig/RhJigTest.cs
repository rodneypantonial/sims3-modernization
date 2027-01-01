using System;
using Ts3Agent;

class RhJigTest
{
    static int sFail;
    static void Is(string want, string got, string name) { if (want != got) { sFail++; Console.WriteLine("FAIL " + name + ": " + got); } }

    static int Main()
    {
        Is("ok", RhJigCore.Verdict(true, 7, 7, 1), "same jig once");
        Is("ok", RhJigCore.Verdict(true, 7, 0, 1), "nothing noted yet");
        Is("closed", RhJigCore.Verdict(false, 7, 7, 1), "ceremony over");
        Is("none", RhJigCore.Verdict(true, 0, 0, 0), "no jig");
        Is("other", RhJigCore.Verdict(true, 8, 7, 1), "jig replaced");
        Is("count", RhJigCore.Verdict(true, 7, 7, 2), "duplicate");
        Is("count", RhJigCore.Verdict(true, 7, 7, 0), "not found");
        Console.WriteLine(sFail == 0 ? "rhjig: PASS" : "rhjig: " + sFail + " FAIL");
        return sFail == 0 ? 0 : 1;
    }
}

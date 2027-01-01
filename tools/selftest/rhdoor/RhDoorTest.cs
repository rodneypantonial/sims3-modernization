using System;
using Ts3Agent;

static class RhDoorTest
{
    static int sFail;
    static void Eq(string got, string want, string name) { if (got != want) { Console.WriteLine("FAIL " + name + ": " + got + " != " + want); sFail++; } }

    static int Main()
    {
        Eq(RhDoorCore.Waiting(true, false, false, 1), "send", "at the door");
        Eq(RhDoorCore.Waiting(false, false, false, 1), "next", "left the hole");
        Eq(RhDoorCore.Waiting(true, true, false, 1), "wait", "still inside");
        Eq(RhDoorCore.Waiting(true, false, true, 1), "wait", "hidden flag");
        Eq(RhDoorCore.Waiting(true, true, false, RhDoorCore.kPolls), "next", "never came out");
        const string L = "0x0000000000000005";
        Eq(RhDoorCore.Answer("recloud: recloud out lot=" + L + " objects=4", L), "out", "out");
        Eq(RhDoorCore.Answer("recloud: recloud refused lot=" + L + ": rabbit-hole cloud kept: 1 Sim(s) at the door (retry)", L), "held", "held");
        Eq(RhDoorCore.Answer("recloud: recloud refused lot=" + L + ": near the camera", L), "next", "other refusal");
        Eq(RhDoorCore.Answer("recloud: REFUSED busy with x", L), "next", "busy");
        Eq(RhDoorCore.Answer("recloud: running recloud:" + L, L), "wait", "running");
        Eq(RhDoorCore.Answer("recloud: recloud out lot=0x0000000000000006 objects=4", L), "wait", "other lot");
        Eq(RhDoorCore.Answer(null, L), "wait", "null");
        Eq(RhDoorCore.MayTry(RhDoorCore.kTries - 1).ToString(), "True", "last try");
        Eq(RhDoorCore.MayTry(RhDoorCore.kTries).ToString(), "False", "bounded");
        Eq(RhDoorCore.Who(1, 0), "once", "removed Sim object");
        Eq(RhDoorCore.Who(1, 1), "once", "live");
        Eq(RhDoorCore.Who(0, 0), "bad", "lost");
        Eq(RhDoorCore.Who(2, 1), "bad", "twice");
        Eq(RhDoorCore.Who(1, 2), "bad", "two live");
        Console.WriteLine(sFail == 0 ? "rhdoor: ok" : "rhdoor: " + sFail + " FAIL");
        return sFail == 0 ? 0 : 1;
    }
}

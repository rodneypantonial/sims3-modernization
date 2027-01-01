using System;
using Ts3Agent;

// Offline checks of EtBulldozeCore (et_move_lot {action: bulldoze}, mods/ts3agent/src/plugin/EtBulldozeCore.cs).
static class EtBulldozeTest
{
    static int sFail, sRun;
    static void Check(bool ok, string what) { sRun++; if (!ok) { sFail++; Console.WriteLine("FAIL " + what); } }

    static int Main()
    {
        Check(EtBulldozeCore.Refusal(true, false, false, true, false) == "", "an unowned built lot goes through");
        Check(EtBulldozeCore.Refusal(false, false, false, true, false).StartsWith("unknown lot"), "unknown id");
        Check(EtBulldozeCore.Refusal(true, true, false, true, false).StartsWith("a household"), "household lot");
        Check(EtBulldozeCore.Refusal(true, false, true, true, false).StartsWith("the active lot"), "active lot");
        Check(EtBulldozeCore.Refusal(true, false, false, false, false).StartsWith("the Edit Town tool"), "lot EA's tool refuses");
        Check(EtBulldozeCore.Refusal(true, false, false, true, true).EndsWith("already empty"), "empty lot");
        string[] before = { "Bed@1,2,3", "Mailbox@0,0,0" }, end = { "Mailbox@0,0,0" };
        Check(EtBulldozeCore.OldBack(before, end, end) == 0, "the mailbox that stays is not an old object back");
        Check(EtBulldozeCore.OldBack(before, end, new string[] { "Mailbox@0,0,0", "Rock@9,9,9" }) == 0, "a new object is not an old one");
        Check(EtBulldozeCore.OldBack(before, end, before) == 1, "the bed is back");
        Console.WriteLine((sFail == 0 ? "ok " : "FAILED ") + (sRun - sFail) + "/" + sRun);
        return sFail == 0 ? 0 : 1;
    }
}

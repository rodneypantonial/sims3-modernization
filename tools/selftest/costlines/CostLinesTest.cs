using System;
using Ts3Fixes;

static class CostLinesTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    // freeze limit (CloudedStepCore)
    static void Steps()
    {
        CloudedStepCore.Reset();
        int f = CloudedStepCore.Begin(0, true), c = CloudedStepCore.Begin(10000, false), p = CloudedStepCore.Begin(20000, false);
        Check(!CloudedStepCore.End(p, CloudedStepCore.kFinish, 0xAB, 7, 220000), "step: nested one not logged");
        Check(!CloudedStepCore.End(c, CloudedStepCore.kChecks, 0, 0, 230000), "step: middle one not logged");
        int s = CloudedStepCore.Begin(230000, false); CloudedStepCore.End(s, CloudedStepCore.kRestore, 1, 1, 231000);
        Check(CloudedStepCore.End(f, CloudedStepCore.kFrame, 0, 0, 250500), "step: outer one logged");
        Check(CloudedStepCore.Line(CloudedStepCore.kFrame, "play") == "clouding-step: ms=250.5 path=cb-step lot=0x00000000000000AB objects=7 state=play inner=run-checks>pagein-finish inner-ms=220.0", "step: line " + CloudedStepCore.Line(CloudedStepCore.kFrame, "play"));
        f = CloudedStepCore.Begin(0, false); Check(!CloudedStepCore.End(f, CloudedStepCore.kFirst, 1, 0, 50000), "step: 50 ms is not over");
        f = CloudedStepCore.Begin(0, false); int g = CloudedStepCore.Begin(0, true);
        Check(!CloudedStepCore.End(f, CloudedStepCore.kFirst, 1, 0, 900000) && CloudedStepCore.Yielded == 1, "step: a scope that yielded is dropped");
        Check(CloudedStepCore.End(g, CloudedStepCore.kFrame, 0, 0, 60000), "step: root after a leaked scope is the outer one");
        Check(CloudedStepCore.Summary("quit").StartsWith("clouding-step summary: at=quit over50=2 yielded=1 cb-step=250.5 run-checks=220.0 pagein-finish=200.0 restore=1.0 recloud=0.0"), "step: summary " + CloudedStepCore.Summary("quit"));
        Check(CloudedStepCore.State(true, true, false, true, false, true, true, true) == "save", "state: save screen");
        Check(CloudedStepCore.State(false, true, false, false, true, false, true, false) == "load", "state: load screen");
        Check(CloudedStepCore.State(false, false, false, true, false, true, false, true) == "unknown", "state: a freeze flag alone is unknown");
        Check(CloudedStepCore.State(false, false, false, false, false, true, true, true) == "pause", "state: pause");
        Check(CloudedStepCore.State(false, false, false, false, false, true, false, true) == "play", "state: play");
        Check(CloudedStepCore.State(false, false, false, false, false, true, false, false) == "unknown", "state: other modes unknown");
    }

    static void Main()
    {
        // slots: names only until the laptops pick them; a placeholder is never written
        Check(!CostLinesCore.SlotReal(CostLinesCore.kSlotTbd), "placeholder slot not real");
        Check(!CostLinesCore.SlotReal(CostLinesCore.kSlotHookACalls) && !CostLinesCore.SlotReal(CostLinesCore.kSlotRcStepMaxUs), "every slot is a placeholder");
        Check(CostLinesCore.SlotReal(0) && CostLinesCore.SlotReal(9999), "a picked slot is real");
        // saturation
        Check(CostLinesCore.Sat(5) == 5 && CostLinesCore.Sat(0) == 0, "sat keeps small values");
        Check(CostLinesCore.Sat(-3) == 0, "sat: negative -> 0");
        Check(CostLinesCore.Sat(5000000000L) == int.MaxValue, "sat: over int -> int.MaxValue");
        // stage tokens and labels
        Check(CostLinesCore.StageToken("census lot=0x0908001D21C2C960") == "census", "token: first word");
        Check(CostLinesCore.StageToken("walk-house") == "walk-house", "token: one word kept");
        Check(CostLinesCore.StageToken(null) == "-" && CostLinesCore.StageToken("") == "-", "token: none -> dash");
        Check(CostLinesCore.StageToken(" x") == "-", "token: leading space -> dash");
        Check(CostLinesCore.StepLabel("walk-house", "walk-house-end complete=True") == "walk-house..walk-house-end", "label: from..to");
        Check(CostLinesCore.StepLabel("census lot=0x1", "census lot=0x1") == "census", "label: same stage once");
        Check(CostLinesCore.StepLabel("", "begin") == "-..begin", "label: no start stage");
        // max
        Check(CostLinesCore.NewMax(10, 11) && !CostLinesCore.NewMax(10, 10) && !CostLinesCore.NewMax(10, 9), "new max strictly greater");
        // line tails: appended fields, keys exact
        Check(CostLinesCore.StepTail(140123, "census..facts", 7) == " max-step-us=140123 max-step=census..facts steps=7", "step tail");
        Check(CostLinesCore.StepTail(0, null, 0) == " max-step-us=0 max-step=- steps=0", "step tail empty");
        Check(CostLinesCore.Ms(12345) == "12.3" && CostLinesCore.Ms(0) == "0.0", "ms one decimal");
        Check(CostLinesCore.MsTail(2500) == " ms=2.5", "ms tail");
        Check(CostLinesCore.WalkTail(2, 3, 1500000) == " walks=5 walk-ms=1500.0 walks-sliced=3", "walk tail");
        Check(CostLinesCore.WalkTail(0, 0, 0) == " walks=0 walk-ms=0.0 walks-sliced=0", "walk tail empty");
        Check(CostLinesCore.HookAText(1200, 34) == "hook-a calls=1200 walked=34", "hook A text");
        Steps();
        Console.WriteLine(sFails == 0 ? "costlines selftest: PASS" : "costlines selftest: " + sFails + " FAIL");
        Environment.Exit(sFails == 0 ? 0 : 1);
    }
}

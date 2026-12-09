using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Ts3Fixes;

// Offline self-check of CloudedEpCensusCore (docs/370 §162). Fixtures are real lines of the EA fix2 census runs (2026-12-09).
static class EpCensusTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }
    static string ClassOf(string line) { Match m = Regex.Match(line, @"class=(\w+)"); return m.Success ? m.Groups[1].Value : ""; }

    static int Main()
    {
        const int S = CloudedEpCensusCore.kOriginSpawnerSpirit, J = CloudedEpCensusCore.kOriginSocialJig, N = CloudedEpCensusCore.kOriginNone;
        // A: real native-only Spirit (Phoenix Martial Arts Academy, China) and a script-listed one (France); out only with the origin record
        string spiritNative = "ts3fixes: cloudedborn: objdiff lot=0xADE50029CF5C2340 via=pagein basis=identity total=1 shown=1 missing=0[] extra=0[] moved=0[] nativeonly=1[id=0xFFD200F6224C1030 class=Spirit key=0x319E4F1D-0x18000000-0x0000000000989EF3 name=Spirit src=native lot=this level=0 pos=1213.7,77.6,1046.6 side=-]";
        string spiritExtra = "ts3fixes: cloudedborn: objdiff lot=0xB128002B7BBB8C90 via=pagein basis=identity total=1 shown=1 missing=0[] extra=1[id=0xFFD200F6227B6F40 class=Spirit key=0x319E4F1D-0x18000000-0x0000000000989EF3 name=Spirit src=native+script lot=this level=0 pos=1132.5,34.7,940.5] moved=0[] nativeonly=0[]";
        foreach (string l in new[] { spiritNative, spiritExtra })
        {
            bool isSpirit = ClassOf(l) == "Spirit";
            Check(isSpirit, "fixture class Spirit");
            Check(CloudedEpCensusCore.TransientOut(S, isSpirit, false), "A: spawner Spirit out");
            Check(!CloudedEpCensusCore.TransientOut(N, isSpirit, false), "A: saved Spirit (no origin) counts");
            Check(!CloudedEpCensusCore.TransientOut(J, isSpirit, false), "A: jig origin on a Spirit counts");
        }
        // D: real social jig line (Varg's Tavern visitor, Moonlight Falls)
        string jig = "ts3fixes: clouded-create: lot=0xB1280029A3E73EA0 class=SocialJigOnePerson creator=Sims3.Gameplay.Actors.Sim+UseLaptopHere.Run path=managed phase=play";
        bool isJig = ClassOf(jig).StartsWith("SocialJig");
        Check(isJig, "fixture class SocialJig*");
        Check(CloudedEpCensusCore.TransientOut(J, false, isJig), "D: started social jig out");
        Check(!CloudedEpCensusCore.TransientOut(N, false, isJig), "D: jig started at world load (no origin) counts");
        Check(!CloudedEpCensusCore.TransientOut(S, false, isJig), "D: spirit origin on a jig counts");
        Check(!CloudedEpCensusCore.TransientOut(J, false, false) && !CloudedEpCensusCore.TransientOut(S, false, false), "A/D: origin on another class counts");

        // B: real replay line (Egypt); a born row rolls after TravelComplete, a re-cloud row never (looted stays looted)
        string replay = "ts3fixes: cloudedborn: tomb treasure replay threw TreasureSpawnPoint.SetupEventListening: TargetException";
        Check(replay.Contains("TargetException"), "fixture C line");
        uint born = 0x00000001u, paged = born | CloudedEpCensusCore.kRowPaged;
        Check(CloudedEpCensusCore.TreasureRollDue(true, true, born), "B: born row rolls");
        Check(!CloudedEpCensusCore.TreasureRollDue(true, true, paged), "B: re-cloud row never re-rolls");
        Check(!CloudedEpCensusCore.TreasureRollDue(false, true, born), "B: before TravelComplete EA rolls itself");
        Check(!CloudedEpCensusCore.TreasureRollDue(true, false, born), "B: lift off");
        Check(CloudedEpCensusCore.kRowPaged == 0x00800000u, "B: paged bit = CloudedCore.kFlagPaged");
        List<ulong> before = new List<ulong> { 0x6C11002A4B3CE351UL, 0x6C11002A4B3CE352UL };
        List<ulong> after = new List<ulong> { 0x6C11002A4B3CE351UL, 0x6C11002A4B3CE352UL, 0xFFD200F622D36F60UL, 0xFFD200F622D36F60UL, 0xFFD200F622D36F70UL };
        List<ulong> made = CloudedEpCensusCore.Made(before, after);
        Check(made.Count == 2 && made[0] == 0xFFD200F622D36F60UL && made[1] == 0xFFD200F622D36F70UL, "B: made = new ids once, lot content left");
        Check(CloudedEpCensusCore.Made(after, before).Count == 0, "B: nothing made when the roll destroys");

        // C: no-arg void instance calls bind; static, valued, argument or target-less calls keep Invoke
        Check(CloudedEpCensusCore.BindCall(false, true, 0, true), "C: SetupEventListening binds");
        Check(!CloudedEpCensusCore.BindCall(true, true, 0, true), "C: static keeps Invoke");
        Check(!CloudedEpCensusCore.BindCall(false, false, 0, true), "C: valued keeps Invoke");
        Check(!CloudedEpCensusCore.BindCall(false, true, 1, true), "C: argument keeps Invoke");
        Check(!CloudedEpCensusCore.BindCall(false, true, 0, false), "C: no target keeps Invoke");

        Console.WriteLine(sFails == 0 ? "epcensus core ok" : "epcensus core FAILED " + sFails);
        return sFails == 0 ? 0 : 1;
    }
}

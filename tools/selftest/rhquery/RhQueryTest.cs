using System;
using Ts3Fixes;

// docs/370 sec. 56: offline checks of CloudedRhQueryCore (kCloudedRabbitHoleDeferredQuery rules)
static class RhQueryTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    static int Main()
    {
        // type key: stable, never 0 (0 = no record), distinct for the usual rabbit-hole names
        Check(CloudedRhQueryCore.TypeHash("Sims3.Gameplay.Objects.RabbitHoles.CityHall") == CloudedRhQueryCore.TypeHash("Sims3.Gameplay.Objects.RabbitHoles.CityHall"), "type key stable");
        Check(CloudedRhQueryCore.TypeHash("Sims3.Gameplay.Objects.RabbitHoles.CityHall") != CloudedRhQueryCore.TypeHash("Sims3.Gameplay.Objects.RabbitHoles.Hospital"), "type keys differ");
        Check(CloudedRhQueryCore.TypeHash("") != 0 && CloudedRhQueryCore.TypeHash(null) != 0, "type key never 0");
        Check(CloudedRhQueryCore.TypeHash("a") == 0xE40C292Cu, "FNV-1a reference value");
        // closest: a strictly closer loaded one wins (no page-in); a closer or tied out record pages in; the closest out one
        Check(CloudedRhQueryCore.PickClosest(4f, new float[] { 9f, 16f }) == -1, "loaded strictly closer: no page-in");
        Check(CloudedRhQueryCore.PickClosest(9f, new float[] { 16f, 4f, 1f }) == 2, "closest out record pages in");
        Check(CloudedRhQueryCore.PickClosest(4f, new float[] { 4f }) == 0, "tie pages in (the caller sees both, as vanilla)");
        Check(CloudedRhQueryCore.PickClosest(float.MaxValue, new float[] { 25f, 25f }) == 0, "nothing loaded: first of equal out records");
        Check(CloudedRhQueryCore.PickClosest(1f, null) == -1 && CloudedRhQueryCore.PickClosest(1f, new float[0]) == -1, "no out records");
        // random: one draw over loaded + out
        Check(CloudedRhQueryCore.PickRandom(2, 3, 1) == 1 && CloudedRhQueryCore.PickRandom(2, 3, 4) == 4, "draw maps to its candidate");
        Check(CloudedRhQueryCore.PickRandom(0, 0, 0) == -1, "no candidates");
        Check(CloudedRhQueryCore.PickRandom(2, 3, 9) == 4 && CloudedRhQueryCore.PickRandom(2, 3, -1) == 0, "draw clamped");
        // exists: a loaded match answers; else one out record; else none
        Check(CloudedRhQueryCore.ExistsPick(1, 5) == -1, "loaded match: no page-in");
        Check(CloudedRhQueryCore.ExistsPick(0, 5) == 0, "nothing loaded: one out record pages in");
        Check(CloudedRhQueryCore.ExistsPick(0, 0) == -1, "nothing anywhere: no page-in");
        // records complete only when every out row has one
        Check(CloudedRhQueryCore.Complete(3, 3) && !CloudedRhQueryCore.Complete(3, 2) && CloudedRhQueryCore.Complete(0, 0), "completeness");
        // classification: unknown sites fail closed
        Check(CloudedRhQueryCore.Classify("No.Such.Site") == CloudedRhQueryCore.kUnknown && CloudedRhQueryCore.Classify(null) == CloudedRhQueryCore.kUnknown, "unknown site = kUnknown");
        CloudedRhQueryCore.Site("A.B", CloudedRhQueryCore.kCount);
        Check(CloudedRhQueryCore.Classify("A.B") == CloudedRhQueryCore.kCount, "registered site");
        // float bits round trip (records keep positions as bits)
        Check(CloudedRhQueryCore.BitsFloat(CloudedRhQueryCore.FloatBits(123.25f)) == 123.25f && CloudedRhQueryCore.FloatBits(100f) == 0x42C80000u, "float bits");
        Console.WriteLine(sFails == 0 ? "rhquery core: ok" : "rhquery core: " + sFails + " FAIL");
        return sFails == 0 ? 0 : 1;
    }
}

// Offline checks of clouded stable ids and the central reattach list (mods/ts3fixes/src/CloudedIdentityCore.cs, docs/370 §56).
using System;
using System.Collections.Generic;
using Ts3Fixes;

static class CloudedIdentityTest
{
    static int fails;
    static void Check(bool ok, string what) { if (!ok) { fails++; Console.WriteLine("FAIL " + what); } }

    static int Main()
    {
        // ids equal after a round trip (order free), any new or lost id is named
        List<ulong> mark = new List<ulong> { 0x10, 0x20, 0x30, 0x20 };
        Check(CloudedIdentityCore.IdDiff(mark, new List<ulong> { 0x30, 0x20, 0x20, 0x10 }, 4) == "", "same ids in another order: equal");
        string d = CloudedIdentityCore.IdDiff(mark, new List<ulong> { 0x10, 0x20, 0x20, 0x99 }, 4);
        Check(d.StartsWith("gone 1 new 1") && d.Contains("-0000000000000030") && d.Contains("+0000000000000099"), "a re-created object with a new id differs: " + d);
        Check(CloudedIdentityCore.IdDiff(mark, new List<ulong> { 0x10, 0x20, 0x30 }, 4).StartsWith("gone 1 new 0"), "a lost twin id differs");
        Check(CloudedIdentityCore.IdDiff(mark, new List<ulong> { 0x10, 0x20, 0x30, 0x20, 0x20 }, 4).StartsWith("gone 0 new 1"), "an extra copy of an id differs");
        Check(CloudedIdentityCore.IdHash(new List<ulong> { 1, 2, 3 }) == CloudedIdentityCore.IdHash(new List<ulong> { 3, 1, 2 }), "hash order free");
        Check(CloudedIdentityCore.IdHash(new List<ulong> { 1, 2, 3 }) != CloudedIdentityCore.IdHash(new List<ulong> { 1, 2, 4 }), "hash sees a changed id");

        // first page-in against the mark game: kept, remade (same class, vanilla random script create), unpaired
        int kept, remade; List<string> rc = new List<string>();
        int un = CloudedIdentityCore.Pair(new List<ulong> { 1, 2, 3 }, new List<string> { "Bed", "Mailbox", "Sofa" }, new List<ulong> { 3, 1, 9 }, new List<string> { "Sofa", "Bed", "Mailbox" }, out kept, out remade, rc);
        Check(un == 0 && kept == 2 && remade == 1 && rc.Count == 1 && rc[0] == "Mailbox", "a remade mailbox pairs, world-file ids kept");
        un = CloudedIdentityCore.Pair(new List<ulong> { 1, 2 }, new List<string> { "Bed", "Sofa" }, new List<ulong> { 1, 7 }, new List<string> { "Bed", "Chair" }, out kept, out remade, null);
        Check(un == 2 && kept == 1 && remade == 0, "a new id of another class and the lost one are unpaired");
        un = CloudedIdentityCore.Pair(new List<ulong> { 1, 2 }, new List<string> { "Bed", "Sofa" }, new List<ulong> { 1 }, new List<string> { "Bed" }, out kept, out remade, null);
        Check(un == 1 && kept == 1, "a lost object is unpaired");
        un = CloudedIdentityCore.Pair(new List<ulong> { 1, 2 }, new List<string> { "Bed", "Mailbox" }, new List<ulong> { 1, 8, 9 }, new List<string> { "Bed", "Mailbox", "Mailbox" }, out kept, out remade, null);
        Check(un == 1 && remade == 1, "one remade per lost object of the class, a second new copy is unpaired");

        // page-out plan: fail closed
        List<string> unk = new List<string>();
        Check(CloudedIdentityCore.Refuse(new string[] { "Career.mCareerLoc", "SimDescription.mPreferredVehicleGuid", "Lot.mObjects" }, null, unk) == null && unk.Count == 0, "catalogued holders: page-out allowed");
        unk.Clear();
        string why = CloudedIdentityCore.Refuse(new string[] { "Career.mCareerLoc", "Situation.mVenue" }, null, unk);
        Check(why != null && why.Contains("Situation.mVenue") && unk.Count == 1, "unknown holder refuses and is named");
        unk.Clear();
        Check(CloudedIdentityCore.Refuse(new string[] { "Vehicle.proxy" }, new List<string>(), unk) != null, "custom holder without its module refuses");
        unk.Clear();
        Check(CloudedIdentityCore.Refuse(new string[] { "Vehicle.proxy" }, new List<string> { "Vehicle.proxy" }, unk) == null, "custom holder with its module live: allowed");
        Check(CloudedIdentityCore.Refuse(null, null, new List<string>()) != null, "no reference walk refuses");
        Check(CloudedIdentityCore.Refuse(new string[0], null, new List<string>()) == null, "no outside reference: allowed");
        Check(CloudedIdentityCore.Find("Career.mCareerLoc").Kind == CloudedIdentityCore.kRelease && CloudedIdentityCore.Find("nope") == null && CloudedIdentityCore.Find(null) == null, "catalogue lookup");

        // reattach by id: back + attach = done; back + cannot attach = dangling, never kept; not back = waits
        List<CloudedIdentityCore.Ref> refs = new List<CloudedIdentityCore.Ref> {
            new CloudedIdentityCore.Ref("Career.mCareerLoc", 1, 0xA), new CloudedIdentityCore.Ref("Career.mCareerLoc", 2, 0xB), new CloudedIdentityCore.Ref("Career.mCareerLoc", 3, 0xC) };
        List<CloudedIdentityCore.Ref> dang = new List<CloudedIdentityCore.Ref>();
        int done = CloudedIdentityCore.Reattach(refs, id => id != 0xC, r => r.Holder != 2, dang);
        Check(done == 1, "one attached");
        Check(dang.Count == 1 && dang[0].Holder == 2, "stale ref reported dangling");
        Check(refs.Count == 1 && refs[0].Id == 0xC, "stale ref never survives; the not-back ref waits");
        done = CloudedIdentityCore.Reattach(refs, id => true, r => true, dang);
        Check(done == 1 && refs.Count == 0, "second page-in attaches the rest");

        if (fails > 0) { Console.WriteLine(fails + " checks FAILED"); return 1; }
        Console.WriteLine("cloudedidentity: all checks ok");
        return 0;
    }
}

using System;
using Ts3Fixes;

// docs/370 sec. 55: offline checks of CloudedRhLiveCore (kCloudedRabbitHoleLive rules)
static class RhLiveTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    static int Main()
    {
        const int U = CloudedRhLiveCore.kUnseen, I = CloudedRhLiveCore.kInstantiated, H = CloudedRhLiveCore.kHousehold;
        uint rh = CloudedReaderProxyCore.kFlagProxy | CloudedReaderProxyCore.kPxRabbitHole;
        // career map: a row hosts its own careers; a row without the map hosts every career (fail closed)
        ulong biz = 0x1234ABCDUL, sci = 0x9876FEDCBAUL;
        uint row = rh | CloudedRhLiveCore.kPxRhMap | CloudedRhLiveCore.CareerBit(biz, true);
        Check(CloudedRhLiveCore.MayHost(row, biz), "row hosts its own career");
        Check(CloudedRhLiveCore.MayHost(rh, sci), "row without the map hosts every career (old marks fail closed)");
        int miss = 0;
        for (ulong g = 1; g < 2000; g++) if (!CloudedRhLiveCore.MayHost(row, g * 7919)) miss++;
        Check(miss > 1500, "a one-career row rejects most other careers (" + miss + "/1999)");
        // the map never touches the role window when the row has one, nor the family / proxy bits
        uint win = CloudedReaderProxyCore.EncodeWindow(9, 17);
        for (ulong g = 1; g < 500; g++)
        {
            Check((CloudedRhLiveCore.CareerBit(g * 104729, false) & (win | 0x3FFu)) == 0, "narrow map clear of window + flags");
            Check((CloudedRhLiveCore.CareerBit(g * 104729, true) & 0x3FFu) == 0, "wide map clear of flags");
            Check((CloudedRhLiveCore.CareerBit(g * 104729, true) & ~CloudedRhLiveCore.MapMask(true)) == 0, "wide bit inside mask");
            Check((CloudedRhLiveCore.CareerBit(g * 104729, false) & ~CloudedRhLiveCore.MapMask(false)) == 0, "narrow bit inside mask");
        }
        uint rowRole = rh | CloudedReaderProxyCore.kPxRoleGiver | win | CloudedRhLiveCore.kPxRhMap | CloudedRhLiveCore.CareerBit(biz, false);
        Check(CloudedRhLiveCore.MayHost(rowRole, biz), "row with a role window hosts its career (narrow map)");
        Check(CloudedReaderProxyCore.WindowStart(rowRole) == CloudedReaderProxyCore.WindowStart(win) && CloudedReaderProxyCore.WindowEnd(rowRole) == CloudedReaderProxyCore.WindowEnd(win) && CloudedReaderProxyCore.WindowStart(win) == 9, "role window kept");
        // due: household / selected / unknown and instantiated Sims always; unseen NPCs only around the commute
        Check(CloudedRhLiveCore.Due(H, true, false, 3, 9, 8), "household job: always due");
        Check(CloudedRhLiveCore.Due(I, true, false, 3, 9, 8), "instantiated NPC: always due");
        Check(!CloudedRhLiveCore.Due(U, true, true, 3, 9, 8), "unseen NPC at 3:00 for a 9:00 job: not due");
        Check(CloudedRhLiveCore.Due(U, true, true, 6, 9, 8), "unseen NPC at 6:00 (start - 3 h): due");
        Check(CloudedRhLiveCore.Due(U, true, true, 12, 9, 8), "unseen NPC at work: due");
        Check(!CloudedRhLiveCore.Due(U, true, true, 17.5, 9, 8), "unseen NPC after work: not due");
        Check(!CloudedRhLiveCore.Due(U, true, false, 8, 9, 8), "unseen NPC on a day off: not due");
        Check(CloudedRhLiveCore.Due(U, false, false, 3, 0, 0), "unknown schedule: due (fail closed)");
        Check(CloudedRhLiveCore.Due(U, true, false, 2, 22, 8), "night shift tail past midnight on a day off: due");
        Check(CloudedRhLiveCore.Due(U, true, false, 23, 1, 6), "lead crossing midnight: due (fail closed)");
        // re-cloud: household-bound and Sims inside keep the lot; unknown facts refuse
        Check(CloudedRhLiveCore.RecloudRefusal(1, 0, true) != null, "household job bound: refuse");
        Check(CloudedRhLiveCore.RecloudRefusal(0, 1, true) != null, "Sim inside: refuse");
        Check(CloudedRhLiveCore.RecloudRefusal(0, 0, false) != null, "unknown: refuse");
        Check(CloudedRhLiveCore.RecloudRefusal(0, 0, true) == null, "NPC jobs only: may re-cloud (detach first)");
        if (sFails == 0) Console.WriteLine("rhlive: all checks passed");
        return sFails == 0 ? 0 : 1;
    }
}

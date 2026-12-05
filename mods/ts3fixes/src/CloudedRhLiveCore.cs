using System;

namespace Ts3Fixes
{
    // docs/370 sec. 55 kCloudedRabbitHoleLive (default off, needs kCloudedRabbitHoleHold): rabbit-hole lots stay clouded in live mode.
    // Pure rules (offline self-test tools/selftest/rhlive). Game code: CloudedRabbitHoleLive.cs.
    public static class CloudedRhLiveCore
    {
        // mark row: the row carries the career map (else it may host any career: fail closed)
        public const uint kPxRhMap = 512;
        // career map = which careers / schools the lot's rabbit holes host, one bit per career hash: bits 24..31 always, bits 10..23
        // too when the row has no role window (CloudedReaderProxyCore keeps the window there). A false hit only pages a lot in early.
        const uint kNarrow = 0xFF000000u, kWide = 0x00FFFC00u;

        public static uint CareerBit(ulong careerGuid, bool wide)
        {
            uint h = unchecked((uint)(careerGuid ^ (careerGuid >> 32)) * 2654435761u);
            uint b = (h >> 8) % (wide ? 22u : 8u);
            return b < 8 ? 1u << (int)(24 + b) : 1u << (int)(10 + b - 8);
        }

        public static uint MapMask(bool wide) { return wide ? kNarrow | kWide : kNarrow; }

        // may this row's lot host the career (job or school) with this guid?
        public static bool MayHost(uint flags, ulong careerGuid)
        {
            if ((flags & kPxRhMap) == 0) return true;
            bool wide = (flags & CloudedReaderProxyCore.kPxRoleGiver) == 0;
            return (flags & CareerBit(careerGuid, wide)) != 0;
        }

        // scope of the Sim holding a job: household, selected Sim or unknown scope = household (equal to vanilla)
        public const int kUnseen = 0, kInstantiated = 1, kHousehold = 2;
        public const double kCommuteLeadMinutes = 180;   // carpool leaves work start - 1 h - travel [verified]; 3 h covers travel + page-in

        // does this held occupation need its rabbit-hole lot in now?
        //   household (and selected / unknown): always (its career panel, map tag, alarms read the bound location every frame);
        //   instantiated NPC (may be seen, may route there): always;
        //   unseen NPC: from work start - commute lead to work end on a work day (schedule unknown = due: fail closed).
        public static bool Due(int scope, bool scheduleKnown, bool workDay, double nowHour, double startHour, double dayLengthHours)
        {
            if (scope != kUnseen) return true;
            if (!scheduleKnown) return true;
            double leadStart = startHour - kCommuteLeadMinutes / 60.0;
            // not a work day: only yesterday's shift running past midnight is due; a lead crossing midnight may be tomorrow's: fail closed
            bool overnightTail = startHour + dayLengthHours > 24 && nowHour < (startHour + dayLengthHours) % 24.0;
            if (!workDay && leadStart >= 0 && !overnightTail) return false;
            return CloudedReaderProxyCore.Due(nowHour, startHour, (startHour + dayLengthHours) % 24.0, kCommuteLeadMinutes);
        }

        // re-cloud of a loaded rabbit-hole lot: never while a household-scope job / school is bound there or a Sim is inside one of
        // its rabbit holes (the Sim keeps the lot until it comes out); unknown facts refuse. null = may re-cloud (NPC jobs detach first).
        public static string RecloudRefusal(int householdBound, int simsInside, bool known)
        {
            if (!known) return "rabbit hole facts unknown";
            if (householdBound > 0) return "household job or school bound";
            if (simsInside > 0) return "Sim inside a rabbit hole";
            return null;
        }
    }
}

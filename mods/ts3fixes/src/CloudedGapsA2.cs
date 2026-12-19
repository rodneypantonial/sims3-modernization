using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Situations;
using Sims3.Gameplay.UI;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.Enums;
using Sims3.Gameplay.Objects.Miscellaneous;
using Sims3.Gameplay.Opportunities;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.Autonomy;

namespace Ts3Fixes
{
    // Test-only ops for the forced clouding tests A2 (kCloudedTimeStatue, kCloudedHolidayLights, kCloudedProtestPage), docs/handoff/clouding-gaps-a2-1219.md.
    // Reached only through CloudedBornCheck("gapa2-..."), never by the game. Each op only makes the situation; EA's and our product code do
    // the work under test. Household, selected and unknown-scope Sims and lots are refused (UdPlayer / TlHousehold).
    public static partial class Fixes
    {
        static ulong sGa2LightsLot, sGa2ProtestLot;
        static int sGa2Protest6163;
        static ImprovedProtestSituation sGa2Protest;
        static object sGa2LastDay;

        static string GapsA2Check(string op)
        {
            string r;
            try { r = GapsA2Run(op); } catch (Exception x) { r = "gapa2: " + op + " threw " + x.GetType().Name + ": " + x.Message; }
            DiagLine("cloudedborn: " + r);
            return r;
        }

        static string GapsA2Run(string op)
        {
            if (op == "gapa2-portal") return Ga2Portal();
            if (op == "gapa2-lights-set") return Ga2LightsSet();
            if (op == "gapa2-lights-out") return Ga2LightsOut();
            if (op == "gapa2-protest") return Ga2Protest(false);
            if (op == "gapa2-protest-poll") return Ga2Protest(true);
            return "gapa2: REFUSED unknown op " + op;
        }

        // TimeStatue: EA's own portal intro (near the home mailbox), now instead of 12:00-14:00 of day 1. TrySpawnTimePortal Sleeps, so it
        // never runs inline here (2026-12-20: inline it threw at Simulator.Sleep after clearing EA's alarm and left an out-of-world portal
        // per poll). As the repro's game-1 steps: intro hour 0 (test tuning, in memory only), then EA's ClearIntroAlarm + SetupIntroAlarm,
        // which queue TrySpawnTimePortal on EA's own OneShotFunction task. Queued again only after a sim hour or in a new game (clock went back),
        // so a spawn still sleeping is never doubled. Later polls report the portal EA made.
        static float sGa2PortalAt = -1f;
        static string Ga2Portal()
        {
            if (GameUtils.IsFutureWorld()) return "gapa2: portal REFUSED future world";
            if (Sims3.Gameplay.Objects.Miscellaneous.TimePortal.TimePortalExists()) return "gapa2: portal exists before=1 spawned=0";
            float h = SimClock.ElapsedTime(TimeUnit.Hours);
            if (sGa2PortalAt >= 0f && h >= sGa2PortalAt && h - sGa2PortalAt < 1f) return "gapa2: portal exists before=0 spawned=0 queued=wait";
            Type tp = typeof(Sims3.Gameplay.Objects.Miscellaneous.TimePortal);
            const BindingFlags st = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            FieldInfo f = tp.GetField("kPortalIntroStartTime", st);
            MethodInfo clear = tp.GetMethod("ClearIntroAlarm", st, null, Type.EmptyTypes, null);
            MethodInfo setup = tp.GetMethod("SetupIntroAlarm", st, null, Type.EmptyTypes, null);
            if (f == null || clear == null || setup == null) return "gapa2: portal FAIL members not found field=" + (f != null ? 1 : 0) + " clear=" + (clear != null ? 1 : 0) + " setup=" + (setup != null ? 1 : 0);
            f.SetValue(null, 0);
            clear.Invoke(null, null);   // drop EA's pending RepeatSpawnPortalAlarm: one spawn task only
            setup.Invoke(null, null);   // CanRunIntroSpawn now true: EA queues OneShotFunction(TrySpawnTimePortal)
            sGa2PortalAt = h;
            return "gapa2: portal exists before=0 spawned=0 queued=1";
        }

        // HolidayLights: light one loaded NPC home (EA's own SetHolidayHouseLightsColor, our hook records it), then force its re-cloud
        // with the normal re-cloud path; "recloud-in" then pages it in (the hook's out/in lines), "lights-read" reads the engine.
        static string Ga2LightsSet()
        {
            sGa2LightsLot = 0;
            foreach (Lot l in LotManager.AllLots)
            {
                if (l.IsWorldLot || !l.IsResidentialLot || l.Household == null || TlHousehold(l) || CbIndex(l.LotId) >= 0) continue;
                sGa2LightsLot = l.LotId;
                l.SetHolidayHouseLightsColor(true, false, 1, 1f, 1f, 1f);
                break;
            }
            if (sGa2LightsLot == 0) return "gapa2: lights-set FAIL no loaded NPC home";
            sTlCheckLot = sGa2LightsLot;   // lights-read of CloudedSpawnerCheck reads the same lot
            return "gapa2: lights-set ok lot=0x" + sGa2LightsLot.ToString("X16") + " recorded=" + (sTlLights.ContainsKey(sGa2LightsLot) ? 1 : 0);
        }

        static string Ga2LightsOut()
        {
            if (sGa2LightsLot == 0) return "gapa2: lights-out FAIL no lot lit";
            Lot l = LotManager.GetLot(sGa2LightsLot);
            if (l == null || TlHousehold(l)) return "gapa2: lights-out REFUSED household or gone";
            string a = RcOutList(new List<ulong> { sGa2LightsLot });
            return "gapa2: lights-out lot=0x" + sGa2LightsLot.ToString("X16") + " answer=" + a;
        }

        // ProtestPage: EA's ImprovedProtestSituation.Create on a born community lot for an NPC organizer, starting in one sim hour. EA's own
        // alarm then runs StartImprovedProtest.Run, whose hook (kCloudedProtestPage) pages the lot in: counter 6163. Poll reads the counter delta.
        static string Ga2Protest(bool poll)
        {
            int[] c = PatchCounters();
            if (poll)
            {
                Lot lp = sGa2ProtestLot == 0 ? null : LotManager.GetLot(sGa2ProtestLot);
                int d = c[6163] - sGa2Protest6163;
                if (d > 0 && sGa2Protest != null) { try { sGa2Protest.Exit(); } catch (Exception) { } sGa2Protest = null; }
                return "gapa2: protest-poll lot=0x" + sGa2ProtestLot.ToString("X16") + " 6163delta=" + d + " born=" + (CbIndex(sGa2ProtestLot) >= 0 ? 1 : 0) + " loaded=" + (lp != null ? 1 : 0);
            }
            Lot target = null;
            foreach (Lot l in LotManager.AllLots)
            {
                if (l.IsWorldLot || !l.IsCommunityLot || CbIndex(l.LotId) < 0 || TlHousehold(l)) continue;
                string st = l.CommercialLotSubType.ToString();
                if (st.IndexOf("Park", StringComparison.OrdinalIgnoreCase) >= 0 || st.IndexOf("City", StringComparison.OrdinalIgnoreCase) >= 0) { target = l; break; }
                if (target == null) target = l;
            }
            if (target == null) return "gapa2: protest FAIL no born community lot";
            Sim organizer = null;
            foreach (Sim s in LotManager.Actors)
                if (!UdPlayer(s) && s.SimDescription.YoungAdultOrAbove && !s.SimDescription.IsServicePerson) { organizer = s; break; }
            if (organizer == null) return "gapa2: protest FAIL no NPC organizer";
            if (ImprovedProtestSituation.FindProtest(target) != null) return "gapa2: protest FAIL a protest is planned there";
            sGa2Protest6163 = c[6163];
            sGa2ProtestLot = target.LotId;
            DateAndTime start = SimClock.Add(SimClock.CurrentTime(), TimeUnit.Hours, 1f);
            sGa2Protest = ImprovedProtestSituation.Create(organizer, target, start, 0, ImprovedProtestSituationType.StandardProtest, ImprovedProtestCauses.AgainstAtoms);
            return "gapa2: protest created=" + (sGa2Protest != null ? 1 : 0) + " lot=0x" + sGa2ProtestLot.ToString("X16") + " sub=" + target.CommercialLotSubType + " organizer=" + organizer.FullName;
        }
    }
}

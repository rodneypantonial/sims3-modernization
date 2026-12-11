using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Controllers;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/415 §2: Island Paradise resort lots (kEP10_Resort) may be born (kCloudedResorts, needs kCloudedVenues). Static map of
    // ResortManager's timers [verified, decompiled Steam 1.67 ResortManager]: HourlyCheck reads a resort's objects only when the
    // active household owns it or a selectable Sim is on it (both keep the lot loaded by the mark's household rules); its
    // UpdateCheckins touches only check-in data; ThoughtBubbleCheck / ResortDegradationCheck return on !IsControllable (= not owned by
    // the active household outside build mode); SendNPCsToFeed skips a lot with no buffet. Only DailyUpdate -> DoUpdate reads a born
    // resort's (absent) objects with a lasting effect: GetMaxOccupancy 0 closes the resort for an owner household (mClosed) and
    // UpdateRating rates 0 objects. While the lot is out DoUpdate is skipped and counted; the page-in runs it once (plausible catch-up:
    // one daily update for N missed days, docs/415 §2.3). The mark keeps a resort with any check-in (tower / VIP door ids, guests).
    // Household / selected / unknown scope: DoUpdate always runs for a resort the active household owns or when there is no active
    // household; no Sim is changed here.
    public static partial class Fixes
    {
        static bool RsOn() { return Instantiator.kCloudedResorts && VnOn(); }

        static readonly FieldInfo sRsChecked = typeof(ResortManager).GetField("mCheckedInSims", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo sRsOwner = typeof(ResortManager).GetField("mOwnerLot", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly MethodInfo sRsDoUpdate = typeof(ResortManager).GetMethod("DoUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly Dictionary<ulong, int> sRsMissed = new Dictionary<ulong, int>();   // lot -> DoUpdate calls skipped while out
        static int sRsMarkYes, sRsMarkKept, sRsSkipped, sRsCaught, sRsCatchFail;            // session counts, harness op "resort"

        static void RsReset() { sRsMissed.Clear(); sRsMarkYes = sRsMarkKept = sRsSkipped = sRsCaught = sRsCatchFail = 0; }

        // the mark's Resort fact: yes = keep (rule 14). No only with the switch on, a known active household that does not own the
        // venue, and no check-in at the resort; anything unread keeps it (unknown counts as household).
        static int RsResortFact(Lot lot)
        {
            if (lot.CommercialLotSubType != CommercialLotSubType.kEP10_Resort) return CloudedCore.kNo;
            if (!RsOn()) return CloudedCore.kYes;
            try
            {
                Household hh = Household.ActiveHousehold;
                if (hh == null || hh.RealEstateManager == null || hh.RealEstateManager.FindVenueProperty(lot) != null) { sRsMarkKept++; return CloudedCore.kYes; }
                ResortManager rm = lot.ResortManager;
                int checkins = 0;
                if (rm != null)
                {
                    ICollection c = sRsChecked == null ? null : sRsChecked.GetValue(rm) as ICollection;
                    if (c == null) { sRsMarkKept++; return CloudedCore.kYes; }
                    checkins = c.Count;
                }
                bool born = checkins == 0;
                if (born) sRsMarkYes++; else sRsMarkKept++;
                CbDiag("cloudedresort: mark lot=0x" + lot.LotId.ToString("X16") + " manager=" + (rm != null) + " checkins=" + checkins + " born=" + (born ? "yes" : "no"));
                return born ? CloudedCore.kNo : CloudedCore.kYes;
            }
            catch (Exception x) { DiagLine("cloudedresort: mark lot=0x" + lot.LotId.ToString("X16") + " threw " + x.GetType().Name + " (kept)"); sRsMarkKept++; return CloudedCore.kYes; }
        }

        static void ApplyCloudedResort()
        {
            if (sRsDoUpdate == null || sRsOwner == null) { DiagLine("cloudedresort: ResortManager.DoUpdate / mOwnerLot not found, hook off"); return; }
            Patch(typeof(ResortManager), "DoUpdate", typeof(RsHook), "DoUpdateHook", "DoUpdateOrig");
        }

        // page-in (CbFinish, born and re-cloud paths): the daily update the lot missed while out, once
        static void RsCatchUp(Lot lot, ulong id)
        {
            int n;
            if (!sRsMissed.TryGetValue(id, out n)) return;
            sRsMissed.Remove(id);
            ResortManager rm = lot.ResortManager;
            if (rm == null || lot.CommercialLotSubType != CommercialLotSubType.kEP10_Resort) return;
            try
            {
                sRsDoUpdate.Invoke(rm, null);   // CbOut is false now: the hook runs EA's body
                sRsCaught++;
                CbDiag("cloudedresort: catch-up lot=0x" + id.ToString("X16") + " missed=" + n + " closed=" + rm.Closed + " rating=" + rm.GetResortData().Rating);
            }
            catch (Exception x) { sRsCatchFail++; DiagLine("cloudedresort: catch-up lot=0x" + id.ToString("X16") + " threw " + (x.InnerException ?? x).GetType().Name); }
        }

        static string RsCheck()
        {
            string v = "cloudedresort: on=" + RsOn() + " mark yes " + sRsMarkYes + " kept " + sRsMarkKept + " skipped " + sRsSkipped + " caught-up " + sRsCaught
                + " fail " + sRsCatchFail + " pending " + sRsMissed.Count;
            DiagLine(v);
            return v;
        }

        // harness op "resort-daily": EA's own DailyUpdate now (born resorts skip, loaded ones run as vanilla)
        static string RsDaily()
        {
            MethodInfo m = typeof(ResortManager).GetMethod("DailyUpdate", BindingFlags.Static | BindingFlags.NonPublic);
            if (m == null) return "cloudedresort: daily not found";
            m.Invoke(null, null);
            return RsCheck();
        }

        public class RsHook
        {
            public void DoUpdateHook()
            {
                ResortManager rm = (ResortManager)(object)this;
                Lot lot = null;
                bool skip = false;
                try
                {
                    lot = sRsOwner.GetValue(rm) as Lot;
                    Household hh = Household.ActiveHousehold;
                    // household / unknown scope: EA's body always
                    skip = RsOn() && lot != null && hh != null && hh.RealEstateManager != null && hh.RealEstateManager.FindVenueProperty(lot) == null && CbOut(lot);
                }
                catch (Exception) { skip = false; }
                if (!skip) { DoUpdateOrig(); return; }
                int n;
                sRsMissed.TryGetValue(lot.LotId, out n);
                sRsMissed[lot.LotId] = n + 1;
                sRsSkipped++;
                if (sRsSkipped <= 20) CbDiag("cloudedresort: daily skipped lot=0x" + lot.LotId.ToString("X16") + " missed=" + (n + 1) + " (lot out)");
            }
            public void DoUpdateOrig() { } // receives ResortManager.DoUpdate's original body
        }
    }
}

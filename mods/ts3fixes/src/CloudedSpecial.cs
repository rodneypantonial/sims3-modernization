using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.ActiveCareer.ActiveCareers;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.ObjectComponents;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Objects.Miscellaneous;
using Sims3.Gameplay.Objects.TombObjects;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/370 sec. 59: special lot kinds under cloudedborn, each behind its own sub-switch (default off). No Sim is touched.
    //   mark: CloudedCore.SpecialLift drops the kind's pins (SpecialLifted / TombRuleLifted); CbSpecialHold keeps a lot whose
    //         objects are read from other lots (named cave / dive-well links, adventure keys) or roll at TravelComplete (tombs).
    //   live: CbSpecialMust pages a born festival lot in at once, a dive / beach lot at once unless its switch is on, a beach
    //         lot while any Sim is a lifeguard.
    //   page-in: CbSpecialReplay runs SeasonalLotMarker.UpdateSeason(false) (EA's PostWorldLoad body) on the paged markers.
    public static partial class Fixes
    {
        static int CbSpecialLift()
        {
            if (!ShortcutOn("cloudedborn")) return 0;
            return (Instantiator.kCloudedTombs ? CloudedCore.kSpTombs : 0) | (Instantiator.kCloudedFestivals ? CloudedCore.kSpFestivals : 0)
                | (Instantiator.kCloudedDiveSites ? CloudedCore.kSpDive : 0) | (Instantiator.kCloudedBeaches ? CloudedCore.kSpBeach : 0);
        }

        static readonly FieldInfo sSpCaveLink = typeof(UnderwaterCave).GetField("mLinkedDestinationName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        static readonly FieldInfo sSpWellLink = typeof(DiveWell).GetField("mLinkedDiveWellName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        static bool sSpCaveLinks, sSpWellLinks;   // this mark's world holds a named cave / well link (a missing field counts as yes)
        static readonly Dictionary<ObjectGuid, bool> sSpKeyed = new Dictionary<ObjectGuid, bool>();   // AdventureKeys targets at the mark

        static void CbSpecialMarkStart()
        {
            sSpKeyed.Clear();
            foreach (ObjectGuid o in AdventureComponent.AdventureKeys.Values) sSpKeyed[o] = true;
            sSpCaveLinks = sSpWellLinks = false;
            foreach (UnderwaterCave c in Sims3.Gameplay.Queries.GetObjects<UnderwaterCave>())
                if (c != null && (sSpCaveLink == null || !string.IsNullOrEmpty(sSpCaveLink.GetValue(c) as string))) sSpCaveLinks = true;
            foreach (DiveWell w in Sims3.Gameplay.Queries.GetObjects<DiveWell>())
                if (w != null && (sSpWellLink == null || !string.IsNullOrEmpty(sSpWellLink.GetValue(w) as string))) sSpWellLinks = true;
        }

        // the mark's hold for one object; f = its lot's facts (rule 16 inputs already set)
        static string CbSpecialHold(GameObject g, CloudedCore.LotFacts f)
        {
            bool warp = (sSpCaveLinks && (g is UnderwaterCave || g is IUnderwaterCaveDestination)) || (sSpWellLinks && g is DiveWell);
            bool tombLot = f.TombOrShell == CloudedCore.kYes && f.ApartmentUnit == CloudedCore.kNo;
            bool treasure = tombLot && (g is TreasureChest || g is TreasureSpawnPoint || g.TreasureComponent != null);
            return CloudedCore.SpecialHold(tombLot, tombLot && sSpKeyed.ContainsKey(g.ObjectId), treasure, warp);
        }

        static readonly Dictionary<ulong, bool> sSpDueLogged = new Dictionary<ulong, bool>();   // one line per born lot (bounded by the list)

        // CbScan: live rule for a born lot (kCloudable = may stay out)
        static int CbSpecialMust(Lot lot, ulong id)
        {
            bool festival = lot.CommercialLotSubType == CommercialLotSubType.kEP8_Festival, dive = lot.IsDivingLot;
            bool beach = lot.CommercialLotSubType == CommercialLotSubType.kBeach;
            if (!festival && !dive && !beach) return CloudedCore.kCloudable;
            if (!CloudedCore.SpecialDue(CbSpecialLift(), festival, dive, beach, beach && CbAnyLifeguard())) return CloudedCore.kCloudable;
            if (!sSpDueLogged.ContainsKey(id)) { sSpDueLogged[id] = true; CbDiag("cloudedborn: special due lot=0x" + id.ToString("X16") + " kind=" + (festival ? "festival" : dive ? "dive" : "beach")); }
            return CloudedCore.kPinned;
        }

        static bool CbAnyLifeguard()
        {
            foreach (Household h in Household.sHouseholdList)
                if (h != null) foreach (SimDescription d in h.AllSimDescriptions) if (d != null && d.Occupation is Lifeguard) return true;
            return false;
        }

        // page-in: EA's SeasonalLotMarker.PostWorldLoad body per marker of this lot
        static void CbSpecialReplay(Lot lot, ref string step)
        {
            step = "seasonal marker";
            foreach (SeasonalLotMarker m in lot.GetObjects<SeasonalLotMarker>()) if (m != null) m.UpdateSeason(false);
        }
    }
}

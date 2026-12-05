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
using Sims3.Gameplay.Utilities;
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
                | (Instantiator.kCloudedDiveSites ? CloudedCore.kSpDive : 0) | (Instantiator.kCloudedBeaches ? CloudedCore.kSpBeach : 0)
                | (Instantiator.kCloudedTombs && Instantiator.kCloudedTombKeys ? CloudedCore.kSpTombKeys : 0);
        }

        static readonly FieldInfo sSpCaveLink = typeof(UnderwaterCave).GetField("mLinkedDestinationName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        static readonly FieldInfo sSpWellLink = typeof(DiveWell).GetField("mLinkedDiveWellName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        static bool sSpCaveLinks, sSpWellLinks;   // this mark's world holds a named cave / well link (a missing field counts as yes)
        static readonly Dictionary<ObjectGuid, bool> sSpKeyed = new Dictionary<ObjectGuid, bool>();   // AdventureKeys targets at the mark

        static void CbSpecialMarkStart()
        {
            sSpKeyed.Clear(); sSpKeyLots.Clear(); sSpRollLogged.Clear();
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
            bool keyed = tombLot && sSpKeyed.ContainsKey(g.ObjectId);
            string hold = CloudedCore.SpecialHold(tombLot, keyed, treasure, warp);
            Lot lot = g.LotCurrent;
            if (lot == null) return hold;
            if (keyed && hold == null) sSpKeyLots[lot.LotId] = true;   // §59.4: served on demand, the row carries kFlagAdvKeys
            if (hold == "tomb treasure roll" && !sSpRollLogged.ContainsKey(lot.LotId))
            {
                sSpRollLogged[lot.LotId] = true;
                CbDiag("cloudedborn: tomb treasure roll pin lot=0x" + lot.LotId.ToString("X16") + " object=" + g.GetType().Name
                    + " reason=TravelComplete resets roll random numbers; a page-in roll is random-equal only (kept pinned pending Rodney's call)");
            }
            return hold;
        }

        static readonly Dictionary<ulong, bool> sSpKeyLots = new Dictionary<ulong, bool>();     // mark: lots born with kFlagAdvKeys
        static readonly Dictionary<ulong, bool> sSpRollLogged = new Dictionary<ulong, bool>();  // mark: one pin-reason line per lot

        static readonly Dictionary<ulong, bool> sSpDueLogged = new Dictionary<ulong, bool>();   // one line per born lot (bounded by the list)

        // CbScan: live rule for a born lot (kCloudable = may stay out)
        static int CbSpecialMust(Lot lot, ulong id)
        {
            if (CloudedCore.AdvKeysDue(CloudedNative.Expect(Lo(id), Hi(id), 3)))   // §59.4: before EA's opportunities ask
            {
                if (!sSpDueLogged.ContainsKey(id)) { sSpDueLogged[id] = true; CbDiag("cloudedborn: special due lot=0x" + id.ToString("X16") + " kind=advkey"); }
                return CloudedCore.kPinned;
            }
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
            step = "adventure keys";
            CbAdvKeysReplay(lot);
        }

        // ---- docs/370 §59.4 adventure keys -------------------------------------------------------------------------------------
        // EA fills AdventureComponent.AdventureKeys (static key -> ObjectGuid) at world start: every object's own startup adds its
        // key, and with world-builder data (not Isla Paradiso) LoadAdventureKeys rebuilds the table over every object, moving the
        // data keys onto the AdventureComponent. A born lot's objects missed that pass. Page-in: with the row's world-builder flag
        // EA's own LoadAdventureKeys runs again (same rule, every loaded object, first key wins as at world start); without it the
        // objects' startup has added their keys already. Logged per lot with the keys gained.
        static void CbAdvKeysReplay(Lot lot)
        {
            uint flags = CloudedNative.Expect(Lo(lot.LotId), Hi(lot.LotId), 3);
            int before = AdventureComponent.AdventureKeys.Count;
            bool wb = (flags & CloudedCore.kFlagWbData) != 0 && GameUtils.GetCurrentWorld() != WorldName.IslaParadiso && CbLotHasDataKey(lot);
            if (wb) AdventureComponent.LoadAdventureKeys();   // the whole-world rebuild only for a lot that carries a data key
            if (wb || CloudedCore.AdvKeysDue(flags))
                CbDiag("cloudedborn: adventure keys lot=0x" + lot.LotId.ToString("X16") + " rebuilt=" + (wb ? "yes" : "no") + " keys " + before + "->" + AdventureComponent.AdventureKeys.Count
                    + (CloudedCore.AdvKeysDue(flags) ? " advkey-row" : ""));
        }

        // a key EA's LoadAdventureKeys would move or add for this lot's objects (its four sources)
        static bool CbLotHasDataKey(Lot lot)
        {
            foreach (GameObject g in lot.GetObjects<GameObject>())
            {
                if (g == null) continue;
                if (g.TreasureComponent != null && !string.IsNullOrEmpty(g.TreasureComponent.AdventureKey)) return true;
                if (g.TombObjectComponent != null && !string.IsNullOrEmpty(g.TombObjectComponent.AdventureKey)) return true;
                TombRoomMarker m = g as TombRoomMarker;
                if (m != null && m.TombRoomInfo != null && !string.IsNullOrEmpty(m.TombRoomInfo.Name)) return true;
                if (g.AdventureComponent != null && !string.IsNullOrEmpty(g.AdventureComponent.AdventureKey) && !AdventureComponent.AdventureKeys.ContainsKey(g.AdventureComponent.AdventureKey)) return true;
            }
            return false;
        }

        // Re-cloud (page-out, not on this branch): call before the lot's objects go. Drops every AdventureKeys entry whose object
        // is on the lot, so EA's readers never get a guid of an object that is gone (NRE paths in Opportunity.CheckRequirement /
        // OpportunityManager.SetupObjectsPreAcceptance). The objects' own startup adds the keys back at the next page-in (ids are
        // the world-file ids, docs/370 §58.1). Returns the entries dropped.
        internal static int CloudedAdvKeysDrop(Lot lot)
        {
            if (lot == null) return 0;
            List<string> drop = new List<string>();
            foreach (KeyValuePair<string, ObjectGuid> e in AdventureComponent.AdventureKeys)
            {
                GameObject g = Sims3.Gameplay.GlobalFunctions.ConvertGuidToObject<GameObject>(e.Value);
                if (g != null && g.LotCurrent == lot) drop.Add(e.Key);
            }
            foreach (string k in drop) AdventureComponent.AdventureKeys.Remove(k);
            if (drop.Count > 0) CbDiag("cloudedborn: adventure keys dropped lot=0x" + lot.LotId.ToString("X16") + " n=" + drop.Count);
            return drop.Count;
        }

        // On demand: pre-hooks on EA's AdventureKeys readers page every born adventure-key lot in first (bounded by the rows with
        // kFlagAdvKeys; one native load each). shortcut: all keyed rows at once, not the asked key's lot (the key -> lot map is not
        // kept across the mark and the born game); upgrade with a mark-time key list in the row sidecar if a world has many.
        // The page-in is synchronous, the keys come with the replay a few passes later: a reader in that window sees what a born
        // lot gives (no key); the first-fill-pass due rule keeps the window to the first seconds after world load. Logged.
        static List<ulong> sSpKeyRows; static int sSpKeyEpoch = -1;
        static void CbAdvKeysDemand(string site)
        {
            if (sSpKeyEpoch != sCbEpoch || sSpKeyRows == null)
            {
                if (CbCount() <= 0) return;
                sSpKeyEpoch = sCbEpoch; sSpKeyRows = new List<ulong>();
                for (int i = 0; i < CloudedNative.Count(); i++)
                {
                    ulong id = CloudedNative.Id(i);
                    if (CloudedCore.AdvKeysDue(CloudedNative.Expect(Lo(id), Hi(id), 3))) sSpKeyRows.Add(id);
                }
            }
            if (sSpKeyRows.Count == 0) return;
            try
            {
                foreach (ulong id in sSpKeyRows.ToArray())
                {
                    if (CbIndex(id) < 0) { sSpKeyRows.Remove(id); continue; }
                    if (CbBackedOff(id)) continue;
                    bool ok = CbPageIn(id, "adventure key " + site);
                    CbDiag("cloudedborn: adventure key ask site=" + site + " lot=0x" + id.ToString("X16") + " pagein=" + (ok ? "ok" : "failed") + " keys-ready=no");
                    if (ok) { sSpKeyRows.Remove(id); PatchCounters()[1956]++; }
                }
            }
            catch (Exception x) { ShortcutLog("cloudedborn: adventure key ask threw " + x.GetType().Name); }
        }

        // EA's AdventureKeys readers (docs/370 §59.1): Opportunity.MapTagTarget / Cleanup / CheckRequirement, OpportunityManager
        // .SetupOneListener / SetupObjectsPostAcceptance / SetupObjectsPreAcceptance, TombRoomManager.GetTombMarkerLotId. Inert
        // without born rows carrying kFlagAdvKeys.
        static void ApplyCloudedAdvKeys()
        {
            Patch(typeof(Sims3.Gameplay.Opportunities.Opportunity), "get_MapTagTarget", typeof(CbAdvKeyHooks), "MapTagHook", "MapTagOrig");
            Patch(typeof(Sims3.Gameplay.Opportunities.Opportunity), "Cleanup", typeof(CbAdvKeyHooks), "CleanupHook", "CleanupOrig");
            Patch(typeof(Sims3.Gameplay.Opportunities.Opportunity), "CheckRequirement", typeof(CbAdvKeyHooks), "RequirementHook", "RequirementOrig");
            Patch(typeof(Sims3.Gameplay.Opportunities.OpportunityManager), "SetupOneListener", typeof(CbAdvKeyHooks), "ListenerHook", "ListenerOrig");
            Patch(typeof(Sims3.Gameplay.Opportunities.OpportunityManager), "SetupObjectsPostAcceptance", typeof(CbAdvKeyHooks), "PostHook", "PostOrig");
            Patch(typeof(Sims3.Gameplay.Opportunities.OpportunityManager), "SetupObjectsPreAcceptance", typeof(CbAdvKeyHooks), "PreHook", "PreOrig");
            Patch(typeof(Sims3.Gameplay.Controllers.TombRoomManager), "GetTombMarkerLotId", typeof(CbAdvKeyHooks), "MarkerLotHook", "MarkerLotOrig");
        }

        public class CbAdvKeyHooks
        {
            public GameObject MapTagHook() { CbAdvKeysDemand("maptag"); return MapTagOrig(); }
            public GameObject MapTagOrig() { return null; } // receives Opportunity.get_MapTagTarget's original body
            public void CleanupHook(bool bSuccess) { CbAdvKeysDemand("cleanup"); CleanupOrig(bSuccess); }
            public void CleanupOrig(bool bSuccess) { } // receives Opportunity.Cleanup's original body
            public bool RequirementHook(object requirement, object s, object data) { CbAdvKeysDemand("requirement"); return RequirementOrig(requirement, s, data); }
            public bool RequirementOrig(object requirement, object s, object data) { return false; } // receives Opportunity.CheckRequirement's original body
            public object ListenerHook(object actor, object toAdd, object eventInfo, object prevTarget) { CbAdvKeysDemand("listener"); return ListenerOrig(actor, toAdd, eventInfo, prevTarget); }
            public object ListenerOrig(object actor, object toAdd, object eventInfo, object prevTarget) { return null; } // receives OpportunityManager.SetupOneListener's original body
            public void PostHook(object toAdd) { CbAdvKeysDemand("post-accept"); PostOrig(toAdd); }
            public void PostOrig(object toAdd) { } // receives OpportunityManager.SetupObjectsPostAcceptance's original body
            public void PreHook(object toAdd) { CbAdvKeysDemand("pre-accept"); PreOrig(toAdd); }
            public void PreOrig(object toAdd) { } // receives OpportunityManager.SetupObjectsPreAcceptance's original body
            public static ulong MarkerLotHook(string markerName) { CbAdvKeysDemand("tomb marker"); return MarkerLotOrig(markerName); }
            public static ulong MarkerLotOrig(string markerName) { return 0; } // receives TombRoomManager.GetTombMarkerLotId's original body
        }
    }
}

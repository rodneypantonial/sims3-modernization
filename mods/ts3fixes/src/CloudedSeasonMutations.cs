using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Objects.Environment;
using Sims3.Gameplay.Objects.Miscellaneous;
using Sims3.Gameplay.Seasons;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.Enums;

namespace Ts3Fixes
{
    // docs/370 §157 (study: docs/clouded-mutations-seasons.md) EA port: M18 and M4 only (lane A exactness fixes; no kCloudedSeasonReplay).
    //   M18 (always on with cloudedborn, exactness): EA's lot type change (Edit Town, resort conversion and purchase, build-mode
    //        resort) finds the objects the new type forbids with lot.GetObjects and deletes them. A paged-out lot has none, so they
    //        came back at page-in. EditTownModel.ChangeLotTypeHelper now pages the lot in first. Counters 6090 page-ins, 6091 still out (must 0).
    //   M4  (always on, only narrows re-cloud): a festival lot (SeasonalLotMarker on it, or the kEP8_Festival sub type) is refused
    //        by re-cloud ("recloud refused lot=..: festival ..."); Lot.Name and the venue type read the marker live. Counter 6092.
    public static partial class Fixes
    {
        const int kSmTypeIn = 6090, kSmTypeOut = 6091, kSmFestRefused = 6092;

        // ---- M18 ---------------------------------------------------------------------------------------------------------------
        public static class CbLotTypeHook
        {
            public static bool HelperHook(Lot lot, bool deleteInvalidObjects, LotType newType, CommercialLotSubType commercialSubType, ResidentialLotSubType residentialSubType)
            {
                bool paged = false;
                try { paged = SmLotTypeFirst(lot, newType + "/" + commercialSubType + "/" + residentialSubType); }
                catch (Exception x) { ShortcutLog("cloudedborn: lot-type page-in threw " + x.GetType().Name); }
                bool r = HelperOrig(lot, deleteInvalidObjects, newType, commercialSubType, residentialSubType);
                if (paged && deleteInvalidObjects) SmLateAdd(lot, newType, commercialSubType, residentialSubType);   // its script objects attach after this returns
                return r;
            }
            public static bool HelperOrig(Lot lot, bool deleteInvalidObjects, LotType newType, CommercialLotSubType commercialSubType, ResidentialLotSubType residentialSubType) { return false; } // receives EditTownModel.ChangeLotTypeHelper's original body
        }

        // test-only (harness op recloud-lottype-m18:off, reference arm): EA's helper runs on the paged-out lot as without M18.
        // Default on; only the op clears it, for the rest of that game session (never saved, no tunable, shipped behaviour unchanged)
        static bool sSmM18On = true;

        static bool SmLotTypeFirst(Lot lot, string to)
        {
            if (lot == null || CbCount() <= 0 || CbIndex(lot.LotId) < 0) return false;
            if (!sSmM18On) { DiagLine("cloudedborn: lot-type m18-off-test lot=0x" + lot.LotId.ToString("X16") + " to=" + to + " out"); return false; }
            int[] c = PatchCounters();
            c[kSmTypeIn]++;
            CbFirst(lot, "lot type change");
            bool still = CbIndex(lot.LotId) >= 0;
            if (still) c[kSmTypeOut]++;
            else SmTypeCount(lot, out sSmTypeObjs, out sSmTypeBad);   // what EA's helper sees now (harness read-back)
            DiagLine("cloudedborn: lot-type page-in lot=0x" + lot.LotId.ToString("X16") + " to=" + to + (still ? " STILL-OUT (EA reads an empty lot)" : " ok"));
            return true;
        }

        // M18 late (docs/370 sec. 197): the page-in above is the native load; the lot's script objects (and late kept spawns) attach in
        // the check's finish and after it, so EA's helper just ran on an empty lot (gate 4: objects-before=0, later forbidden=4). The helper
        // (deletes only what the new type forbids, idempotent) is run again after the finish and on the 1 s scan, at most
        // CloudedCore.kLotTypeLatePasses times, only on a known non-household lot (clouded lots never are one; unknown scope = household).
        sealed class SmPend { public ulong Id; public LotType T; public CommercialLotSubType C; public ResidentialLotSubType R; public int Passes; }
        static readonly List<SmPend> sSmPend = new List<SmPend>();

        static void SmLateAdd(Lot lot, LotType t, CommercialLotSubType c, ResidentialLotSubType r)
        {
            SmPend p = new SmPend(); p.Id = lot.LotId; p.T = t; p.C = c; p.R = r;
            sSmPend.RemoveAll(delegate (SmPend o) { return o.Id == p.Id; });
            sSmPend.Add(p);
        }

        // once per scan second (only = 0) and right after a check's finish (only = lot id)
        static void SmLateRun(ulong only, string why)
        {
            if (sSmPend.Count == 0) return;
            for (int i = sSmPend.Count - 1; i >= 0; i--)
            {
                SmPend p = sSmPend[i];
                if (only != 0 && p.Id != only) continue;
                try
                {
                    Lot lot = LotManager.GetLot(p.Id);
                    if (lot == null || p.Passes >= CloudedCore.kLotTypeLatePasses) { sSmPend.RemoveAt(i); continue; }
                    if (CbIndex(p.Id) >= 0) continue;   // clouded again: nothing to read
                    p.Passes++;
                    bool known = lot.Household == null && Household.ActiveHousehold != null;
                    int objs, bad;
                    SmTypeCount(lot, out objs, out bad);
                    if (!CloudedCore.LotTypeRerun(known, bad, p.Passes - 1)) { if (!known) sSmPend.RemoveAt(i); continue; }
                    SmListForbidden(lot, "late-" + why + "-" + p.Passes);
                    CbLotTypeHook.HelperOrig(lot, true, p.T, p.C, p.R);
                    int objs2, bad2;
                    SmTypeCount(lot, out objs2, out bad2);
                    DiagLine("cloudedborn: lot-type late cleanup lot=0x" + p.Id.ToString("X16") + " why=" + why + " pass=" + p.Passes + " objects=" + objs + "->" + objs2 + " forbidden=" + bad + "->" + bad2);
                }
                catch (Exception x) { DiagLine("cloudedborn: lot-type late cleanup threw " + x.GetType().Name); sSmPend.RemoveAt(i); }
            }
        }

        // one line per forbidden object left (class, id, where it sits): shows what attached after EA's helper and when (the tag names the pass)
        static void SmListForbidden(Lot lot, string tag)
        {
            MethodInfo m = sSmEditTown.GetMethod("IsNotValidCommunityLotObject", kStaticAll);
            if (m == null) return;
            int n = 0;
            foreach (GameObject g in lot.GetObjects<GameObject>())
            {
                if (g == null || !(bool)m.Invoke(null, new object[] { g })) continue;
                if (++n > 12) break;
                DiagLine("cloudedborn: lot-type forbidden-left tag=" + tag + " lot=0x" + lot.LotId.ToString("X16") + " class=" + g.GetType().Name + " id=0x" + g.ObjectId.Value.ToString("X16") + " parent=" + (g.Parent == null ? "none" : g.Parent.GetType().Name));
            }
        }

        static readonly Type sSmEditTown = typeof(Lot).Assembly.GetType("Sims3.Gameplay.EditTownModel");   // internal class
        static int sSmTypeObjs = -1, sSmTypeBad = -1;
        static void SmTypeCount(Lot lot, out int objs, out int bad)
        {
            MethodInfo m = sSmEditTown.GetMethod("IsNotValidCommunityLotObject", kStaticAll);
            GameObject[] all = lot.GetObjects<GameObject>();
            objs = all.Length; bad = m == null ? -1 : 0;
            if (m != null) foreach (GameObject g in all) if (g != null && (bool)m.Invoke(null, new object[] { g })) bad++;
        }

        // ---- M4 ----------------------------------------------------------------------------------------------------------------
        static string RcFestivalRefusal(Lot lot)
        {
            int markers = 0; bool sub = false;
            try { markers = lot.GetObjects<SeasonalLotMarker>().Length; sub = lot.CommercialLotSubType == CommercialLotSubType.kEP8_Festival; }
            catch (Exception) { return "festival check threw (unknown)"; }
            if (!CloudedCore.FestivalRefused(markers, sub)) return null;
            return "festival (markers=" + markers + " sub=" + lot.CommercialLotSubType + ")";
        }

        static void ApplyCloudedSeasonMutations()
        {
            Patch(sSmEditTown, "ChangeLotTypeHelper", typeof(CbLotTypeHook), "HelperHook", "HelperOrig");   // M18
        }

        // harness (docs/370 §157 repros; stress, labelled as such in the queues):
        //   recloud-lottype:<hex|out|vacant>:<CommercialLotSubType>  EA's EditTownModel.ChangeLotType(lot, Commercial, sub) (resort
        //       conversion path) on a lot id, the re-clouded lot (out) or recloud-kind:vacant's pick (vanilla arm); answers the objects
        //       the new type forbids that are left (must be 0), the lot as EA's helper saw it (objects / forbidden before; fix arm: right
        //       after the hook's page-in) and ensure-delta = after - before + forbidden (EA's ensure step; compared with the vanilla arm)
        //   recloud-lottype-m18:<off|on>  the test-only M18 gate (reference arm: Born=1, M18 off, same re-clouded lot)
        //   recloud-lottype-left  pages the last op's lot in (CbFirst, as any reader) and counts the objects its type forbids:
        //       the reference arm shows them back (the bug), the fix arm 0
        static ulong sSmLastLot;
        static string SmHarness(string op)
        {
            if (op == "recloud-lottype-m18:off" || op == "recloud-lottype-m18:on") { sSmM18On = op.EndsWith(":on"); return "recloud-lottype-m18: " + (sSmM18On ? "on" : "off"); }
            if (op == "recloud-lottype-left")
            {
                Lot l = sSmLastLot != 0 ? LotManager.GetLot(sSmLastLot) : null;
                if (l == null) return "recloud-lottype-left: REFUSED no lot (run recloud-lottype first)";
                CbFirst(l, "lot type left");
                int o, b;
                SmTypeCount(l, out o, out b);
                string r = "recloud-lottype-left: lot=0x" + l.LotId.ToString("X16") + " type=" + l.CommercialLotSubType + " out-now=" + (CbIndex(l.LotId) >= 0 ? 1 : 0) + " objects=" + o + " forbidden=" + b;
                DiagLine(r);
                if (b > 0) SmListForbidden(l, "left-op");
                return r;
            }
            string[] ps = op.Substring(16).Split(':');
            if (ps.Length != 2) return "recloud-lottype: REFUSED want <hex>:<CommercialLotSubType>";
            ulong lid = 0;
            if (ps[0] == "out") { foreach (ulong k in sRcLots.Keys) lid = k; }
            else if (ps[0] == "vacant") lid = RcPickKind("vacant");
            else lid = Convert.ToUInt64(ps[0].Replace("0x", ""), 16);
            Lot lot = lid != 0 ? LotManager.GetLot(lid) : null;
            if (lot == null) return "recloud-lottype: REFUSED no lot " + ps[0];
            if (Household.ActiveHousehold == null || lot.Household != null) return "recloud-lottype: REFUSED household or unknown scope (lot.Household set)";
            sSmLastLot = lot.LotId;
            CommercialLotSubType sub = (CommercialLotSubType)Enum.Parse(typeof(CommercialLotSubType), ps[1], true);
            bool wasOut = CbIndex(lot.LotId) >= 0;
            sSmTypeObjs = sSmTypeBad = -1;
            if (!wasOut) SmTypeCount(lot, out sSmTypeObjs, out sSmTypeBad);   // vanilla arm: the lot as EA's helper sees it
            MethodInfo ct = sSmEditTown.GetMethod("ChangeLotType", kStaticAll, null, new Type[] { typeof(Lot), typeof(LotType), typeof(CommercialLotSubType), typeof(ResidentialLotSubType) }, null);
            if (ct == null) return "recloud-lottype: REFUSED no EditTownModel.ChangeLotType(Lot, ..)";
            bool ok = (bool)ct.Invoke(null, new object[] { lot, LotType.Commercial, sub, ResidentialLotSubType.kResidentialUndefined });
            int after, left;
            SmTypeCount(lot, out after, out left);
            string res = "recloud-lottype: lot=0x" + lot.LotId.ToString("X16") + " to=" + lot.CommercialLotSubType + " ok=" + (ok ? 1 : 0) + " was-out=" + (wasOut ? 1 : 0)
                + " out-now=" + (CbIndex(lot.LotId) >= 0 ? 1 : 0) + " forbidden-left=" + left + " objects-before=" + sSmTypeObjs + " forbidden-before=" + sSmTypeBad
                + " objects-after=" + after + " ensure-delta=" + (sSmTypeObjs < 0 ? "?" : (after - sSmTypeObjs + sSmTypeBad).ToString());
            DiagLine(res);
            return res;
        }

    }
}

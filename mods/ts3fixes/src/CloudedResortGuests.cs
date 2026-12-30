using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Controllers;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // cloudedresortguests (kCloudedResortGuests, on): EA keys check-ins by Sim id, but VIP rooms and assigned towers by object id.
    // Both survive the resort going out and coming back. docs/handoff/resort-guests-1230.md
    public static partial class Fixes
    {
        static int sRgKept, sRgRefresh, sRgMoved;

        static bool RgOn() { return ShortcutOn("cloudedresortguests"); }

        static void RgReset() { sRgKept = sRgRefresh = sRgMoved = 0; }

        static void ApplyCloudedResortGuests()
        {
            Patch(typeof(ResortManager), "RemoveDoorFromVIPRoom", new Type[] { typeof(ObjectGuid) }, typeof(RgDoorHook), "RemoveHook", "RemoveOrig");
        }

        // VipRefreshHook (VipRoomRefresh.cs) asks first: true = the lot is out, the rooms stay as they are until the page-in
        static bool RgSkipRefresh(ResortManager rm)
        {
            Lot lot = sRzOwner == null || rm == null ? null : sRzOwner.GetValue(rm) as Lot;
            if (!ResortGuestCore.SkipRefresh(RgOn(), CbOut(lot))) return false;
            if (++sRgRefresh <= 20) CbDiag("resortguests: refresh skipped lot=0x" + lot.LotId.ToString("X16") + " rooms=" + rm.VIPRooms.Count);
            return true;
        }

        // a collision pair of a page-in (RsfMove): door ids of the VIP rooms and assigned towers follow the object's new id
        static void RgMove(ulong from, ulong to)
        {
            if (!RgOn()) return;
            try
            {
                ObjectGuid old = new ObjectGuid(from), now = new ObjectGuid(to);
                GameObject live = GameObject.GetObject(old);
                Lot liveLot = live is CommonDoor || live is RabbitHole ? live.LotCurrent : null;
                foreach (object o in LotManager.AllLots)
                {
                    Lot lot = o as Lot;
                    ResortManager rm = lot == null ? null : lot.ResortManager;
                    if (rm == null || !ResortGuestCore.MayMove(true, liveLot == lot)) continue;
                    int n = 0;
                    if (rm.VIPRooms != null)
                        foreach (ResortManager.VIPRoomData room in rm.VIPRooms)
                            if (room != null && room.DoorIds != null && ResortGuestCore.MoveDoor(room.DoorIds, old, now)) n++;
                    n += RgMoveTowers(rm, old, now);
                    if (n == 0) continue;
                    sRgMoved += n;
                    DiagLine("resortguests: moved 0x" + from.ToString("X16") + " -> 0x" + to.ToString("X16") + " lot=0x" + lot.LotId.ToString("X16") + " refs=" + n);
                }
            }
            catch (Exception x) { DiagLine("resortguests: move 0x" + from.ToString("X16") + " threw " + x.GetType().Name); }
        }

        static int RgMoveTowers(ResortManager rm, ObjectGuid old, ObjectGuid now)
        {
            IDictionary all = sRzChecked == null ? null : sRzChecked.GetValue(rm) as IDictionary;
            if (all == null) return 0;
            int n = 0;
            foreach (object info in all.Values)   // CheckinInformation, a private class
            {
                FieldInfo f = info == null ? null : info.GetType().GetField("mAssignedTower", BindingFlags.Instance | BindingFlags.NonPublic);
                if (f == null || !old.Equals(f.GetValue(info))) continue;
                f.SetValue(info, now);
                n++;
            }
            return n;
        }

        static string RgCounts()
        {
            return "resortguests: on=" + RgOn() + " doors-kept " + sRgKept + " refresh-skipped " + sRgRefresh + " moved " + sRgMoved;
        }

        public class RgDoorHook
        {
            public void RemoveHook(ObjectGuid doorId)
            {
                if (!ResortGuestCore.KeepDoor(RgOn(), sRsf.KeepOnDispose(doorId.Value))) { RemoveOrig(doorId); return; }
                if (++sRgKept <= 20) CbDiag("resortguests: kept door=0x" + doorId.Value.ToString("X16"));
            }
            public void RemoveOrig(ObjectGuid doorId) { } // receives ResortManager.RemoveDoorFromVIPRoom's original body
        }
    }
}

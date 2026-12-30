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
        static int sRgKept, sRgRefresh;

        static bool RgOn() { return ShortcutOn("cloudedresortguests"); }

        static void RgReset() { sRgKept = sRgRefresh = 0; }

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

        static string RgCounts()
        {
            return "resortguests: on=" + RgOn() + " doors-kept " + sRgKept + " refresh-skipped " + sRgRefresh;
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

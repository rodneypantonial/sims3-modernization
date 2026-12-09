using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Electronics;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/370 §170 (EA bug; ledger docs/51 §740): EA loses the wall speaker's stereo effect on a plain save / reload.
    // Root cause [verified, decompiled 1.67]: GameObject.Init (GameObject.cs:6124-6167) runs OnLoad, then LotManager.PlaceObjectOnLot
    // (WallMountedSpeaker.InternalOnSetLotCurrent sets StereoMaster to the lot's master; the setter pushes, Stereo.AddPeripheralStereoSpeaker,
    // only when the reference changes, WallMountedSpeaker.cs:525, and the loaded reference is equal), then OnStartup, whose last statement
    // is SetupEffects(speakerVfxName), the speaker's own default (WallMountedSpeaker.cs:832). The master's list is saved; the effect (and a
    // playing speaker's broadcaster) is not re-made. EA 1.69 job masterpush-vanilla-reload-ss-1209-ea: fxm=3 before, fxm=0 after
    // (80475205 -> 2A7BABD3). No managed hook on OnStartup exists without replacing EA's assembly, so the fix replays after the load.
    //   Fix (kSpeakerReloadFix, default off, independent of clouding): at World.OnWorldLoadFinished every lot with a wall speaker gets the
    //   §166 re-push (MrpPushLot: EA's own AddPeripheralStereoSpeaker; a broken speaker only its list + effect steps).
    // Household / selected / unknown (MrpScope): the active household's lot and the selected Sim's household lot are skipped, because a
    // vanilla speaker after EA's own reset (DoReset, WallMountedSpeaker.cs:903) keeps the default effect under its master, so the pushed
    // result is not provably vanilla's pre-save state there. A lot with a household while there is no active household yet waits for one
    // (game-time alarm, then the same rule). Memory only, nothing in a save. Counters 6100-6103.
    public static partial class Fixes
    {
        const int kSrlPushed = 6100, kSrlListFx = 6101, kSrlNoMaster = 6102, kSrlHousehold = 6103;
        static readonly List<ulong> sSrlLater = new List<ulong>();
        static AlarmHandle sSrlAlarm = AlarmHandle.kInvalidHandle;

        internal static void SpeakerReloadWorldLoad()
        {
            sSrlLater.Clear(); sSrlAlarm = AlarmHandle.kInvalidHandle;   // the last world's alarms went with it
            if (!Instantiator.kSpeakerReloadFix) return;
            Dictionary<ulong, Lot> lots = new Dictionary<ulong, Lot>();
            foreach (WallMountedSpeaker sp in Sims3.Gameplay.Queries.GetObjects<WallMountedSpeaker>())   // the only IPeripheralStereoSpeaker (§166.1)
            {
                Lot l = sp.LotCurrent;
                if (l != null && !sp.HasBeenDestroyed) lots[l.LotId] = l;
            }
            SrlRun(new List<Lot>(lots.Values), false);
            if (sSrlLater.Count > 0)
                sSrlAlarm = AlarmManager.Global.AddAlarmRepeating(1f, TimeUnit.Minutes, SrlLaterStep, 1f, TimeUnit.Minutes, "Ts3Fixes.SpeakerReload", AlarmType.NeverPersisted, null);
        }

        static void SrlLaterStep()
        {
            if (Household.ActiveHousehold == null) return;
            if (sSrlAlarm != AlarmHandle.kInvalidHandle) { AlarmManager.Global.RemoveAlarm(sSrlAlarm); sSrlAlarm = AlarmHandle.kInvalidHandle; }
            List<Lot> lots = new List<Lot>();
            foreach (ulong id in sSrlLater) { Lot l = LotManager.GetLot(id); if (l != null) lots.Add(l); }
            sSrlLater.Clear();
            try { SrlRun(lots, true); } catch (Exception x) { DiagLine("speaker-reload: later threw " + x.GetType().Name); }
        }

        static void SrlRun(List<Lot> lots, bool late)
        {
            int pushed = 0, listFx = 0, noMaster = 0, household = 0, deferred = 0;
            foreach (Lot lot in lots)
            {
                int scope = MrpScope(lot);
                if (scope == CloudedMasterPushCore.kScopeHousehold) { household++; continue; }
                if (scope == CloudedMasterPushCore.kScopeLater) { if (!sSrlLater.Contains(lot.LotId)) sSrlLater.Add(lot.LotId); deferred++; continue; }
                int p0 = pushed, l0 = listFx;
                MrpPushLot(lot, lot.LotId, ref pushed, ref listFx, ref noMaster);
                if (pushed + listFx > p0 + l0) DiagLine("speaker-reload: lot=0x" + lot.LotId.ToString("X16") + " pushed=" + (pushed - p0) + " list-fx=" + (listFx - l0));   // the queues' household-untouched check
            }
            int[] c = PatchCounters();
            c[kSrlPushed] += pushed; c[kSrlListFx] += listFx; c[kSrlNoMaster] += noMaster; c[kSrlHousehold] += household;
            DiagLine("speaker-reload: lots=" + lots.Count + " pushed=" + pushed + " list-fx=" + listFx + " no-master=" + noMaster + " household=" + household + " deferred=" + deferred + (late ? " late=1" : ""));
        }
    }
}

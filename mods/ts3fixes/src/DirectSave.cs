using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using UD = Ts3Fixes.UnloadDesimCore;
using DV = Ts3Fixes.DirectSaveCore;
using FC = Ts3Fixes.FarCareerCore;

namespace Ts3Fixes
{
    // docs/1004, kDirectSimSave (default off): instead of making a Sim for each held NPC before a game save (DesimSave.cs), one EA
    // alarm per NPC (EA's SimDescription.SendSimHome, AlwaysPersisted, owned by the description) is in the file and leaves memory
    // after the write. EA makes the Sim when the alarm fires in the loaded game, with or without this mod.
    // Travel saves, other worlds and every NPC in doubt use the fallback. Household, selected, unknown scope: never (DsDecide).
    public static partial class Fixes
    {
        static readonly DV sDv = new DV();
        static readonly Dictionary<ulong, AlarmHandle> sDvH = new Dictionary<ulong, AlarmHandle>();
        static readonly List<ulong> sDvFading = new List<ulong>();       // caught mid-fade by this save
        static readonly List<SimDescription> sDvMake = new List<SimDescription>();   // a loaded save's, made a few per second
        static long sDvMakeUs;

        static bool DvOn(bool travel)
        {
            return !travel && ShortcutOn("directsimsave") && UdOn() && !GameUtils.IsOnVacation() && !GameUtils.IsUniversityWorld() && !GameUtils.IsFutureWorld();
        }
        static void DvReset() { sDv.Ids.Clear(); sDvH.Clear(); sDvFading.Clear(); sDvMake.Clear(); }   // the alarms go with EA's world

        static bool DvArmed(ulong id) { AlarmHandle h; return sDvH.TryGetValue(id, out h) && AlarmManager.Global.GetTimeLeft(h, TimeUnit.Minutes) > 0f; }
        static void DvRemove(ulong id)
        {
            AlarmHandle h;
            if (!sDvH.TryGetValue(id, out h)) return;
            if (AlarmManager.Global != null) AlarmManager.Global.RemoveAlarm(h);
            sDvH.Remove(id);
        }

        static int DvSort(ulong id, SimDescription d)
        {
            try
            {
                Lot home = d.LotHome;
                // apartment and houseboat residents: SendSimHome's entry point is not their door
                bool homeGone = home == null || LotManager.GetLot(home.LotId) != home || d.VirtualLotHome != null || home.IsHouseboatLot();
                bool special = !d.IsHuman || d.ToddlerOrBelow || d.IsPregnant || d.IsEP11Bot || d.IsServicePerson || d.AssignedRole != null
                    || d.DeathStyle != SimDescription.DeathType.None || d.IsTravelingForPassport || d.IsAwayForPassport || sFt4Ph.ContainsKey(id) && sFt4Ph[id] != null;
                FC.Rec r;
                sFc.TryGetValue(id, out r);
                int w = DV.Sort(sDvFading.Contains(id), sUdStash.ContainsKey(id), special, homeGone, sFt4Car.ContainsKey(id), r != null && (r.Handed || r.Pending != 0));
                if (w != DV.kDirect || r == null) return w;
                // the far career's pay applies now and EA's work alarms are in the file; FcTick takes it far again after the save
                if (!FcReflect()) return DV.kCareer;
                Career c = d.Occupation as Career;
                if (FC.ReattachRule(d.IsValidDescription, c != null && c == sFcJob[id] && c.CurLevel != null, FcPlayer(d), false, true, FcOn(), false) != FC.AStay) return DV.kCareer;
                FcSettle(id, d, c, FcNowH(), true);
                if (r.Pending != 0) return DV.kCareer;   // a level change needs the Sim
                FcReattach(id, FC.AReleased, FcNowH());
                return DV.kDirect;
            }
            catch (Exception x) { ShortcutLog("directsave: sort threw " + x.GetType().Name); return DV.kError; }
        }

        // before the fallback: what is armed leaves ids
        static void DvBeforeSave(bool travel, List<ulong> ids, Dictionary<ulong, SimDescription> desc)
        {
            DvClear();   // a save that overlaps a failed clear
            if (!DvOn(travel)) return;
            sDv.Arm(ids, delegate(ulong id) { return DsDecide(desc[id]); }, delegate(ulong id) { return DvSort(id, desc[id]); },
                delegate(ulong id, double min)
                {
                    SimDescription d = desc[id];
                    AlarmHandle h = AlarmManager.Global.AddAlarm((float)min, TimeUnit.Minutes, d.SendSimHome, "SendSimHome", AlarmType.AlwaysPersisted, d);
                    sDvH[id] = h;
                    AlarmManager.Global.AlarmWillYield(h);   // EA runs it as its own task
                    return true;
                }, DvArmed, DvRemove);
        }

        // in the write step, after the settle: false = an NPC would be lost, nothing is written
        static bool DvRecheck()
        {
            if (sDv.Ids.Count == 0) return true;
            bool ok = true;
            foreach (ulong id in sDv.Recheck(delegate(ulong i) { return DsDecide(SimDescription.Find(i)); }, DvArmed, DvRemove))
            {
                SimDescription d = SimDescription.Find(id);
                if (!DsMake(d, 1)) { ok = false; ShortcutLog("directsave: lost alarm and no Sim: " + d.FullName); }
            }
            return ok;
        }

        // after the write, also a failed one
        static void DvClear()
        {
            if (sDv.Ids.Count == 0) return;
            int n = sDv.Ids.Count, left = sDv.Clear(DvRemove, DvArmed);
            sFcDue = true;   // the careers handed back for the file go far again
            string l = "directsave: alarms removed " + (n - left) + " left " + left;
            ShortcutLog(l); DiagLine(l);
        }

        // once, at a load with the clouding on, before UdReinstate: the file's alarms. Claimed first, removed second, so an early
        // save has the NPC either way. An alarm this misses fires as EA's.
        static void DvLoad()
        {
            AlarmManager am = AlarmManager.Global;
            FieldInfo q = typeof(AlarmManager).GetField("mTimerQueue", kInstAll);
            IEnumerable timers = am == null || q == null ? null : q.GetValue(am) as IEnumerable;
            if (timers == null) { ShortcutLog("directsave: load, no alarm list"); return; }
            List<KeyValuePair<AlarmHandle, SimDescription>> found = new List<KeyValuePair<AlarmHandle, SimDescription>>();
            foreach (object t in timers)
            {
                if (t == null) continue;
                Delegate cb = t.GetType().GetField("CallBack", kInstAll).GetValue(t) as Delegate;
                SimDescription d = cb == null ? null : cb.Target as SimDescription;
                if (d == null || cb.Method.Name != "SendSimHome" || t.GetType().GetField("ObjectRef", kInstAll).GetValue(t) != (object)d) continue;
                found.Add(new KeyValuePair<AlarmHandle, SimDescription>((AlarmHandle)t.GetType().GetField("Handle", kInstAll).GetValue(t), d));
            }
            int[] n = new int[3];
            foreach (KeyValuePair<AlarmHandle, SimDescription> e in found)
                try
                {
                    SimDescription d = e.Value;
                    int r = DV.LoadRule(IsPlayerDesc(d), DsHasSim(d), !d.IsValidDescription || d.IsDead || DsHome(d) == null);
                    n[r]++;
                    if (r == DV.kLeave) continue;
                    if (r == DV.kTake && !sDvMake.Contains(d))
                    {
                        DsRec rec = new DsRec(); rec.D = d; sDs[d.SimDescriptionId] = rec;
                        sDvMake.Add(d);
                    }
                    am.RemoveAlarm(e.Key);
                }
                catch (Exception x) { ShortcutLog("directsave: load threw " + x.GetType().Name); }   // EA's alarm does it
            string l = "directsave: load alarms " + found.Count + " taken " + n[DV.kTake] + " dropped " + n[DV.kDrop] + " left to EA " + n[DV.kLeave];
            ShortcutLog(l); DiagLine(l);
        }

        // once a frame: four NPCs a second, on the footpath when the home is out; then far again if unseen (DsResumeTick)
        static void DvTick()
        {
            if (sDv.Ids.Count > 0 && !sSaveBarrier && !SaveInProgress()) DvClear();
            if (sDvMake.Count == 0 || sSaveBarrier || SaveInProgress() || FarHubPaused() || !GameStates.IsLiveState) return;
            long us = CbNowUs();
            if (us - sDvMakeUs < 250000) return;
            sDvMakeUs = us;
            SimDescription d = sDvMake[0];
            sDvMake.RemoveAt(0);
            if (DsDecide(d) != UD.kRsYes) return;
            Lot home = DsHome(d);
            if (!DsMake(d, CbIndex(home.LotId) >= 0 ? 1 : UD.kSaveTries)) { UdReinstateLater(d, home); return; }
            DsRec r = new DsRec(); r.D = d; r.Old = d.CreatedSim;
            sDsResume[d.SimDescriptionId] = r;
        }
    }
}

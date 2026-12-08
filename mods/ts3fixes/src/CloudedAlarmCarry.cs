using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/clouded-mutations-objtime.md §4: re-cloud alarm carry. GameObject.Dispose clears every timer a lot object holds on its
    // lot's AlarmManager (AlarmManager.OnDispose), and a re-cloud page-in runs only EA's PostLoad (OnLoad, OnStartup), never
    // OnCreation [verified]. So every AlwaysPersisted alarm set outside the startup was lost for good on a re-cloud: plants stop
    // growing (Plant.OnCreation's daily EvaluatePlantGrowth), honey, coop eggs, fruit timeouts, food spoil set at cooking, venue
    // show schedules, junk pile refills (static census: 298 sites in 137 classes, tools/clouded-mutation-census.ts). A save keeps
    // those alarms; a re-cloud must too.
    //   Page-out (RcOut, before the drop): AcCapture copies each such timer of a paged non-Sim owner (fields only, memory only:
    //   nothing in the save or a sidecar). Page-in (RcFinish, before the catch-up): AcApply puts each back under its own handle
    //   (the object's saved handle field stays valid) with the owner and callback target remapped by object id. A startup that
    //   armed the same callback on the same owner wins. Alarms the catch-up replays get their page-out time left so CxRecloud
    //   replays them from the page-out moment; the rest keep their own time (a past one fires once at the next simulate, EA's own
    //   late fire).
    //   Switch kCloudedAlarmCarry (default off; needs cloudedborn; only reached through the re-cloud path).
    //   shortcut: Global-manager alarms of lot objects (60 sites, mostly fades / VFX) and component-target callbacks are not
    //   carried (counted target-skip); carry them when a run shows one matters.
    // Household / selected / unknown: the active household's lot and an unknown scope capture nothing (re-cloud already refuses
    // them); Sim owners and Sim targets are never captured. Counters 6085-6089 (docs/registry.md fixes-6085).
    public static partial class Fixes
    {
        const int kAcCaptured = 6085, kAcRestored = 6086, kAcStartup = 6087, kAcOwnerGone = 6088, kAcTargetSkip = 6089;

        sealed class AcRec
        {
            public ulong Owner, Target; public int TargetKind; public MethodInfo Method; public Delegate Static;
            public long Ticks; public float RepeatLength; public byte Data; public object Handle; public string Key;
        }

        static readonly Dictionary<ulong, List<AcRec>> sAcCarry = new Dictionary<ulong, List<AcRec>>();
        static MethodInfo sAcAdd; static FieldInfo sAcIndex, sAcHandle;

        static bool AcOn() { return Instantiator.kCloudedAlarmCarry && ShortcutOn("cloudedborn"); }

        static string sAcLast = "clouded-alarmcarry: none";   // harness op catchupcarry: the last page-in line
        static void AcWorldReset() { sAcCarry.Clear(); sAcLast = "clouded-alarmcarry: none"; }

        static bool AcReflect()
        {
            if (!CxReflect()) return false;
            if (sAcAdd != null) return sAcIndex != null && sAcHandle != null;
            Type tt = typeof(AlarmManager).GetNestedType("Timer", BindingFlags.NonPublic);
            sAcAdd = typeof(AlarmManager).GetMethod("InternalAddAlarm", kInstAll);
            sAcIndex = typeof(AlarmManager).GetField("mGameObjectIndex", kInstAll);
            sAcHandle = tt == null ? null : tt.GetField("Handle");
            return sAcAdd != null && sAcIndex != null && sAcHandle != null;
        }

        static bool AcScopeOk(Lot lot)
        {
            return lot != null && Household.ActiveHousehold != null && (lot.Household == null || lot.Household != Household.ActiveHousehold);
        }

        // RcOut, after the page set is fixed and before the first Destroy (the timers are cleared by the drop)
        static void AcCapture(Lot lot, ulong id, List<ulong> vector)
        {
            sAcCarry.Remove(id);
            if (!AcOn()) return;
            if (!AcScopeOk(lot)) { DiagLine("clouded-alarmcarry: out lot=0x" + id.ToString("X16") + " captured=0 scope=" + (Household.ActiveHousehold == null ? "unknown" : "household")); return; }
            if (lot.AlarmManager == null || !AcReflect()) { DiagLine("clouded-alarmcarry: out lot=0x" + id.ToString("X16") + " captured=0 reflect-failed"); return; }
            Dictionary<ulong, bool> paged = new Dictionary<ulong, bool>();
            foreach (ulong o in vector) paged[o] = true;
            IDictionary timers = sCxTimers.GetValue(lot.AlarmManager) as IDictionary;
            List<AcRec> l = new List<AcRec>();
            int seen = 0;
            if (timers != null)
                foreach (DictionaryEntry e in timers)
                {
                    IList ts = e.Value as IList;
                    if (ts == null) continue;
                    foreach (object t in ts)
                    {
                        seen++;
                        GameObject owner = sCxOwner.GetValue(t) as GameObject;
                        byte data = (byte)sCxData.GetValue(t);
                        bool cleared = (data & 0x20) != 0, yield = (data & 0x40) != 0;
                        int type = (data & 0x18) >> 3;
                        if (!CloudedAlarmCarryCore.Capture(true, cleared, owner != null && paged.ContainsKey(owner.ObjectId.Value), owner is Sim, type, yield)) continue;
                        Delegate cb = sCxCb.GetValue(t) as Delegate;
                        if (cb == null || cb.Method == null) continue;
                        GameObject tg = cb.Target as GameObject;
                        int kind = CloudedAlarmCarryCore.Target(cb.Target == null, cb.Target == (object)owner, tg != null, tg is Sim);
                        AcRec r = new AcRec();
                        r.Owner = owner.ObjectId.Value; r.TargetKind = kind; r.Target = tg != null ? tg.ObjectId.Value : 0;
                        r.Method = cb.Method as MethodInfo; r.Static = cb.Target == null ? cb : null;
                        r.Ticks = ((DateAndTime)sCxTicks.GetValue(t)).Ticks; r.RepeatLength = (float)sCxRepLen.GetValue(t);
                        r.Data = (byte)(data & ~0x20); r.Handle = sAcHandle.GetValue(t);
                        r.Key = (cb.Method.DeclaringType != null ? cb.Method.DeclaringType.Name : "?") + "." + cb.Method.Name;
                        l.Add(r);
                    }
                }
            if (l.Count > 0) sAcCarry[id] = l;
            PatchCounters()[kAcCaptured] += l.Count;
            DiagLine("clouded-alarmcarry: out lot=0x" + id.ToString("X16") + " timers=" + seen + " captured=" + l.Count);
        }

        static bool AcArmed(AlarmManager mgr, GameObject owner, MethodBase m)
        {
            IDictionary idx = sAcIndex.GetValue(mgr) as IDictionary, timers = sCxTimers.GetValue(mgr) as IDictionary;
            IList hs = idx != null && idx.Contains(owner) ? idx[owner] as IList : null;
            if (hs == null || timers == null) return false;
            foreach (object h in hs)
            {
                IList ts = timers.Contains(h) ? timers[h] as IList : null;
                if (ts == null) continue;
                foreach (object t in ts)
                {
                    Delegate cb = sCxCb.GetValue(t) as Delegate;
                    if (cb != null && cb.Method == m && ((byte)sCxData.GetValue(t) & 0x20) == 0) return true;
                }
            }
            return false;
        }

        // RcFinish, after the reattach and the census, before CxRecloud
        static void AcApply(Lot lot, ulong id, long outT)
        {
            List<AcRec> l;
            if (!sAcCarry.TryGetValue(id, out l)) return;
            sAcCarry.Remove(id);
            if (!AcOn() || !AcScopeOk(lot) || lot.AlarmManager == null || !AcReflect()) { DiagLine("clouded-alarmcarry: in lot=0x" + id.ToString("X16") + " captured=" + l.Count + " restored=0 off-or-scope"); return; }
            AlarmManager mgr = lot.AlarmManager;
            Type tt = typeof(AlarmManager).GetNestedType("Timer", BindingFlags.NonPublic);
            int[] c = PatchCounters();
            int restored = 0, startup = 0, gone = 0, tskip = 0, replayed = 0, threw = 0;
            long now = SimClock.CurrentTicks;
            Dictionary<string, int> mech = new Dictionary<string, int>();
            foreach (AcRec r in l)
            {
                GameObject owner = RcObj(r.Owner);
                object target = null;
                if (owner != null && r.Method != null)
                {
                    if (r.TargetKind == CloudedAlarmCarryCore.kTargetOwner) target = r.Static != null ? null : (object)owner;
                    else if (r.TargetKind == CloudedAlarmCarryCore.kTargetObject) target = RcObj(r.Target);
                }
                bool targetBack = r.Static != null || target != null;
                int d = CloudedAlarmCarryCore.Decide(owner != null, targetBack, owner != null && AcArmed(mgr, owner, r.Method));
                if (d == CloudedAlarmCarryCore.kSkipOwnerGone) { gone++; continue; }
                if (d == CloudedAlarmCarryCore.kSkipTarget) { tskip++; continue; }
                if (d == CloudedAlarmCarryCore.kSkipStartup) { startup++; continue; }
                try
                {
                    Delegate cb = r.Static ?? Bind(typeof(AlarmTimerCallback), target, r.Method);
                    bool rep = CxOn() && (CxAllowed(cb) != null || ApOnce(cb, owner, lot));
                    if (rep) replayed++;
                    object t = Activator.CreateInstance(tt, true);
                    sCxTicks.SetValue(t, new DateAndTime(CloudedAlarmCarryCore.At(r.Ticks, now, outT, rep)));
                    sCxCb.SetValue(t, cb); sCxRepLen.SetValue(t, r.RepeatLength); sCxOwner.SetValue(t, owner);
                    sCxData.SetValue(t, r.Data); sAcHandle.SetValue(t, r.Handle);
                    sAcAdd.Invoke(mgr, new object[] { t });
                    restored++;
                    int n; mech.TryGetValue(r.Key, out n); mech[r.Key] = n + 1;
                }
                catch (Exception) { threw++; }
            }
            c[kAcRestored] += restored; c[kAcStartup] += startup; c[kAcOwnerGone] += gone; c[kAcTargetSkip] += tskip + threw;
            List<string> ms = new List<string>();
            foreach (KeyValuePair<string, int> kv in mech) ms.Add(kv.Key + ":" + kv.Value);
            ms.Sort(StringComparer.Ordinal);
            sAcLast = "clouded-alarmcarry: in lot=0x" + id.ToString("X16") + " captured=" + l.Count + " restored=" + restored + " startup=" + startup
                + " owner-gone=" + gone + " target-skip=" + tskip + " replayed=" + replayed + (threw > 0 ? " threw=" + threw : "")
                + " mechanisms=" + (ms.Count > 0 ? string.Join(",", ms.ToArray()) : "none");
            DiagLine(sAcLast);
        }
    }
}

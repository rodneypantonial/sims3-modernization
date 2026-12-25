using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Utilities;

namespace Ts3Agent
{
    // aging_alarm (read only; docs/512 §6): one Sim's aging alarm, to compare before a save and after its reload.
    //   aging_alarm {"due":"young fix"}  the Sim of ts3fixes' "ageupabort due young" (this game process only)
    //   aging_alarm {"id":"123"}         by SimDescriptionId (survives a restart)
    // state: "handle=invalid|valid left=N.NNh|unreadable alarms=N|unreadable oldEnough=True|False|unreadable".
    // alarms counts AgeTransition* timers of this Sim in every AlarmManager, so an alarm whose handle was lost still shows.
    public static partial class Handlers
    {
        static void RegisterAgingAlarm() { Dispatcher.Register("aging_alarm", AgingAlarm); }

        static object AgingAlarm(Args a)
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            string due = a.Str("due", ""), id = a.Str("id", "");
            SimDescription sd = null;
            if (due != "")
            {
                Type check = null;
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                    if (check == null) check = asm.GetType("Ts3Fixes.Fixes", false);
                Type rec = check == null ? null : check.GetNestedType("AuDue", all);
                FieldInfo map = check == null ? null : check.GetField("sAuDue", all);
                IDictionary dues = map == null || rec == null ? null : map.GetValue(null) as IDictionary;
                if (dues == null || !dues.Contains(due)) throw new InvalidOperationException("hollow repro: no due record " + due);
                sd = LcGet(dues[due], "Sim") as SimDescription;
            }
            else foreach (Household h in new List<Household>(Household.sHouseholdList))
                if (h != null) foreach (SimDescription d in h.SimDescriptions) if (d != null && d.SimDescriptionId.ToString() == id) sd = d;
            if (sd == null) throw new InvalidOperationException("hollow repro: no Sim for " + due + id);
            AgingState st = sd.AgingState;
            if (st == null) throw new InvalidOperationException("hollow repro: " + sd.FullName + " has no aging state (unreadable)");

            string handle = "unreadable", alarms = "unreadable", old = "unreadable";
            try
            {
                AlarmHandle h = (AlarmHandle)typeof(AgingState).GetField("AgeTransitionWithoutCakeAlarm", all).GetValue(st);
                handle = h == AlarmHandle.kInvalidHandle ? "invalid" : "valid";
                if (handle == "valid") handle += " left=" + AlarmManager.Global.GetTimeLeft(h, TimeUnit.Hours).ToString("0.00") + "h";
            }
            catch (Exception) { }
            try
            {
                int n = 0;
                foreach (AlarmManager m in AllAlarmManagers())
                    foreach (object list in ((IDictionary)LcGet(m, "mTimers")).Values)
                        foreach (object t in (IEnumerable)list)
                        {
                            Delegate cb = LcGet(t, "CallBack") as Delegate;
                            if (cb != null && (cb.Target == st || LcGet(t, "ObjectRef") == sd) && LcMethod(cb).Contains("AgeTransition")) n++;
                        }
                alarms = n.ToString();
            }
            catch (Exception) { }
            try { old = typeof(AgingManager).GetMethod("SimIsOldEnoughToTransition", all, null, new Type[] { typeof(AgingState) }, null).Invoke(AgingManager.Singleton, new object[] { st }).ToString(); }
            catch (Exception) { }

            Dictionary<string, object> r = new Dictionary<string, object>();
            r["id"] = sd.SimDescriptionId.ToString();
            r["name"] = sd.FullName;
            r["age"] = sd.Age.ToString();
            r["state"] = "handle=" + handle + " alarms=" + alarms + " oldEnough=" + old;
            return r;
        }
    }
}

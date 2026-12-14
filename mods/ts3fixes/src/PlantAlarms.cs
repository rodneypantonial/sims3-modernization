using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Gardening;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        // plantalarmrepair: a save made with v0.3.0 to v0.3.4 and then played without the mod has lost the daily growth alarm of its
        // plants for good (docs/handoff/save-alarms-1214.md). EA sets it once, when the plant is made, and nothing removes it; so a
        // plant whose handle no alarm manager knows gets the same alarm again. Household plants too: this only restores EA's game.
        static readonly FieldInfo sPaAlarm = typeof(Plant).GetField("mDailyEvaluatePlantGrowthAlarm", kInstAll);
        static readonly FieldInfo sPaLast = typeof(Plant).GetField("mLastEvaluationTime", kInstAll);
        static readonly FieldInfo sPaVariance = typeof(Plant).GetField("kDailyEvaluatePlantGrowthVarianceInSimMinutes", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        static readonly FieldInfo sPaTimers = typeof(AlarmManager).GetField("mTimers", kInstAll);

        static bool PaMissing(Plant p, List<IDictionary> timers)
        {
            AlarmHandle h = (AlarmHandle)sPaAlarm.GetValue(p);
            if (h == AlarmHandle.kInvalidHandle) return false;  // EA never set one
            foreach (IDictionary t in timers) if (t.Contains(h)) return false;
            return true;
        }

        public static void PlantAlarmWorldLoad()
        {
            if (!ShortcutOn("plantalarmrepair")) return;
            int repaired = 0, errors = 0;
            List<IDictionary> timers = new List<IDictionary>();  // every lot's: an alarm found on another lot still runs
            timers.Add((IDictionary)sPaTimers.GetValue(AlarmManager.Global));
            foreach (Lot l in LotManager.AllLots) timers.Add((IDictionary)sPaTimers.GetValue(l.AlarmManager));
            foreach (Plant p in Sims3.Gameplay.Queries.GetObjects<Plant>())
            {
                try
                {
                    if (p.HasBeenDestroyed || !PaMissing(p, timers)) continue;
                    // as Plant.OnCreation; the time too, or the first evaluation counts the whole lost time at once
                    AlarmHandle h = p.AddAlarmDay(5f + RandomUtil.GetFloat((float)sPaVariance.GetValue(null) / 60f), DaysOfTheWeek.All, p.EvaluatePlantGrowth, "PlantGrowth: " + p, AlarmType.AlwaysPersisted);
                    sPaAlarm.SetValue(p, h);
                    sPaLast.SetValue(p, SimClock.ElapsedTime(TimeUnit.Hours));
                    repaired++;
                }
                catch (Exception) { errors++; }
            }
            if (repaired + errors > 0) ShortcutLog("plantalarmrepair: daily growth alarm set again for " + repaired + " plants, errors=" + errors);
        }
    }
}
// tools/selftest/plantalarms/run.ts
// mutant: ["switch ignored","if (!ShortcutOn(\"plantalarmrepair\")) return;",""]
// mutant: ["plant EA never gave an alarm","if (h == AlarmHandle.kInvalidHandle) return false;",""]
// mutant: ["global alarm not seen","timers.Add((IDictionary)sPaTimers.GetValue(AlarmManager.Global));",""]
// mutant: ["alarms of the lots not seen","foreach (Lot l in LotManager.AllLots) timers.Add((IDictionary)sPaTimers.GetValue(l.AlarmManager));",""]
// mutant: ["destroyed plant","p.HasBeenDestroyed || ",""]
// mutant: ["healthy plants too"," || !PaMissing(p, timers)",""]
// mutant: ["handle not kept","sPaAlarm.SetValue(p, h);",""]
// mutant: ["lost time counted at once","sPaLast.SetValue(p, SimClock.ElapsedTime(TimeUnit.Hours));",""]
// mutant: ["last evaluation in other units","ElapsedTime(TimeUnit.Hours)","ElapsedTime(TimeUnit.Minutes)"]
// mutant: ["no random part","5f + RandomUtil.GetFloat((float)sPaVariance.GetValue(null) / 60f)","5f"]
// mutant: ["variance taken as hours","sPaVariance.GetValue(null) / 60f","sPaVariance.GetValue(null)"]
// mutant: ["not saved","AlarmType.AlwaysPersisted","AlarmType.NeverPersisted"]
// mutant: ["one bad plant stops the rest","catch (Exception) { errors++; }","catch (Exception) { errors++; break; }"]
// mutant: ["errors not counted","catch (Exception) { errors++; }","catch (Exception) { }"]
// mutant: ["not counted","repaired++;",""]
// mutant: ["a line for healthy saves","if (repaired + errors > 0) ",""]

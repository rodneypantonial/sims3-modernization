using System;
using System.Collections.Generic;

// The real VacationWorldLoad (cut from EaVacation.cs by run.ts) on small fakes: a save made in the 10 minutes before the
// teen check loses that alarm, so the load sets it again when only `vacteendelete` is on.
class Lot { }
delegate void AlarmTimerCallback();
class Situation
{
    public static List<ParentsLeavingTownSituation> All = new List<ParentsLeavingTownSituation>();
    public static List<ParentsLeavingTownSituation> GetSituations<T>() { return All; }
}
class ParentsLeavingTownSituation
{
    public bool SituationExited, Away = true;
    public Lot Lot = new Lot();
    public List<object> Teens = new List<object>();
    public bool AreParentsOutOfTown() { return Away; }
}

static partial class Fixes
{
    static bool sVacQuitting, sGuard, sTeen;
    static readonly List<ParentsLeavingTownSituation> sRepaired = new List<ParentsLeavingTownSituation>(), sChecked = new List<ParentsLeavingTownSituation>();
    static readonly List<AlarmTimerCallback> sAlarms = new List<AlarmTimerCallback>();
    static readonly List<string> sAlarmAt = new List<string>();

    static bool ShortcutOn(string name)
    {
        if (name == "vacstoreguard") return sGuard;
        if (name == "vacteendelete") return sTeen;
        throw new Exception("unknown switch " + name);
    }
    static void VacRepair(ParentsLeavingTownSituation s, string why) { sRepaired.Add(s); }
    static void VacTeenCheck(ParentsLeavingTownSituation s) { sChecked.Add(s); }
    static void VacLater(Lot owner, float minutes, string name, AlarmTimerCallback f)
    {
        bool known = false;
        foreach (ParentsLeavingTownSituation s in Situation.All) if (s != null && s.Lot == owner) known = true;
        sAlarmAt.Add((known ? "lot " : "no lot ") + minutes);
        sAlarms.Add(f);
    }

    static void Load(bool guard, bool teen, params ParentsLeavingTownSituation[] trips)
    {
        sGuard = guard; sTeen = teen; sVacQuitting = true;
        sRepaired.Clear(); sChecked.Clear(); sAlarms.Clear(); sAlarmAt.Clear();
        Situation.All = new List<ParentsLeavingTownSituation>(trips);
        VacationWorldLoad();
    }

    public static void Test(Action<bool, string> check)
    {
        ParentsLeavingTownSituation a = new ParentsLeavingTownSituation(), b = new ParentsLeavingTownSituation(), teenLeft = new ParentsLeavingTownSituation(),
            exited = new ParentsLeavingTownSituation(), home = new ParentsLeavingTownSituation(), noList = new ParentsLeavingTownSituation();
        teenLeft.Teens.Add(new object()); exited.SituationExited = true; home.Away = false; noList.Teens = null;

        Load(false, true, a, b);
        check(sAlarms.Count == 2 && sRepaired.Count == 0 && !sVacQuitting, "load, only vacteendelete: the lost teen check is set again");
        check(sAlarmAt.TrueForAll(delegate(string s) { return s == "lot 10"; }), "load: 10 minutes, on the trip's lot");
        check(sChecked.Count == 0, "load: the check itself runs later, not in the load");
        foreach (AlarmTimerCallback f in sAlarms) f();
        check(sChecked.Count == 2 && sChecked[0] == a && sChecked[1] == b, "load: each alarm checks its own trip");

        Load(false, true, null, teenLeft, exited, home, noList);
        check(sAlarms.Count == 0 && sRepaired.Count == 0, "load, only vacteendelete: trip with a teen, over, not away or without a list untouched");
        Load(false, false, a);
        check(sAlarms.Count == 0 && sRepaired.Count == 0 && !sVacQuitting, "load, both switches off: nothing");
        for (int i = 0; i < 2; i++)
        {
            Load(true, i == 1, a, teenLeft, exited, home);
            check(sAlarms.Count == 0 && sRepaired.Count == 2 && sRepaired[0] == a && sRepaired[1] == teenLeft, "load, vacstoreguard: the full repair, no second check " + i);
        }
    }
}

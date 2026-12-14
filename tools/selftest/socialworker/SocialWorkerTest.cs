using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Ts3Fixes;

namespace Sims3.SimIFace { public enum TimeUnit { Minutes } public enum AlarmType { AlwaysPersisted, DeleteOnReset, NeverPersisted } }
namespace Sims3.Gameplay.Core { public class Lot { } }
namespace Sims3.Gameplay.Actors
{
    public class Sim
    {
        public Lot LotCurrent;
        public int SocialsOff;
        public void EnableSocialsOnSim() { if (SocialsOff > 0) SocialsOff--; }
    }
}
namespace Sims3.Gameplay.Utilities
{
    public delegate void AlarmTimerCallback();
    public struct AlarmHandle { public int Id; }
    public class AlarmManager
    {
        public class Timer { public int Id; public float Minutes; public AlarmTimerCallback Call; public AlarmType Type; public object Owner; public bool Yields; }
        public static AlarmManager Global = new AlarmManager();
        public static bool Yielding;
        public List<Timer> Timers = new List<Timer>();
        int mNext;
        public AlarmHandle AddAlarm(float n, TimeUnit u, AlarmTimerCallback c, string name, AlarmType t, object owner)
        {
            Timers.Add(new Timer { Id = ++mNext, Minutes = n, Call = c, Type = t, Owner = owner });
            return new AlarmHandle { Id = mNext };
        }
        public void AlarmWillYield(AlarmHandle h) { foreach (Timer t in Timers) if (t.Id == h.Id) t.Yields = true; }
        public void RemoveAlarm(AlarmHandle h) { Timers.RemoveAll(delegate(Timer t) { return t.Id == h.Id; }); }
        public void Fire()
        {
            Timer t = Timers[0];
            Timers.RemoveAt(0);
            Yielding = t.Yields;
            try { t.Call(); } finally { Yielding = false; }
        }
    }
}
namespace Sims3.Gameplay.Services
{
    public class Situation
    {
        public Lot Lot;
        public Situation Child, Up;
        public bool SituationExited;
        public virtual void CleanUp() { if (Up != null) Up.Child = null; Up = null; }
        public void SetState(State s)
        {
            if (Child != null) Child.CleanUp();
            Child = s; s.Up = this; s.Lot = Lot;
            s.Init((Visit)this);
        }
        public void SetState(Situation s) { SetState((State)s); }
        public void Exit()
        {
            Situation top = Up ?? this, leaf = top.Child;
            top.SituationExited = true;
            if (leaf != null) { leaf.SituationExited = true; leaf.CleanUp(); }
        }
    }
    public abstract class State : Situation { public Visit Parent; public abstract void Init(Visit p); }
    public abstract class WaitState : State { }
    public abstract class RouteState : State
    {
        protected void Start(Visit p, bool sleeps)
        {
            p.Started++;
            if (sleeps) p.Worker.EnableSocialsOnSim();
            if (sleeps && !AlarmManager.Yielding && p.Worker.LotCurrent == Lot) p.BadYields++;
        }
    }
    public class Visit : Situation { public Sim Worker; public bool Refuse; public int Checked, Started, BadYields; }

    // What the swapped Init does in the game: the hook's method runs with the game's state as `this`.
    public static class Game
    {
        public static bool Mod;
        public static bool Call(object state, Visit p)
        {
            MethodInfo h;
            if (!Mod || !Fixes.Swaps.TryGetValue(state.GetType(), out h)) return false;
            DynamicMethod d = new DynamicMethod("call", null, new Type[] { typeof(object), typeof(Visit) }, typeof(Game).Module, true);
            ILGenerator il = d.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Call, h); il.Emit(OpCodes.Ret);
            ((Action<object, Visit>)d.CreateDelegate(typeof(Action<object, Visit>)))(state, p);
            return true;
        }
    }
}
namespace Ts3Fixes
{
    public static partial class Fixes
    {
        const BindingFlags kInstAll = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        public static Dictionary<Type, MethodInfo> Swaps = new Dictionary<Type, MethodInfo>();
        public static bool On;
        static readonly int[] sCounters = new int[400];
        public static int[] PatchCounters() { return sCounters; }
        static bool ShortcutOn(string name) { return On && name == "socialworkeronlot"; }
        static Delegate Bind(Type t, object target, MethodInfo m) { return Delegate.CreateDelegate(t, target, m); }
        static void Patch(Type target, string method, Type hook, string replacement, string stub)
        {
            MethodInfo a = target.GetMethod(method), b = hook.GetMethod(replacement);
            if (b.GetParameters()[0].ParameterType != target.DeclaringType || hook.GetMethod(stub) == null || a == null) throw new Exception("wrong pair " + target);
            Swaps.Add(target, b);
        }
        public static void Apply() { ApplySocialWorkerOnLot(); }
    }
}

static class SocialWorkerTest
{
    static int sFails, sCases;
    static string sType;
    static void Check(bool ok, string what) { sCases++; if (!ok) { sFails++; Console.WriteLine("FAIL " + sType + ": " + what); } }

    static readonly AlarmManager A = AlarmManager.Global;
    static Visit New(Type t, Sim w, Lot lot, bool refuse) { return (Visit)Activator.CreateInstance(t, w, lot, refuse); }
    static bool In(Visit v, string state) { return v.Child != null && v.Child.GetType().Name == state && v.Child.GetType().DeclaringType == v.GetType(); }
    static bool OnlyEa(AlarmManager.Timer t, Visit v) { return t.Call.Target == v.Child && t.Call.Method.Name == "TimeToRoute" && t.Call.Method.DeclaringType == v.Child.GetType(); }

    static int Main()
    {
        Fixes.Apply();
        Check(Fixes.Swaps.Count == 8, "eight states hooked");
        foreach (Type t in new Type[] { typeof(SocialWorkerChildAbuseSituation), typeof(SocialWorkerAdoptionSituation), typeof(SocialWorkerPetAdoptionSituation), typeof(SocialWorkerPetPutUpSituation) })
            foreach (int socials in new int[] { 0, 1 }) One(t, socials);
        Console.WriteLine(sFails == 0 ? "socialworker: " + sCases + " checks ok" : "socialworker: " + sFails + " of " + sCases + " FAILED");
        return sFails == 0 ? 0 : 1;
    }

    static void One(Type t, int socials)
    {
        sType = t.Name;
        Lot home = new Lot(), away = new Lot();
        bool abuse = t == typeof(SocialWorkerChildAbuseSituation);

        // EA alone, worker on the lot: starts in the constructor, child abuse where it cannot yield
        Game.Mod = false; Fixes.On = false; A.Timers.Clear();
        Sim w = new Sim { LotCurrent = home, SocialsOff = socials };
        Visit v = New(t, w, home, false);
        Check(v.Started == 1 && A.Timers.Count == 0 && In(v, "RouteToLot") && v.BadYields == (abuse ? 1 : 0), "EA alone");
        int eaSocials = w.SocialsOff;

        // switch off: the same
        Game.Mod = true;
        v = New(t, new Sim { LotCurrent = home }, home, false);
        Check(v.Started == 1 && A.Timers.Count == 0 && In(v, "RouteToLot"), "switch off, on the lot");
        v = New(t, new Sim { LotCurrent = away }, home, false);
        Check(A.Timers.Count == 1 && !A.Timers[0].Yields && A.Timers[0].Minutes == 60f, "switch off, elsewhere");
        A.Timers.Clear();

        // worker on the lot
        Fixes.On = true;
        int c = Fixes.PatchCounters()[383];
        w = new Sim { LotCurrent = home, SocialsOff = socials };
        v = New(t, w, home, false);
        Check(v.Started == 0 && v.Checked == 1 && In(v, "WaitToRoute"), "waits in EA's wait state, EA's checks made once");
        Check(A.Timers.Count == 1 && A.Timers[0].Minutes == 1f && A.Timers[0].Yields && A.Timers[0].Owner == w, "one yielding alarm of a minute");
        Check(A.Timers.Count == 1 && A.Timers[0].Type == AlarmType.AlwaysPersisted && OnlyEa(A.Timers[0], v), "the alarm is saved and holds only the game's classes");
        Check(Fixes.PatchCounters()[383] == c + 1, "counted");
        A.Fire();
        Check(v.Started == 1 && v.BadYields == 0 && In(v, "RouteToLot") && A.Timers.Count == 0, "starts once, where it can yield");
        Check(w.SocialsOff == eaSocials, "the worker's socials as without the mod");
        ((State)v.Child).Init(v); // EA's retry after a failed route
        Check(v.Started == 2 && A.Timers.Count == 0, "a retry does not wait again");

        // saved in that minute, loaded without the mod, or with the switch off
        foreach (bool mod in new bool[] { false, true })
        {
            v = New(t, new Sim { LotCurrent = home }, home, false);
            Game.Mod = mod; Fixes.On = false;
            A.Fire();
            Check(v.Started == 1 && v.BadYields == 0 && A.Timers.Count == 0 && In(v, "RouteToLot"), "goes on after a load, mod " + mod);
            Game.Mod = true; Fixes.On = true;
        }

        // the visit ends during the wait
        v = New(t, new Sim { LotCurrent = home }, home, false);
        v.Exit();
        Check(A.Timers.Count == 0 && v.Started == 0, "no alarm left after the visit ended");
        A.Timers.Clear();

        // EA's own checks refuse the visit
        c = Fixes.PatchCounters()[383];
        v = New(t, new Sim { LotCurrent = home }, home, true);
        Check(v.SituationExited && v.Child == null && A.Timers.Count == 0 && v.Started == 0 && Fixes.PatchCounters()[383] == c, "a refused visit stays ended");
        A.Timers.Clear();

        // worker elsewhere: EA's own wait; he is on the lot when it ends
        w = new Sim { LotCurrent = away };
        v = New(t, w, home, false);
        Check(A.Timers.Count == 1 && A.Timers[0].Minutes == 60f && A.Timers[0].Yields && v.Checked == 1, "EA's own wait, marked as yielding");
        w.LotCurrent = home;
        A.Fire();
        Check(v.Started == 1 && v.BadYields == 0 && A.Timers.Count == 0, "starts once after EA's wait");

        // two visits, the second one made before the first one's alarm
        Visit a = New(t, new Sim { LotCurrent = home }, home, false), b = New(t, new Sim { LotCurrent = home }, home, false);
        Check(A.Timers.Count == 2, "two visits, two alarms");
        while (A.Timers.Count > 0) A.Fire();
        Check(a.Started == 1 && b.Started == 1, "each visit starts once");
    }
}

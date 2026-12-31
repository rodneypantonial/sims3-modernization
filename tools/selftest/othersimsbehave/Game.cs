// tools/selftest/othersimsbehave: small stand-ins for EA's game types, only what the compiled CloudedOtherSims* code reads.
// Member names that our code looks up by reflection (OsVisitNeed, the Role fields) are the names our own source uses; the
// values and the behaviour are the stand-in's own. Every EA fact the repo does not hold is marked QUESTION.
// Each change a stand-in makes to the game is written to EaLog, which the cases compare.
using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.CAS;

public static class EaLog
{
    public static readonly List<string> Acts = new List<string>();
    public static int Rolls;
    public static void Add(string s) { Acts.Add(s); }
    public static string Text() { return string.Join("; ", Acts.ToArray()); }
}

namespace Sims3.SimIFace
{
    public struct Vector3 { public float x, y, z; public Vector3(float a, float b, float c) { x = a; y = b; z = c; } }
    public struct ObjectGuid { public ulong Value; public bool IsValid { get { return Value != 0; } } }
    public static class Simulator
    {
        public static readonly List<object> Tasks = new List<object>();
        public static ObjectGuid AddObject(object task) { Tasks.Add(task); EaLog.Add("task " + task.GetType().Name); ObjectGuid g; g.Value = 1; return g; }
    }
    public static class CameraController
    {
        public static Vector3 GetTarget() { return new Vector3(0, 0, 0); }
        public static Vector3 GetPosition() { return new Vector3(0, 10, 0); }
    }
}

namespace Sims3.Gameplay
{
    public delegate void Function();
    public class OneShotFunction
    {
        public Function F; public Sims3.SimIFace.ObjectGuid ObjectId;
        public OneShotFunction(Function f) { F = f; ObjectId.Value = 1; }
    }
    public class OneShotFunctionTask { public Function F; public OneShotFunctionTask(Function f) { F = f; } }
    public static class Queries
    {
        public static readonly List<object> All = new List<object>();
        public static T[] GetObjects<T>() where T : class
        {
            List<T> r = new List<T>();
            foreach (object o in All) { T t = o as T; if (t != null) r.Add(t); }
            return r.ToArray();
        }
    }
    public static class GameStates { public static Household TravelHousehold; public static bool IsLiveState = true; public static bool IsEditTownState; }
}

namespace Sims3.Gameplay.Interactions
{
    public class InteractionInstance { }
}

namespace Sims3.Gameplay.Abstracts
{
    public class GameObject
    {
        public string Name = "?"; public bool HasBeenDestroyed; public GameObject Parent; public bool Unreadable; Lot mLot; public Lot LotCurrent { get { if (Unreadable) throw new System.InvalidOperationException(); return mLot; } set { mLot = value; } } public bool InWorld = true; public int Value;
        public void UnParent() { EaLog.Add("unparent " + Name); Parent = null; }
        public void RemoveFromWorld() { EaLog.Add("remove " + Name); InWorld = false; }
    }
}

namespace Sims3.Gameplay.Objects
{
    public class ComeAndSeeObject
    {
        public enum Kind { None, Shown, Stolen }   // QUESTION: EA's enum of the second parameter; our code passes 2
        public static void CreateComeAndSeeObject(GameObject o, Kind k) { EaLog.Add("comeandsee " + o.Name + " " + (int)k); }
    }
    public class Urnstone { public class KillSim { public static readonly object Singleton = new object(); } }
    public class Inventory
    {
        public readonly List<GameObject> Items = new List<GameObject>(); public bool Refuse;
        public bool TryToAdd(GameObject o) { if (Refuse) return false; Items.Add(o); EaLog.Add("inventory " + o.Name); return true; }
    }
    public class FamilyInventory { public Inventory Inventory = new Inventory(); }
}

namespace Sims3.Gameplay.Objects.Vehicles
{
    public class Vehicle : GameObject { }
}

namespace Sims3.Gameplay.Objects.Beds { public class BedStub { } }

namespace Sims3.Gameplay.Core
{
    public class RealEstateManager
    {
        public readonly List<Lot> Owned = new List<Lot>();
        public object FindProperty(Lot lot) { return Owned.Contains(lot) ? (object)lot : null; }
    }
    public class Household
    {
        public string Name; public bool IsSpecialHousehold; public Lot LotHome;
        public static Household ActiveHousehold, NpcHousehold;
        public RealEstateManager RealEstateManager = new RealEstateManager();
        public Sims3.Gameplay.Objects.FamilyInventory SharedFamilyInventory = new Sims3.Gameplay.Objects.FamilyInventory();
        public List<GameObject> ComeAndSeeOutOfWorldObjects = new List<GameObject>();
        public List<Sim> Sims = new List<Sim>();
        public Household(string name) { Name = name; }
    }
    public class FireManager { public int FireCount; }
    public class Lot
    {
        public ulong LotId; public bool IsWorldLot, IsDivingLot; public Household EffectiveHousehold, Household; public object MoveInScenario; public FireManager FireManager;
        public Action GetSimsHook;   // a test may change the world when the code reads who is on the lot
        public List<Sim> GetSims()
        {
            if (GetSimsHook != null) GetSimsHook();
            List<Sim> r = new List<Sim>();
            foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>()) if (!s.HasBeenDestroyed && s.LotCurrent == this) r.Add(s);
            return r;
        }
        public int GetSimsCount() { return GetSims().Count; }
    }
    public static class LotManager
    {
        public static readonly List<Lot> AllLots = new List<Lot>();
        public delegate bool LotPredicate(Lot lot);
        public static Lot GetLot(ulong id) { foreach (Lot l in AllLots) if (l.LotId == id) return l; return null; }
    }
}

namespace Sims3.Gameplay.CAS
{
    public class SimDescription
    {
        public enum DeathType { None, Drown }
        public ulong SimDescriptionId; public string FullName; public Household Household; public Sims3.Gameplay.Roles.Role AssignedRole;
        public bool IsHorse, IsGenie, IsDeer, IsRaccoon, IsUnicorn, IsTombMummy, IsBonehilda, IsDead, ChildOrBelow;
        public bool IsValidDescription = true; public Sim CreatedSim; public DeathType DeathStyle;
    }
}

namespace Sims3.Gameplay.ActorSystems
{
    public enum TraitNames : ulong { None }
    public enum BuffNames : ulong { None }
    public enum Origin : ulong { None }
    public static class TraitFunctions { public static void ItemStolenCallback(Household h, Origin o) { EaLog.Add("stolen-callback " + (h == null ? "?" : h.Name)); } }
    public class BuffManager
    {
        public readonly List<BuffNames> Buffs = new List<BuffNames>();
        public bool HasElement(BuffNames b) { return Buffs.Contains(b); }
        public void AddElement(BuffNames b, Origin o) { Buffs.Add(b); EaLog.Add("buff"); }
    }
    public class Posture
    {
        public Sims3.Gameplay.Interactions.InteractionInstance GetStandingTransition() { return new Sims3.Gameplay.Interactions.InteractionInstance(); }
        public object Container;
    }
    public class RidingPosture : Posture { public Sim Mount; public bool PushRiderToDismount() { EaLog.Add("dismount"); return true; } }
    public class BeingCarriedPosture : Posture { public Sim Parent; public class PushPutDownOnParent { public static readonly object Singleton = new object(); } }
    public class BeingCarriedPetPosture : Posture { }
}

namespace Sims3.Gameplay.ActorSystems.Children
{
    public class PutDownChild { public static readonly object Singleton = new object(); }
}

namespace Sims3.Gameplay.Skills
{
    public enum SkillNames : ulong { None }
    public class Athletic { public bool IsBodyBuilder() { return false; } }
    public class SkillManager
    {
        public T GetSkill<T>(SkillNames n) where T : class { return null; }
        public int GetSkillLevel(SkillNames n) { return 0; }
    }
}

namespace Sims3.Gameplay.EventSystem
{
    public enum EventTypeId { None }
    public static class EventTracker { public static void SendEvent(EventTypeId e, Sim s) { EaLog.Add("event " + (int)e + " " + s.Name); } }
}

namespace Sims3.Gameplay.Socializing
{
    public class Conversation { public static float kAthleticSkillFightModifier = 0.05f, kTraitSimFightModifier = 0.1f; }   // values: the stand-in's own
    public static class ActiveTopic { public static void AddToSim(Sim s, string topic) { EaLog.Add("topic " + s.Name); } }
}

namespace Sims3.Gameplay.Autonomy { public class AutonomyStub { } }
namespace Sims3.Gameplay.Interfaces
{
    public interface IRoleGiver { Lot LotCurrent { get; } bool InWorld { get; } }
    public interface IRoleGiverExtended : IRoleGiver { void GetRoleTimes(out float start, out float end); }
}

namespace Sims3.Gameplay.Utilities
{
    public enum TimeUnit { Minutes }
    public static class SimClock
    {
        public static float Now;   // sim-minutes, set by the cases
        public static float ElapsedTime(TimeUnit u) { return Now; }
        public static bool IsTimeBetweenTimes(float a, float b) { return false; }
    }
    public static class RandomUtil
    {
        public static bool Answer = true;   // every roll answers this; EaLog.Rolls counts them
        public static bool RandomChance01(float p) { EaLog.Rolls++; return Answer; }
    }
}

namespace Sims3.Gameplay.Situations
{
    public class Situation
    {
        public Situation Child { get; set; }
        public bool SituationExited { get; set; }
        public virtual void Exit() { SituationExited = true; EaLog.Add("exit state " + GetType().Name); }
    }
    public class PetGuardSitutation : Situation   // EA's spelling, as our code names it
    {
        public class GuardTheHouse : Situation { public static float kChanceForBurglarToFreakOutAtBarkingPet = 0.5f, kChanceForBurglarToRunAwayAfterFreakOut = 0.5f; }
    }
}

namespace Sims3.Gameplay.Roles
{
    public class RoleData { public bool InHours = true; public bool IsValidTimeForRole() { return InHours; } }
    public class Role
    {
        public enum RoleType { None, Paparazzi, Tourist, Explorer, TimeTraveler, FutureHobo, Bartender, BaristaBarTender, SpecialMerchant, Bouncer }
        public RoleType Type; public bool IsActive = true, Good = true; public Sims3.Gameplay.Interfaces.IRoleGiver RoleGivingObject; public RoleData Data = new RoleData();
        private SimDescription mSim;
        private Sims3.Gameplay.OneShotFunction mStartRoleOneShot;
        public bool IsSimGood() { return Good; }
        public void SetSim(SimDescription d) { mSim = d; }
        public SimDescription SimForTest() { return mSim; }
        public bool StartingForTest() { return mStartRoleOneShot != null; }
        void StartRoleAlarmHandler() { EaLog.Add("start role " + Type); }
        void EndRole() { EaLog.Add("end role " + Type); }
    }
    public class NPCAnimal : Role { public void RemoveSimFromRole() { EaLog.Add("animal out"); } }
    public class RoleManager
    {
        public static RoleManager sRoleManager;
        public Dictionary<Role.RoleType, List<Role>> mRoles = new Dictionary<Role.RoleType, List<Role>>();
    }
}

namespace Sims3.Gameplay.Actors
{
    public class InteractionQueue
    {
        public Sim Owner; public int Count;
        public bool CancelInteraction(Sims3.Gameplay.Interactions.InteractionInstance i, bool b)
        {
            EaLog.Add("cancel " + Owner.Name + " " + (i == null ? "null" : i.GetType().Name));
            if (Owner.CurrentInteraction == i) Owner.CurrentInteraction = null;
            if (Owner.OnCancel != null) Owner.OnCancel();
            return true;
        }
        public bool HasInteractionOfType(object t) { return false; }
        public bool AddNext(Sims3.Gameplay.Interactions.InteractionInstance i) { EaLog.Add("addnext " + Owner.Name); return true; }
    }
    public class Sim : GameObject
    {
        public SimDescription SimDescription; public string FullName { get { return SimDescription.FullName; } }
        public object SimRoutingComponent = new object(), Motives = new object(), Autonomy = new object();
        public InteractionQueue InteractionQueue; public Sims3.Gameplay.Interactions.InteractionInstance CurrentInteraction;
        public Household Household { get { return SimDescription.Household; } }
        public Sims3.Gameplay.Skills.SkillManager SkillManager = new Sims3.Gameplay.Skills.SkillManager();
        public Sims3.Gameplay.ActorSystems.BuffManager BuffManager = new Sims3.Gameplay.ActorSystems.BuffManager();
        public Sims3.Gameplay.ActorSystems.Posture Posture; public Lot LotHome; public bool IsSelectable;
        public readonly List<Sims3.Gameplay.ActorSystems.TraitNames> Traits = new List<Sims3.Gameplay.ActorSystems.TraitNames>();
        // facts for the stand-ins of our own code (Ours.cs) and of EA's situation lookup
        public int ScopeCode = Ts3Fixes.CloudScopeCore.kOtherHh;   // what CqHousehold answers for this Sim
        public bool InSight;                                        // what the camera part of TownieUnseen answers
        public bool PlayerSim;                                      // IsPlayerSim's answer, the household line of TownieUnseen
        public Sims3.Gameplay.Services.ServiceSituation Sit;        // FindServiceSituationInvolving's answer
        public string Tie; public bool AskThrows;                  // OsTiedAsk's stand-in: a tie, or a read that throws
        public bool VcOwnMay;                                       // VcOwn's answer: the far take may take this visitor
        public Action OnCancel;
        public bool HasTrait(Sims3.Gameplay.ActorSystems.TraitNames t) { return Traits.Contains(t); }
        public void ModifyFunds(int v) { EaLog.Add("funds " + Name + " " + v); }
        public void SetObjectToReset() { EaLog.Add("reset " + Name); }
        public void FadeOut(bool a, bool b) { EaLog.Add("fade " + Name); }
        public static bool MakeSimGoHome(Sim s, bool b) { EaLog.Add("go home " + s.Name); return true; }
        public class Dismount { public static readonly object Singleton = new object(); }
    }
}

namespace Sims3.Gameplay.Services
{
    public enum ServiceType { None, Burglar, Repoman, Police, Maid }
    public class Service { public ServiceType ServiceType; public bool IsServiceRequested(Lot l) { return false; } public int NumSimsAssignedToLot(Lot l) { return 0; } }
    public class ServiceSituation : Sims3.Gameplay.Situations.Situation
    {
        public Sim Worker; public Lot Lot; public Service Service; public bool IsSocializing;
        // QUESTION: EA's lookup after Exit(). Here the call stays found until EaCleanUp (the case) detaches it, the safe side
        public static ServiceSituation FindServiceSituationInvolving(Sim s) { return s == null ? null : s.Sit; }
        public override void Exit() { SituationExited = true; EaLog.Add("exit " + Service.ServiceType + " " + (Worker == null ? "?" : Worker.Name)); }
        public virtual void SetToLeave() { EaLog.Add("settoleave " + Worker.Name); }
        public void EndService() { EaLog.Add("endservice " + Worker.Name); }
        public class LeaveLot<T> : Sims3.Gameplay.Situations.Situation { }
    }
    public class BurglarSituation : ServiceSituation
    {
        public List<GameObject> StolenObjects = new List<GameObject>(); public int CurrentValue; public bool Fought; public bool HasBeenDefeated;
        public bool IsBurglarBeingFought() { return Fought; }
        public class Stealing : Sims3.Gameplay.Situations.Situation
        {
            public readonly List<GameObject> Left = new List<GameObject>();   // what the stand-in's pick offers
            public class Steal : Sims3.Gameplay.Interactions.InteractionInstance { }
            public void LeaveOrStealMore() { }
            public GameObject FindNextObjectToSteal() { foreach (GameObject o in Left) if (o.InWorld) return o; return null; }
        }
        public class WaitToBeApprehended : Sims3.Gameplay.Situations.Situation { }
        public class WaitByCar : Sims3.Gameplay.Situations.Situation { }
        public class WaitToBeFought : Sims3.Gameplay.Situations.Situation { public class Fight : Sims3.Gameplay.Interactions.InteractionInstance { } }
        public class LeaveSuccessful : Sims3.Gameplay.Situations.Situation { }
        public class LeaveUnsuccessful : Sims3.Gameplay.Situations.Situation { }
        public class ReactToAlarm : Sims3.Gameplay.Situations.Situation { }
    }
    public class RepomanSituation : ServiceSituation
    {
        public class RepoWithRegularRouting : Sims3.Gameplay.Situations.Situation { }
        public class RepoWhileRoutingThrough : Sims3.Gameplay.Situations.Situation { }
        public class RepoTeleport : Sims3.Gameplay.Situations.Situation { }
        public class Leave : Sims3.Gameplay.Situations.Situation { }
        public class Repossess : Sims3.Gameplay.Interactions.InteractionInstance { }
        // QUESTION: what EA's call sets next; here the visit goes to its Leave state
        public void RescheduleRepossessionThenLeave() { EaLog.Add("reschedule " + Worker.Name); Child = new Leave(); }
    }
    public class PoliceSituation : ServiceSituation
    {
        private Sim mBurglar;
        private bool mPickingUpPrankster;
        public object PoliceCar;
        public List<Sim> Teens = new List<Sim>();
        public bool IsCurfewSituation { get; set; }
        public Sim RequestingSim; public bool WasBurglarOnLotWhenCalled;
        public void SetBurglar(Sim b) { mBurglar = b; }
        public bool PranksterForTest() { return mPickingUpPrankster; }
        public class LookForBurglar : Sims3.Gameplay.Situations.Situation { }
        public class FightBurglar : Sims3.Gameplay.Situations.Situation { }
        public class ArrestBurglar : Sims3.Gameplay.Situations.Situation { }
        public class GoToCar : Sims3.Gameplay.Situations.Situation { }
        public class SurveyHouse : Sims3.Gameplay.Situations.Situation { }
        public class TalkToSim : Sims3.Gameplay.Situations.Situation { }
        public class HangAroundBeforeLeaving : Sims3.Gameplay.Situations.Situation { }
        public class Leave : Sims3.Gameplay.Situations.Situation { }
        public class AssessBurglarSituation : Sims3.Gameplay.Situations.Situation { }
        public class RoundUpTeens : Sims3.Gameplay.Situations.Situation { }
    }
    public class Police { public static float kPoliceFightModifier = 0.1f; }
    public class PerformerSituation : ServiceSituation { }
    public class ResortWorkerSituation : ServiceSituation { }
    public class GrimReaperSituation : ServiceSituation { }
    public class SocialWorkerSituation : ServiceSituation { }
    public class SocialWorkerAdoptionSituation : SocialWorkerSituation { }
    public class SocialWorkerPetAdoptionSituation : SocialWorkerSituation { }
    public class SocialWorkerPetPutUpSituation : SocialWorkerSituation { }
}

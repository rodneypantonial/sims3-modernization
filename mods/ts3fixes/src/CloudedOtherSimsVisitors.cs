// docs/handoff/clouded-burglar-1228.md steps 2 and 3: burglar, repo man and the police on a burglar. Ask, reflection
// handles and the stuck watch; rules in OsVisitCore.cs. Changes to the game, another household's lot only:
// nudge D and the two settles (steps 4 and 5).
using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Situations;
using Sims3.Gameplay.Skills;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        static readonly Dictionary<string, MemberInfo> sOsVisitHandles = new Dictionary<string, MemberInfo>();
        static string sOsVisitMissing; static bool sOsVisitResolved;
        // memory only: a new visit or state object, or a clock that went back (other save), starts the limit again
        class OsVisitSeen { public ServiceSituation Visit; public Type State; public float Since; public bool Nudged; public int Verdict, Thefts; }
        static readonly Dictionary<ulong, OsVisitSeen> sOsVisitSeen = new Dictionary<ulong, OsVisitSeen>();

        // all handles once; the first one missing = null is never returned again, the whole package holds
        static string OsVisitHandlesMissing()
        {
            if (sOsVisitResolved) return sOsVisitMissing;
            Type b = typeof(BurglarSituation), p = typeof(PoliceSituation), r = typeof(RepomanSituation);
            OsVisitNeed(b, "Stealing", "WaitToBeApprehended", "WaitByCar", "WaitToBeFought", "LeaveSuccessful", "LeaveUnsuccessful",
                        "SetToLeave", "IsBurglarBeingFought", "StolenObjects", "HasBeenDefeated", "Child");
            OsVisitNeed(p, "LookForBurglar", "FightBurglar", "ArrestBurglar", "GoToCar", "SurveyHouse", "TalkToSim", "HangAroundBeforeLeaving",
                        "Leave", "AssessBurglarSituation", "mBurglar", "IsCurfewSituation", "Teens");
            OsVisitNeed(r, "RepoWithRegularRouting", "RepoWhileRoutingThrough", "RepoTeleport", "Leave", "RescheduleRepossessionThenLeave");
            OsVisitNeed((Type)OsVisitHandle(b, "Stealing"), "LeaveOrStealMore");
            // step 4, the settle
            OsVisitNeed(b, "ReactToAlarm", "SituationExited");
            OsVisitNeed((Type)OsVisitHandle(b, "Stealing"), "FindNextObjectToSteal");
            OsVisitNeed(typeof(Sims3.Gameplay.Objects.ComeAndSeeObject), "CreateComeAndSeeObject");
            OsVisitNeed(typeof(PetGuardSitutation), "GuardTheHouse");
            OsVisitNeed((Type)OsVisitHandle(typeof(PetGuardSitutation), "GuardTheHouse"),
                        "kChanceForBurglarToFreakOutAtBarkingPet", "kChanceForBurglarToRunAwayAfterFreakOut");
            OsVisitNeed(typeof(Conversation), "kAthleticSkillFightModifier", "kTraitSimFightModifier");
            OsVisitNeed(typeof(Police), "kPoliceFightModifier");
            sOsVisitResolved = true;
            return sOsVisitMissing;
        }

        static void OsVisitNeed(Type t, params string[] names)
        {
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (string name in names)
            {
                MemberInfo found = null;
                for (Type k = t; k != null && found == null; k = k.BaseType)
                {
                    MemberInfo[] m = k.GetMember(name, all);
                    if (m.Length > 0) found = m[0];
                }
                string key = (t == null ? "?" : t.FullName) + "." + name;
                if (found != null) sOsVisitHandles[key] = found;
                else if (sOsVisitMissing == null) sOsVisitMissing = key;
            }
        }

        static MemberInfo OsVisitHandle(Type t, string name)
        {
            MemberInfo m;
            return sOsVisitHandles.TryGetValue(t.FullName + "." + name, out m) ? m : null;
        }

        static bool OsTravel(Household h) { Household t = Sims3.Gameplay.GameStates.TravelHousehold; return t != null && h == t; }

        static int OsVisitScope(Lot lot)
        {
            Household h = lot == null ? null : lot.EffectiveHousehold, active = Household.ActiveHousehold;
            bool there = false; string why;
            if (lot != null)
                foreach (Sim x in lot.GetSims()) if (CqHousehold(x, out why)) { there = true; break; }
            return OsVisitCore.Scope(h != null, active != null, h != null && (h == active || OsTravel(h)), there);
        }

        // no household lives there and it is nobody's of ours; asked only with no household Sim on it (scope unknown)
        static bool OsHomeless(Lot lot)
        {
            Household active = Household.ActiveHousehold, travel = Sims3.Gameplay.GameStates.TravelHousehold;
            return lot != null && lot.EffectiveHousehold == null && lot.Household == null && active != null && OsVisitScope(lot) == OsVisitCore.kScopeUnknown
                && active.RealEstateManager.FindProperty(lot) == null && (travel == null || travel.RealEstateManager.FindProperty(lot) == null);
        }

        static PoliceSituation OsOfficerFor(Sim burglar, out Sim cop)
        {
            cop = null;
            foreach (Sim x in OsSims())
            {
                PoliceSituation p = ServiceSituation.FindServiceSituationInvolving(x) as PoliceSituation;
                if (p != null && p.Worker == x && OsVisitValue(typeof(PoliceSituation), "mBurglar", p) == (object)burglar) { cop = x; return p; }
            }
            return null;
        }

        static bool OsForBurglar(ServiceSituation police)
        {
            Sim b = OsVisitValue(typeof(PoliceSituation), "mBurglar", police) as Sim;
            bool there = b != null && !b.HasBeenDestroyed;
            return OsVisitCore.PoliceForBurglar(there, there && ServiceSituation.FindServiceSituationInvolving(b) is BurglarSituation);
        }

        static bool OsCurfewCall(PoliceSituation officer)
        {
            if (officer == null) return false;
            System.Collections.ICollection teens = (System.Collections.ICollection)OsVisitValue(typeof(PoliceSituation), "Teens", officer);
            return (bool)OsVisitValue(typeof(PoliceSituation), "IsCurfewSituation", officer) || (teens != null && teens.Count > 0);
        }

        // settling a burglar ends his officer's call too, wherever the officer is: the burglar's own questions, asked for the officer.
        // ends = the act ends the call. The cancel of a stuck fight does not (EA goes on with it), and EA has no time limit for a fight: asking there would hold the lot for good.
        // null = the act may go on
        static string OsOfficerStays(Sim cop, bool ends)
        {
            string hh;
            if (cop == null) return null;
            if (CqHousehold(cop, out hh)) return "officer is household:" + hh;
            if (ends)
            {
                PoliceSituation p = ServiceSituation.FindServiceSituationInvolving(cop) as PoliceSituation;
                if (p != null && p.RequestingSim != null && CqHousehold(p.RequestingSim, out hh)) return "household caller";
                if (HeldSimsCore.HeldBack(HeldSimsCore.kPolice, Instantiator.kCloudedOtherSimsHeldKinds)) return "police held back";
            }
            return TownieUnseen(cop, null) ? null : "officer in sight";
        }

        // no goods, no household: police first, then the burglar. Nothing is moved or paid
        static void OsVisitExitEmpty(Sim s, BurglarSituation bs, ref string act, ref string why)
        {
            string hh;
            if (CqHousehold(s, out hh) || !OsHomeless(bs.Lot) || bs.StolenObjects.Count > 0) { why = "scope changed"; return; }
            if ((bool)OsVisitValue(typeof(BurglarSituation), "SituationExited", bs)) return;
            Sim cop;
            PoliceSituation officer = OsOfficerFor(s, out cop);
            if (OsCurfewCall(officer)) { why = "officer on a curfew call"; return; }
            string stays = OsOfficerStays(cop, true);
            if (stays != null) { why = stays; return; }
            if (OsCarUsed(officer)) { why = "a Sim is in the police car"; return; }
            if (officer != null) officer.Exit();
            bs.Exit();
            act = "settle"; why = "no household";
        }

        // may = the act step (OsActOn). A question reads the clock and the plan and changes nothing.
        // a state unchanged for the limit: logged "stuck"; on another household's lot the repo man's Leave is ended (D)
        static void OsVisitWatch(Sim s, ServiceSituation ss, int scope, bool may, ref string act, ref string why)
        {
            Situation child = (Situation)OsVisitValue(typeof(BurglarSituation), "Child", ss);
            if (child == null) return;
            ulong id = s.SimDescription.SimDescriptionId;
            float now = SimClock.ElapsedTime(TimeUnit.Minutes);
            OsVisitSeen m;
            if (!sOsVisitSeen.TryGetValue(id, out m) || m.Visit != ss || m.State != child.GetType() || now < m.Since)
            {
                int verdict = m != null && m.Visit == ss && now >= m.Since ? m.Verdict : 0;     // no second roll in one visit
                int thefts = m != null && m.Visit == ss ? m.Thefts : 0;
                m = new OsVisitSeen(); m.Visit = ss; m.State = child.GetType(); m.Since = now; m.Verdict = verdict; m.Thefts = thefts;
                if (may) sOsVisitSeen[id] = m;
            }
            OsVisitCore.Visit v = new OsVisitCore.Visit();
            v.Scope = scope; v.Repo = ss is RepomanSituation; v.Nudged = m.Nudged;
            v.Child = OsVisitCore.ChildOf(m.State.Name);
            BurglarSituation bs = ss as BurglarSituation;
            if (bs != null)
            {
                v.Fought = (bool)((MethodInfo)OsVisitHandle(typeof(BurglarSituation), "IsBurglarBeingFought")).Invoke(bs, null);
                object doing = s.CurrentInteraction;
                v.StealRunning = doing != null && doing.GetType().DeclaringType == (Type)OsVisitHandle(typeof(BurglarSituation), "Stealing");
            }
            else
            {
                object doing = s.CurrentInteraction;    // Repossess or its routes: EA's own end of it sets the next state
                v.StealRunning = doing != null && doing.GetType().DeclaringType == typeof(RepomanSituation);
            }
            v.Stuck = now - m.Since >= Instantiator.kCloudedOtherSimsServiceLimitMin;
            v.QueueEmpty = s.InteractionQueue.Count == 0;
            v.Homeless = bs != null && OsHomeless(bs.Lot);
            v.Goods = bs == null ? 0 : bs.StolenObjects.Count;
            int plan = OsVisitCore.Plan(v);
            if (!may && plan != OsVisitCore.kHold && plan != OsVisitCore.kLive) why += ", the act step settles this";
            else if (plan == OsVisitCore.kNudgeD && ss.Worker == s)
            {
                m.Nudged = true;
                child.Exit();                       // ends the whole repo visit, as Leave.OnRoute does
                act = "nudge"; why = "D";
            }
            else if (plan == OsVisitCore.kCancel && ss.Worker == s)
            {
                Sim cop;
                OsOfficerFor(s, out cop);           // the fight may be with him
                string stays = OsOfficerStays(cop, false);
                if (stays != null) { why = stays; return; }
                m.Nudged = true;                    // once: EA sets the next state, a later ask settles
                if (s.CurrentInteraction != null) s.InteractionQueue.CancelInteraction(s.CurrentInteraction, false);
                act = "nudge"; why = "cancel fight or theft";
            }
            else if (plan == OsVisitCore.kExitEmpty && bs != null && ss.Worker == s) OsVisitExitEmpty(s, bs, ref act, ref why);
            else if (plan == OsVisitCore.kSettle && bs != null && ss.Worker == s) OsVisitSettle(s, bs, child, m, ref act, ref why);
            else if (plan == OsVisitCore.kSettleRepo && ss.Worker == s) OsVisitSettleRepo(s, ss, ref act, ref why);
            else if (scope == OsVisitCore.kScopeOther && (v.Fought || v.StealRunning)) why = "fight, theft or repossession running";
            else if (v.Stuck && scope != OsVisitCore.kScopeOther) why += " stuck";
        }

        // the burglary's end in EA's terms. One tick, no sleep: nothing of ours is on a stack a save can write.
        // Stopping after any step is safe: a moved object is off StolenObjects, the police leave before the burglar
        static void OsVisitSettle(Sim s, BurglarSituation bs, Situation child, OsVisitSeen m, ref string act, ref string why)
        {
            Lot lot = bs.Lot;
            string hh;
            // scope again, in the tick that settles
            if (CqHousehold(s, out hh) || OsVisitScope(lot) != OsVisitCore.kScopeOther) { why = "scope changed"; return; }
            Household home = lot.EffectiveHousehold;
            if ((bool)OsVisitValue(typeof(BurglarSituation), "SituationExited", bs)) return;

            Sim cop;
            PoliceSituation officer = OsOfficerFor(s, out cop);
            if (OsCurfewCall(officer)) { why = "officer on a curfew call"; return; }
            string stays = OsOfficerStays(cop, true);
            if (stays != null) { why = stays; return; }
            if (OsCarUsed(officer)) { why = "a Sim is in the police car"; return; }
            bool curfew = false; int teenCount = 0;   // refused above

            if (m.Verdict == 0)
            {
                Type guard = (Type)OsVisitHandle(typeof(PetGuardSitutation), "GuardTheHouse");
                bool pet = false;
                foreach (Sim x in lot.GetSims()) if (x.HasTrait((TraitNames)0x6b79003c78c94d90UL)) { pet = true; break; }   // EA's ReactToPet test
                m.Verdict = OsVisitCore.Verdict(OsVisitCore.ChildOf(child.GetType().Name), pet, officer != null && cop.LotCurrent == lot,
                    delegate
                    {
                        return RandomUtil.RandomChance01((float)OsVisitValue(guard, "kChanceForBurglarToFreakOutAtBarkingPet", null))
                            && RandomUtil.RandomChance01((float)OsVisitValue(guard, "kChanceForBurglarToRunAwayAfterFreakOut", null));
                    },
                    delegate
                    {
                        return OsVisitCore.ActorWins(OsVisitFighter(cop), OsVisitFighter(s),
                            (float)OsVisitValue(typeof(Conversation), "kAthleticSkillFightModifier", null),
                            (float)OsVisitValue(typeof(Conversation), "kTraitSimFightModifier", null),
                            (float)OsVisitValue(typeof(Police), "kPoliceFightModifier", null),
                            delegate(double p) { return RandomUtil.RandomChance01((float)p); });
                    });
            }

            if (m.Verdict == OsVisitCore.kTheftThenKeeps)
            {
                // the rest of EA's theft: its own pick and Stealing.Steal's effects, without the walk
                if (child.GetType() != (Type)OsVisitHandle(typeof(BurglarSituation), "Stealing")) { why = "theft not started"; if (m.Thefts > 0) m.Verdict = OsVisitCore.kKeeps; else m.Verdict = 0; return; }   // ask again next pass
                MethodInfo next = (MethodInfo)OsVisitHandle(child.GetType(), "FindNextObjectToSteal");
                // a few per tick: the rest in later calls, m keeps the count; a taken object is on StolenObjects, never taken twice
                bool done;
                int cs = CsBegin();
                try
                {
                    done = OsSliceCore.Walk(100, ref m.Thefts, OsSliceCore.kLimitUs, CbNowUs, delegate(int n)
                    {
                        GameObject o = (GameObject)next.Invoke(child, null);
                        if (o == null || bs.StolenObjects.Contains(o)) return false;
                        o.UnParent();
                        o.RemoveFromWorld();
                        bs.StolenObjects.Add(o);
                        bs.CurrentValue += o.Value;
                        TraitFunctions.ItemStolenCallback(home, (Origin)0x8bfc002118898641UL);
                        return true;
                    });
                }
                finally { CsEnd(cs, CloudedStepCore.kOsTheft, 0, bs.StolenObjects.Count); }
                if (!done) { why = "theft going on"; return; }
                m.Verdict = OsVisitCore.kKeeps;
            }

            bool keeps = m.Verdict == OsVisitCore.kKeeps;
            MethodInfo see = (MethodInfo)OsVisitHandle(typeof(Sims3.Gameplay.Objects.ComeAndSeeObject), "CreateComeAndSeeObject");
            for (int n = 0; n < 3; n++)
            {
                switch (OsVisitCore.Step(false, bs.Worker != null, bs.StolenObjects.Count, officer != null, true, curfew, teenCount))
                {
                    case OsVisitCore.kStepGoods:
                        // a slice a pass, like the theft. shortcut: a load between slices rolls the verdict again, the rest may go the other way
                        int gave, csg = CsBegin();
                        try
                        {
                            gave = OsSliceCore.HandOver<GameObject>(bs.StolenObjects, delegate(GameObject o) { return o == null || o.HasBeenDestroyed; }, delegate(GameObject o)
                            {
                                if (!keeps) return home.SharedFamilyInventory.Inventory.TryToAdd(o);
                                // already listed: EA paid for it (LeaveSuccessful keeps its list), or we did
                                if (home.ComeAndSeeOutOfWorldObjects.Contains(o)) return true;
                                see.Invoke(null, new object[] { o, Enum.ToObject(see.GetParameters()[1].ParameterType, 2) });
                                home.ComeAndSeeOutOfWorldObjects.Add(o);
                                bs.Worker.ModifyFunds(o.Value);
                                return true;
                            }, OsSliceCore.kLimitUs, CbNowUs);
                        }
                        finally { CsEnd(csg, CloudedStepCore.kOsGoods, 0, bs.StolenObjects.Count); }
                        if (OsSliceCore.HandOverThrew != null) DiagLine("other-sims: visitor hand-over threw " + OsSliceCore.HandOverThrew);
                        if (gave != OsSliceCore.kAllGiven) { why = gave == OsSliceCore.kRefused ? "goods refused" : "goods going over"; return; }
                        if (keeps) foreach (Sim x in home.Sims) EventTracker.SendEvent((EventTypeId)0x91, x);
                        break;
                    case OsVisitCore.kStepPoliceExit:
                        officer.Exit(); officer = null;
                        break;
                    case OsVisitCore.kStepBurglarExit:
                        bs.Exit();
                        act = "settle"; why = keeps ? "keeps" : "returns";
                        return;
                    default:
                        why = "no worker";
                        return;
                }
            }
        }

        // the repo man leaves through EA's own call. For a household that is not active its Init only calls SetToLeave:
        // the debt stays, goods already taken stay taken. It does not cancel an interaction that is running
        static void OsVisitSettleRepo(Sim s, ServiceSituation ss, ref string act, ref string why)
        {
            Lot lot = ss.Lot;
            string hh;
            // scope again, in the tick that settles. Init reads Lot.Household, the scope test EffectiveHousehold: test both
            if (CqHousehold(s, out hh) || OsVisitScope(lot) != OsVisitCore.kScopeOther || lot.Household == Household.ActiveHousehold || OsTravel(lot.Household))
            { why = "scope changed"; return; }
            if ((bool)OsVisitValue(typeof(BurglarSituation), "SituationExited", ss)) return;
            ((MethodInfo)OsVisitHandle(typeof(RepomanSituation), "RescheduleRepossessionThenLeave")).Invoke(ss, null);
            act = "settle"; why = "repo leaves";
        }

        static OsVisitCore.Fighter OsVisitFighter(Sim x)
        {
            OsVisitCore.Fighter f = new OsVisitCore.Fighter();
            Athletic athletic = x.SkillManager.GetSkill<Athletic>((SkillNames)2);
            f.Bonehilda = x.SimDescription.IsBonehilda;
            f.Martial = x.SkillManager.GetSkillLevel((SkillNames)32) > 0;
            f.Clumsy = x.HasTrait((TraitNames)0xb82d0015b9294440UL);
            f.BodyBuilder = athletic != null && athletic.IsBodyBuilder();
            f.Athletic = x.SkillManager.GetSkillLevel((SkillNames)2);
            f.FightTrait = x.HasTrait((TraitNames)0xb82d0015b92941c0UL) || x.HasTrait((TraitNames)0xb82d0015b92942a0UL)
                || x.HasTrait((TraitNames)0x04c800171bd46ac0UL) || x.BuffManager.HasElement((BuffNames)0x8bfc001dad2c6ff0UL);
            f.PoliceTrait = x.HasTrait((TraitNames)0x70a9011c931363d0UL);
            return f;
        }

        // false: not a visitor of this package, the caller's own rule decides. Every answer keeps the lot loaded
        // (join: OsServiceAsk and OsServiceLeave call this first)
        internal static bool OsVisitorAsk(Sim s, Lot lot, bool may, out OsAnswer a)
        {
            a = OsHold(OtherSimsCore.kService, "off");
            if (!Instantiator.kCloudedOsVisitors) return false;
            string act = "hold", why;
            try
            {
                ServiceSituation ss = ServiceSituation.FindServiceSituationInvolving(s);
                if (!(ss is BurglarSituation || ss is RepomanSituation || ss is PoliceSituation)) return false;
                if (CqHousehold(s, out why)) why = "household:" + why;
                else
                {
                    string missing = OsVisitHandlesMissing();
                    if (ss is PoliceSituation && missing == null && (!OsForBurglar(ss) || OsCurfewCall((PoliceSituation)ss))) return false;
                    int scope = OsVisitScope(ss.Lot);
                    why = OsVisitCore.Ask(missing, scope, out act);
                    if (missing == null && !(ss is PoliceSituation))
                    {
                        // the watch settles the burglary (moves objects, sends the police off): not while the kind is held
                        string held = OsHeldBy(s, OtherSimsCore.kService);
                        if (held != null) why = "held back: " + held + ", " + why;
                        else OsVisitWatch(s, ss, scope, may, ref act, ref why);
                    }
                }
            }
            catch (Exception x) { why = "threw " + x.GetType().Name; }
            a.Why = why;
            OsLog(s, lot, a.Type, act, why, false);
            return true;
        }

        static object OsVisitValue(Type t, string name, object on)
        {
            MemberInfo m = OsVisitHandle(t, name);
            FieldInfo f = m as FieldInfo;
            return f != null ? f.GetValue(on) : ((PropertyInfo)m).GetValue(on, null);
        }
    }
}

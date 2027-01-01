// Behaviour cases for the other-Sims visitor watch (burglar, police, repo man) and the role-hour record: the real code that run.ts
// lists, against the stand-ins of Game.cs and Ours.cs. Each case starts from a fresh world; EaLog holds every change made to it.
//   othersimsbehave-test.exe [--group N] [--xfail "<group>: <name>|..."]   exit 1 = a case outside the xfail list failed
using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Objects.Vehicles;
using Sims3.Gameplay.Roles;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Situations;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

static class Program { static int Main(string[] a) { return Ts3Fixes.Fixes.BehaveMain(a); } }

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        delegate void Body();
        delegate void Spoil(Visit v);
        delegate void Call(Sim s, Lot lot);
        static int sFails; static string sFail, sGroup; static string[] sXfail = new string[0];

        internal static int BehaveMain(string[] args)
        {
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--group") sGroup = args[i + 1];
                if (args[i] == "--xfail") sXfail = args[i + 1].Split('|');
            }
            Group0(); Group1(); Group2(); Group3(); Group4(); Group5(); Group6();
            return sFails == 0 ? 0 : 1;
        }

        static void Case(string group, string name, Body body)
        {
            if (sGroup != null && sGroup != group) return;
            string full = group + ": " + name;
            TestReset();
            sFail = null;
            try { body(); }
            catch (Exception x) { if (sFail == null) sFail = "threw " + x.GetType().Name + ": " + OtherSimsCore.OneLine(x.Message); }
            bool xf = Array.IndexOf(sXfail, full) >= 0;
            if (sFail == null) Console.WriteLine((xf ? "XPASS " : "PASS ") + full);
            else if (xf) Console.WriteLine("XFAIL " + full + ": " + sFail);
            else { sFails++; Console.WriteLine("FAIL " + full + ": " + sFail); }
        }
        static void Ok(bool c, string what) { if (!c && sFail == null) sFail = what; }
        static void Eq(object got, object want, string what) { if (!object.Equals(got, want) && sFail == null) sFail = what + ": got [" + got + "] want [" + want + "]"; }
        static string Acts() { return EaLog.Text(); }
        static void Acted(string want, string what) { Eq(Acts(), want, what); EaLog.Acts.Clear(); }
        static void NoActs(string what) { Acted("", what); }

        // ---- the world ----
        static Household sActive, sOther, sNpc, sThird;
        static Lot sLotA, sLotE, sLotHome, sLotB, sLotC, sWorld;
        static ulong sIds;

        static void TestReset()
        {
            Queries.All.Clear(); LotManager.AllLots.Clear(); EaLog.Acts.Clear(); EaLog.Rolls = 0; sDiag.Clear(); Simulator.Tasks.Clear();
            SimClock.Now = 0; sTestUs = 1000000000000L; sTestHeld = sTestGateShut = sTestVcOff = sNoAnchors = false; sTestFestival = null;
            Instantiator.kCloudedOtherSims = true; Instantiator.kCloudedOtherSimsOwnPass = false; Instantiator.kCloudedOsVisitors = true; Instantiator.kCloudedScopeLog = false;
            Instantiator.kCloudedOtherSimsHold = ""; Instantiator.kCloudedOtherSimsHeldKinds = "";   // the shipped lists hold these Sims: Shipped has them
            Instantiator.kCloudedOtherSimsPerRound = 4; Instantiator.kCloudedOtherSimsLeaveMin = Shipped.LeaveMin;
            Instantiator.kCloudedOtherSimsServiceLimitMin = Shipped.LimitMin; Instantiator.kCloudedOtherSimsRideMin = 120f;
            Sims3.Gameplay.Utilities.RandomUtil.Answer = true;
            OsReset(); sVcNoHhSince.Clear(); sVcScanWhy = -1;
            sActive = new Household("active"); sOther = new Household("other"); sNpc = new Household("npc"); sNpc.IsSpecialHousehold = true; sThird = new Household("third");
            Household.ActiveHousehold = sActive; Household.NpcHousehold = sNpc; GameStates.TravelHousehold = null;
            sLotHome = NewLot(0x10, sActive, sActive); sActive.LotHome = sLotHome;
            sLotA = NewLot(0xA0, sOther, sOther); sOther.LotHome = sLotA;
            sLotE = NewLot(0xE0, null, null);
            sLotB = NewLot(0xB0, sThird, sThird); sThird.LotHome = sLotB;
            sLotC = NewLot(0xC0, null, null);
            sWorld = NewLot(0x1, null, null); sWorld.IsWorldLot = true;   // QUESTION: a Sim on the street has the world lot as LotCurrent
            RoleManager.sRoleManager = new RoleManager();
            sIds = 0x100;
            OsVisitHandlesMissing();
        }

        static Lot NewLot(ulong id, Household eff, Household hh) { Lot l = new Lot(); l.LotId = id; l.EffectiveHousehold = eff; l.Household = hh; LotManager.AllLots.Add(l); return l; }
        static Sim NewSim(string name, Lot on, Household hh)
        {
            Sim s = new Sim(); s.Name = name;
            SimDescription d = new SimDescription(); d.SimDescriptionId = ++sIds; d.FullName = name; d.Household = hh; d.CreatedSim = s; s.SimDescription = d;
            s.LotCurrent = on; s.InteractionQueue = new InteractionQueue(); s.InteractionQueue.Owner = s;
            if (hh != null) hh.Sims.Add(s);
            Queries.All.Add(s);
            return s;
        }
        static Sim HouseholdSim(string name, Lot on) { Sim s = NewSim(name, on, sActive); s.ScopeCode = CloudScopeCore.kActiveHh; s.PlayerSim = true; return s; }
        static Service Svc(ServiceType t) { Service v = new Service(); v.ServiceType = t; return v; }
        static GameObject Goods(string n, int value, bool inWorld) { GameObject g = new GameObject(); g.Name = n; g.Value = value; g.InWorld = inWorld; return g; }
        static void At(float min) { SimClock.Now = min; sTestUs += 20000000; }   // two rounds of the clock per step: an exit noted earlier no longer holds
        static Dictionary<Sim, bool> Carriers() { return OsCarriers(Queries.GetObjects<Sim>()); }
        static OsAnswer Ask(Sim s, Lot lot) { return OsAsk(s, lot, Carriers()); }
        // EA's own end of an exited call (QUESTION: when EA takes the body off the lot): the Sim leaves the lot, the call is gone
        static void EaCleanUp() { foreach (Sim s in Queries.GetObjects<Sim>()) if (s.Sit != null && s.Sit.SituationExited) { s.Sit = null; s.LotCurrent = null; } }

        sealed class Visit { public Sim B, Cop, Owner, Guest; public BurglarSituation Bs; public PoliceSituation Ps; public Lot Lot; }
        static Visit Burglary(Lot lot, Situation child, bool officer, bool goods)
        {
            Visit v = new Visit(); v.Lot = lot;
            if (lot.EffectiveHousehold != null) v.Owner = NewSim("owner", null, lot.EffectiveHousehold);   // the family is out
            v.B = NewSim("burglar", lot, sNpc);
            v.Bs = new BurglarSituation(); v.Bs.Worker = v.B; v.Bs.Lot = lot; v.Bs.Service = Svc(ServiceType.Burglar); v.Bs.Child = child; v.B.Sit = v.Bs;
            if (goods) v.Bs.StolenObjects.Add(Goods("vase", 100, false));
            if (officer)
            {
                v.Cop = NewSim("cop", lot, sNpc);
                v.Ps = new PoliceSituation(); v.Ps.Worker = v.Cop; v.Ps.Lot = lot; v.Ps.Service = Svc(ServiceType.Police); v.Ps.SetBurglar(v.B);
                v.Ps.Child = new PoliceSituation.ArrestBurglar(); v.Cop.Sit = v.Ps;
            }
            v.Guest = NewSim("guest", lot, sThird); v.Guest.VcOwnMay = true;   // a visitor the far take may take: the lot goes when only he is left
            return v;
        }
        static Visit Ready() { return Burglary(sLotA, new BurglarSituation.WaitToBeApprehended(), true, true); }   // settles at the first act
        static Visit Fight(bool endsOnCancel)
        {
            Visit v = Burglary(sLotA, new BurglarSituation.WaitToBeFought(), true, true);
            v.Bs.Fought = true; v.B.CurrentInteraction = new BurglarSituation.WaitToBeFought.Fight();
            if (endsOnCancel) v.B.OnCancel = delegate { v.Bs.Fought = false; };   // EA sets the next state after the cancel
            else v.B.OnCancel = delegate { v.B.CurrentInteraction = new BurglarSituation.WaitToBeFought.Fight(); };   // EA starts the fight again
            return v;
        }
        static Visit Homeless() { return Burglary(sLotE, new BurglarSituation.Stealing(), true, false); }   // stuck after the limit: leaves
        static Sim Repo(Lot lot, Situation child)
        {
            Sim r = NewSim("repo", lot, sNpc);
            RepomanSituation rs = new RepomanSituation(); rs.Worker = r; rs.Lot = lot; rs.Service = Svc(ServiceType.Repoman); rs.Child = child; r.Sit = rs;
            Sim g = NewSim("guest", lot, sThird); g.VcOwnMay = true;
            return r;
        }
        const string kSettled = "inventory vase; exit Police cop; exit Burglar burglar";
        const string kCancelled = "cancel burglar Fight";
        const string kExited = "exit Police cop; exit Burglar burglar";

        // ---- 0: the stand-ins are complete ----
        static void Group0()
        {
            Case("0", "every handle of the visitor package is found", () => Eq(OsVisitHandlesMissing(), null, "missing handle"));
        }

        // ---- 1: burglar and officer are settled once, then the lot can go ----
        static void Group1()
        {
            Case("1", "goods back, officer and burglar settled once, then the lot can go", () =>
            {
                Visit v = Ready();
                Ok(!VcOnlyLeavers(sLotA), "the burglar holds the lot before the act");
                Ok(ScanSlice(sLotA), "the scan waits for the lot");
                Acted(kSettled, "the first scan settles");
                Eq(sOther.SharedFamilyInventory.Inventory.Items.Count, 1, "goods in the family inventory");
                At(1); ScanSlice(sLotA); At(200); ScanSlice(sLotA); Ask(v.B, sLotA); Ask(v.Cop, sLotA);
                NoActs("a settled visit is not settled again");
                Ok(!VcOnlyLeavers(sLotA), "the lot waits until EA has taken the bodies off");
                EaCleanUp();
                Ok(VcOnlyLeavers(sLotA), "then the lot can go");
                Ok(!ScanSlice(sLotA), "and the scan no longer waits");
                NoActs("nothing after the lot is free");
            });
            Case("1", "the burglar keeps the goods (left with them), no officer: paid, settled once", () =>
            {
                Visit v = Burglary(sLotA, new BurglarSituation.LeaveSuccessful(), false, true);
                ScanSlice(sLotA);
                Acted("comeandsee vase 2; funds burglar 100; event 145 owner; exit Burglar burglar", "keeps");
                Eq(sOther.ComeAndSeeOutOfWorldObjects.Count, 1, "listed as stolen");
                At(1); ScanSlice(sLotA); At(300); ScanSlice(sLotA);
                NoActs("settled once");
                Eq(EaLog.Rolls, 0, "no roll");
                Ok(v.Bs.SituationExited, "the visit exited");
            });
            Case("1", "a theft that goes on ends by EA's pick and keeps, settled once", () =>
            {
                BurglarSituation.Stealing st = new BurglarSituation.Stealing();
                Visit v = Burglary(sLotA, st, false, false);
                GameObject tv = Goods("tv", 300, true); st.Left.Add(tv);
                ScanSlice(sLotA);
                Acted("unparent tv; remove tv; stolen-callback other; comeandsee tv 2; funds burglar 300; event 145 owner; exit Burglar burglar", "theft then keeps");
                Eq(v.Bs.CurrentValue, 300, "value counted");
                At(1); ScanSlice(sLotA);
                NoActs("settled once");
            });
            Case("1", "a stuck fight is cancelled once at the limit, then settled", () =>
            {
                Visit v = Fight(true);
                ScanSlice(sLotA); At(119); ScanSlice(sLotA);
                NoActs("not stuck before the limit");
                At(120); ScanSlice(sLotA);
                Acted(kCancelled, "the cancel at the limit");
                At(121); ScanSlice(sLotA);
                Acted(kSettled, "the next scan settles");
                Eq(EaLog.Rolls, 1, "one roll for the officer's fight");
                At(400); ScanSlice(sLotA);
                NoActs("settled once");
            });
            Case("1", "a fight that EA starts again after the cancel is not cancelled again", () =>
            {
                Fight(false);
                ScanSlice(sLotA); At(120); ScanSlice(sLotA);
                Acted(kCancelled, "the cancel");
                At(121); ScanSlice(sLotA); At(400); ScanSlice(sLotA); At(800); ScanSlice(sLotA);
                NoActs("cancelled once");
            });
            Case("1", "a lot without a household: a stuck burglar without goods and his officer leave once, then the lot can go", () =>
            {
                Homeless();
                ScanSlice(sLotE); At(119); ScanSlice(sLotE);
                NoActs("not before the limit");
                At(120); ScanSlice(sLotE);
                Acted(kExited, "both exits at the limit, officer first");
                At(121); ScanSlice(sLotE); At(400); ScanSlice(sLotE);
                NoActs("once");
                EaCleanUp();
                Ok(VcOnlyLeavers(sLotE), "then the lot can go");
            });
            Case("1", "the repo man on another household's lot leaves by EA's call once; a stuck Leave gets one end", () =>
            {
                Repo(sLotA, new RepomanSituation.RepoWithRegularRouting());
                ScanSlice(sLotA);
                Acted("reschedule repo", "EA's leave call");
                At(1); ScanSlice(sLotA); At(100); ScanSlice(sLotA);
                NoActs("once");
                At(121); ScanSlice(sLotA);
                Acted("exit state Leave", "a Leave stuck past the limit is ended (D)");
                At(122); ScanSlice(sLotA); At(500); ScanSlice(sLotA);
                NoActs("D once");
            });
            Case("1", "with the shipped hold list the burglar is held back: nothing is settled", () =>
            {
                Instantiator.kCloudedOtherSimsHold = Shipped.Hold;
                Ok(Shipped.Hold.IndexOf("service.Burglar", StringComparison.OrdinalIgnoreCase) >= 0, "the shipped list holds service.Burglar (else this case has to change)");
                Ready();
                ScanSlice(sLotA); At(200); ScanSlice(sLotA);
                NoActs("held back");
            });
            Case("1", "with the visitor switch off nothing is settled", () =>
            {
                Instantiator.kCloudedOsVisitors = false;
                Ready(); Homeless();
                ScanSlice(sLotA); ScanSlice(sLotE); At(200); ScanSlice(sLotA); ScanSlice(sLotE);
                NoActs("switch off");
            });
            Case("1", "with the other-Sims switch off nothing is settled", () =>
            {
                Instantiator.kCloudedOtherSims = false;
                Ready();
                ScanSlice(sLotA); At(200); ScanSlice(sLotA);
                NoActs("switch off");
            });
        }

        // ---- 2: asking ("may this lot go?") never acts ----
        static void AskAll(Lot lot) { Dictionary<Sim, bool> c = Carriers(); foreach (Sim s in Queries.GetObjects<Sim>()) if (s.LotCurrent == lot) OsAsk(s, lot, c); }
        static void Group2()
        {
            Case("2", "questions on a visit ready to settle settle nothing", () =>
            {
                Visit v = Ready();
                for (int t = 0; t <= 400; t += 100) { At(t); AskAll(sLotA); Ok(!VcOnlyLeavers(sLotA), "holds"); }
                NoActs("questions");
                OsAnswer a = Ask(v.B, sLotA);
                Eq(a.Act, OtherSimsCore.kHold, "the burglar holds");
                Ok(a.Why != null && a.Why.Contains("the act step settles this"), "the why names the act step: " + a.Why);
                ScanSlice(sLotA);
                Acted(kSettled, "the act step still settles");
            });
            Case("2", "questions on a stuck fight start no clock: the limit counts from the first act", () =>
            {
                Fight(true);
                for (int t = 0; t <= 300; t += 50) { At(t); AskAll(sLotA); }
                NoActs("questions");
                At(300); ScanSlice(sLotA);
                NoActs("the first act starts the clock");
                At(419); ScanSlice(sLotA);
                NoActs("before the limit");
                At(420); ScanSlice(sLotA);
                Acted(kCancelled, "at the limit");
            });
            Case("2", "questions on a lot without a household start no clock and send nobody off", () =>
            {
                Homeless();
                for (int t = 0; t <= 300; t += 50) { At(t); AskAll(sLotE); }
                NoActs("questions");
                At(300); ScanSlice(sLotE); At(419); ScanSlice(sLotE);
                NoActs("the limit counts from the first act");
                At(420); ScanSlice(sLotE);
                Acted(kExited, "at the limit");
            });
            Case("2", "questions on a stuck repo Leave end nothing", () =>
            {
                Repo(sLotA, new RepomanSituation.Leave());
                for (int t = 0; t <= 300; t += 50) { At(t); AskAll(sLotA); }
                NoActs("questions");
                At(300); ScanSlice(sLotA);
                NoActs("the first act starts the clock");
                At(420); ScanSlice(sLotA);
                Acted("exit state Leave", "at the limit");
            });
            Case("2", "questions on a repo visit call no EA leave", () =>
            {
                Repo(sLotA, new RepomanSituation.RepoTeleport());
                for (int t = 0; t <= 300; t += 100) { At(t); AskAll(sLotA); }
                NoActs("questions");
                ScanSlice(sLotA);
                Acted("reschedule repo", "the act step");
            });
            Case("2", "questions start no leave clock of an officer whose burglar is gone", () =>
            {
                Sim cop = NewSim("cop", sLotA, sNpc);
                PoliceSituation ps = new PoliceSituation(); ps.Worker = cop; ps.Lot = sLotA; ps.Service = Svc(ServiceType.Police); ps.Child = new PoliceSituation.Leave(); cop.Sit = ps;
                Sim g = NewSim("guest", sLotA, sThird); g.VcOwnMay = true;
                At(0); Eq(Ask(cop, sLotA).Act, OtherSimsCore.kHold, "leaving by itself");
                At(200); Eq(Ask(cop, sLotA).Act, OtherSimsCore.kHold, "a question at 200 still holds: no clock from the question at 0");
                ScanSlice(sLotA);
                At(319); Eq(Ask(cop, sLotA).Act, OtherSimsCore.kHold, "the clock runs from the act at 200");
                At(320); Eq(Ask(cop, sLotA).Act, OtherSimsCore.kLeave, "past the limit after the act");
                NoActs("nothing done");
            });
            Case("2", "questions start no clock of a stuck teen call; the act does", () =>
            {
                Sim cop = NewSim("cop", sLotA, sNpc), teen = NewSim("teen", sLotA, sThird);
                PoliceSituation ps = new PoliceSituation(); ps.Worker = cop; ps.Lot = sLotA; ps.Service = Svc(ServiceType.Police); ps.Child = new PoliceSituation.RoundUpTeens();
                ps.IsCurfewSituation = true; ps.Teens.Add(teen); cop.Sit = ps; teen.Sit = ps;   // a caught teen belongs to the call (our code asks him too)
                for (int t = 0; t <= 200; t += 50) { At(t); Eq(Ask(cop, sLotA).Act, OtherSimsCore.kHold, "questions only: EA's drive runs at " + t); }
                ScanSlice(sLotA);
                At(319); Eq(Ask(cop, sLotA).Act, OtherSimsCore.kHold, "the clock runs from the act at 200");
                At(320); Eq(Ask(cop, sLotA).Act, OtherSimsCore.kLeave, "past the limit after the act");
                NoActs("nothing done");
            });
            Case("2", "the exit's own question settles nobody", () =>
            {
                Visit v = Ready();
                Ok(!OsServiceLeave(v.B, sLotA), "the burglar does not leave by the service exit");
                Ok(!OsServiceLeave(v.Cop, sLotA), "nor the officer");
                NoActs("the exit's question");
            });
        }

        // ---- 3: officer in sight, household, selected, of unknown scope or in his car: both left alone until the next scan ----
        static string LeftAlone(int path, Spoil spoil, Spoil fix)
        {
            Visit v = path == 0 ? Ready() : path == 1 ? Fight(true) : Homeless();
            Lot lot = v.Lot;
            spoil(v);
            ScanSlice(lot); At(120); spoil(v); ScanSlice(lot); At(300); spoil(v); ScanSlice(lot);
            string held = Acts(); EaLog.Acts.Clear();
            fix(v);
            At(301); ScanSlice(lot);
            // a gate in front of the watch (seen burglar, act step not run) starts no clock: the limit counts from the scan at 301
            if (path != 0 && Acts() == "") { At(420); ScanSlice(lot); Eq(Acts(), "", "the limit counts from the first unheld scan"); At(421); ScanSlice(lot); }
            string want = path == 0 ? kSettled : path == 1 ? kCancelled : kExited;
            Eq(Acts(), want, "the next scan acts");
            return held;
        }
        // the call may not be ended: both settles wait, but a stuck fight is still cancelled (EA has no time limit for it) and EA goes on with the call
        static void CallStays(string name, Spoil spoil, Spoil fix)
        {
            Case("3", name + ": settle", () => Eq(LeftAlone(0, spoil, fix), "", "left alone"));
            Case("3", name + ": exit from a lot without a household", () => Eq(LeftAlone(2, spoil, fix), "", "left alone"));
            Case("3", name + ": a stuck fight is cancelled, the call goes on", () =>
            {
                Visit v = Fight(true); spoil(v);
                ScanSlice(sLotA); At(120); ScanSlice(sLotA);
                Acted(kCancelled, "the cancel at the limit");
                At(121); ScanSlice(sLotA); At(300); ScanSlice(sLotA);
                NoActs("the call is not ended");
                fix(v);
                At(301); ScanSlice(sLotA);
                Acted(kSettled, "the next scan settles");
            });
        }
        static void Officer(string name, Spoil spoil, Spoil fix)
        {
            string[] paths = { "settle", "cancel of a stuck fight", "exit from a lot without a household" };
            for (int p = 0; p < 3; p++)
            {
                int path = p;
                Case("3", name + ": " + paths[p], () => { string held = LeftAlone(path, spoil, fix); if (sFail == null && held != "") sFail = "acted while held: " + held; });
            }
        }
        static void OffLot(Visit v, int code, bool player) { v.Cop.LotCurrent = sLotB; v.Cop.ScopeCode = code; v.Cop.PlayerSim = player; }
        static void Group3()
        {
            Officer("officer in sight", v => v.Cop.InSight = true, v => v.Cop.InSight = false);
            Officer("officer in his car", v => v.Cop.Parent = new Vehicle(), v => v.Cop.Parent = null);
            Officer("household officer off the lot", v => OffLot(v, CloudScopeCore.kActiveHh, true), v => OffLot(v, CloudScopeCore.kOtherHh, false));
            Officer("selected officer off the lot", v => OffLot(v, CloudScopeCore.kSelected, true), v => OffLot(v, CloudScopeCore.kOtherHh, false));
            Officer("officer of unknown scope (read failed) off the lot", v => OffLot(v, CloudScopeCore.kThrew, false), v => OffLot(v, CloudScopeCore.kOtherHh, false));
            Officer("officer with a scope code past the list off the lot", v => OffLot(v, 99, false), v => OffLot(v, CloudScopeCore.kOtherHh, false));
            Officer("household officer on the lot", v => { v.Cop.ScopeCode = CloudScopeCore.kActiveHh; v.Cop.PlayerSim = true; }, v => { v.Cop.ScopeCode = CloudScopeCore.kOtherHh; v.Cop.PlayerSim = false; });
            CallStays("the call was made by a household Sim who left the lot", v => v.Ps.RequestingSim = HouseholdSim("caller", null), v => v.Ps.RequestingSim = null);
            CallStays("police is a held kind", v => Instantiator.kCloudedOtherSimsHeldKinds = "police", v => Instantiator.kCloudedOtherSimsHeldKinds = "");
            Officer("burglar in sight", v => v.B.InSight = true, v => v.B.InSight = false);
            Officer("burglar in a car", v => v.B.Parent = new Vehicle(), v => v.B.Parent = null);
            Officer("save, trip or pause (DrHeld)", v => sTestHeld = true, v => sTestHeld = false);
            Officer("a page job runs (RtGate)", v => sTestGateShut = true, v => sTestGateShut = false);
            Officer("a Sim is leaving the lot", v => sOsLeaving[v.Lot.LotId] = OsNow(), v => sOsLeaving.Clear());
            Officer("a festival refuses the lot", v => sTestFestival = "festival", v => sTestFestival = null);
            Case("3", "a Sim whose household was dropped just now is on the lot: nobody touched for an hour", () =>
            {
                Visit v = Ready();
                v.Guest.SimDescription.Household = null; v.Guest.ScopeCode = CloudScopeCore.kNoHh;   // not household for CqHousehold, still the player's for VcPlayer
                ScanSlice(sLotA); At(30); ScanSlice(sLotA); At(59); ScanSlice(sLotA);
                NoActs("within the hour");
                At(60); ScanSlice(sLotA);
                Acted(kSettled, "after the hour");
            });
            Officer("a household Sim on the lot", v => { v.Guest.ScopeCode = CloudScopeCore.kActiveHh; v.Guest.PlayerSim = true; }, v => { v.Guest.ScopeCode = CloudScopeCore.kOtherHh; v.Guest.PlayerSim = false; });
        }

        // ---- 4: the household sites of the visitor package (CloudedOtherSimsVisitors.cs) ----
        static void Group4()
        {
            Case("4", "a stuck fight on the active household's lot is EA's: nothing done", () =>
            {
                Visit v = Burglary(sLotHome, new BurglarSituation.WaitToBeFought(), true, true); v.Bs.Fought = true;
                for (int t = 0; t <= 600; t += 120) { At(t); ScanSlice(sLotHome); }
                NoActs("own lot");
            });
            Case("4", "a burglary on the travel household's lot is ours: nothing done", () =>
            {
                GameStates.TravelHousehold = sOther;
                Fight(true);
                for (int t = 0; t <= 600; t += 120) { At(t); ScanSlice(sLotA); }
                NoActs("travel lot");
            });
            Case("4", "without an active household the scope is unknown: nothing done", () =>
            {
                Household.ActiveHousehold = null;
                Fight(true);
                for (int t = 0; t <= 600; t += 120) { At(t); ScanSlice(sLotA); }
                NoActs("unknown scope");
            });
            Case("4", "a household Sim on another household's lot: the watch is EA's (asked with the act flag)", () =>
            {
                Visit v = Ready();
                Sim kid = HouseholdSim("kid", sLotA);
                OsAnswer a;
                At(0); OsVisitorAsk(v.B, sLotA, true, out a); At(120); OsVisitorAsk(v.B, sLotA, true, out a);
                NoActs("household Sim there");
                Ok(a.Why != null && a.Why.Contains("household Sim there"), "why: " + a.Why);
                kid.LotCurrent = null;
                OsVisitorAsk(v.B, sLotA, true, out a);
                Acted(kSettled, "settled once the kid has gone");
            });
            string[] homeless = { "the active household owns the empty lot", "the travel household owns the empty lot", "the empty lot has a Household (no EffectiveHousehold)", "no active household" };
            for (int k = 0; k < homeless.Length; k++)
            {
                int kind = k;
                Case("4", homeless[k] + ": a stuck burglar there does not leave", () =>
                {
                    if (kind == 0) sActive.RealEstateManager.Owned.Add(sLotE);
                    if (kind == 1) { GameStates.TravelHousehold = sThird; sThird.RealEstateManager.Owned.Add(sLotE); }
                    if (kind == 2) sLotE.Household = sThird;
                    if (kind == 3) Household.ActiveHousehold = null;
                    Homeless();
                    for (int t = 0; t <= 600; t += 120) { At(t); ScanSlice(sLotE); }
                    NoActs("not a lot without a household");
                });
            }
            Case("4", "a household Sim on the empty lot: a stuck burglar there does not leave (asked with the act flag)", () =>
            {
                Visit v = Homeless();
                Sim kid = HouseholdSim("kid", sLotE);
                OsAnswer a;
                At(0); OsVisitorAsk(v.B, sLotE, true, out a); At(120); OsVisitorAsk(v.B, sLotE, true, out a); At(300); OsVisitorAsk(v.B, sLotE, true, out a);
                NoActs("household Sim there");
            });
            // the exit's own scope test, in the tick that sends the burglar off (direct calls of OsVisitExitEmpty)
            Case("4", "exit without goods: asked again at the exit", () =>
            {
                string[] change = { "", "burglar now selected, on his way (off the lot)", "lot now owned by the active household", "goods now carried" };
                for (int k = 0; k < change.Length && sFail == null; k++)
                {
                    TestReset();
                    Visit v = Homeless();
                    if (k == 1) { v.B.ScopeCode = CloudScopeCore.kSelected; v.B.PlayerSim = true; v.B.LotCurrent = sWorld; }   // on his way: the lot's Sims do not show him
                    if (k == 2) sActive.RealEstateManager.Owned.Add(sLotE);
                    if (k == 3) v.Bs.StolenObjects.Add(Goods("ring", 50, false));
                    string act = "hold", why = "";
                    OsVisitExitEmpty(v.B, v.Bs, ref act, ref why);
                    if (k == 0) { Acted(kExited, "unchanged: exits"); Eq(act, "settle", "act"); }
                    else { Acted("", change[k]); Eq(why, "scope changed", change[k]); }
                }
            });
            Case("4", "settle: asked again in the tick that settles", () =>
            {
                string[] change = { "", "burglar now selected, on his way (off the lot)", "a household Sim arrived", "the lot is now the active household's" };
                for (int k = 0; k < change.Length && sFail == null; k++)
                {
                    TestReset();
                    Visit v = Ready();
                    if (k == 1) { v.B.ScopeCode = CloudScopeCore.kSelected; v.B.PlayerSim = true; v.B.LotCurrent = sWorld; }
                    if (k == 2) HouseholdSim("kid", sLotA);
                    if (k == 3) sLotA.EffectiveHousehold = sActive;
                    OsVisitSeen m = new OsVisitSeen(); m.Visit = v.Bs; m.State = v.Bs.Child.GetType();
                    string act = "hold", why = "";
                    OsVisitSettle(v.B, v.Bs, v.Bs.Child, m, ref act, ref why);
                    if (k == 0) Acted(kSettled, "unchanged: settles");
                    else { Acted("", change[k]); Eq(why, "scope changed", change[k]); }
                }
            });
            Case("4", "repo man: the lot's Household is the active one (EffectiveHousehold another): nothing done", () =>
            {
                sLotA.Household = sActive;
                Repo(sLotA, new RepomanSituation.RepoTeleport());
                for (int t = 0; t <= 300; t += 100) { At(t); ScanSlice(sLotA); }
                NoActs("active Household");
            });
            Case("4", "repo man: the lot's Household is the travel one: nothing done", () =>
            {
                GameStates.TravelHousehold = sThird; sLotA.Household = sThird;
                Repo(sLotA, new RepomanSituation.RepoTeleport());
                for (int t = 0; t <= 300; t += 100) { At(t); ScanSlice(sLotA); }
                NoActs("travel Household");
            });
            Case("4", "repo man: a lot without Household and no trip is another household's: settled", () =>
            {
                sLotA.Household = null;
                Repo(sLotA, new RepomanSituation.RepoTeleport());
                ScanSlice(sLotA);
                Acted("reschedule repo", "settled");
            });
            Case("4", "repo man: asked again in the tick that settles", () =>
            {
                string[] change = { "", "repo man now selected, off the lot", "the lot is now the active household's" };
                for (int k = 0; k < change.Length && sFail == null; k++)
                {
                    TestReset();
                    Sim r = Repo(sLotA, new RepomanSituation.RepoTeleport());
                    if (k == 1) { r.ScopeCode = CloudScopeCore.kSelected; r.PlayerSim = true; r.LotCurrent = sWorld; }
                    if (k == 2) sLotA.EffectiveHousehold = sActive;
                    string act = "hold", why = "";
                    OsVisitSettleRepo(r, r.Sit, ref act, ref why);
                    if (k == 0) Acted("reschedule repo", "unchanged: settles");
                    else { Acted("", change[k]); Eq(why, "scope changed", change[k]); }
                }
            });
            Case("4", "a household burglar asked with the act flag: household reason, a stuck fight is not cancelled", () =>
            {
                Visit v = Fight(true);
                v.B.ScopeCode = CloudScopeCore.kActiveHh; v.B.PlayerSim = true;
                OsAnswer a;
                At(0); OsVisitorAsk(v.B, sLotA, true, out a); At(200); OsVisitorAsk(v.B, sLotA, true, out a);
                NoActs("household burglar");
                Ok(a.Why != null && a.Why.StartsWith("household:"), "why: " + a.Why);
            });
        }

        // ---- 5: the six callers of the question (CloudedVisitorClear.cs x3, CloudedOtherSims.cs x2, CloudedOtherSimsPairs.cs) ----
        static void Caller(string name, Call call)
        {
            Case("5", name + ": a visit ready to settle", () =>
            {
                Ready();
                for (int t = 0; t <= 260; t += 130) { At(t); foreach (Sim s in Queries.GetObjects<Sim>()) if (s.LotCurrent == sLotA) call(s, sLotA); }
                NoActs("the caller");
                ScanSlice(sLotA);
                Acted(kSettled, "the act step still settles");
            });
            Case("5", name + ": a stuck fight", () =>
            {
                Fight(true);
                for (int t = 0; t <= 300; t += 60) { At(t); foreach (Sim s in Queries.GetObjects<Sim>()) if (s.LotCurrent == sLotA) call(s, sLotA); }
                NoActs("the caller");
                At(300); ScanSlice(sLotA);
                NoActs("no clock from the caller");
                At(420); ScanSlice(sLotA);
                Acted(kCancelled, "the act step cancels at its own limit");
            });
        }
        static void Group5()
        {
            Case("5", "a tied visitor without a household is not taken", () =>
            {
                Sim s = NewSim("tied", sLotA, null); s.VcOwnMay = true; s.ScopeCode = CloudScopeCore.kNoHh; s.Tie = "pregnant";
                int why; At(0); VcAsk(s, sLotA, Carriers(), out why); At(30); VcAsk(s, sLotA, Carriers(), out why); At(61);   // past the hour of a just-dropped household
                Ok(VcAsk(s, sLotA, Carriers(), out why) == null, "no method may take him");
                Eq(why, CloudedVisitorClearCore.kTied, "why");
            });
            Case("5", "an ask that throws holds the Sim", () =>
            {
                Sim s = NewSim("odd", sLotA, null); s.VcOwnMay = true; s.ScopeCode = CloudScopeCore.kNoHh; s.AskThrows = true;
                OsAnswer a = Ask(s, sLotA);
                Eq(a.Type, OtherSimsCore.kTied, "type"); Ok(a.Act != OtherSimsCore.kLeave, "no exit");
                int why; At(0); VcAsk(s, sLotA, Carriers(), out why); At(30); VcAsk(s, sLotA, Carriers(), out why); At(61);
                Ok(VcAsk(s, sLotA, Carriers(), out why) == null, "no method may take him");
            });
            Caller("VcOtherType.May", (s, lot) => sVcOs.May(s, lot, Carriers()));
            Caller("VcOtherType.Remove", (s, lot) => { if (sVcOs.Remove(s, lot) && sFail == null) sFail = "removed " + s.Name; });
            Caller("VcAsk", (s, lot) => { int why; VcAsk(s, lot, Carriers(), out why); });
            Caller("OsMayClear", (s, lot) =>
            {
                Sim[] all = Queries.GetObjects<Sim>();
                List<KeyValuePair<Sim, OsAnswer>> go = new List<KeyValuePair<Sim, OsAnswer>>(); List<Sim> push = new List<Sim>();
                if (OsMayClear(lot, RtScan(all), OsCarriers(all), go, push, new OsMayState()) && sFail == null) sFail = "the lot may clear";
                if (go.Count > 0 && sFail == null) sFail = "a Sim to send off";
            });
            Caller("OtherSimsCheck", (s, lot) => { OtherSimsCheck("lot " + lot.LotId.ToString("X")); OtherSimsCheck("ask " + s.SimDescription.SimDescriptionId.ToString("X")); OtherSimsCheck("services"); });
            Caller("OsPairPush", (s, lot) => OsPairPush(s, lot, Carriers()));
            Caller("VcOnlyLeavers (the scan's question)", (s, lot) => VcOnlyLeavers(lot));
        }

        // ---- 6: the role-hour record of a Sim on the lot (CloudedOtherSimsRoleHours.cs OsRhMinutesHere) ----
        static Sim Staff(Lot on, Lot post)
        {
            Sim s = NewSim("bouncer", on, sThird);
            Role r = new Role(); r.Type = Role.RoleType.Bouncer; r.SetSim(s.SimDescription);
            Giver g = new Giver(); g.Name = "post"; g.LotCurrent = post; r.RoleGivingObject = g;
            s.SimDescription.AssignedRole = r;
            RoleManager.sRoleManager.mRoles[r.Type] = new List<Role>(new Role[] { r });
            return s;
        }
        sealed class Giver : GameObject, IRoleGiver { Lot IRoleGiver.LotCurrent { get { return LotCurrent; } } bool IRoleGiver.InWorld { get { return InWorld; } } }
        static string Why(OsAnswer a) { return OtherSimsCore.ActName(a.Act) + " " + a.Why; }
        static void Group6()
        {
            Case("6", "own pass: unreadable anchors keep the round and are said once", () =>
            {
                Instantiator.kCloudedOtherSimsOwnPass = true;
                At(0); OsStep();
                object round = sOsRound;
                Ok(round != null, "a round started");
                sNoAnchors = true;
                At(1); OsStep(); Ok(sOsRound == round, "the round is kept");
                Eq(sDiag.Count, 0, "silent at first");
                for (int t = 2; t < 12; t++) { At(t); OsStep(); }   // At moves the clock 20 s
                Eq(sDiag.FindAll(l => l.Contains("anchors unreadable")).Count, 1, "said once");
                Ok(sOsRound == round, "still the same round");
            });
            Case("6", "a Sim that stays on the lot: role transit ends after 90 minutes", () =>
            {
                Sim s = Staff(sLotA, sLotB);
                At(0); OsAnswer a = Ask(s, sLotA);
                Ok(a.Act == OtherSimsCore.kHold && a.Why.Contains("role transit"), "in transit at 0: " + Why(a));
                At(89); a = Ask(s, sLotA); Ok(a.Act == OtherSimsCore.kHold && a.Why.Contains("role transit"), "in transit at 89: " + Why(a));
                At(90); a = Ask(s, sLotA); Eq(a.Act, OtherSimsCore.kLeave, "may leave at 90 (" + a.Why + ")");
                NoActs("questions");
            });
            Case("6", "a Sim at its own post is not in transit", () =>
            {
                Sim s = Staff(sLotA, sLotA);
                At(0); Eq(Ask(s, sLotA).Act, OtherSimsCore.kLeave, "may leave at once");
            });
            Case("6", "a Sim asked on another lot in between starts a new record", () =>
            {
                Sim s = Staff(sLotA, sLotB);
                At(0); Ask(s, sLotA);
                s.LotCurrent = sLotC; At(50); Ask(s, sLotC); OsStep();
                s.LotCurrent = sLotA; At(100); OsAnswer a = Ask(s, sLotA);
                Ok(a.Act == OtherSimsCore.kHold && a.Why.Contains("role transit"), "back on A: in transit again: " + Why(a));
                At(189); Eq(Ask(s, sLotA).Act, OtherSimsCore.kHold, "transit at 189");
                At(190); Eq(Ask(s, sLotA).Act, OtherSimsCore.kLeave, "may leave at 190");
            });
            Case("6", "a Sim on one lot and queued on another, asked about both in turn: each clock runs", () =>
            {
                Sim s = Staff(sLotA, sLotC);
                sUser = s; sUsed = sLotB;
                At(0); Ask(s, sLotA); Ask(s, sLotB);
                At(50); OsStep(); Ask(s, sLotA); Ask(s, sLotB);
                At(90); OsAnswer a = Ask(s, sLotA), b = Ask(s, sLotB);
                sUser = null;
                Ok(!new OtherSimsRoleHoursCore.Key(1, 2).Equals(new OtherSimsRoleHoursCore.Key(1, 3)), "equal hashes of two lots stay two records");
                Ok(a.Act == OtherSimsCore.kLeave, "lot A may leave at 90; got " + Why(a));
                Ok(b.Act == OtherSimsCore.kLeave, "lot B may leave at 90; got " + Why(b));
            });
            foreach (bool was in new bool[] { false, true })
                foreach (bool bad in new bool[] { false, true })
                    Case("6", "the scan of one puts the trigger's state back (quiet " + was + (bad ? ", scan throws)" : ")"), () =>
                    {
                        Sim s = OffLot(1)[0];
                        Dictionary<object, RecloudTriggerCore.Sampled> own = new Dictionary<object, RecloudTriggerCore.Sampled>();
                        sRtNoCount = was; sRtWalkUs = 123; sRtOwnSamples = own; sOwnScans = 0; if (bad) sBadScan = s;
                        At(10); OsStep();
                        sBadScan = null;
                        Eq(sOwnScans, 1, "scans");
                        Eq(sRtNoCount, was, "sRtNoCount");
                        Eq(sRtWalkUs, 123L, "sRtWalkUs");
                        Ok(sRtOwnSamples == own, "sRtOwnSamples");
                        sRtNoCount = false; sRtWalkUs = 0; sRtOwnSamples = null;
                    });
            Case("6", "a destroyed Sim off the lot: its record is dropped", () =>
            {
                Sim s = OffLot(1)[0];
                sUser = s; sUsed = sLotA;
                s.HasBeenDestroyed = true; At(10); OsStep();
                s.HasBeenDestroyed = false; At(100); OsAnswer a = Ask(s, sLotA);
                sUser = null;
                Ok(a.Act == OtherSimsCore.kHold && a.Why.Contains("role transit"), "a new record; got " + Why(a));
            });
            Case("6", "off the lot, on it, off again: due at once", () =>
            {
                Sim s = OffLot(1)[0];
                sUser = s; sUsed = sLotA;
                At(10); OsStep();
                s.LotCurrent = sLotA; OsStep();
                s.LotCurrent = sWorld; sOwnScans = 0; OsStep();
                sUser = null;
                Eq(sOwnScans, 1, "scans");
            });
            // docs/handoff/othersims-port-1231.md, "Role hours": the sim step drops the record of a Sim off the lot (cc7f98f62c)
            Case("6", "a Sim who leaves the lot and returns starts a new role-hour record", () =>
            {
                Sim s = Staff(sLotA, sLotB);
                At(0); OsAnswer a = Ask(s, sLotA);
                Ok(a.Act == OtherSimsCore.kHold && a.Why.Contains("role transit"), "in transit at 0: " + Why(a));
                s.LotCurrent = sWorld;   // on the street, asked nowhere; the sim step runs on
                for (int t = 10; t < 100; t += 10) { At(t); OsStep(); }
                s.LotCurrent = sLotA;
                At(100); a = Ask(s, sLotA);
                Ok(a.Act == OtherSimsCore.kHold && a.Why.Contains("role transit"), "back on the lot at 100: a new record, in transit again; got " + Why(a));
            });
            Case("6", "a holder off the lot keeps its clock and may leave after 90 minutes", () =>
            {
                Sim s = Staff(sLotA, sLotB);
                s.LotCurrent = sWorld; sUser = s; sUsed = sLotA;
                At(0); OsAnswer a = Ask(s, sLotA);
                Ok(a.Act == OtherSimsCore.kHold && a.Why.Contains("role transit"), "in transit at 0: " + Why(a));
                for (int t = 10; t < 90; t += 10) { At(t); OsStep(); }
                At(90); a = Ask(s, sLotA);
                Ok(a.Act == OtherSimsCore.kLeave, "may leave at 90; got " + Why(a));
                sUser = null;
            });
            Case("6", "a holder off the lot that stops holding starts a new record at the next hold", () =>
            {
                Sim s = Staff(sLotA, sLotB);
                s.LotCurrent = sWorld; sUser = s; sUsed = sLotA;
                At(0); Ask(s, sLotA);
                sUser = null; At(50); OsStep();
                sUser = s; At(100); OsAnswer a = Ask(s, sLotA);
                Ok(a.Act == OtherSimsCore.kHold && a.Why.Contains("role transit"), "holds again at 100: in transit again; got " + Why(a));
                sUser = null;
            });
            Case("6", "many records off the lot: two scans a step, round-robin, the trigger's scan untouched", () =>
            {
                OffLot(7); sAllRoute = true;
                At(10); sOwnScans = sTriggerScans = 0;
                OsStep(); Eq(sOwnScans, 2, "scans in step 1");
                OsStep(); OsStep(); OsStep(); Eq(sOwnScans, 7, "each of 7 once after 4 steps");
                OsStep(); Eq(sOwnScans, 7, "none is due again yet");
                Eq(sTriggerScans, 0, "RtScan calls");
                At(20); OsStep(); Eq(sOwnScans, 9, "due again");
                sAllRoute = false;
            });
            Case("6", "an unchecked record keeps its last answer until its turn", () =>
            {
                Sim s = OffLot(1)[0];
                sRouter = s; At(10); OsStep();
                sRouter = null; sOwnScans = 0; OsStep(); Eq(sOwnScans, 0, "not due");
                At(100); OsAnswer a = Ask(s, sLotA); Eq(a.Act, OtherSimsCore.kLeave, "old clock before the turn; got " + Why(a));
                OsStep(); At(101); a = Ask(s, sLotA);
                Ok(a.Act == OtherSimsCore.kHold, "dropped at its turn; got " + Why(a));
            });
            foreach (bool cross in new bool[] { false, true })
                Case("6", "a holder by " + (cross ? "crossing" : "route") + " keeps its clock", () =>
                {
                    Sim s = Staff(sLotA, sLotB);
                    s.LotCurrent = sWorld; if (cross) sCrosser = s; else sRouter = s;
                    sCross = cross;
                    At(0); Ask(s, sLotA);
                    for (int t = 10; t < 90; t += 10) { At(t); OsStep(); }
                    At(90); OsAnswer a = Ask(s, sLotA);
                    sRouter = sCrosser = null; sCross = false;
                    Ok(a.Act == OtherSimsCore.kLeave, "may leave at 90; got " + Why(a));
                });
            foreach (bool scan in new bool[] { false, true })
                Case("6", "a record whose " + (scan ? "scan" : "lot read") + " throws is dropped, the others go on", () =>
                {
                    Sim bad = Staff(sLotA, sLotB), gone = Staff(sLotA, sLotB), kept = Staff(sLotA, sLotB);
                    At(0); Ask(bad, sLotA); Ask(gone, sLotA); Ask(kept, sLotA);
                    bad.LotCurrent = gone.LotCurrent = sWorld;
                    if (scan) sBadScan = bad; else bad.Unreadable = true;
                    At(10); OsStep();
                    sBadScan = null; bad.Unreadable = false; bad.LotCurrent = gone.LotCurrent = sLotA;
                    At(100);
                    Eq(Ask(bad, sLotA).Act, OtherSimsCore.kHold, "the throwing record restarted");
                    Eq(Ask(gone, sLotA).Act, OtherSimsCore.kHold, "the next one was removed too");
                    Eq(Ask(kept, sLotA).Act, OtherSimsCore.kLeave, "the on-lot one kept its clock");
                });
        }
        static Sim[] OffLot(int n)
        {
            Sim[] all = new Sim[n];
            At(0);
            for (int i = 0; i < n; i++) { all[i] = Staff(sLotA, sLotB); Ask(all[i], sLotA); all[i].LotCurrent = sWorld; }
            return all;
        }
    }
}

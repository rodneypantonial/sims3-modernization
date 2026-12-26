using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.ChildAndTeenUpdates;
using Sims3.Gameplay.DreamsAndPromises;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace Ts3Agent
{
    // Forced repro for docs/12536: op play makes two new young adults in a household nobody plays, one graduates from boarding
    // school through the game's own GraduateSim, the other from the town school (control). op read, some seconds later (the
    // game shows a memory a moment after the event), prints "boardgradevent force (switch off|on): ...; verdict:
    // BROKEN|FIXED|NOBUG" and takes both away again. "setup:" errors say nothing about the fix, "control failed" ends the run.
    // Never save afterwards.
    public static partial class Handlers
    {
        const int kFbgSlot = 120476;
        const uint kFbgHonors = 183816902, kFbgNormal = 183816899;
        static readonly uint[] kFbgMemories = { kFbgNormal, kFbgHonors, 183816904, 183816906 };  // graduated, with honors, valedictorian, badly
        static SimDescription sFbgBoard, sFbgTown;
        static EventListener sFbgListener;
        static int sFbgBoardEvents, sFbgTownEvents, sFbgWould, sFbgFixed, sFbgErrors;

        static void RegisterForceBoardGrad()
        {
            Dispatcher.Register("boardgradevent_force", Gate(kLiveOnly, FbgRun));
        }

        static int FbgCount(int at) { return ((int[])AppDomain.CurrentDomain.GetData("ts3fixes.counters"))[kFbgSlot + at]; }

        static object FbgRun(Args a)
        {
            string op = a.Str("op", "read");
            Dictionary<string, object> r = Util.Obj();
            if (op == "undo") { FbgUndo(); r["undone"] = true; return r; }
            int[] c = AppDomain.CurrentDomain.GetData("ts3fixes.counters") as int[];
            if (c == null || c.Length <= kFbgSlot + 2) throw new McpException("setup: ts3fixes counters missing or too short (ts3fixes not loaded, or an older package)");
            if (op == "play")
            {
                FbgUndo();
                bool ok = false;
                try { r["line"] = FbgPlay(); ok = true; }
                finally { if (!ok) FbgUndo(); }
                return r;
            }
            if (op != "read") throw new McpException("boardgradevent_force: op play|read|undo");
            if (sFbgBoard == null || sFbgTown == null) throw new McpException("setup: op play first");
            try { r["line"] = FbgRead(); }
            finally { FbgUndo(); }
            return r;
        }

        static SimDescription FbgSim(Household h, string last)
        {
            SimDescription d = Genetics.MakeSim(CASAgeGenderFlags.YoungAdult, CASAgeGenderFlags.Female, GameUtils.GetCurrentWorld(), uint.MaxValue);
            if (d == null) throw new McpException("setup: no test Sim");
            d.FirstName = "Test";
            d.LastName = last;
            h.Add(d);
            return d;
        }

        static string FbgPlay()
        {
            if (!GameUtils.IsInstalled(ProductVersion.EP4)) throw new McpException("setup: Generations (EP4) is not installed");
            if (!(bool)FtmqGet(null, typeof(LifeEventManager), "sIsLifeEventManagerEnabled")) throw new McpException("setup: memories are switched off in the game");
            if (Household.ActiveHousehold == null) throw new McpException("setup: no active household, the game makes no memories then");
            // Without it EA opens the lifetime wish picker, which nobody answers in a test.
            if (ModOn("bsltwguard") != true) throw new McpException("setup: switch bsltwguard on first");
            BoardingSchool.BoardingSchoolData school;
            if (BoardingSchool.BoardingSchoolData.sBoardingSchoolDataList == null || !BoardingSchool.BoardingSchoolData.sBoardingSchoolDataList.TryGetValue(BoardingSchool.BoardingSchoolTypes.Prep, out school)) throw new McpException("setup: no boarding school data");
            // Townspeople: for the active household EA opens a message that waits for a click.
            Household home = null;
            int seen = 0;
            foreach (Household h in Household.sHouseholdList)
            {
                if (h == null || h.IsActive || h.IsSpecialHousehold || h.LotHome == null) continue;
                seen++;
                if (home == null && h.AllSimDescriptions.Count < 7) home = h;
            }
            if (home == null) throw new McpException("setup: no household of townspeople with room for two (with a home: " + seen + ")");

            sFbgBoardEvents = sFbgTownEvents = 0;
            sFbgWould = FbgCount(0); sFbgFixed = FbgCount(1); sFbgErrors = FbgCount(2);
            sFbgBoard = FbgSim(home, "Boarder");
            sFbgTown = FbgSim(home, "Pupil");
            sFbgListener = EventTracker.AddListener(EventTypeId.kGraduated, FbgSeen);

            // control: the town school, EA's own ApplyGraduation; without a school of her own the grade is C
            Sim body = sFbgTown.InstantiateOffScreen(home.LotHome);
            if (body == null || sFbgTown.CareerManager == null) throw new McpException("setup: the control Sim got " + (body == null ? "no body" : "no career manager"));
            MethodInfo apply = null;
            foreach (MethodInfo m in typeof(School).GetMethods(kFtmqAll)) if (m.Name == "ApplyGraduation" && m.GetParameters().Length == 3) apply = m;
            FieldInfo list = typeof(School).GetField("sGraduatingSims", kFtmqAll);
            if (apply == null || list == null) throw new McpException("setup: School.ApplyGraduation / sGraduatingSims not found");
            IDictionary old = (IDictionary)list.GetValue(null), use = old ?? (IDictionary)Activator.CreateInstance(list.FieldType);
            try
            {
                use.Add(sFbgTown, Activator.CreateInstance(list.FieldType.GetGenericArguments()[1]));
                list.SetValue(null, use);
                apply.Invoke(null, new object[] { sFbgTown, AlmaMater.Community, false });
            }
            finally
            {
                use.Remove(sFbgTown);
                list.SetValue(null, old);  // EA clears the field when its list is empty
            }

            // the case: no body yet, as for every pupil who is away
            foreach (uint wish in DreamsAndPromisesManager.sMajorWishes.Keys) { sFbgBoard.LifetimeWish = wish; break; }  // had one before: bsltwguard keeps it, no picker
            if (!sFbgBoard.HasLifetimeWish) throw new McpException("setup: the game has no lifetime wishes loaded");
            sFbgBoard.BoardingSchool = new BoardingSchool.BoardingSchoolInfo(sFbgBoard, school);
            sFbgBoard.BoardingSchool.GraduateSim();
            return "boardgradevent play: both graduate, read in some seconds";
        }

        static ListenerAction FbgSeen(Event e)
        {
            Sim s = e == null ? null : e.Actor as Sim;
            if (s != null && sFbgBoard != null && s.SimDescription == sFbgBoard) sFbgBoardEvents++;
            if (s != null && sFbgTown != null && s.SimDescription == sFbgTown) sFbgTownEvents++;
            return ListenerAction.Keep;
        }

        // The graduation memories of a Sim that are visible, "none" or "183816902 x1".
        static string FbgMemories(SimDescription d)
        {
            if (d.LifeEventManager == null) return "no memory manager";
            IDictionary all = (IDictionary)FtmqGet(d.LifeEventManager, typeof(LifeEventManager), "mLifeEvents");
            string text = "";
            foreach (uint id in kFbgMemories)
            {
                IList l = all.Contains(id) ? all[id] as IList : null;
                int shown = 0, hidden = 0;
                if (l != null) foreach (object o in l) if ((bool)FtmqGet(o, o.GetType(), "mIsVisible")) shown++; else hidden++;
                if (shown > 0) text += (text == "" ? "" : ", ") + id + " x" + shown;
                if (hidden > 0) text += (text == "" ? "" : ", ") + id + " not shown yet x" + hidden;
            }
            return text == "" ? "none" : text;
        }

        static string FbgRead()
        {
            string town = FbgMemories(sFbgTown), board = FbgMemories(sFbgBoard);
            int would = FbgCount(0) - sFbgWould, done = FbgCount(1) - sFbgFixed, errors = FbgCount(2) - sFbgErrors;
            if (sFbgTownEvents != 1 || town != kFbgNormal + " x1")
                throw new McpException("control failed: town school: events " + sFbgTownEvents + ", memories " + town + " (wanted 1, " + kFbgNormal + " x1)");
            bool body = sFbgBoard.CreatedSim != null, high = sFbgBoard.BoardingSchool != null && sFbgBoard.BoardingSchool.GraduatedHigh != BoardingSchool.BoardingSchoolTypes.None;
            if (!body || !high || would + errors == 0)
                throw new McpException("setup: the boarding school graduation did not finish: body " + (body ? "yes" : "no") + ", graduated " + (high ? "yes" : "no") + ", would " + would + ", errors " + errors);
            bool bug = sFbgBoardEvents == 0 && board == "none" && done == 0;
            bool good = sFbgBoardEvents == 1 && board == kFbgHonors + " x1" && done == 1;
            return "boardgradevent force (switch " + (ModOn("boardgradevent") == true ? "on" : "off") + "): boarding school: events " + sFbgBoardEvents + ", memories " + board + ", would " + would + ", fixed " + done
                + "; control ok; errors " + errors + "; verdict: " + (errors != 0 ? "NOBUG" : bug ? "BROKEN" : good ? "FIXED" : "NOBUG");
        }

        static void FbgUndo()
        {
            if (sFbgListener != null) { EventTracker.RemoveListener(sFbgListener); sFbgListener = null; }
            SimDescription[] both = { sFbgBoard, sFbgTown };
            sFbgBoard = null; sFbgTown = null;
            foreach (SimDescription d in both)
            {
                if (d == null) continue;
                try { if (d.BoardingSchool != null) d.BoardingSchool.OnRemovedFromSchool(); }  // takes the pick-up alarm out if she never graduated
                catch (ResetException) { throw; }
                catch (Exception) { }
                try
                {
                    Sim s = d.CreatedSim;
                    if (s != null && !s.HasBeenDestroyed && s.Inventory != null) s.Inventory.DestroyItems();  // the diploma
                    if (d.Household != null) d.Household.Remove(d);
                    d.Dispose(true, false, true);
                }
                catch (ResetException) { throw; }
                catch (Exception) { }
            }
        }
    }
}

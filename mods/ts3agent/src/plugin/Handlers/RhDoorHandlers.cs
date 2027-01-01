using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;

using Sims3.SimIFace;

namespace Ts3Agent
{
    // rh_door {mode: "step"|"who", lot} (docs/1003, test only). step, polled: cancels one hidden NPC's visit inside a rabbit
    // hole of the lot (the exit is FORCED; never household, selected, selectable or unknown scope) and, on the first poll that
    // finds it listed and not hidden, asks for the re-cloud in the same call. who: that Sim's description and live count.
    public static partial class Handlers
    {
        static ulong sRhDoorSim, sRhDoorLot;
        static string sRhDoorState;   // null = pick the next one, "waiting", "sent", or a final verdict
        static int sRhDoorTries, sRhDoorPolls, sRhDoorJig;
        static readonly List<ulong> sRhDoorTried = new List<ulong>();

        static void RegisterRhDoor() { Dispatcher.Register("rh_door", RhDoor); }

        const BindingFlags kRhDoorAll = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static object RhDoorFx(string method, Type[] types, params object[] args)
        {
            Type f = FindType("Ts3Fixes.Fixes");
            MethodInfo m = f == null ? null : f.GetMethod(method, kRhDoorAll, null, types, null);
            if (m == null) throw new McpException("rh_door: no Ts3Fixes.Fixes." + method + " in this build");
            return m.Invoke(null, args);
        }

        static string RhDoorRecloud(string op) { return (string)RhDoorFx("CloudedBornCheck", new[] { typeof(string) }, op); }

        static bool RhDoorOn(string name) { return (bool)RhDoorFx("ShortcutOn", new[] { typeof(string) }, name); }

        // the hole (or its proxy) of the lot that lists the Sim
        static RabbitHole RhDoorHole(Lot lot, Sim s)
        {
            foreach (RabbitHole rh in lot.GetObjects<RabbitHole>())
                foreach (RabbitHole h in new RabbitHole[] { rh, rh.RabbitHoleProxy })
                    if (h != null && h.ActorsUsingMe != null && h.ActorsUsingMe.Contains(s)) return h;
            return null;
        }

        static bool RhDoorHidden(RabbitHole h, Sim s)
        {
            return (bool)RhDoorFx("RkHidden", new[] { typeof(bool), typeof(RabbitHole), typeof(Sim) }, true, h, s);
        }

        static Sim RhDoorFind(ulong id)
        {
            foreach (Sim s in LotManager.Actors)
                if (s != null && !s.HasBeenDestroyed && s.SimDescription != null && s.SimDescription.SimDescriptionId == id) return s;
            return null;
        }

        static void RhDoorPick(Lot lot)
        {
            if (RhDoorCore.MayTry(sRhDoorTries))
                foreach (Sim s in LotManager.Actors)
                {
                    if (s == null || s.HasBeenDestroyed || s.SimDescription == null || s == Sim.ActiveActor || s.InteractionQueue == null) continue;
                    if (sRhDoorTried.Contains(s.SimDescription.SimDescriptionId)) continue;
                    Household hh = s.Household;
                    if (RhOnLotCore.Refuse(hh != null, hh != null && hh == Household.ActiveHousehold, s.IsSelectable, false) != "") continue;
                    RabbitHole h = RhDoorHole(lot, s);
                    if (h == null || !RhDoorHidden(h, s)) continue;
                    sRhDoorSim = s.SimDescription.SimDescriptionId;
                    sRhDoorTried.Add(sRhDoorSim);
                    sRhDoorTries++;
                    sRhDoorPolls = sRhDoorJig = 0;
                    s.InteractionQueue.CancelAllInteractions();
                    sRhDoorState = "waiting";
                    return;
                }
            sRhDoorState = "giveup";
        }

        static object RhDoor(Args a)
        {
            RequireLive();
            Lot lot = FindLot(a.Str("lot"));
            string hex = "0x" + lot.LotId.ToString("X16", CultureInfo.InvariantCulture);
            if (a.Str("mode", "step") == "who")
            {
                if (sRhDoorLot != lot.LotId || sRhDoorSim == 0) throw new McpException("rh_door: no visit cancelled on this lot");
                int desc = 0, live = 0;
                foreach (Household h in Household.sHouseholdList)
                    foreach (SimDescription d in h.AllSimDescriptions) if (d != null && d.SimDescriptionId == sRhDoorSim) desc++;
                foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
                    if (s != null && !s.HasBeenDestroyed && s.SimDescription != null && s.SimDescription.SimDescriptionId == sRhDoorSim) live++;
                return "rh_door who sim=0x" + sRhDoorSim.ToString("X16") + " desc=" + desc + " live=" + live + " verdict=" + RhDoorCore.Who(desc, live);
            }
            if (sRhDoorLot != lot.LotId) { sRhDoorLot = lot.LotId; sRhDoorState = null; sRhDoorSim = 0; sRhDoorTries = 0; sRhDoorTried.Clear(); }
            string verdict;
            // with de-sim off a Sim at the door holds by design: nothing to prove
            if (!RhDoorOn("unloaddesim") || !RhDoorOn("cloudedborn")) verdict = "nodesim";
            else
            {
                if (sRhDoorState == null) RhDoorPick(lot);
                else if (sRhDoorState == "waiting")
                {
                    Sim s = RhDoorFind(sRhDoorSim);
                    RabbitHole h = s == null ? null : RhDoorHole(lot, s);
                    string next = RhDoorCore.Waiting(h != null, h != null && RhDoorHidden(h, s),
                        s != null && s.GetHiddenFlags() != HiddenFlags.Nothing, ++sRhDoorPolls);
                    if (next == "send")
                    {
                        foreach (RabbitHoleDoorJig j in lot.GetObjects<RabbitHoleDoorJig>())
                            if (j.ActorsUsingMe != null && j.ActorsUsingMe.Contains(s)) sRhDoorJig = 1;
                        RhDoorRecloud("recloud:" + hex);
                        sRhDoorState = "sent";
                    }
                    else if (next == "next") sRhDoorState = null;
                }
                else if (sRhDoorState == "sent")
                {
                    string r = RhDoorCore.Answer(RhDoorRecloud("recloud-poll"), hex);
                    if (r == "next") sRhDoorState = null;
                    else if (r != "wait") sRhDoorState = r;
                }
                verdict = sRhDoorState == null || sRhDoorState == "waiting" ? "wait" : sRhDoorState;
            }
            return "rh_door lot=" + hex + " sim=0x" + sRhDoorSim.ToString("X16") + " tries=" + sRhDoorTries + " polls=" + sRhDoorPolls
                + " jig=" + sRhDoorJig + " verdict=" + verdict;
        }
    }
}

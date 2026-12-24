// The lost-Sim list (switch lostsimkeep, docs/handoff/bodiless-sim-keep-1224.md): a Sim still without a body after the save rounds is
// noted and exactly that Sim is rebuilt on a later world load. Decisions: LostSimCore.cs; list and file: native/ts3native/lostsim.cpp.
using System;
using System.Collections.Generic;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        static readonly Dictionary<ulong, string> sLsNames = new Dictionary<ulong, string>();   // noted and not yet rebuilt, for the notice
        static bool sLsTravel, sLsMoving;
        static int sLsEpoch;
        static string sLsRefused;   // this save is refused for these household Sims (DsRefuseText)

        static void LsLog(string s) { ShortcutLog(s); CbDiag(s); }   // not UdLog: its 200-line cap can hide these
        static bool LsAsk(string line) { return DiagLine("played: " + line) && DiagSend(6, 0); }
        static string LsNames() { return string.Join(", ", new List<string>(sLsNames.Values).ToArray()); }

        // from CbWorldLoaded, clouding or not. MovingWorldName is cleared when live mode starts, so it is read here
        static void LsWorldLoaded()
        {
            sLsEpoch++;
            sLsTravel = GameStates.IsTravelling; sLsMoving = GameStates.MovingWorldName != null;
            if (ShortcutOn("lostsimkeep")) Simulator.AddObject(new LoopTask(LsRun));
        }

        static void LsRun()
        {
            int ep = sLsEpoch;
            while (ep == sLsEpoch && !GameStates.IsWorldShuttingDown)
            {
                if (LostSimCore.Ready(GameStates.IsLiveState, GameStates.IsTravelling, Household.ActiveHousehold != null, sUdRsPending && CbLive()))
                {
                    LsPass();
                    return;
                }
                Simulator.Sleep(0);
            }
        }

        // once per load, after UdReinstate: its makes are seen here as a CreatedSim
        static void LsPass()
        {
            if (!sLsTravel && !sLsMoving) sLsNames.Clear();
            if (!DiagLine("played: " + LostSimCore.LoadLine(sLsTravel, sLsMoving, PlayedSaveKey()))) return;
            if (!DiagSend(6, 0)) { SgNotice(LostSimCore.kDamaged); return; }
            if (!LsAsk("lostany")) return;
            int built = 0, failed = 0, kept = 0;
            string failedNames = "";
            foreach (SimDescription x in new List<SimDescription>(Household.EverySimDescription()))
            {
                SimDescription d = x;
                try
                {
                    ulong id = d.SimDescriptionId;
                    if (!LsAsk("lostis " + id)) continue;
                    Household h = d.Household;
                    Lot home = h == null ? null : h.LotHome;
                    int r = LostSimCore.Step(d.CreatedSim != null, !d.IsValidDescription || (d.IsDead && !d.IsPlayableGhost) || h == null,
                        home == null || UdAway(d, home),
                        home != null && (CbIndex(home.LotId) >= 0 || LsHeld(d)), delegate { return UdRsInstantiate(d, home) != null && d.CreatedSim != null; });
                    if (r == LostSimCore.kDrop || r == LostSimCore.kBuilt)
                    {
                        LsAsk("lostdel " + id);
                        sLsNames.Remove(id);
                        LsLog("lostsim: " + (r == LostSimCore.kBuilt ? "rebuilt " : "no longer needed ") + d.FullName);
                        if (r == LostSimCore.kBuilt) built++;
                        continue;
                    }
                    sLsNames[id] = d.FullName;
                    if (r == LostSimCore.kFailed) { failed++; failedNames += (failedNames.Length > 0 ? ", " : "") + d.FullName; }
                    else kept++;
                }
                catch (Exception e) { kept++; LsLog("lostsim: kept, " + e.GetType().Name); }
            }
            LsLog("lostsim: load rebuilt " + built + " failed " + failed + " kept " + kept);
            if (failed > 0) SgNotice("These Sims still have no body. They stay on the list for the next load: " + failedNames + ".");
        }

        // a de-sim claim, far record or direct-save hold: whoever holds it makes the Sim
        static bool LsHeld(SimDescription d)
        {
            ulong id = d.SimDescriptionId;
            return sDs.ContainsKey(id) || sFt4.Has(id) || sFt4Desc.ContainsKey(id) || sDvHold.Contains(d);
        }

        // end of DsBeforeSave: every Sim this save still has no body for (a cleared NPC is in neither list). Returns the household
        // names the save must be refused for, else null. canRefuse = a game save (EA ignores a travel, move or hold refusal)
        static string LsRecord(List<ulong> household, List<ulong> npc, Dictionary<ulong, SimDescription> desc, bool canRefuse)
        {
            sLsRefused = null;
            if (!ShortcutOn("lostsimkeep")) return null;
            List<ulong> ids = new List<ulong>(household), atRisk = new List<ulong>(household);
            foreach (ulong id in npc)
            {
                SimDescription d;
                if (!ids.Contains(id)) ids.Add(id);
                if (!atRisk.Contains(id) && (!desc.TryGetValue(id, out d) || DsPlayer(d))) atRisk.Add(id);   // unknown = household
            }
            // noted earlier and still without a body: this save's list is the only one that brings them back
            if (sLsNames.Count > 0)
                foreach (SimDescription d in new List<SimDescription>(Household.EverySimDescription()))
                    try
                    {
                        ulong id = d.SimDescriptionId;
                        if (!sLsNames.ContainsKey(id) || atRisk.Contains(id) || !DsPlayer(d) || DsHasSim(d) || (d.IsDead && !d.IsPlayableGhost)) continue;
                        Household h = d.Household;
                        if (!UdAway(d, h == null ? null : h.LotHome)) { atRisk.Add(id); desc[id] = d; }
                    }
                    catch (Exception e) { LsLog("lostsim: listed check threw " + e.GetType().Name); }
            if (ids.Count == 0 && atRisk.Count == 0) return null;
            bool ok = LsAsk("lostprobe " + PlayedSaveKey());
            foreach (ulong id in ids)
            {
                SimDescription d;
                sLsNames[id] = desc.TryGetValue(id, out d) ? DsName(d) : id.ToString();
                if (!LsAsk("lostadd " + id)) ok = false;
            }
            bool written = ok && CbLive();   // without the clouding native there is no save mark, so lostsave writes nothing
            LsLog("lostsim: noted " + ids.Count + " written=" + written);   // a queue requires it: no pass with an empty list
            if (!LostSimCore.Refuses(canRefuse, written, atRisk.Count)) { LsTell(ok); return null; }
            List<string> names = new List<string>();
            foreach (ulong id in atRisk) { SimDescription d; names.Add(desc.TryGetValue(id, out d) ? DsName(d) : id.ToString()); }
            sLsRefused = string.Join(", ", names.ToArray());
            LsLog("lostsim: save refused, list not writable, household at risk " + atRisk.Count);
            return sLsRefused;
        }

        // DsBeforeSave threw: a travel save is written all the same, so every claim still without a Sim is noted
        static void LsRecordThrown()
        {
            Dictionary<ulong, SimDescription> desc = new Dictionary<ulong, SimDescription>(sFt4Desc);
            foreach (KeyValuePair<ulong, DsRec> e in sDs) desc[e.Key] = e.Value.D;
            LsRecord(LostSimCore.Bodiless(desc.Keys, delegate (ulong id) { return DsHasSim(desc[id]); }), new List<ulong>(), desc, false);   // a game save is refused anyway
        }

        // SaveGameHook, after a write that worked (never a travel save: the list stays in memory)
        static void LsWrite()
        {
            if (ShortcutOn("lostsimkeep")) LsTell(LsAsk("lostsave " + PlayedSaveKey()));
        }

        static void LsTell(bool noted)
        {
            string text = LostSimCore.Notice(LsNames(), noted, CbLive());
            if (text != null) SgNotice(text);
        }
    }
}

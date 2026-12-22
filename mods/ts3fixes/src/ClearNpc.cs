using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Roles;
using Sims3.Gameplay.Socializing;
using Sims3.SimIFace;
using CN = Ts3Fixes.ClearNpcCore;

namespace Ts3Fixes
{
    // Rodney 2026-12-22, kClearLostNpc (default off): the game side of ClearNpcCore. The first save refused for an unreadable NPC also
    // copies the old save. The clear on the next save is NOT built: until then that save is refused as without this switch.
    public static partial class Fixes
    {
        static readonly CN sCn = new CN();
        static int sCnAttempt;    // saves that came through the game-save hook
        static string sCnName;    // the name this save is written under, null = unreadable
        static bool sCnCopy;      // the last DsBeforeSave refused, and the old save may be copied

        static bool CnOn() { return ShortcutOn("clearnpc"); }

        // from SaveGameHook, before the barrier. A save that comes in while another one runs must not change that one's name
        static void CnSave(LoadSaveFileInfo info)
        {
            if (!CnOn() || SbBusy()) return;
            sCnAttempt++;
            try { sCnName = info.ID; } catch (Exception) { sCnName = null; }
        }

        // as EA's LiveModeState.SaveFileNameExists
        static bool CnExists(string name)
        {
            foreach (string f in new WorldFileSearch(1u))
            {
                string s = f.ToLower();
                if (s.EndsWith(".sims3")) s = s.Substring(0, s.Length - 6);
                if (s == name.ToLower()) return true;
            }
            return false;
        }

        // household, selected and unknown scope. DsScope alone answers "NPC" with no active household, PlayerDescRead does not
        static int CnScope(SimDescription d)
        {
            Sim sel = PlumbBob.SelectedActor;
            return DsScope(d) || PlayerDescRead(d) || (sel != null && sel.SimDescription == d) ? CN.kPlayer : CN.kNpc;
        }

        // null = EA's kill can run to its end for this NPC. A throw is a refusal too (ClearNpcCore.Blocked)
        static string CnBlock(SimDescription d)
        {
            if (d.CreatedSim != null) return "has a body";
            if (!d.IsValidDescription) return "not valid";
            Household h = d.Household;
            if (h == null) return "no household";
            if (d.IsDead || d.IsGhost || Urnstone.FindGhostsGrave(d) != null) return "dead already";
            if (d.IsPregnant) return "pregnant";
            if (d.AssignedRole is Bouncer || d.AssignedRole is Pianist || d.AssignedRole is KissingBoothAttendant) return "role";
            if (d.Occupation is Medical && !ShortcutOn("medalarmnull")) return "medical job";
            if (d.Genealogy == null || d.SkillManager == null || d.TraitManager == null || d.CareerManager == null) return "part missing";
            Relationship.GetRelationships(d);   // read only: must not throw
            if (h.LotHome == null && d.TeenOrAbove)
            {   // EA would dispose the children and pets that stay behind
                bool other = false, older = false;
                foreach (SimDescription m in h.AllSimDescriptions) if (m != d) { other = true; older |= m.TeenOrAbove; }
                if (other && !older) return "last teen or older of a homeless household";
            }
            return null;
        }

        // once per DsBeforeSave of a player's own save. hh = the household pass also lost a Sim. True = copy the old save
        static bool CnPlan(bool hh, List<ulong> lost, Dictionary<ulong, int> why, Dictionary<ulong, SimDescription> desc)
        {
            sCn.Note(sCnAttempt, lost);
            if (!hh && lost.Count == 0) return false;
            string name = sCnName;
            bool sure = false;
            try { sure = !string.IsNullOrEmpty(name) && sCn.Sure(name, CnExists(name)); }
            catch (Exception x) { ShortcutLog("clearnpc: save list threw " + x.GetType().Name); }
            List<string> blocked = new List<string>();
            if (hh) blocked.Add("household");
            foreach (ulong id in lost)
            {
                int w; if (!why.TryGetValue(id, out w)) w = CN.kScopeUnreadable;
                blocked.Add(sCn.Blocked(id, w, delegate(ulong i) { return CnScope(desc[i]); }, delegate(ulong i) { return CnBlock(desc[i]); }));
            }
            int plan = sCn.Plan(true, true, sure ? name : null, blocked);
            string l = "clearnpc: " + (plan == CN.kCopy ? "copy" : plan == CN.kClear ? "clear due (not built, refused)" : "refuse") + " lost=" + lost.Count + " sure=" + (sure ? 1 : 0)
                + " blocked=" + string.Join(",", blocked.ConvertAll(delegate(string b) { return b ?? "no"; }).ToArray());
            ShortcutLog(l); DiagLine(l);
            return plan == CN.kCopy;
        }

        // the write step of a refused save: the old save is copied, nothing is written
        static uint CnCopy(SaveBarrierCore.Write ea)
        {
            bool done;
            uint r = sCn.CopyRun(sCnName, CloudedIc.Carry, delegate { return ea(); }, out done);
            string l = "clearnpc: copy " + (done ? "ok" : "FAILED") + " r=" + r + (r == 0 ? " (the game WROTE the save without the Sim)" : "");
            ShortcutLog(l); DiagLine(l);
            return r;
        }
    }
}

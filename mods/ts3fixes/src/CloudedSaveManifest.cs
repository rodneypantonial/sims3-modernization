using System;
using System.Collections.Generic;
using Sims3.Gameplay.Core;

// The list of a save's clouded lots (native's born manifest) and the save itself belong together: native writes the list before EA's
// write. A player's save goes through all the same (rule 12-27): the write is tried again once; then a full copy of the old save is
// made and the save written without the list; no copy: the old save is left alone and the game goes to a new name (SaveHook). Only
// without a SaveHook is it refused. A trip cannot be stopped: native tries the list twice, then it is written and the player warned.
// The next save writes the list again (nothing here is kept). Gap: a load of a save written without it takes an earlier list, so lots
// clouded since then come up empty without a word, and a later save prunes their pages. docs/handoff/lot-repair-followup3-1228-c.md.
// node tools/harness/gate-check.ts --run-mutants mods/ts3fixes/src/CloudedSaveManifest.cs --check "node tools/selftest/saveguard/run.ts"
// mutant: ["the refusal is never armed", "try { armed = CloudedIc.Carry(15, strict ? 1u : 0u, 0); }", "try { }"]
// mutant: ["a trip is armed to be refused", "bool strict = !travel && ", "bool strict = "]
// mutant: ["not tried again", "if (strict && res == -1) res = SgManifestTry(true, ea, out w);", ""]
// mutant: ["written without a copy", "if (c == 1 || c == 2 || kind == CloudedSaveGuardCore.kMove)", "if (true)"]
// mutant: ["a failed copy refuses a town move", " || kind == CloudedSaveGuardCore.kMove)", ")"]
// mutant: ["the old save is not kept", "SaveRun.Cur.sSgKeepOld = true;", ""]
// mutant: ["the travel hold arms it", "kind == CloudedSaveGuardCore.kHold || !CbLive()", "!CbLive()"]
// mutant: ["not live, armed all the same", "kind == CloudedSaveGuardCore.kHold || !CbLive()", "kind == CloudedSaveGuardCore.kHold"]
// mutant: ["an older native's answer is used", "if (armed == 1) try", "try"]
// mutant: ["a good write does not clear it", "else if (w == 0) sSgManifest = 0;", ""]
// mutant: ["told twice", "sSgManifest = 0;   // told", "// told"]
namespace Ts3Fixes
{
    static class CloudedSaveManifestCore
    {
        public const string kRefused = "Your game was not saved, because the list of clouded lots could not be written and no copy of your earlier save could be made. Your earlier save is untouched. Free some disk space and save again.";
        // res: -1 refused, -2 written without the list or its owed mark, -3 the same after a full copy
        public static string Notice(int res, string lots)
        {
            if (res == -1) return kRefused;
            if (res != -2 && res != -3) return null;
            return "Your game was saved, but the list of clouded lots could not be written. These lots may come up empty when this save is loaded: " + lots + ". "
                + (res == -3 ? "A full copy of your earlier save was made first. " : "") + "Free some disk space and save again before you quit.";
        }
    }

    public static partial class Fixes
    {
        // after the open: the lots whose page the loaded list did not name (native clouded-stale.inl)
        static void SgStaleTell()
        {
            List<ulong> back = new List<ulong>(), kept = new List<ulong>(), older = new List<ulong>();
            bool twice = false;   // native has no duplicate filter here
            foreach (Lot lot in LotManager.AllLots)
            {
                if (lot == null) continue;
                int r = CloudedIc.Carry(30, Lo(lot.LotId), Hi(lot.LotId));
                if (r == 1) back.Add(lot.LotId); else if (r == 2) kept.Add(lot.LotId); else if (r == 3 || r == 4) { older.Add(lot.LotId); twice |= r == 4; }
            }
            if (back.Count > 0) SgNotice("The list of clouded lots was older than this save. These lots were restored from their saved pages: " + SgLotNames(back) + ".");
            if (older.Count > 0) SgNotice("These clouded lots were restored from an older saved page, because the newest one is damaged. Changes made on them after that page are missing: " + SgLotNames(older) + "." + (twice ? CloudedSaveGuardCore.kRepairTwice : ""));
            if (kept.Count > 0) SgNotice("These clouded lots may be missing contents in this save. Their saved pages were kept: " + SgLotNames(kept) + ".");
        }

        static int sSgManifest { get { return SaveRun.Cur.sSgManifest; } set { SaveRun.Cur.sSgManifest = value; } }   // Notice's res for this save

        // One of the save's writes. Only notes the answer: a failed save may be written again at once (SbRunRedo), SgManifestTell speaks at the end.
        // Inside SgKeepWrite: a second try here does not use up its lot lists.
        static uint SgManifestWrite(bool travel, string kind, SgWriteFn ea)
        {
            if (kind == CloudedSaveGuardCore.kHold || !CbLive()) return ea();   // the hold writes nothing
            // armed = native writes nothing without the list. Not for a trip, a new name or a target EA deleted: nothing older to protect
            bool strict = !travel && !CloudedSaveGuardCore.TargetGone && !SaveRun.Cur.sSgNewName;
            uint w;
            int res = SgManifestTry(strict, ea, out w), said = -2;
            if (strict && res == -1) res = SgManifestTry(true, ea, out w);   // a lock is often short
            if (strict && res == -1)
            {
                int c = -1;
                try { if (sSgName.Length > 0 && CloudedIc.KeepFrom(sSgName + ".sims3") == 1) c = CloudedIc.Carry(19, 0, 0); } catch (Exception x) { SgThrew(0, "lot list copy", x); }
                // a town move cannot take a new name and a refused one loses the town: written whatever the copy
                if (c == 1 || c == 2 || kind == CloudedSaveGuardCore.kMove)
                {
                    if (c == 1) said = -3;
                    res = SgManifestTry(false, ea, out w);
                }
                else
                {
                    SaveRun.Cur.sSgKeepOld = true;   // SaveHook writes under a new name, and says so
                    sSgManifest = CloudedSaveGuardCore.Separate ? 0 : -1;
                    SgManifestLog(kind, travel, "no copy, the old file stays", w);
                    return w;
                }
            }
            if (res == -1 || res == -2)
            {
                sSgManifest = res == -1 ? -1 : said;
                SgManifestLog(kind, travel, res == -1 ? "nothing written" : said == -3 ? "full copy, then written without it" : "written without it", w);
            }
            else if (w == 0) sSgManifest = 0;   // a later write went well
            return w;
        }

        static int SgManifestTry(bool strict, SgWriteFn ea, out uint w)
        {
            int armed = -1, res = 0;
            try { armed = CloudedIc.Carry(15, strict ? 1u : 0u, 0); } catch (Exception x) { SgThrew(0, "lot list arm", x); }   // also clears an older save's answer
            w = ea();
            if (armed == 1) try { res = CloudedIc.Carry(16, 0, 0); } catch (Exception x) { SgThrew(0, "lot list result", x); }
            return res;
        }

        static void SgManifestLog(string kind, bool travel, string what, uint w)
        {
            string l = "save-guard: the list of clouded lots could not be written kind=" + kind + (travel ? " travel" : "") + ": " + what + " write=" + w;
            ShortcutLog(l); DiagLine(l);
        }

        // the end of the whole save: one notice, whatever the number of writes
        static void SgManifestTell()
        {
            int res = sSgManifest;
            sSgManifest = 0;   // told
            if (res == 0 || CbListSaveFailed(res)) return;
            string lots = "";
            if (res != -1)
                try
                {
                    List<ulong> ids = new List<ulong>();
                    for (int i = 0; i < CloudedIc.Count(); i++) ids.Add(CloudedIc.Id(i));
                    lots = SgLotNames(ids);
                }
                catch (Exception x) { SgThrew(0, "lot list names", x); }
            SgNotice(CloudedSaveManifestCore.Notice(res, lots));
        }
    }
}

using System;

// The list of a save's clouded lots (native's born manifest) and the save itself belong together: native writes the list before EA's
// write. If that fails, a normal save is refused (the old file stays) and the player is told; a trip or a town move, which EA cannot
// stop, is written and the player is warned. docs/handoff/fold-manifest-1222.md item 1.
// node tools/harness/gate-check.ts --run-mutants mods/ts3fixes/src/CloudedSaveManifest.cs --check "node tools/selftest/saveguard/run.ts"
// mutant: ["the refusal is never armed", "try { armed = CloudedIc.Carry(15, strict ? 1u : 0u, 0); }", "try { }"]
// mutant: ["a trip is refused too", "strict ? 1u : 0u", "1u"]
// mutant: ["a normal save is not refused", "strict ? 1u : 0u", "0u"]
// mutant: ["the travel hold arms it", "kind == CloudedSaveGuardCore.kHold || !CbLive()", "!CbLive()"]
// mutant: ["not live, armed all the same", "kind == CloudedSaveGuardCore.kHold || !CbLive()", "kind == CloudedSaveGuardCore.kHold"]
// mutant: ["an older native's answer is used", "if (armed == 1) try", "try"]
// mutant: ["the second write's success is not seen", "else if (w == 0) sSgManifest = 0;", ""]
// mutant: ["a second write that never ran hides the refusal", "else if (w == 0) sSgManifest = 0;", "else sSgManifest = 0;"]
// mutant: ["told twice", "sSgManifest = 0;   // told", "// told"]
namespace Ts3Fixes
{
    static class CloudedSaveManifestCore
    {
        public const string kRefused = "Your game was not saved, because a file that has to be saved with it could not be written. Your last save is untouched. Free some disk space and save again.";
        public const string kWarned = "Your game was saved, but a file that belongs to it could not be written, and some lots may not load correctly from this save. Free some disk space and save again before you quit.";
        public static string Notice(int res) { return res == -1 ? kRefused : res == -2 ? kWarned : null; }
    }

    public static partial class Fixes
    {
        static int sSgManifest { get { return SaveRun.Cur.sSgManifest; } set { SaveRun.Cur.sSgManifest = value; } }   // native's last bad answer in this save: -1 refused, -2 written without the list

        // One of the save's writes. Only notes the answer: a failed save may be written again at once (SbRunRedo), SgManifestTell speaks at the end.
        static uint SgManifestWrite(bool travel, string kind, SgWriteFn ea)
        {
            if (kind == CloudedSaveGuardCore.kHold || !CbLive()) return ea();   // the hold writes nothing
            int armed = -1, res = 0;
            bool strict = !CloudedSaveGuardCore.Written(travel, kind);
            try { armed = CloudedIc.Carry(15, strict ? 1u : 0u, 0); } catch (Exception x) { SgThrew(0, "lot list arm", x); }   // also clears an older save's answer
            uint w = ea();
            if (armed == 1) try { res = CloudedIc.Carry(16, 0, 0); } catch (Exception x) { SgThrew(0, "lot list result", x); }
            if (res == -1 || res == -2)
            {
                sSgManifest = res;
                string l = "save-guard: the list of clouded lots could not be written kind=" + kind + (travel ? " travel" : "") + (res == -1 ? ": save refused, the old file stays" : ": save written without it") + " write=" + w;
                ShortcutLog(l); DiagLine(l);
            }
            else if (w == 0) sSgManifest = 0;   // the second write went well
            return w;
        }

        // the end of the whole save: one notice, whatever the number of writes
        static void SgManifestTell()
        {
            string text = CloudedSaveManifestCore.Notice(sSgManifest);
            sSgManifest = 0;   // told
            if (text != null) SgNotice(text);
        }
    }
}

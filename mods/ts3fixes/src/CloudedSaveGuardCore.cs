using System;
using System.Collections.Generic;
using System.Globalization;

// node tools/harness/gate-check.ts --run-mutants mods/ts3fixes/src/CloudedSaveGuardCore.cs --check "node tools/selftest/saveguard/run.ts"
// mutant: ["carried lot counts as out", "return !carried && (", "return ("]
// mutant: ["deferred lot is not out", "(deferred || (rowFlags", "((rowFlags"]
// mutant: ["paged lot is not out", "(rowFlags & CloudedCore.kFlagPaged) != 0 || complete", "complete"]
// mutant: ["born row is not out in complete mode", " != 0 || complete)", " != 0)"]
// mutant: ["equal count is lower", "live < want; }", "live <= want; }"]
// mutant: ["nothing to compare with is lower", "return want > 0 && live", "return live"]
// mutant: ["an object on the live lot is lost", "now.ContainsKey(id) || valid(id)", "valid(id)"]
// mutant: ["an object alive elsewhere is lost", "now.ContainsKey(id) || valid(id)", "now.ContainsKey(id)"]
// mutant: ["a replaced object is lost", "if (made.TryGetValue(cls, out m) && m > 0) { made[cls] = m - 1; continue; }", ""]
// mutant: ["one new object replaces many", "made[cls] = m - 1; ", ""]
// mutant: ["another class replaces", "{ return line.Substring(17); }", "{ return \"\"; }"]
// mutant: ["an old object of the class replaces", " && !src.ContainsKey(id))", ")"]
// mutant: ["what EA removed is lost", "foreach (ulong g in gone) now[g] = true;", ""]
// mutant: ["effect line counts", "line.Substring(0, 16), Num", "line.Substring(2, 14), Num"]
// mutant: ["what left later is lost", "lost.FindAll(before.Contains)", "lost"]
// mutant: ["travel is refused", "isShort && !travel && !exempt", "isShort && !exempt"]
// mutant: ["household or unknown scope is refused", "isShort && !travel && !exempt", "isShort && !travel"]
// mutant: ["short lot is written", "return isShort && !travel", "return false && !travel"]
// mutant: ["never refused", "(always || !asked)", "always"]
// mutant: ["the setting refuses no more than once", "(always || !asked)", "!asked"]
// mutant: ["refused at every save", "(always || !asked)", "true"]
namespace Ts3Fixes
{
    // docs/handoff/save-empty-lot-1212.md: no lot is written while only our page (or the world file / the old save) holds its content.
    // Pure rules, no game types. A line is RecloudCore.CensusLine: "ID16:class".
    public static class CloudedSaveGuardCore
    {
        // a row of the clouded set whose content would not be in the save; carried = carry-save writes the content itself.
        // complete = kCloudedSaveComplete: plain born rows count too (off: they stay rows of the world file by that mode's design)
        public static bool Out(bool carried, bool deferred, int rowFlags, bool complete)
        {
            return !carried && (deferred || (rowFlags & CloudedCore.kFlagPaged) != 0 || complete);
        }

        // fewer live objects than the page holds (live < 0 = unreadable, counts as fewer); want <= 0 = nothing to compare with
        public static bool Lower(int live, long want) { return want > 0 && live < want; }

        // an effect line ("FX...") has no id: the effect is remade under a new one at every page-in
        public static bool Id(string line, out ulong id)
        {
            id = 0;
            return line.Length > 16 && ulong.TryParse(line.Substring(0, 16), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id);
        }

        static string Class(string line) { return line.Substring(17); }

        // The source lines whose object is lost: not in the lot's vector, alive nowhere else, and not replaced. One object of the same class
        // under an id the source does not know replaces one lost object. gone = ids EA itself removed (tree merge, station reassembly).
        public static List<string> Lost(List<string> source, List<ulong> live, List<string> liveLines, List<ulong> gone, Predicate<ulong> valid)
        {
            Dictionary<ulong, bool> src = new Dictionary<ulong, bool>(), now = new Dictionary<ulong, bool>();
            Dictionary<string, int> made = new Dictionary<string, int>();
            List<string> lost = new List<string>();
            ulong id; int m;
            foreach (string s in source) if (Id(s, out id)) src[id] = true;
            foreach (string s in liveLines)
                if (Id(s, out id) && !src.ContainsKey(id)) { string c = Class(s); made.TryGetValue(c, out m); made[c] = m + 1; }
            foreach (ulong v in live) now[v] = true;
            foreach (ulong g in gone) now[g] = true;
            foreach (string s in source)
            {
                if (!Id(s, out id) || now.ContainsKey(id) || valid(id)) continue;
                string cls = Class(s);
                if (made.TryGetValue(cls, out m) && m > 0) { made[cls] = m - 1; continue; }
                lost.Add(s);
            }
            return lost;
        }

        // a later look at a lot found short: only what was lost then can still be lost; what left the lot since never refuses
        public static List<string> StillLost(List<string> lost, List<string> before) { return before == null ? lost : lost.FindAll(before.Contains); }

        // a household or unknown-scope lot (the player may edit it) and a travel save (EA ignores the result) only log.
        // asked = an earlier save was refused for this lot: written now, unless always (kCloudedSaveRefuseShort).
        // A lot that is still out is refused either way (CloudedCore.SaveRefuse).
        public static bool Refuses(bool isShort, bool travel, bool exempt, bool asked, bool always) { return isShort && !travel && !exempt && (always || !asked); }
    }
}

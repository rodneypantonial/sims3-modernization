using System;
using System.Collections.Generic;
using System.Globalization;

// node tools/harness/gate-check.ts --run-mutants mods/ts3fixes/src/CloudedSaveGuardCore.cs --check "node tools/selftest/saveguard/run.ts"
// mutant: ["no scripts: a travel hold waits for them", "(kind == kGame || Quiet(kind)); }", "(kind != kMove); }"]
// mutant: ["no scripts: asked again at every save", "return !ignored && !asked && (kind == kGame", "return !ignored && (kind == kGame"]
// mutant: ["no scripts: a background save writes before the question", "(kind == kGame || Quiet(kind)); }", "kind == kGame; }"]
// mutant: ["no scripts: a travel save is refused", "return !ignored && !asked && (kind == kGame", "return !asked && (kind == kGame"]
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
// mutant: ["travel is refused", "isShort && !travel && (", "isShort && ("]
// mutant: ["household or unknown scope is refused at every save", "always && !exempt)", "always)"]
// mutant: ["household or unknown scope is never refused (review F6)", "(!asked || always && !exempt)", "!exempt && (!asked || always)"]
// mutant: ["short lot is written", "return isShort && !travel", "return false && !travel"]
// mutant: ["never refused", "(!asked || always && !exempt)", "always && !exempt"]
// mutant: ["the setting refuses no more than once", "(!asked || always && !exempt)", "!asked"]
// mutant: ["town move looks like a normal save", "if (f.EndsWith(\".MovingWorldUtil.SaveGameForWorldMove\")) return kMove;", ""]
// mutant: ["modal and Passport saves are the player's", "if (f.EndsWith(\".SaveWhenModalExits\")) return kForced;", ""]
// mutant: ["the soak test's saves are the player's", "if (f.Contains(\".AutoSave.\")) return kBackground;", ""]
// mutant: ["town move is refused", "return travel || kind == kMove;", "return travel;"]
// mutant: ["a background save is never refused", "return travel || kind == kMove;", "return travel || kind != kGame;"]
// mutant: ["I/O error is no partial load", "(rc == -20 || rc == -99 || rc == kRcShort)", "(rc == -99 || rc == kRcShort)"]
// mutant: ["fault is no partial load", "(rc == -20 || rc == -99 || rc == kRcShort)", "(rc == -20 || rc == kRcShort)"]
// mutant: ["empty lot is a partial load", "rc == kRcShort) && objects > 0", "rc == kRcShort)"]
// mutant: ["reason without the result", "(rc == 0 ? \"\" : \" rc=\" + rc)", "\"\""]
// mutant: ["deferred lot is said to have a page", "(deferred ? \", only the earlier save holds it\" : \"\")", "\"\""]
// mutant: ["dropped twin counts as lost", "&& Class(p) == Class(l)", "&& false"]
// mutant: ["nothing beside is ever lost", "&& Class(p) == Class(l)", ""]
// mutant: ["an object that was beside is doubled", "foreach (string s in beside) if (Id(s, out id)) old[id] = true;", ""]
// mutant: ["a replacement is doubled", "now.ContainsKey(id) ? m : m + 1", "m"]
// mutant: ["one lost object hides every double", "missing[Class(s)] = m - 1; else", "{ } else"]
// mutant: ["a new object of another class is doubled", "&& missing.TryGetValue(Class(s), out m))", "&& (missing.TryGetValue(Class(s), out m) || true))"]
// mutant: ["a throw after the load leaves the lot as loaded", "!judged && (rc == 0 || rc == -21) ? -99 : rc", "rc"]
// mutant: ["a throw at native's count-differs result stays loaded", "!judged && (rc == 0 || rc == -21)", "!judged && rc == 0"]
// mutant: ["a throw after the verdict takes a whole lot out", "!judged && (rc == 0", "(rc == 0"]
// mutant: ["a later short lot is refused again", "if (any) foreach (ulong id in ids)", "if (false) foreach (ulong id in ids)"]
// mutant: ["only the lot after the asked one is spared", "if (!asked.ContainsKey(id)) asked[id] = 0;", "if (!asked.ContainsKey(id) && id != ids[0]) asked[id] = 0;"]
// mutant: ["nothing asked yet marks all as asked", "bool any = false;", "bool any = true;"]
// mutant: ["refused at every save", "(!asked || always && !exempt)", "true"]
namespace Ts3Fixes
{
    // docs/handoff/save-empty-lot-1212.md: no lot is written while only our page (or the world file / the old save) holds its content.
    // Everything one running save or travel hold keeps over a yield. Saves can overlap (travel, town move, target gone) and resume in
    // any order: each makes its own object at its start and every yield of a save sits in using (SaveRun.Yield()), which makes it current
    // again. A new per-save value goes HERE, never in a static (savebarrier/run.ts checks).
    public sealed class SaveRun
    {
        public static SaveRun Cur = new SaveRun();
        public static int Saves;   // saves and holds numbered so far
        // The frame that yields may be a Sim's and get saved: it keeps a number, never the run (waitinglocals). Not found (a loaded
        // save) = nothing to hand back.
        static readonly Dictionary<int, SaveRun> sParked = new Dictionary<int, SaveRun>();
        static int sPark = System.Environment.TickCount;
        public struct Resume : IDisposable { public int Slot; public void Dispose() { SaveRun r; if (sParked.TryGetValue(Slot, out r)) { sParked.Remove(Slot); Cur = r; } } }
        public static Resume Yield() { Resume y; y.Slot = ++sPark; sParked[y.Slot] = Cur; return y; }
        // a travel hold judges the same file as whoever started it, and nothing else of it
        public SaveRun ForHold() { SaveRun r = new SaveRun(); r.sCnName = sCnName; r.sSgName = sSgName; r.TargetGone = TargetGone; return r; }
        // the hold run as current until disposed; the caller keeps a number only
        public static Resume Hold() { Resume y = Yield(); Cur = Cur.ForHold(); return y; }

        public string sCnName;
        public bool sCnCopy;
        public List<ulong> sCnLost = new List<ulong>();
        public bool sCnOver;
        public int sCnNamed;
        public bool sCnAsk;
        public bool sCnSureAsked;
        public bool sCnSure;
        public string sHhbNames = "";
        public bool sHhbCopy;
        public bool sHhbGame;
        public List<ulong> sRpWait = new List<ulong>();
        public string sRpNames = "";
        public bool sCnGo;
        public int sCnGoRes;
        public List<ulong> sCnWarn;
        public List<ulong> sCnLostNow;
        public Dictionary<ulong, string> sSbPagedIn = new Dictionary<ulong, string>();
        public int sSgT0;
        public Dictionary<ulong, List<string>> sSgSaved;
        public int sSgSave;
        public Dictionary<ulong, int> sSgRc = new Dictionary<ulong, int>();
        public Dictionary<ulong, List<string>> sSgBeside = new Dictionary<ulong, List<string>>();
        public bool sSgMove;
        public string sSgName = "";
        public int sSgManifest;
        public bool sCarryRedo;
        public string sLsRefused;   // LostSim.cs
        public List<ulong> sLsWarn;
        public bool sLsGo;
        public object sLsFault;   // a SaveCheckFault; object so this file compiles without LostSimCore.cs
        public bool sDsInSave, sDsShortBusy;   // PetStock.cs, DesimSave.cs
        public string sDsShortLeft = "";
        public readonly List<ulong> sDsShortRefused = new List<ulong>();
        public bool TargetGone, MoveCancels;
        // Town move saves only: true while refused or unfinished. MoveHook runs after SbRun has returned and EA's refusal dialog has let
        // other saves run, so it finds its own save by the task, never by Cur.
        public bool MoveCancel;
        static readonly Dictionary<ulong, SaveRun> sMoves = new Dictionary<ulong, SaveRun>();
        public void MoveBegin(ulong task) { MoveCancel = true; sMoves[task] = this; }
        public static bool MoveTake(ulong task) { SaveRun r; if (!sMoves.TryGetValue(task, out r)) return false; sMoves.Remove(task); return r.MoveCancel; }
        // The separate save (docs/1061), found by its task like a town move: sSgSepNow = this write is it, sSgSepAsk = refused, a separate save is due,
        // sSgKeepOld = Save As over a save EA was kept from deleting (SaveExistsHook): this write is always refused
        public bool sSgSepNow, sSgSepAsk, sSgKeepOld;
        // copy-first (CloudedSeparateSave.cs): sSgCopyHeld = no further full copy for this write; sSgNewName = written under a new name, never refused for a lot
        public bool sSgCopyHeld, sSgNewName;
        // sSgWrite = the checks are judging a save's write: they refuse nothing, every damaged lot goes to SgKeepWrite's copy lists
        public bool sSgWrite;
        static readonly Dictionary<ulong, SaveRun> sSeps = new Dictionary<ulong, SaveRun>();
        public static void SepBegin(ulong task, bool now) { SaveRun r = new SaveRun(); r.sSgSepNow = now; sSeps[task] = r; }
        public void SepJoin(ulong task) { SaveRun r; if (sSeps.TryGetValue(task, out r)) { sSgSepNow = r.sSgSepNow; sSgKeepOld = r.sSgKeepOld; sSgCopyHeld = r.sSgCopyHeld; sSgNewName = r.sSgNewName; sSeps[task] = this; } }
        public static bool SepKeepOld(ulong task) { SaveRun r; return sSeps.TryGetValue(task, out r) && (r.sSgKeepOld = true); }
        public static void SepCopy(ulong task, bool held, bool newName) { SaveRun r; if (sSeps.TryGetValue(task, out r)) { r.sSgCopyHeld = held; r.sSgNewName = newName; } }
        public static SaveRun SepTake(ulong task) { SaveRun r; if (sSeps.TryGetValue(task, out r)) sSeps.Remove(task); return r; }
        public static void MoveReset() { sMoves.Clear(); sSeps.Clear(); sParked.Clear(); }   // world quit: a frame torn down without Dispose leaves nothing
    }

    // mutant: ["a kept name is matched as typed only", "return n.EndsWith(\".sims3\") ? n.Substring(0, n.Length - 6) : n;", "return n;"]
    // mutant: ["a kept name is written when its file is there", "if (there(name)) return true;", ""]
    // mutant: ["an unreadable name is written", "if (name.Length == 0) return true;", "if (name.Length == 0) return false;"]
    // mutant: ["a kept name blocks after the player agreed to replace it", "sNames.Remove(Key(name));\n            return false;", "return true;"]
    // mutant: ["the plain save goes on under a kept name", "return string.IsNullOrEmpty(old) || sNames.ContainsKey(Key(old)) ? \"\" : old;", "return saveName;"]
    // mutant: ["the earlier name is put back though it is the kept one", "string.IsNullOrEmpty(old) || sNames.ContainsKey(Key(old))", "string.IsNullOrEmpty(old)"]
    // Passport and the first save in a new town (docs/1061): EA was told that a save of this name is not there, so it neither asked nor
    // deleted. No write to the name while that file exists, until the player agrees to replace it (Agreed); a file that is gone has nothing to lose.
    public static class SepKept
    {
        static readonly Dictionary<string, string> sNames = new Dictionary<string, string>();   // name, SaveName before it
        static string Key(string n)   // as ClearNpc.CnExists compares
        {
            n = n.ToLower();
            if (n.IndexOf(':') >= 0) n = n.Substring(0, n.IndexOf(':'));
            return n.EndsWith(".sims3") ? n.Substring(0, n.Length - 6) : n;
        }
        public static void Keep(string name, string saveName) { sNames[Key(name)] = saveName; }
        public static void Agreed(string name) { if (name != null) sNames.Remove(Key(name)); }
        // name: null = a travel save, writes no named file; "" = unreadable, may be the kept one
        public static bool Refuses(string name, Predicate<string> there)
        {
            if (name == null || sNames.Count == 0) return false;
            if (name.Length == 0) return true;
            if (!sNames.ContainsKey(Key(name))) return false;
            if (there(name)) return true;
            sNames.Remove(Key(name));
            return false;
        }
        // the SaveName to go on with: never a kept name; "" = EA asks for one
        public static string Restore(string saveName)
        {
            string old;
            if (string.IsNullOrEmpty(saveName) || !sNames.TryGetValue(Key(saveName), out old)) return saveName;
            return string.IsNullOrEmpty(old) || sNames.ContainsKey(Key(old)) ? "" : old;
        }
        public static void Reset() { sNames.Clear(); }
    }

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

        // The kind of a normal save by its call stack ("Type.Method"). EA ignores the result of the town move and of the background saves.
        public const string kForced = "first save", kGame = "save", kMove = "move save", kBackground = "background save", kHold = "travel hold";
        public static string Kind(IEnumerable<string> frames)
        {
            foreach (string f in frames)
            {
                if (f.EndsWith(".MovingWorldUtil.SaveGameForWorldMove")) return kMove;
                if (f.EndsWith(".SaveWhenModalExits")) return kForced;
                if (f.Contains(".AutoSave.")) return kBackground;
            }
            return kGame;
        }

        // EA ignores the result of kForced too (Passport, first save in a new town), but the player started it and is told
        public static bool Told(string kind) { return kind == kGame || kind == kForced; }
        public static bool Quiet(string kind) { return kind == kBackground || kind == kForced; }   // never counts as asked

        // Saves that are written whatever is missing. The town move saves before GameStates knows the new town, so it looks like a normal
        // save; refused, EA goes on to the new town ("continue without saving") and everything since the last save is lost, not one lot.
        public static bool Ignored(bool travel, string kind) { return travel || kind == kMove; }
        // CloudedTravelHold.cs stops the move itself after a refusal: then its save is refused like any other
        public static bool MoveCancels { get { return SaveRun.Cur.MoveCancels; } set { SaveRun.Cur.MoveCancels = value; } }
        public static bool Written(bool travel, string kind) { return TargetGone && kind != kHold || Ignored(travel, kind) && (travel || !MoveCancels); }
        // EA deletes the target before save on Save As over a name, a first save over a name and the Passport: a name not listed at the
        // write has nothing left to protect, so no refusal (an unreadable list counts as listed); other saves are not touched
        public static bool TargetGone { get { return SaveRun.Cur.TargetGone; } set { SaveRun.Cur.TargetGone = value; } }
        public const string kBusyNotice = "Not saved: another save is still running. Your game and your last save are unchanged. Save again in a moment.";
        // mutant: ["a forced save says the last save is unchanged", "kind == kForced ? text.Replace(kUnchanged, kForcedText) : text", "text"]
        // EA has deleted a file the player agreed to replace before a forced save starts: that text may not say the last save is unchanged
        const string kUnchanged = "Your game and your last save are unchanged.", kForcedText = "Your game is unchanged but not saved yet. If you replaced a save, that file may already be deleted.";
        public static string ForKind(string kind, string text) { return kind == kForced ? text.Replace(kUnchanged, kForcedText) : text; }
        // docs/1061: set once the hook of the separate save is in (CloudedSeparateSave.cs)
        public static bool Separate;
        // true once the separate save can hold a lot's older copy or the shipped lot (docs/1061 sec. 5). Nothing sets it yet: until
        // then the third save is refused like the first two, never written with an empty lot
        public static bool SepFilled;
        public const int kSepRefusals = 2;
        // not HasTravelData: it is sTravelData != null, true all the time on a travel world (as CbSaveHook)
        public static bool WorldChange(bool travelling, string moving) { return travelling || moving != null; }
        // kGoneLots is true only for a write that goes ahead, and the separate save has its own message
        public static bool GoneTold(bool sepNow, bool ignored, bool refused) { return TargetGone && !sepNow && ignored && !refused; }
        // one ".sims3" off: EA adds it only when missing, so this is the name of the file a typed name is written to, also for a doubled one
        public static string Bare(string save) { return save != null && save.EndsWith(".sims3", StringComparison.OrdinalIgnoreCase) ? save.Substring(0, save.Length - 6) : save; }
        // what a separate name is built from: a long name is cut, so the earlier save is found by the same rule
        // mutant: ["a long name is not cut", "if (b.Length > 40) b = b.Substring(0, 40);", ""]
        public static string SepBase(string save)
        {
            string b = Bare(save) ?? "";
            if (b.Length > 40) b = b.Substring(0, 40);
            return b.Trim();
        }
        // the save a "<b> - separate" was split from. A sibling "<b> - separate 2" of a cut name has the same base: not it
        // mutant: ["a sibling counts as the earlier save", "&& !Bare(file).StartsWith(b + \" - separate\", StringComparison.OrdinalIgnoreCase)", ""]
        public static bool SepFrom(string file, string b)
        {
            return string.Equals(SepBase(file), b, StringComparison.OrdinalIgnoreCase) && !Bare(file).StartsWith(b + " - separate", StringComparison.OrdinalIgnoreCase);
        }
        // the first free name; null = none, then nothing is written
        public static string SepName(string save, Predicate<string> exists)
        {
            string b = SepBase(save);
            if (b.Length == 0) return null;
            for (int i = 1; i < 100; i++)
            {
                string n = b + " - separate" + (i == 1 ? "" : " " + i);
                if (!exists(n)) return n;
            }
            return null;
        }
        public static string CopyNotice(string lots) { return "These lots could not be loaded back completely: " + lots + ". A full copy of your save was made first."; }
        public static string CopyNewNameNotice(string lots, string name) { return (lots.Length == 0 ? "" : "These lots could not be loaded back completely: " + lots + ". ") + "Your earlier save could not be copied, so it was not changed. The game was saved as \"" + name + "\" and you are now playing that save."; }
        public static string SepOutNotice(string lots) { return "Not saved: these lots could not be loaded back: " + lots + ". Your game and your last save are unchanged. Save again to retry."; }
        public const string kSepQuestion = "Some lots still cannot be loaded back. The game can be saved as a separate save under a new name. Those lots are then older copies in it: their latest changes are missing. Your own save is not changed. Save separately?";
        public static string SepKeptNotice(string name, string lots) { return "The save \"" + name + "\" was not replaced: " + (lots == null ? "the lots could not be checked or another save is running" : "these lots could not be loaded back: " + lots) + ". It was not deleted."; }
        public static string SepDoneNotice(string name) { return "Saved as a separate save: \"" + name + "\". Lots that could not be loaded back are older copies in it, without their latest changes. Your earlier save was not changed. You are now playing the separate save."; }
        public const string kSepFailed = "The separate save could not be written. Your earlier save was not changed.";
        public const string kSepTrip = "Not saved: a separate save is not possible while the game changes worlds. Your earlier save was not changed.";
        public static string OutNotice(string lots) { return "Not saved: these lots could not be loaded back: " + lots + ". Your game and your last save are unchanged. Save again: if they still cannot load, the game is saved after a safety copy of your old save, and their content may be lost."; }
        public static string MoveNotice(string lots) { return "The trip or move is held: these lots could not be loaded back: " + lots + ". A trip home tries again by itself; otherwise try again to go anyway. A safety copy of your save is made first where possible, and their content may be lost."; }
        public const int kOutCopied = 0, kOutEarlier = 1, kOutNoOld = 2, kOutNone = 3, kOutCopiedLate = 4;   // what OutWritten says about the copy
        public static string OutWritten(string lots, int copy)
        {
            const string file = " (its name ends in .keep- and the time).";
            return "Saved with lots that could not be loaded back: " + lots + ". Their content may be lost in this save. " + (copy == kOutCopied ? "A safety copy of your old save was made first" + file : copy == kOutCopiedLate ? kCopiedLate : copy == kOutEarlier ? "Keep the safety copy made earlier" + file : copy == kOutNoOld ? "There was no old save of this name to copy." : "No safety copy could be made.");
        }
        public const string kEarlierNoCopy = "The last save of this name was written without a safety copy, so the file being copied may already miss content; keep any older copy.";
        public const string kCopiedLate = "A safety copy of the save file was made first. " + kEarlierNoCopy;
        // only for a copy that cannot be armed or would not run: disk space is kKeepRefused's case
        public const string kOutNoCopy = "Not saved: some lots could not be loaded back and no safety copy of your save can be made here (the copy step is not running). Your last save is untouched. Save As with a new name to keep your progress.";
        public const string kGoneLots = "Some lots could not be loaded and are saved empty. There was no old file of this save name to keep, so the save was written instead of refused. Your other saves are not changed.";
        public static string GoneSims(string names) { return "Saved without a Sim for " + names + ". There was no old file of this save name to keep, so the save was written instead of refused. Your other saves are not changed."; }

        // a load that failed half way (I/O error, fault) with objects on the lot: a second load would double them
        // shortcut: objects that were there before the load count too; compare with the count before it if such a lot is ever seen blocked
        public static bool Partial(int rc, int objects) { return (rc == -20 || rc == -99 || rc == kRcShort) && objects > 0; }

        // the result of a page-in that threw: one native had loaded is a partial load (as a native fault) unless SgLoaded had judged it
        public static int Thrown(int rc, bool judged) { return !judged && (rc == 0 || rc == -21) ? -99 : rc; }

        // a re-cloud page-in that brought less than its page holds. Native's ClRowEnds keeps the row for it (any rc but 0 / -21)
        public const int kRcShort = -23;
        public const int kRcUnbound = -24;   // native: the objects of a deferred lot are in, a saved script is not (row kept, never loaded again)
        public const int kShortLoads = 4;   // the first load and three retries; a save tries on its own (SgRetry)

        // The line no job may log (queue.ts NEVER_LOG), also when a retry repairs the lot. sinceUs = long.MaxValue: no drop end known
        public static string ShortLine(ulong id, int found, long stored, string lost, int rc, string before, long sinceUs, string why, bool sliced, int load)
        {
            return "recloud: FAIL page-in short lot=0x" + id.ToString("X16") + " found=" + found + " stored=" + stored + " " + lost + " rc=" + rc
                + " after=" + (sinceUs == long.MaxValue || before == null ? "nothing known" : before + " " + sinceUs / 1000 + " ms before") + " why=" + why + " path=" + (sliced ? "sliced" : "one-call") + " load=" + load;
        }
        public static string RepairedLine(ulong id, int found, long stored, int load)
        { return "recloud: short page-in repaired lot=0x" + id.ToString("X16") + " found=" + found + " stored=" + stored + " load=" + load; }
        public static string GaveUpLine(ulong id, int found, long stored, int loads)
        { return "recloud: ERROR short page-in not repaired lot=0x" + id.ToString("X16") + " found=" + found + " stored=" + stored + " loads=" + loads + ": its page is kept, the lot stays short until a save loads the rest"; }

        // why a lot is still out at the write; rc 0 = no page-in got as far as native in this save
        public static string Reason(bool lot, bool household, bool partial, bool deferred, int rc)
        {
            string r = !lot ? "no Lot object" : partial ? "partial load" : household ? "household lot" : rc == -7 ? "objects beside it"
                : rc == -4 || rc == -6 ? "source or page not readable" : rc == 0 ? "page-in not started" : "page-in failed";
            return r + (rc == 0 ? "" : " rc=" + rc) + (deferred ? ", only the earlier save holds it" : "");
        }

        // Objects that stood on the lot before its page loaded beside them and are gone now. page = the page's lines: a line of a class the
        // page has is a dropped twin or a placeholder the page brings itself.
        // shortcut: that also hides a real loss of the same class; native has to report the twins it dropped to tell them apart
        public static List<string> BesideLost(List<string> beside, List<string> page, List<ulong> live, Predicate<ulong> valid)
        {
            List<string> b = beside;
            if (page != null) b = beside.FindAll(l => { ulong id; return Id(l, out id) && !page.Exists(p => Id(p, out id) && Class(p) == Class(l)); });
            return Lost(b, live, new List<string>(), new List<ulong>(), valid);
        }

        // Live objects of the page's classes that neither the page nor the lot had and that replace nothing: doubled
        public static List<string> Doubled(List<string> page, List<string> beside, List<string> live)
        {
            Dictionary<ulong, bool> old = new Dictionary<ulong, bool>(), now = new Dictionary<ulong, bool>();
            Dictionary<string, int> missing = new Dictionary<string, int>();   // class of the page -> its objects that are not live
            List<string> r = new List<string>();
            ulong id; int m;
            foreach (string s in live) if (Id(s, out id)) now[id] = true;
            foreach (string s in beside) if (Id(s, out id)) old[id] = true;
            foreach (string s in page) if (Id(s, out id)) { old[id] = true; missing.TryGetValue(Class(s), out m); missing[Class(s)] = now.ContainsKey(id) ? m : m + 1; }
            foreach (string s in live)
                if (Id(s, out id) && !old.ContainsKey(id) && missing.TryGetValue(Class(s), out m)) { if (m > 0) missing[Class(s)] = m - 1; else r.Add(s); }
            return r;
        }

        // Review F1 (Rodney: warn, make a full copy of the save, then save). What the player reads, in plain words. lots = how many.
        static string Lots(int n) { return n == 1 ? "1 lot" : n + " lots"; }
        // the first refusal of a player's save for lots that would be written as they are
        public static string AskNotice(int shortLots, int noScriptLots, int urns = 0, int checks = 0)
        {
            return "Not saved yet: " + Damage(shortLots, noScriptLots, urns, checks) + " The game keeps your last save. Save again to save the town as it is now; a full copy of your save is made first.";
        }
        const string kCheckUnknown = "One of the mod's save checks failed, so it is not known whether this town saves completely.";
        public const string kCheckThrewAgain = "One of the mod's save checks failed again: this save was not checked. Keep the earlier copy of your save if one was made (its name ends in .keep- and the time).";
        public const string kTripCheckThrew = "The trip or move is held: one of the mod's save checks failed. A trip home goes on by itself; otherwise try again to go anyway. The save is copied first where possible, unless that was done before.";
        static string Damage(int shortLots, int noScriptLots, int urns, int checks)
        {
            string s = shortLots > 0 ? Lots(shortLots) + " in this town came back with objects missing or doubled." : "";
            if (noScriptLots > 0) s += (s.Length > 0 ? " " : "") + Lots(noScriptLots) + " in this town " + (noScriptLots == 1 ? "has" : "have") + " objects without their saved scripts.";
            if (urns > 0) s += (s.Length > 0 ? " " : "") + (urns == 1 ? "1 urn or grave" : urns + " urns or graves") + " could not be put into the save: a save made now loses " + (urns == 1 ? "it and its dead Sim." : "them and their dead Sims.");
            if (checks > 0) s += (s.Length > 0 ? " " : "") + kCheckUnknown;
            return s;
        }
        // the arm itself failed (save hooks off, carry throws): no copy can be made, so the save is refused once. Trips and town moves never.
        // A refusal changes no save data: no household exemption needed.
        public static bool UnarmedRefuses(bool strict, int armed, string kind, bool asked) { return strict && armed != 1 && kind != kMove && !asked; }
        public static string UnarmedNotice(int shortLots, int noScriptLots, int urns, int checks = 0)
        {
            return "Not saved yet: " + Damage(shortLots, noScriptLots, urns, checks) + " No safety copy of your save could be made, so nothing was written and the save you loaded is untouched. Save again to write it without a copy.";
        }
        // out, short and scriptless lots are never written without a copy: a new name is (nothing to copy, Written)
        public static string NoCopyNotice(bool outLots, int shortLots, int noScriptLots, int urns = 0, int checks = 0)
        {
            string d = Damage(shortLots, noScriptLots, urns, checks);
            if (d.Length == 0) return kOutNoCopy;
            return "Not saved: " + (outLots ? "some lots could not be loaded back. " : "") + d + " No safety copy of your save can be made here (the copy step is not running). Your last save is untouched. Save As with a new name to keep your progress.";
        }
        // right before a save that writes such lots: copy = native took the order to copy the old save first
        public static string KeepNotice(int shortLots, int noScriptLots, bool copy, int urns = 0, int checks = 0)
        {
            return "Saving the town as it is: " + Damage(shortLots, noScriptLots, urns, checks) + (copy
                ? " A full copy of your save is made first, next to it in the Saves folder (the copy's name ends in .keep- and the time); a save name that has no file yet has nothing to copy."
                : " No copy of your save could be made; the game's own .backup of your save holds the save before this one until you save again.");
        }
        public static string UrnGoneNotice(int urns) { return (urns == 1 ? "1 urn or grave that could not be saved was" : urns + " urns or graves that could not be saved were") + " removed from the town."; }
        public const string kKeepFailed = "The full copy of your save could not be made. Your save was written; the game's own .backup of your save holds the save before this one until you save again.";
        // on a trip only the working copy was written: the save file changes at the first save after the trip
        public const string kKeepFailedTrip = "The full copy of your save could not be made. The trip goes on and your save file is not changed yet, but your next save writes over it: copy your save folder yourself before you save again.";
        // the outbound trip hold: a parked urn or grave that does not go into a save
        public static string UrnTripNotice(int urns) { return "The trip is off: " + (urns == 1 ? "1 urn or grave" : urns + " urns or graves") + " could not be put into the save, so travelling now could lose " + (urns == 1 ? "it and its dead Sim." : "them and their dead Sims."); }
        public static string UrnHomeNotice(int urns) { return "The trip home waits: " + (urns == 1 ? "1 urn or grave" : urns + " urns or graves") + " could not be put into the save. It is tried again for a few minutes; if that fails, you travel home and the old save is kept as a full copy."; }
        // A save that needs the full copy is refused when the copy fails (Rodney 2026-12-20 for RecordSkip, docs/370 sec. 57.10; every save since
        // 2026-12-22). strict = native was told to fail the info step itself after a failed copy (res -1). Not a save EA cannot refuse (Written),
        // and not an unarmed copy (the old save may be deleted already: Save As over a name, Passport): those are written and warned (KeepWarned).
        // write 0 = the game did write: an older native ignores strict, or (result 0) another mod displaced our save hook. Never told as refused.
        // A refusal changes no save data: no household exemption needed.
        public static bool KeepRefused(bool strict, int armed, int res, uint write) { return strict && armed == 1 && res == -1 && write != 0; }
        public static bool KeepWarned(int armed, int res, uint write) { return write == 0 && (armed != 1 || res == -1 || res == 0); }
        public const string kKeepRefused = "The full copy of your save could not be made, so the save was not written. Your last save is untouched. Free some disk space and save again, or use Save As with a new name.";
        // EA's name of a save is "<name>.sims3", or "<name>.sims3:<world>" for a world inside it (GameStates.SetLoadFileName).
        // Native checks the name again before it builds a path from it.
        public static string TripSave(string loaded, string travelData)
        {
            foreach (string s in new string[] { loaded, travelData })
            {
                if (s == null) continue;
                int i = s.IndexOf(':');
                string n = i < 0 ? s : s.Substring(0, i);
                if (n.EndsWith(".sims3", StringComparison.OrdinalIgnoreCase)) return n;
            }
            return "";
        }

        // native's answer to a copy (ClIcCarry op 13): 1 copied, 2 no old save of that name (Save As), -1 failed, 0 not reached
        public static string KeepResult(int armed, int res)
        {
            return armed != 1 ? "no copy (save hooks or native not there, arm=" + armed + ")" : res == 1 ? "copied" : res == 2 ? "no old save of that name, the file loaded stays as it was" : res == -1 ? "copy failed" : "not reached";
        }

        // review F4: a lot without its saved scripts (nothing brings them back before the world loads again). Refused only by the player's
        // save that has not asked yet, and by a background save before that question (EA ignores its result); a trip, the travel hold and
        // the town move never wait for it. asked = an earlier player's save was refused for it.
        public static bool NoScriptRefuses(bool ignored, string kind, bool asked) { return !ignored && !asked && (kind == kGame || Quiet(kind)); }

        // record skip (docs/370): one refusal for all its short lots together. Once the player was asked for one of them, every other one found later counts as asked (0 = an earlier save).
        public static void AskedTogether(List<ulong> ids, Dictionary<ulong, int> asked)
        {
            bool any = false;
            foreach (ulong id in ids) if (asked.ContainsKey(id)) any = true;
            if (any) foreach (ulong id in ids) if (!asked.ContainsKey(id)) asked[id] = 0;
        }

        // a travel save (EA ignores the result) only logs. asked = an earlier save was refused for this lot: written now (after a notice and
        // a full copy, SgKeepWrite), unless always (kCloudedSaveRefuseShort). Review F6: a household or unknown-scope lot is checked the same
        // way (exempt means we do not cloud it, not that we do not check it): refused once, then written, also with the test setting, so
        // the household can always save.
        // A lot that is still out has its own rule, whatever the setting: refused once per lot, then copy and write (SgOutRefuse).
        public static bool Refuses(bool isShort, bool travel, bool exempt, bool asked, bool always) { return isShort && !travel && (!asked || always && !exempt); }
    }
}

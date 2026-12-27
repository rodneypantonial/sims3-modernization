// EA's save routes over an existing name (docs/1061) with the real hooks and the real head of SbRun (cut out by run.ts).
// Invariant: a file the hooks called "not there" is never written over.
using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.UI;
using Sims3.SimIFace;
using Ts3Fixes;

namespace Sims3.SimIFace { public class ResetException : Exception { } public struct ObjectGuid { public ulong Value; } public static class Simulator { public static ObjectGuid CurrentTask; } }
namespace Sims3.UI
{
    public static class TwoButtonDialog { public static bool Show(string a, string b, string c) { return false; } }
    public class Responder { public static Responder Instance = new Responder(); public OptionsModel OptionsModel = new OptionsModel(); }
}
namespace Sims3.Gameplay { public class LiveModeState { } public static class GameStates { public static bool IsTravelling; public static string MovingWorldName, LoadFileName; } }
namespace Sims3.Gameplay.UI { public class OptionsModel { public string SaveName = ""; } }
namespace Sims3.Gameplay.Passport { public class PassportWizardModel { } public class Passport { static object mUploadSim; public static void Set(object o) { mUploadSim = o; } } }

namespace Ts3Fixes
{
    static class Instantiator { public static bool kCloudedSeparateSave = true; }
    static class SaveGate { public static int Enter(int t) { return 1; } public static void Leave(int t) { } }
    static class SaveBarrierCore { public delegate bool Pass(); public static void Settle(Pass p, out bool settled) { p(); settled = true; } }

    public static class SepWorld
    {
        public static Dictionary<string, string> Files = new Dictionary<string, string>();
        public static string Typed, Forced;
        public static bool Upload, PreThrow, AnyWay;   // AnyWay: every later rule of SbRun would write
        public static Action AfterAsk;
        static string Bare(string n) { n = n.ToLower(); return n.EndsWith(".sims3") ? n.Substring(0, n.Length - 6) : n; }
        public static bool Exists(string n) { return Files.ContainsKey(Bare(n)); }
        // EA: exists, "replace?" (yes), DeleteSaveFile
        static void Ask(bool there) { if (there) Files.Remove(Bare(Typed)); if (AfterAsk != null) AfterAsk(); }
        public static bool Sync(bool force, bool saveAs)
        {
            OptionsModel m = Sims3.UI.Responder.Instance.OptionsModel;
            if (saveAs || m.SaveName == "") { Ask(Fixes.SaveExistsHook.ExistsHook(Typed)); m.SaveName = Typed + ".sims3"; }
            if (PreThrow) throw new InvalidOperationException();
            if (Fixes.Write(m.SaveName) != 0) return false;
            Files[Bare(m.SaveName)] = "new"; return true;
        }
        public static void Wizard() { Sims3.Gameplay.Passport.Passport.Set(null); Ask(Fixes.PassportExistsHook.ExistsHook(Typed)); Forced = Typed; if (Upload) Sims3.Gameplay.Passport.Passport.Set("sim"); }
        public static void Live() { Ask(new Fixes.LiveExistsHook().ExistsHook(Typed)); Forced = Typed; Later(); }
        public static bool Later() { Simulator.CurrentTask.Value++; Sims3.UI.Responder.Instance.OptionsModel.SaveName = Forced; return Save(false); }   // SaveWhenModalExits
        public static bool Save(bool saveAs) { return new Fixes.SeparateSaveHook().SaveHook(false, saveAs); }
    }

    public static partial class Fixes
    {
        static bool sCbSaveHooked = true, sSaveBarrier, sBusy, sThrow;
        static string sSbWhy, sNotice;
        static int sSbPassN, sScLots, sReclouded, sFails, sN;
        static List<ulong> sOut = new List<ulong>();
        static bool CbLive() { return true; }
        static bool SbBusy() { return sBusy; }
        static void SbWait(string k, int t) { }
        static void SaveFreeze(string w) { if (!sSaveBarrier) sSbWhy = w; sSaveBarrier = true; }
        static void SaveThaw() { sSaveBarrier = false; }
        static void SgBegin() { }
        static bool SbPass(bool t, List<ulong> paged) { if (sThrow) throw new InvalidOperationException(); if (sOut.Count == 0) paged.Add(5); return false; }
        static List<ulong> SgOutChecked() { return sOut; }
        static bool SgKeepsOld() { return sOut.Count > 0; }
        static string SgLotNames(List<ulong> l) { return "Lot" + l[0]; }
        static void SgNotice(string t) { sNotice = t; }
        static void ShortcutLog(string s) { }
        static void ScAfterSave(List<ulong> l, bool t, uint rc, int n) { sReclouded += l.Count; }
        static bool Patch(Type t, string n, Type[] a, Type h, string x, string y) { return true; }
        static bool CnThere(string n) { return SepWorld.Exists(n); }
        public static uint Write(string name)
        {
            uint r = SbHead(name);
            if (r != 0) return r;
            if (SepWorld.AnyWay) return 0;
            return sBusy || sOut.Count > 0 && CnThere(name) ? 11u : 0u;
        }
        static void Ok(bool ok, string n) { sN++; if (!ok) { sFails++; Console.WriteLine("FAIL sepsave: " + n); } }
        static OptionsModel M { get { return Sims3.UI.Responder.Instance.OptionsModel; } }
        static void New(string why)
        {
            SgSepReset(); SaveRun.MoveReset(); sOut.Clear(); sBusy = sThrow = sSaveBarrier = false; sReclouded = 0; sNotice = null; sSbWhy = null;
            SepWorld.Files.Clear(); SepWorld.Files["old"] = "old"; SepWorld.Files["mine"] = "old"; SepWorld.Typed = "Old"; SepWorld.Upload = true; SepWorld.PreThrow = false; SepWorld.AnyWay = true; M.SaveName = "";
            SepWorld.AfterAsk = delegate { sBusy = sThrow = false; sOut.Clear(); };   // the reason is gone at the write: the lot loads on retry
            if (why == "lot" || why == "lot stays") sOut.Add(9);
            if (why == "lot stays") { SepWorld.AfterAsk = null; SepWorld.AnyWay = false; }
            if (why == "busy") sBusy = true;
            if (why == "throw") sThrow = true;
        }
        static bool Kept { get { return SepWorld.Files.ContainsKey("old") && SepWorld.Files["old"] == "old"; } }

        static int Main()
        {
            sSgUpload = typeof(Sims3.Gameplay.Passport.Passport).GetField("mUploadSim", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (string why in new string[] { "lot", "lot stays", "busy", "throw" })
                foreach (string route in new string[] { "save as", "new town", "passport" })
                {
                    string n = route + ", " + why + ": ";
                    New(why); if (route == "save as") M.SaveName = "mine.sims3";
                    if (route == "save as") SepWorld.Save(true); else if (route == "new town") SepWorld.Live(); else { new PassportEndHook().EndHook(); Ok(Kept, n + "kept after the wizard"); SepWorld.Later(); }
                    Ok(Kept, n + "the existing file is not written over");
                    Ok(M.SaveName == (route == "save as" ? "mine.sims3" : ""), n + "the earlier name is back");
                    Ok(sNotice != null && sNotice.Contains("Lot9") == why.StartsWith("lot"), n + "the lot is named");
                    Ok(!sSaveBarrier && sSgPrePaged.Count == 0, n + "no freeze left");
                    // the next plain save: EA asks for a name when it has none
                    sOut.Clear(); sBusy = sThrow = false; SepWorld.AfterAsk = null; SepWorld.Typed = "Other";
                    Ok(SepWorld.Save(false) && Kept, n + "the next plain save leaves the file alone");
                    // asked again with every lot in, and the player agrees: EA's normal replace
                    SepWorld.Typed = "Old"; Ok(SepWorld.Save(true) && SepWorld.Files["old"] == "new" && SepWorld.Save(false), n + "an agreed replace works, and saves after it");
                }
            // the old town's name is still the save's name after "Continue without saving"
            New("lot"); M.SaveName = "OLD.sims3"; SepWorld.Live(); Ok(Kept && M.SaveName == "", "new town under the old town's name: kept, and the name is not put back");
            New("lot"); M.SaveName = "mine"; SepWorld.Live(); Ok(Kept && M.SaveName == "mine", "new town: another earlier name is put back");
            New("lot"); SepWorld.Live(); M.SaveName = "Old.sims3"; Ok(!SepWorld.Save(false) && Kept, "a kept name set again by anyone is refused, with its extension");
            New("lot"); SepWorld.Live(); Ok(SbHead("") == 11 && SbHead(null) == 0, "an unreadable name is refused, a travel save is not touched");
            New("lot"); M.SaveName = "mine.sims3"; SepWorld.PreThrow = true; try { SepWorld.Save(true); } catch (InvalidOperationException) { } Ok(Kept && M.SaveName == "mine.sims3", "a save that throws puts the name back");
            New("lot"); SepWorld.PreThrow = true; try { SepWorld.Live(); } catch (InvalidOperationException) { } Ok(Kept && M.SaveName == "", "a new-town save that throws puts the name back");
            foreach (string why in new string[] { "lot", "throw", "busy" }) { New(why); Ok(SgBeforeDelete("Old"), why + ": the file is kept"); sBusy = false; Ok(!sSaveBarrier, why + ": no freeze after a kept file"); }
            // SgBeforeDelete, all lots in: the freeze holds until the save, then the lots are clouded again
            New(""); Ok(!SgBeforeDelete("Old") && sSaveBarrier && sSgPrePaged.Count == 1 && sNotice == null, "all in: EA may delete, the freeze holds");
            SgPreEnd(true); Ok(!sSaveBarrier && sReclouded == 1, "all in: ended after the save");
            New(""); new PassportEndHook().EndHook(); Ok(sSaveBarrier && sReclouded == 0, "passport: the freeze holds while the upload runs");
            PassportErrorHook.ErrorHook(1); Ok(!sSaveBarrier && sReclouded == 1, "passport: a failed upload ends it");
            New(""); SepWorld.Upload = false; new PassportEndHook().EndHook(); Ok(!sSaveBarrier && sReclouded == 1, "passport: an upload that did not start ends it");
            New(""); SgBeforeDelete("Old"); PassportErrorHook.ErrorHook(1); Ok(sSaveBarrier, "passport: another route's freeze is not ended");
            New("lot"); SepWorld.Live(); sSgPrePaged.Add(5); SgSepReset(); Ok(sSgPrePaged.Count == 0 && SbHead("Old") == 0, "world quit clears the lots and the kept names");
            if (sFails == 0) Console.WriteLine("sepsave ok (" + sN + " checks)");
            return sFails;
        }
    }
}

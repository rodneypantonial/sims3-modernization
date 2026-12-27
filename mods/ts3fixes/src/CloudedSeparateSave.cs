using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.UI;
using Sims3.SimIFace;
using Sims3.UI;

namespace Ts3Fixes
{
    // docs/1061: a save with a lot that cannot be loaded back is refused. After two refusals the player may save under a new name, once that save can hold the lot's older copy (SepFilled).
    public static partial class Fixes
    {
        static MethodInfo sSgNameExists;   // OptionsModel.SaveFileNameExists(string): EA's own test before a Save As
        static void ApplySeparateSave()
        {
            if (!Instantiator.kCloudedSeparateSave) { ShortcutLog("separatesave: off (kCloudedSeparateSave)"); return; }
            sSgNameExists = typeof(OptionsModel).GetMethod("SaveFileNameExists", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[] { typeof(string) }, null);
            CloudedSaveGuardCore.Separate = sSgNameExists != null
                && Patch(typeof(OptionsModel), "SaveGameSynchronous", new Type[] { typeof(bool), typeof(bool) }, typeof(SeparateSaveHook), "SaveHook", "SaveOrig");
            if (CloudedSaveGuardCore.Separate && !Patch(typeof(OptionsModel), "SaveFileNameExists", new Type[] { typeof(string) }, typeof(SaveExistsHook), "ExistsHook", "ExistsOrig"))
                ShortcutLog("separatesave: ERROR Save As over an existing save is not guarded");
            if (CloudedSaveGuardCore.Separate && !Patch(typeof(LiveModeState), "SaveFileNameExists", new Type[] { typeof(string) }, typeof(LiveExistsHook), "ExistsHook", "ExistsOrig"))
                ShortcutLog("separatesave: ERROR the first save in a new town is not guarded over an existing save");
            if (CloudedSaveGuardCore.Separate && !Patch(typeof(Sims3.Gameplay.Passport.PassportWizardModel), "SaveFileNameExists", new Type[] { typeof(string) }, typeof(PassportExistsHook), "ExistsHook", "ExistsOrig"))
                ShortcutLog("separatesave: ERROR the Passport save is not guarded over an existing save");
            ShortcutLog("separatesave: " + (CloudedSaveGuardCore.Separate ? "on" : "ERROR not armed, the save guard keeps its old rule"));
        }

        static readonly List<ulong> sSgPrePaged = new List<ulong>();   // paged in before the delete: clouded again after the save
        static string sSgLiveKept;   // the name typed for the first save in a new town, whose old file was kept

        // EA is about to delete the save of this name: page every lot in now, as a save does. True = one is still out, keep the file.
        // The freeze stays on when all are in, so none goes out again before the write; SgPreEnd ends it.
        static bool SgBeforeDelete(string name)
        {
            if (!sCbSaveHooked || !CbLive()) return false;
            bool keep = true;   // a throw or a save still running keeps the file
            if (SbBusy()) SbWait("save as", System.Environment.TickCount);
            if (!SbBusy())
            {
                int token = SaveGate.Enter(System.Environment.TickCount);
                try
                {
                    using (SaveRun.Hold())
                    {
                        SaveFreeze("save as"); sSbPassN = 0; SgBegin();
                        bool settled;
                        SaveBarrierCore.Settle(delegate { return SbPass(false, sSgPrePaged); }, out settled);
                        keep = SgKeepsOld();
                    }
                }
                catch (ResetException) { throw; }
                catch (Exception x) { ShortcutLog("separatesave: ERROR page-in before the delete threw " + x.GetType().Name); }
                finally { SaveGate.Leave(token); if (keep) SgPreEnd(false); }
            }
            ShortcutLog("separatesave: before the delete of an existing save: " + (keep ? "a lot is still out, the file is kept" : "all lots in"));
            if (keep) SgNotice(CloudedSaveGuardCore.SepKeptNotice(name));
            return keep;
        }
        static void SgPreEnd(bool saved)
        {
            if (!SbBusy()) SaveThaw();
            if (sSgPrePaged.Count == 0) return;
            List<ulong> l = new List<ulong>(sSgPrePaged); sSgPrePaged.Clear();
            sScLots = l.Count;
            try { ScAfterSave(l, false, saved ? 0u : 1u, 0); } catch (Exception x) { ShortcutLog("separatesave: re-cloud after the save threw " + x.GetType().Name); }
        }

        public class SeparateSaveHook
        {
            public bool SaveHook(bool forceUseSaveName, bool forceSaveAs)
            {
                ulong task = Simulator.CurrentTask.Value;
                OptionsModel m = (OptionsModel)(object)this;
                string old = m.SaveName, name = null;
                SaveRun.SepBegin(task, false);
                bool saved = false, pre = true;
                try { saved = SaveOrig(forceUseSaveName, forceSaveAs); pre = false; }
                finally { if (pre) SaveRun.SepTake(task); if (pre || sSbWhy == "save as" || sSgPrePaged.Count > 0) SgPreEnd(saved); }
                SaveRun run = SaveRun.SepTake(task);
                if (!saved && (forceSaveAs || run != null && run.sSgKeepOld)) m.SaveName = old;   // EA has set the name of a save that was kept or not written
                if (!saved && sSgLiveKept != null) m.SaveName = "";   // the player never agreed to replace that file: EA asks for a name again
                sSgLiveKept = null;
                if (saved || run == null || !run.sSgSepAsk) return saved;
                if (CloudedSaveGuardCore.WorldChange(GameStates.IsTravelling, GameStates.MovingWorldName)) { SgNotice(CloudedSaveGuardCore.kSepTrip); return false; }
                using (SaveRun.Yield()) if (!TwoButtonDialog.Show(CloudedSaveGuardCore.kSepQuestion, "Save separately", "Cancel")) return false;
                // EA writes the loaded save's name unless told to use SaveName
                string from = forceUseSaveName || forceSaveAs || string.IsNullOrEmpty(GameStates.LoadFileName) ? old : GameStates.LoadFileName;
                try { name = CloudedSaveGuardCore.SepName(from, n => (bool)sSgNameExists.Invoke(null, new object[] { n })); }
                catch (Exception x) { ShortcutLog("separatesave: ERROR name test threw " + x.GetType().Name); }
                if (name == null) { SgNotice(CloudedSaveGuardCore.kSepFailed); return false; }
                try
                {
                    SaveRun.SepBegin(task, true);
                    m.SaveName = name + ".sims3";   // as EA's own Save As sets it
                    saved = SaveOrig(true, false);
                }
                finally { SaveRun.SepTake(task); if (!saved) m.SaveName = old; }
                ShortcutLog("separatesave: " + (saved ? "written" : "ERROR not written"));
                SgNotice(saved ? CloudedSaveGuardCore.SepDoneNotice(name) : CloudedSaveGuardCore.kSepFailed);
                return saved;
            }
            public bool SaveOrig(bool forceUseSaveName, bool forceSaveAs) { return false; } // OptionsModel.SaveGameSynchronous(bool, bool)
        }

        // EA asks this right before "replace?" and DeleteSaveFile. "Not there" skips both; the write itself is then refused (SbRun).
        public class SaveExistsHook
        {
            public static bool ExistsHook(string saveName)
            {
                bool there = ExistsOrig(saveName);
                if (!there || !SgBeforeDelete(saveName)) return there;
                SaveRun.SepKeepOld(Simulator.CurrentTask.Value);
                return false;
            }
            public static bool ExistsOrig(string saveName) { return false; } // OptionsModel.SaveFileNameExists(string)
        }

        // EA's two other "replace?" questions before a delete. The file is kept, so the write guard sees it and refuses the save itself.
        public class LiveExistsHook
        {
            public bool ExistsHook(string fileName)
            {
                if (!ExistsOrig(fileName)) return false;
                bool keep = SgBeforeDelete(fileName);
                if (keep) sSgLiveKept = fileName;
                return !keep;
            }
            public bool ExistsOrig(string fileName) { return false; } // LiveModeState.SaveFileNameExists(string)
        }
        public class PassportExistsHook
        {
            public static bool ExistsHook(string fileName) { return ExistsOrig(fileName) && !SgBeforeDelete(fileName); }
            public static bool ExistsOrig(string fileName) { return false; } // PassportWizardModel.SaveFileNameExists(string)
        }
    }
}

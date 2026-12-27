using System;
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
            ShortcutLog("separatesave: " + (CloudedSaveGuardCore.Separate ? "on" : "ERROR not armed, the save guard keeps its old rule"));
        }

        public class SeparateSaveHook
        {
            public bool SaveHook(bool forceUseSaveName, bool forceSaveAs)
            {
                ulong task = Simulator.CurrentTask.Value;
                OptionsModel m = (OptionsModel)(object)this;
                string old = m.SaveName, name = null;
                SaveRun.SepBegin(task, false);
                bool saved = SaveOrig(forceUseSaveName, forceSaveAs);
                SaveRun run = SaveRun.SepTake(task);
                if (!saved && run != null && run.sSgKeepOld) m.SaveName = old;   // EA has set the name of the save that was kept
                if (saved || run == null || !run.sSgSepAsk) return saved;
                // not HasTravelData: it is sTravelData != null, true all the time on a travel world (as CbSaveHook)
                if (GameStates.IsTravelling || GameStates.MovingWorldName != null) { SgNotice(CloudedSaveGuardCore.kSepTrip); return false; }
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
                if (!there || !sCbSaveHooked || !SgKeepsOld() || !SaveRun.SepKeepOld(Simulator.CurrentTask.Value)) return there;
                ShortcutLog("separatesave: Save As over an existing save refused before the delete");
                SgNotice(CloudedSaveGuardCore.SepKeptNotice(saveName));
                return false;
            }
            public static bool ExistsOrig(string saveName) { return false; } // OptionsModel.SaveFileNameExists(string)
        }
    }
}

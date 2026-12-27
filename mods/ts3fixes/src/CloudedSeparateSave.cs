using System;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.UI;

namespace Ts3Fixes
{
    // docs/1061: the save after two refused ones is written under a new name; the player's own save is never written with a lot empty.
    public static partial class Fixes
    {
        static MethodInfo sSgNameExists;   // OptionsModel.SaveFileNameExists(string): EA's own test before a Save As
        static void ApplySeparateSave()
        {
            if (!Instantiator.kCloudedSeparateSave) { ShortcutLog("separatesave: off (kCloudedSeparateSave)"); return; }
            sSgNameExists = typeof(OptionsModel).GetMethod("SaveFileNameExists", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[] { typeof(string) }, null);
            CloudedSaveGuardCore.Separate = sSgNameExists != null
                && Patch(typeof(OptionsModel), "SaveGameSynchronous", new Type[] { typeof(bool), typeof(bool) }, typeof(SeparateSaveHook), "SaveHook", "SaveOrig");
            ShortcutLog("separatesave: " + (CloudedSaveGuardCore.Separate ? "on" : "ERROR not armed, the save guard keeps its old rule"));
        }

        public class SeparateSaveHook
        {
            public bool SaveHook(bool forceUseSaveName, bool forceSaveAs)
            {
                sSgSepAsk = false;
                bool saved = SaveOrig(forceUseSaveName, forceSaveAs);
                if (saved || !sSgSepAsk) return saved;
                sSgSepAsk = false;
                if (GameStates.HasTravelData) { SgNotice(CloudedSaveGuardCore.kSepTrip); return false; }
                OptionsModel m = (OptionsModel)(object)this;
                string old = m.SaveName, name = null;
                // EA writes the loaded save's name unless told to use SaveName
                string from = forceUseSaveName || forceSaveAs || string.IsNullOrEmpty(GameStates.LoadFileName) ? old : GameStates.LoadFileName;
                try { name = CloudedSaveGuardCore.SepName(from, n => (bool)sSgNameExists.Invoke(null, new object[] { n })); }
                catch (Exception x) { ShortcutLog("separatesave: ERROR name test threw " + x.GetType().Name); }
                if (name == null) { SgNotice(CloudedSaveGuardCore.kSepFailed); return false; }
                try
                {
                    sSgSepNow = true;
                    m.SaveName = name + ".sims3";   // as EA's own Save As sets it
                    saved = SaveOrig(true, false);
                }
                finally { sSgSepNow = false; if (!saved) m.SaveName = old; }
                ShortcutLog("separatesave: " + (saved ? "written" : "ERROR not written"));
                SgNotice(saved ? CloudedSaveGuardCore.SepDoneNotice(name) : CloudedSaveGuardCore.kSepFailed);
                return saved;
            }
            public bool SaveOrig(bool forceUseSaveName, bool forceSaveAs) { return false; } // OptionsModel.SaveGameSynchronous(bool, bool)
        }
    }
}

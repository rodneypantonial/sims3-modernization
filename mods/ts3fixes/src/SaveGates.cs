using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // A save veto for mods that sit on top of ts3fixes (first user: Boundless Atlas, its docs/025 §6.2: after its
    // out-of-process store is lost, a Save As would write a save whose region pages cannot be verified). Called from
    // DisposeSaveHook.SaveHook (OptionsModel.SaveGame, every UI and script save) after our own pre-save passes and
    // before the game saves. A gate returns null to let the save run, or the reason it refuses; the refusing mod tells
    // the player itself. No gate registered = nothing changes. A gate that throws counts as "let it run": a broken
    // add-on never blocks saving.
    // Other mods find these types by name (Delegate.CreateDelegate on Ts3Fixes.SaveGate, then SaveGates.Add), so they
    // need no compile-time reference to ts3fixes; keep both names and signatures stable.
    public delegate string SaveGate(bool forceUseSaveName, bool forceSaveAs);

    public static class SaveGates
    {
        static readonly List<SaveGate> sGates = new List<SaveGate>();

        public static void Add(SaveGate gate)
        {
            if (gate != null && !sGates.Contains(gate)) sGates.Add(gate);
        }

        public static void Remove(SaveGate gate) { sGates.Remove(gate); }

        public static int Count { get { return sGates.Count; } }

        internal static bool Refused(bool forceUseSaveName, bool forceSaveAs)
        {
            for (int i = 0; i < sGates.Count; i++)
            {
                string why = null;
                try { why = sGates[i](forceUseSaveName, forceSaveAs); }
                catch (Exception) { }
                if (why != null) return true;
            }
            return false;
        }
    }
}

namespace Ts3Fixes
{
    // docs/handoff/save-empty-lot-1212.md: no lot is written while only our page (or the world file / the old save) holds its content.
    // Pure rules, no game types.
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
    }
}

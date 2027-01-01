namespace Ts3Agent
{
    // Game-independent rules of rh_onlot (tools/selftest/rhonlot checks it).
    public static class RhOnLotCore
    {
        // "" = the Sim may be moved, else why not. No household = unknown scope, which counts as the player's household.
        public static string Refuse(bool hasHousehold, bool active, bool selectable, bool hidden)
        {
            if (!hasHousehold) return "unknown";
            if (active) return "household";
            if (selectable) return "selectable";
            if (hidden) return "hidden";
            return "";
        }

        public static string Verdict(bool found, ulong simLot, ulong lot, bool hidden)
        {
            if (!found) return "lost";
            if (hidden) return "hidden";
            return simLot == lot ? "on" : "off";
        }
    }
}

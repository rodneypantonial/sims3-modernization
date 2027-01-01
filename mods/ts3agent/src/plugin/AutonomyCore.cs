namespace Ts3Agent
{
    // autonomy command: what to do with one Sim's counter. ours = increments we hold on it, off = its autonomy is off now.
    public static class AutonomyCore
    {
        public static int Delta(bool enable, int ours, bool off)
        {
            if (enable) return -ours;
            return ours == 0 || !off ? 1 : 0; // off without us: still add ours, so another owner's release keeps it off
        }
    }
}

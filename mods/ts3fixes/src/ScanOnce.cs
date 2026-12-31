// docs/handoff/clouding-scans-1231.md: one read of a world list per scan, not one per lot or Sim. Closed = every Get reads (the
// old path, switch cloudedscanfull). Open only around code that cannot yield: nobody can arrive, leave or die in between.
namespace Ts3Fixes
{
    // one spare id list for a per-frame snapshot. A nested caller finds no spare and gets its own; a list not given back (a
    // throw) is just dropped. fresh = the old path (cloudedscanfull).
    public class IdBuffer
    {
        System.Collections.Generic.List<ulong> mSpare;
        public System.Collections.Generic.List<ulong> Take(bool fresh)
        {
            System.Collections.Generic.List<ulong> l = fresh ? null : mSpare;
            if (!fresh) mSpare = null;
            return l ?? new System.Collections.Generic.List<ulong>();
        }
        public void Give(System.Collections.Generic.List<ulong> l) { l.Clear(); mSpare = l; }
    }

    // farwakeslice: which held Sims get the full wake check this frame. Household or unknown scope, no known position and anything
    // within twice the wake radius: every frame. The rest: one frame in 8, by id (a list position shifts when a Sim leaves), so
    // their wake, of any cause, is at most 7 frames late.
    public static class WakeSlice
    {
        public static bool Due(bool player, bool known, int distCm, int wakeCm, ulong id, int frame)
        {
            // open decision: the household exemption (player), docs/handoff/clouding-scans-1231.md "Open after review"
            if (player || !known || distCm <= 2L * wakeCm) return true;
            return ((((int)(id ^ (id >> 32))) + frame) & 7) == 0;
        }
    }

    public delegate T ScanMake<T>();

    public class ScanOnce<T> where T : class
    {
        T mValue; bool mOpen;
        public void Open() { mValue = null; mOpen = true; }
        public void Close() { mValue = null; mOpen = false; }
        // a make that throws or answers null stores nothing: the next Get reads again
        public T Get(ScanMake<T> make)
        {
            if (!mOpen) return make();
            return mValue ?? (mValue = make());
        }
    }
}

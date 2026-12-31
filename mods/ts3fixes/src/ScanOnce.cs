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

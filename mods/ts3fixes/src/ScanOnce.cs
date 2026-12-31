// docs/handoff/clouding-scans-1231.md: one read of a world list per scan, not one per lot or Sim. Closed = every Get reads (the
// old path, switch cloudedscanfull). Open only around code that cannot yield: nobody can arrive, leave or die in between.
namespace Ts3Fixes
{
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

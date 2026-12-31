// Own page writer, work package 1's native half as the adapter sees it. NOT BUILT YET: every answer here refuses, none succeeds.
// WP1 replaces the bodies with its icalls (and raises PwCheckCore.kIcVersion with them: a missing icall jumps to address 0).
namespace Ts3Fixes
{
    public static class PwNat
    {
        public const string kMissing = "native-writer-missing";
        public static bool Ready() { return false; }
        public static int Open(ulong lot, ulong[] ids) { return -1; }     // 0 = open
        public static int Slice(long budgetUs) { return -1; }             // 1 = all native records written, 0 = more
        public static int Seal() { return -1; }                           // 0 = sealed, buffers stand
        public static void Close() { }                                    // stands a second call and a half-opened one
        public static int TaskCtx(ulong[] ids) { return -1; }             // script contexts of these objects; below 0 = unknown = a script
    }

    // clouded-pw-pack.inl is in the asi, its icalls are not: same rule, refuse
    public static class PwPackNat
    {
        public static bool Ready() { return false; }
        public static bool Post(int take, ulong lot, byte[] doors) { return false; }     // false: the buffers stay the take's
        public static int Poll(int take, out int bytes) { bytes = 0; return -1; }        // 0 pending, 1 done, below 0 PW_E_*
        public static bool Row(int take, ulong lot) { return false; }                    // PwPackRow plus the publish lines of OutWrite
        public static void Cancel(int take) { }
    }

    public static class PwDoorsNat
    {
        // resource 07CD07EC: u32 5, u32 2, two u64 door ids. ClDoorsTake is on feature/save-pagefree-1231. 1 = taken, 0 = the lot has none, below 0 = unknown
        public static int Take(ulong lot, byte[] into) { return -1; }
    }
}

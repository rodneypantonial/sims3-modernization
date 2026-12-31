// Own page writer, work package 1's native half as the adapter sees it (clouded-pw-ic.inl). Seal, the pack job and the door ids
// are NOT BUILT: they refuse, so Ready() stays false and no take starts. CloudedIc guards an older or unregistered ts3native.
namespace Ts3Fixes
{
    public static class PwNat
    {
        public const string kMissing = "native-writer-missing";
        public static bool Ready() { return false; }
        // PwNatOpen(id) @ 65882cbac0: finds the native lot itself. -2 = not now (no world, a save being written, lot missing or empty), nothing opened:
        // the lot stays loaded and is tried again after the pause. Abort on a closed writer does nothing.
        // 0 open, -10 address row missing, -11 busy, -12 to -18 an opening step failed, -19 fault
        public static int Open(ulong id) { return CloudedIc.PwOpen((uint)id, (uint)(id >> 32)); }
        public static int Start(ulong[] ids) { return CloudedIc.PwStart(ids); } // PwNatStart, after the managed seed: 0 = started. It keeps the pointer: copy the ids
        public static int Slice(long budgetUs) { return CloudedIc.PwSlice(budgetUs); } // PwNatStep: 1 more, 0 all native records written, below 0 ended
        public static int Seal() { return -1; }                           // PwNatSeal: 0 = page complete in the temp file, not renamed; else closed and thrown away
        // PwNatAbort: any state, any number of calls. Never between a good Seal and the swap: the temp page belongs to the take then.
        public static void Abort() { CloudedIc.PwAbort(); }
        public static int TaskCtx(ulong[] ids) { return CloudedIc.PwTaskCtx(ids); } // script contexts of these objects; below 0 = unknown = a script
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

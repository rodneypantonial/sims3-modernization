// Own page writer's native half as the adapter sees it (clouded-pw-ic.inl, clouded-pw-doors.inl). Ready() asks it:
// CloudedIc guards an older or unregistered ts3native (version 0), which is a no, never a throw.
namespace Ts3Fixes
{
    public static class PwNat
    {
        public const string kMissing = "native-writer-missing";
        public const int kIc = 25;                   // door icall and take numbers; some 24 builds have neither
        public const string kOld = "native-writer-old-ic-need-25";
        // op 28 with count 0 only disarms; a build without our writer does not give its answer
        public static bool Ready() { return CloudedIc.Version() >= kIc && CloudedIc.Mark(28, 0, 0, 0, 0, 0, 0) == 0x50575348; }
        // PwNatOpen(id) @ 65882cbac0: finds the native lot itself. -2 = not now (no world, a save being written, lot missing or empty), nothing opened:
        // the lot stays loaded and is tried again after the pause. Abort on a closed writer does nothing.
        // 0 open, -10 address row missing, -11 busy, -12 to -18 an opening step failed, -19 fault
        public static int Open(ulong id) { return CloudedIc.PwOpen((uint)id, (uint)(id >> 32)); }
        public static int Start(ulong[] ids) { return CloudedIc.PwStart(ids); } // PwNatStart, after the managed seed: 0 = started. It keeps the pointer: copy the ids
        public static int Slice(long budgetUs) { return CloudedIc.PwSlice(budgetUs); } // PwNatStep: 1 more, 0 all native records written, below 0 ended
        // Before the first Seal, once: our script resource, the doors (null = none) and what the page row says
        public static bool Hand(int take, byte[] script, byte[] doors, int count, uint census) { return CloudedIc.PwHand(take, script, doors, count, census); }
        public static int Seal(int take) { return CloudedIc.PwSeal(take); } // once per slice: 1 again, 0 temp complete, below 0 thrown away
        // PwNatAbort: any state, any number of calls. Never between a good Poll and the swap: the page belongs to the take then.
        public static void Abort() { CloudedIc.PwAbort(); }
        public static int TaskCtx(ulong[] ids) { return CloudedIc.PwTaskCtx(ids); } // script contexts of these objects; below 0 = unknown = a script
    }

    // the pack job of clouded-pw-pack.inl, in the same native build
    public static class PwPackNat
    {
        public static bool Ready() { return PwNat.Ready(); }
        public static bool Post(int take) { return CloudedIc.PwPost(take); }              // false: the buffers stay the take's
        public static int Poll(int take, out int bytes) { return CloudedIc.PwPoll(take, out bytes); } // 0 pending, 1 done, below 0 failed
        public static bool Row(int take, ulong lot) { return CloudedIc.PwRow(take, (uint)lot, (uint)(lot >> 32)); } // only after Poll said 1
        public static void Cancel(int take) { CloudedIc.PwCancel(take); }
    }

    public static class PwDoorsNat
    {
        // resource 07CD07EC: u32 5, u32 2, two u64 door ids (0 = none). 1 = taken, below 0 = unknown: retail 1.67, no lot entry
        // (also the active lot), the routing lock busy, an entry that does not read as expected
        public static int Take(ulong lot, byte[] into) { return CloudedIc.PwDoors((uint)lot, (uint)(lot >> 32), into); }
    }
}

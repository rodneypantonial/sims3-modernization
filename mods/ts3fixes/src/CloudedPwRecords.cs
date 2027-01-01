using System;

namespace Ts3Fixes
{
    // Script records of our own lot page (docs/handoff/pw-wp3-1231.md). No game caller yet, so no switch. One write: Open, Step per
    // frame, Seal, or Abort anywhere in between. LoadSaveManager's three statics are ours only inside these calls.
    public sealed class PwRecordWrite
    {
        readonly RwsDriver driver;
        readonly RwsStatics statics;
        readonly RwsSet set;
        object[] mine;
        public string Refused;      // why there is no page; EA's writer does the lot

        public PwRecordWrite(RwsDriver d, RwsStatics s, RwsSet setStatic) { driver = d; statics = s; set = setStatic; }

        public delegate void Work();
        public delegate int Seed();

        public const int kSeedMore = -2;    // seed's answer: not done, call it again with SeedOn
        public bool Seeding;

        // ours: native writer, object writer, task states. seed adds the roots, the task states last; it returns their record number.
        public bool Open(object[] ours, Seed seed)
        {
            if (Refused != null || !statics.Begin()) return false;
            mine = ours;
            Seeding = true;
            try { for (int i = 0; i < RwsStatics.kCount; i++) set(i, ours[i]); }
            catch (Exception x) { Refused = Why(x); statics.End(); return false; }
            return Part(seed);
        }

        // true: the seed is done and the write has begun. False with no Refused: call again.
        public bool SeedOn(Seed seed)
        {
            if (Refused != null || !Seeding || !statics.IsOpen) return false;
            try { statics.Enter(); }
            catch (Exception x) { Refused = Why(x); statics.End(); return false; }
            return Part(seed);
        }

        bool Part(Seed seed)
        {
            try
            {
                int late = seed();
                Same();
                if (late != kSeedMore)
                {
                    Seeding = false;
                    driver.Late = late;
                    driver.Strict = true;
                    if (late < 0 || !driver.Begin()) Refused = "seed";
                }
            }
            catch (Exception x) { Refused = Why(x); }
            finally { statics.Leave(); if (Refused != null) statics.End(); }
            return Refused == null && !Seeding;
        }

        // true: no record left, or refused
        public bool Step(long budgetUs)
        {
            bool done = true;
            Run(delegate { done = driver.Step(budgetUs); });
            return done || Refused != null;
        }

        public const int kTaskNone = -1;    // the only code our page may hold: the task has no saved context

        // preSave: record numbers of the PersistPreSave types. taskCodes: one per entry of the task states, as EA would write
        // it (0 failed, -1 no context, else a body); null: not known.
        // false and More: the budget ran out, call again (preSave and taskCodes are read by the first call only)
        public bool Seal(RwsStale stale, int[] preSave, int[] taskCodes, long budgetUs = long.MaxValue)
        {
            bool body = taskCodes == null;
            if (More) body = false;
            else if (!body) foreach (int c in taskCodes) body |= c != kTaskNone;
            if (body && Refused == null) { Refused = "task-body"; statics.End(); return false; }
            bool ok = false;
            Run(delegate { ok = driver.Finish(stale, preSave, budgetUs); });
            if (More) return false;
            if (!ok && Refused == null) Refused = "changed";
            statics.End();
            return ok && Refused == null;
        }

        public bool More { get { return Refused == null && driver.Sealing; } }

        public string Abort(int flags)
        {
            string why = driver.Abort(flags);
            if (why == null) return null;
            Refused = why;
            statics.End();
            return why;
        }

        // game code that calls LoadSaveManager (the native object records) between two of ours: its roots go into our writer
        public void Run(Work w)
        {
            if (Refused != null || !statics.IsOpen) return;
            try { statics.Enter(); }
            catch (Exception x) { Refused = Why(x); return; }
            try { w(); Same(); }
            catch (Exception x) { Refused = Why(x); }
            finally { statics.Leave(); if (Refused != null) statics.End(); }
        }

        // EA's BeginSaveObjects assigns all three statics anew: what was queued since is not in our writer
        void Same() { if (!statics.Holds(mine)) throw new InvalidOperationException("statics-swapped"); }

        static string Why(Exception x)
        {
            while (x is System.Reflection.TargetInvocationException && x.InnerException != null) x = x.InnerException;
            return x.GetType().Name + " " + x.Message;
        }
    }

    // The game parts of one write (CloudedPwRecGame.cs).
    public interface IPwRecGame
    {
        object[] Make(RwsHasher hash, out IRwsRecords records);    // private writer, stream, native writer, task states
        int Seed(object[] ours);        // header and RcSeed; returns the task states' record number
        int NamedStatics();             // now against the seed: 1 same, -1 changed, else unknown
        int NamedStep(long budgetUs);   // the same in parts; PwRec.kMore: call again
        int[] PreSave(object[] ours);   // null: a PersistPreSave type that is not allowed
        int[] TaskCodes(object[] ours); // null: not known
        byte[] Bytes(object[] ours);
        void Free(object[] ours);       // any state, parts may be missing
        object[] Trap();                // fresh object writer and task list of EA's types; throws when they cannot be made
        int Held(object[] trap);        // entries in the two; -1: not known
        void Drop(object[] trap);
    }

    // IPwPort.Rec*: one write at a time, statics ours only inside a call
    public sealed class PwRec
    {
        readonly IPwRecGame game;
        readonly RwsGet get;
        readonly RwsSet set;
        readonly RwsClock clock;
        object[] ours;
        IRwsRecords records;
        PwRecordWrite write;
        byte[] bytes;                   // of a good Seal, not yet compared
        public byte[] Page;             // the script resource after a good Seal and a Stale that said "same"

        public PwRec(IPwRecGame g, RwsGet staticGet, RwsSet staticSet, RwsClock us) { game = g; get = staticGet; set = staticSet; clock = us; }

        public int Count { get { return records == null ? -1 : records.Count; } }

        public string Open(RwsHasher hash)
        {
            bool more = write != null && write.Seeding && write.Refused == null;   // the seed's next part
            if (ours != null && !more) return "records-open";
            Page = null;
            try
            {
                if (!more)
                {
                    ours = game.Make(hash, out records);
                    write = new PwRecordWrite(new RwsDriver(records, clock), new RwsStatics(get, set), set);
                }
                PwRecordWrite.Seed seed = delegate { return game.Seed(ours); };
                if (more ? write.SeedOn(seed) : write.Open(ours, seed)) return null;
                if (write.Seeding && write.Refused == null) return "more";
                return No(write.Refused ?? "statics-busy");
            }
            catch (Exception x) { return No("records-open " + x.GetType().Name + " " + x.Message); }
        }

        public bool Step(long budgetUs, out string refused)
        {
            refused = "records-closed";
            if (write == null) return false;
            bool done = write.Step(budgetUs);
            refused = write.Refused;
            return done && refused == null;
        }

        // false: not run, or it failed; no page from this write
        public bool Run(PwRecordWrite.Work w)
        {
            if (write == null) return false;
            write.Run(w);
            return write.Refused == null;
        }

        public const int kTrapUsed = -101, kTrapNone = -102;
        public delegate int Native();

        // A native call outside Run: with no save session EA's statics 1 and 2 are null, and a SaveObject from it would leave
        // the object in no writer, which no count sees. So a trap stands there; one that was used or moved refuses.
        // sessionCounted: the call may run EA's own session (which leaves both null) and counts that session's objects itself.
        public int Trapped(Native call, bool sessionCounted)
        {
            object[] trap;
            object writer, tasks;
            try { trap = game.Trap(); writer = get(1); tasks = get(2); }
            catch (Exception) { return kTrapNone; }
            try
            {
                set(1, trap[0]); set(2, trap[1]);
                int rc = call();
                object w = get(1), t = get(2);
                bool kept = ReferenceEquals(w, trap[0]) && ReferenceEquals(t, trap[1]);
                bool ended = sessionCounted && w == null && t == null;
                return (kept || ended) && game.Held(trap) == 0 ? rc : kTrapUsed;
            }
            finally { set(1, writer); set(2, tasks); game.Drop(trap); }
        }

        public const int kMore = 2;

        // null: sealed; "more": the budget ran out, call again
        public string Seal(long budgetUs = long.MaxValue)
        {
            if (write == null) return "records-closed";
            try
            {
                bool first = !write.More;
                int[] pre = first ? game.PreSave(ours) : null;
                if (first && pre == null) return "presave-type";
                if (!write.Seal(delegate { return false; }, pre, first ? game.TaskCodes(ours) : null, budgetUs)) return write.More ? "more" : write.Refused ?? "records-closed";
                bytes = game.Bytes(ours);     // the statics are compared in Stale, a step of its own
                return bytes == null ? "records-bytes" : null;
            }
            catch (Exception x) { return "records-seal " + x.GetType().Name + " " + x.Message; }
        }

        // "more" (call again), "same", "changed" or "unknown"; only "same" gives the page out
        public string Stale(long budgetUs = long.MaxValue)
        {
            if (bytes == null) return "unknown";
            int n;
            try { n = game.NamedStep(budgetUs); }
            catch (Exception) { n = 0; }
            if (n == kMore) return "more";
            if (n == 1) Page = bytes;
            return n == 1 ? "same" : n == -1 ? "changed" : "unknown";
        }

        public void Close()
        {
            if (ours == null) return;
            if (write != null) write.Abort(1);   // ends an open write; theirs are already in the statics
            object[] o = ours;
            ours = null; records = null; write = null; bytes = null;
            game.Free(o);
        }

        string No(string why) { Close(); return why; }
    }
}

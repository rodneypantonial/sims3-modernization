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

        // ours: native writer, object writer, task states. seed adds the roots, the task states last; it returns their record number.
        public bool Open(object[] ours, Seed seed)
        {
            if (Refused != null || !statics.Begin()) return false;
            try
            {
                mine = ours;
                for (int i = 0; i < RwsStatics.kCount; i++) set(i, ours[i]);
                driver.Late = seed();
                Same();
                driver.Strict = true;
                if (driver.Late < 0 || !driver.Begin()) Refused = "seed";
            }
            catch (Exception x) { Refused = Why(x); }
            finally { statics.Leave(); if (Refused != null) statics.End(); }
            return Refused == null;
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
        public bool Seal(RwsStale stale, int[] preSave, int[] taskCodes)
        {
            bool body = taskCodes == null;
            if (!body) foreach (int c in taskCodes) body |= c != kTaskNone;
            if (body && Refused == null) { Refused = "task-body"; statics.End(); return false; }
            bool ok = false;
            Run(delegate { ok = driver.Finish(stale, preSave); });
            if (!ok && Refused == null) Refused = "changed";
            statics.End();
            return ok && Refused == null;
        }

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
        bool Stale();                   // unknown = true
        int[] PreSave(object[] ours);   // null: a PersistPreSave type that is not allowed
        int[] TaskCodes(object[] ours); // null: not known
        byte[] Bytes(object[] ours);
        void Free(object[] ours);       // any state, parts may be missing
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
        public byte[] Page;             // the script resource after a good Seal

        public PwRec(IPwRecGame g, RwsGet staticGet, RwsSet staticSet, RwsClock us) { game = g; get = staticGet; set = staticSet; clock = us; }

        public int Count { get { return records == null ? -1 : records.Count; } }

        public string Open(RwsHasher hash)
        {
            if (ours != null) return "records-open";
            Page = null;
            try
            {
                ours = game.Make(hash, out records);
                write = new PwRecordWrite(new RwsDriver(records, clock), new RwsStatics(get, set), set);
                if (write.Open(ours, delegate { return game.Seed(ours); })) return null;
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

        public string Seal()
        {
            if (write == null) return "records-closed";
            try
            {
                int[] pre = game.PreSave(ours);
                if (pre == null) return "presave-type";
                if (!write.Seal(game.Stale, pre, game.TaskCodes(ours))) return write.Refused ?? "records-closed";
                Page = game.Bytes(ours);
                return Page == null ? "records-bytes" : null;
            }
            catch (Exception x) { return "records-seal " + x.GetType().Name + " " + x.Message; }
        }

        public void Close()
        {
            if (ours == null) return;
            if (write != null) write.Abort(1);   // ends an open write; theirs are already in the statics
            object[] o = ours;
            ours = null; records = null; write = null;
            game.Free(o);
        }

        string No(string why) { Close(); return why; }
    }
}

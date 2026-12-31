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
                for (int i = 0; i < RwsStatics.kCount; i++) set(i, ours[i]);
                driver.Late = seed();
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
            return ok;
        }

        public string Abort(int flags)
        {
            string why = driver.Abort(flags);
            if (why == null) return null;
            Refused = why;
            statics.End();
            return why;
        }

        void Run(Work w)
        {
            if (Refused != null || !statics.IsOpen) return;
            try { statics.Enter(); }
            catch (Exception x) { Refused = Why(x); return; }
            try { w(); }
            catch (Exception x) { Refused = Why(x); }
            finally { statics.Leave(); if (Refused != null) statics.End(); }
        }

        static string Why(Exception x)
        {
            while (x is System.Reflection.TargetInvocationException && x.InnerException != null) x = x.InnerException;
            return x.GetType().Name + " " + x.Message;
        }
    }
}

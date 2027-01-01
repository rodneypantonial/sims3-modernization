using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        // The game parts of PwRec (docs/handoff/pw-wp5-adapter-1231.md). Ours = the three save statics in RwsStatics order:
        // native writer, object writer, task states. One write at a time.
        sealed class PwRecGame : IPwRecGame
        {
            public ulong Lot;
            public bool Shadow;   // EA's row is in but the lot is not booked yet: the token maps must stay
            public Dictionary<ulong, int> Kinds;
            ScriptCore.PersistWriter writer;
            FastStreamWriter stream;
            ScriptCore.TaskStateCollection tasks;
            RwsWriterRecords records;
            uint native;
            Dictionary<object, RcToken> named;      // the seed's map: every build makes a new one, so this one stays as it was
            int namedUnread;
            RcStaticsMap now;           // the map of a running NamedStep: its own, the shared one is never touched
            IEnumerator<int> nowStep;
            bool nowBuilt;

            const BindingFlags kPrivate = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;
            static FieldInfo[] sStatics;
            static MethodInfo sCreate, sDestroy;

            static void Bind()
            {
                if (sStatics != null) return;
                Type lsm = typeof(ScriptCore.PersistWriter).Assembly.GetType("ScriptCore.LoadSaveManager", true);
                FieldInfo[] f = { lsm.GetField("sNativeWriter", kPrivate), lsm.GetField("mObjectGroupWriter", kPrivate), lsm.GetField("sTaskStates", kPrivate) };
                sCreate = lsm.GetMethod("LoadSaveManager_CreateNativeWriter", kPrivate);
                sDestroy = lsm.GetMethod("LoadSaveManager_DestroyNativeWriter", kPrivate);
                if (f[0] == null || f[1] == null || f[2] == null || sCreate == null || sDestroy == null) throw new MissingMemberException("LoadSaveManager shape");
                sStatics = f;
            }

            public static object Get(int i) { Bind(); return sStatics[i].GetValue(null); }
            public static void Set(int i, object value) { Bind(); sStatics[i].SetValue(null, value); }

            public object[] Make(RwsHasher hash, out IRwsRecords made)
            {
                Bind();
                try
                {
                    seeding = null;
                    writer = new ScriptCore.PersistWriter();
                    writer.Begin();
                    stream = new FastStreamWriter();
                    native = (uint)sCreate.Invoke(null, null);
                    if (native == 0) throw new InvalidOperationException("no native writer");
                    tasks = new ScriptCore.TaskStateCollection();
                    records = new RwsWriterRecords(writer, stream, hash, 1);
                    records.Checked = true;
                    records.OwnToken = typeof(RcToken);
                    made = records;
                    return new object[] { new ScriptCore.NativePersistWriter(native), writer, tasks };
                }
                catch { Free(null); throw; }
            }

            // the seed between its parts: the walk, the shadow take's own maps, and the numbers of the log line
            IEnumerator<bool> seeding;
            Dictionary<ulong, object> myObj, mySim, myDesc, myHh, myLot, myPruned;
            int parts; long longestUs, totalUs, finalUs;

            // the header as PersistWriter.End writes it, the tokens of everything outside the lot, the task states. In parts of
            // kSliceBudgetUs; kSeedMore: call again
            public int Seed(object[] ours)
            {
                if (seeding == null)
                {
                    if (Kinds == null) throw new InvalidOperationException("no page set");
                    records.WriteHeader();      // also puts our stream into the writer
                    myObj = mySim = myDesc = myHh = myLot = myPruned = null;
                    parts = 0; longestUs = totalUs = 0;
                }
                // The shadow take runs after EA's own write of the same lot: it seeds into maps of its own and leaves the shared
                // fields as it found them, the same instances (StepMap and RcSliceAbsorb compare by reference).
                Dictionary<ulong, object> obj = sRcTokObject, sim = sRcTokSim, desc = sRcTokDesc, hh = sRcTokHh, lot = sRcTokLot, pruned = sRcTokPruned;
                Dictionary<object, RcToken> statics = sRcStatics;
                int unread = sRcStaticsUnread;
                long us = sRcStaticsUs, scanUs = sRcScanUs;
                bool more;
                try
                {
                    if (Shadow) { sRcTokObject = myObj; sRcTokSim = mySim; sRcTokDesc = myDesc; sRcTokHh = myHh; sRcTokLot = myLot; sRcTokPruned = myPruned; }
                    if (seeding == null)
                    {
                        if (!Shadow) TkpSeedLot(Lot);
                        seeding = RcSeedSteps(Kinds, new long[3], new string[1], RecloudCore.kSliceBudgetUs);
                    }
                    long t0 = CbNowUs();
                    more = seeding.MoveNext();
                    long t = CbNowUs() - t0;
                    parts++; totalUs += t; finalUs = t; if (t > longestUs) longestUs = t;
                    if (!more) { named = sRcStatics; namedUnread = sRcStaticsUnread; }
                }
                finally
                {
                    if (Shadow)
                    {
                        myObj = sRcTokObject; mySim = sRcTokSim; myDesc = sRcTokDesc; myHh = sRcTokHh; myLot = sRcTokLot; myPruned = sRcTokPruned;
                        sRcTokObject = obj; sRcTokSim = sim; sRcTokDesc = desc; sRcTokHh = hh; sRcTokLot = lot; sRcTokPruned = pruned;
                        sRcStatics = statics; sRcStaticsUnread = unread; sRcStaticsUs = us; sRcScanUs = scanUs;
                    }
                }
                if (more) return PwRecordWrite.kSeedMore;
                seeding = null;
                DiagLine("pw-own seed lot=0x" + Lot.ToString("X16") + " slices=" + parts + " longest=" + (longestUs / 1000.0).ToString("F1")
                    + " total=" + (totalUs / 1000.0).ToString("F1") + " final=" + (finalUs / 1000.0).ToString("F1") + " restarts=0");
                return writer.AddObject(tasks);
            }

            // RwsWriterRecords.NamedStatics of the seed's map and one built now. The shared map, its counter and the timers of the
            // seed line are put back: this build belongs to no seed.
            public int NamedStatics()
            {
                Dictionary<object, RcToken> map = sRcStatics;
                int unread = sRcStaticsUnread;
                long us = sRcStaticsUs, scanUs = sRcScanUs;
                try
                {
                    RcBuildStatics();
                    return RwsWriterRecords.NamedStatics(named, namedUnread, sRcStatics, sRcStaticsUnread, NameOf);
                }
                catch (Exception x) { DiagLine("pw-own named statics " + x.GetType().Name + " " + x.Message); return 0; }
                finally { sRcStatics = map; sRcStaticsUnread = unread; sRcStaticsUs = us; sRcScanUs = scanUs; }
            }

            // As NamedStatics, built in parts. What changes in a part already read is seen by the final check, which builds the whole map in one call.
            public int NamedStep(long budgetUs)
            {
                try
                {
                    long t0 = CbNowUs();
                    if (now == null) { now = new RcStaticsMap(); nowBuilt = false; nowStep = RcStaticsSteps(now); }
                    if (!nowBuilt)
                    {
                        while (nowStep.MoveNext()) if (CbNowUs() - t0 >= budgetUs) return PwRec.kMore;
                        nowBuilt = true;
                        return PwRec.kMore;     // the compare gets a call of its own
                    }
                    RcStaticsMap m = now;
                    now = null; nowStep = null;
                    return RwsWriterRecords.NamedStatics(named, namedUnread, m.Map, m.Unread, NameOf);
                }
                catch (Exception x) { now = null; nowStep = null; DiagLine("pw-own named step " + x.GetType().Name + " " + x.Message); return 0; }
            }

            static string NameOf(object token)
            {
                RcToken k = (RcToken)token;
                return k.Kind + "|" + k.Type + "|" + k.Field + "|" + k.Key;
            }

            public int[] PreSave(object[] ours)
            {
                return records.PreSaveRecords(delegate(Type t) { return t == typeof(ScriptCore.VisualEffect) || t == typeof(Sims3.Gameplay.Core.PersistableStopWatch); });   // exact: a mod type may carry the same name
            }

            // Only no task at all. An entry means a stack: EA's Write drops a failed one in silence, and without live frames
            // it writes -1 also where that is not safe (component-save-re-1231 "Q3 answer"); nothing here can tell them apart.
            public int[] TaskCodes(object[] ours)
            {
                FieldInfo f = typeof(ScriptCore.TaskStateCollection).GetField("mTasks", kPrivate);
                object list = f == null ? null : f.GetValue(tasks);
                if (list == null) return null;
                FieldInfo count = list.GetType().GetField("Count", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                return count != null && (int)count.GetValue(list) == 0 ? new int[0] : null;
            }

            // objects and stacks waiting in EA's own session writer; -1: not known. Both statics null: no session, nothing waits (ours opens at the seal).
            public static int EaQueued()
            {
                try
                {
                    object w = Get(1), t = Get(2);
                    if (w == null && t == null) return 0;
                    return w == null || t == null ? -1 : Queued(w, "mObjectsInOrder") + Queued(t, "mTasks");
                }
                catch (Exception) { return -1; }
            }
            static int Queued(object o, string field)
            {
                const BindingFlags kAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                object list = o.GetType().GetField(field, kAny).GetValue(o);
                return (int)list.GetType().GetField("Count", kAny).GetValue(list);
            }

            public object[] Trap()
            {
                Bind();
                ScriptCore.PersistWriter w = new ScriptCore.PersistWriter();
                w.Begin();
                return new object[] { w, new ScriptCore.TaskStateCollection() };
            }

            public int Held(object[] trap)
            {
                try { return Queued(trap[0], "mObjectsInOrder") + Queued(trap[1], "mTasks"); }
                catch (Exception) { return -1; }
            }

            public void Drop(object[] trap)
            {
                Quiet(delegate { ((ScriptCore.PersistWriter)trap[0]).Dispose(); });
                Quiet(delegate { ((ScriptCore.TaskStateCollection)trap[1]).Dispose(); });
            }

            public byte[] Bytes(object[] ours) { return stream.ToArray(); }

            public void Free(object[] ours)
            {
                if (native != 0) Quiet(delegate { sDestroy.Invoke(null, new object[] { native }); });
                if (writer != null) Quiet(delegate { writer.Dispose(); });
                if (stream != null) Quiet(delegate { stream.Dispose(); });
                if (tasks != null) Quiet(delegate { tasks.Dispose(); });
                native = 0; writer = null; stream = null; tasks = null; records = null; named = null; now = null; nowStep = null;
                // shortcut: a swapped lot is not in sRcLots until step 6 books it; then this must run after the booking
                if (!Shadow) Quiet(RcDropTokensIdle);
            }

            // one part that does not close must not keep the others open
            static void Quiet(PwRecordWrite.Work w)
            {
                try { w(); }
                catch (Exception x) { DiagLine("pw-own records free " + x.GetType().Name + " " + x.Message); }
            }
        }
    }
}

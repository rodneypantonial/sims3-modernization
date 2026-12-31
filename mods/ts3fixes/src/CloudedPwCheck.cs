// Own page writer, work package 4: the game side of CloudedPwCheckCore. Nothing calls it yet (WP5).
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // clouded.cpp kClIcs (CL_IC_VERSION 23): call only behind PwCheckCore.Usable
    public static class PwCheckNative
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Stamp(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int from, int n);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Hash(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int n, int threads, int[] info);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Statics(IntPtr[] slots, IntPtr[] was, int n);
    }

    public delegate int PwTaskCtx(ulong[] ids);
    public delegate int PwCount();
    public delegate IntPtr[] PwStatics(out IntPtr[] slots);
    public delegate object[] PwTaskStates();

    public static partial class Fixes
    {
        // The writer of one lot fills these in; a member left null answers unknown (the task gate: hit).
        public sealed class PwGameWorld : IPwWorld
        {
            public ulong Lot;
            public PwTaskCtx Contexts;   // PwNatTaskCtx, work package 1
            public PwCount Records;
            public PwStatics StaticSlots;
            public PwTaskStates States;

            public int IcVersion() { return CloudedIc.Version(); }
            public int PwCap() { return CloudedIc.DestroyRec(4, 0); }
            public long NowUs() { return CbNowUs(); }
            public string ExecuteType(ulong id) { return RcObj(id).GetScriptExecuteType().ToString(); }
            public int TaskContexts(ulong[] ids) { return Contexts == null ? -1 : Contexts(ids); }
            public int RecordCount() { return Records == null ? -1 : Records(); }
            public long SimStamp() { return CiSimStamp(); }
            public long RecloudGen() { return RcGenQuiet(Lot); }
            public IntPtr[] Statics(out IntPtr[] slots) { slots = null; return StaticSlots == null ? null : StaticSlots(out slots); }
            public object[] TaskStates() { return States == null ? null : States(); }
            public int Stamp(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int from, int n) { return PwCheckNative.Stamp(records, fmts, was, loc, from, n); }
            public int StaticsDiffer(IntPtr[] slots, IntPtr[] was) { return PwCheckNative.Statics(slots, was, was.Length); }
            public int Hash(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int threads, int[] info) { return PwCheckNative.Hash(records, fmts, was, loc, records.Length, threads, info); }
            public ulong LotId() { return Lot; }
            public object LotObject() { return LotManager.GetLot(Lot); }
            public ulong[] LotIds() { int n; ulong[] a = CbLotIds(Lot, out n); return n < 0 ? null : a; }
            public int ArmCreates() { return CloudedIc.LotJournal(1, 0); }
            public int CreateHead() { return CloudedIc.LotJournal(0, 0); }
            public int DestroyHead() { return CloudedIc.DestroyRec(0, 0); }
            public ulong CreatedId(int seq) { return CloudedIc.LotJournalId(seq); }
            public ulong DestroyedId(int seq) { return CloudedIc.DestroyRecId(seq); }
            public ulong Holder(ulong id) { return RkParent(id); }
            public ulong LotOf(ulong id) { GameObject g = RcObj(id); return g == null || g.LotCurrent == null ? 0 : g.LotCurrent.LotId; }
            public ulong[] Children(ulong id)
            {
                GameObject g = RcObj(id);
                if (g == null) return null;
                List<ulong> a = new List<ulong>();
                foreach (Slot slot in g.GetContainmentSlots())
                {
                    IGameObject c = g.GetContainedObject(slot);
                    if (c != null) a.Add(c.ObjectId.Value);
                }
                Inventory inv = g.Inventory;
                if (inv != null)
                    foreach (InventoryStack st in inv.InventoryItems.Values)
                        if (st != null && st.List != null)
                            foreach (InventoryItem it in st.List)
                            {
                                if (it == null || it.Object == null) return null;
                                a.Add(it.Object.ObjectId.Value);
                            }
                return a.ToArray();
            }
        }

        // the final check of one take, with its log line
        public static PwResult PwFinalCheck(PwGameWorld w, PwSnapshot s)
        {
            long t = CbNowUs();
            PwVerdict v = PwCheckCore.Check(w, s, 8);
            DiagLine("clouded: pw-check last-us=" + (CbNowUs() - t) + " lot=0x" + (w == null ? 0 : w.Lot).ToString("X") + " " + v);
            return v.Answer;
        }
    }
}

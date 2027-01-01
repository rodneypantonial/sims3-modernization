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
    // clouded.cpp kClIcs: call only behind PwCheckCore.Usable (PwCheckCore.kPwCap, not CL_IC_VERSION, says the rows are in the build)
    public static class PwCheckNative
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Stamp(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int from, int n);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Hash(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int n, int threads, int[] info);
    }

    public delegate int PwTaskCtx(ulong[] ids);
    public delegate int PwCount();
    public delegate object[] PwTaskStates();

    public static partial class Fixes
    {
        // The writer of one lot fills these in; a member left null answers unknown (the task gate: hit).
        public sealed class PwGameWorld : IPwWorld
        {
            public ulong Lot;
            public PwTaskCtx Contexts;   // PwNatTaskCtx, work package 1
            public PwCount Records;
            public PwCount Named;   // PwRecGame.NamedStatics of the lot's record seed
            public PwTaskStates States;
            public Dictionary<ulong, int> Kinds;   // RcPageSet of the lot, the one RcSeed makes the tokens from

            public int IcVersion() { return CloudedIc.Version(); }
            public int PwCap() { return CloudedIc.DestroyRec(4, 0); }
            public long NowUs() { return CbNowUs(); }
            public string ExecuteType(ulong id) { return RcObj(id).GetScriptExecuteType().ToString(); }
            public int TaskContexts(ulong[] ids) { return Contexts == null ? -1 : Contexts(ids); }
            public int RecordCount() { return Records == null ? -1 : Records(); }
            public long SimStamp() { return CiSimStamp(); }
            public long RecloudGen() { return RcGenQuiet(Lot); }
            public int NamedStatics() { return Named == null ? 0 : Named(); }
            public object[] TaskStates() { return States == null ? null : States(); }
            public int Stamp(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int from, int n) { return PwCheckNative.Stamp(records, fmts, was, loc, from, n); }
            public int Hash(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int threads, int[] info) { return PwCheckNative.Hash(records, fmts, was, loc, records.Length, threads, info); }
            public ulong LotId() { return Lot; }
            public object LotObject() { return LotManager.GetLot(Lot); }
            // Without the kept rabbit holes, as PwLot.Vector. No RkTrim: it would let the keep set grow by a page object.
            public ulong[] LotIds()
            {
                int n; ulong[] a = CbLotIds(Lot, out n);
                if (n < 0 || !RkOn(Lot)) return n < 0 ? null : a;
                List<ulong> l = new List<ulong>(a);
                CloudedRhCloudCore.Trim(l, sRkKeep);
                return l.ToArray();
            }
            public int ArmCreates() { return CloudedIc.LotJournal(1, 0); }
            public int CreateHead() { return CloudedIc.LotJournal(0, 0); }
            public int DestroyHead() { return CloudedIc.DestroyRec(0, 0); }
            public ulong CreatedId(int seq) { return CloudedIc.LotJournalId(seq); }
            public ulong DestroyedId(int seq) { return CloudedIc.DestroyRecId(seq); }
            public ulong Holder(ulong id) { return RkParent(id); }
            public ulong LotOf(ulong id) { GameObject g = RcObj(id); return g == null || g.LotCurrent == null ? 0 : g.LotCurrent.LotId; }
            public bool Kept(ulong id, bool inventory)
            {
                int kind;
                return Kinds != null && Kinds.TryGetValue(id, out kind) && kind == (inventory ? RecloudCore.kKeptInventory : RecloudCore.kKeptSlotted);
            }
            static PwChild Child(ulong id, bool inventory, uint place, int order)
            {
                PwChild c = new PwChild(); c.Id = id; c.Inventory = inventory; c.Place = place; c.Order = order;
                GameObject g = RcObj(id);
                if (g != null && !g.HasBeenDestroyed) c.Obj = g;
                return c;
            }
            public PwChild[] Children(ulong id)
            {
                GameObject g = RcObj(id);
                if (g == null) return null;
                List<PwChild> a = new List<PwChild>();
                foreach (Slot slot in g.GetContainmentSlots())
                {
                    int at = 0;
                    foreach (ObjectGuid c in Slots.GetChildren(g.ObjectId, slot)) a.Add(Child(c.Value, false, (uint)slot, at++));   // all of them, as RcPageSet
                }
                Inventory inv = g.Inventory;
                if (inv != null)
                    foreach (KeyValuePair<uint, InventoryStack> st in inv.InventoryItems)
                        if (st.Value != null && st.Value.List != null)
                        {
                            int at = 0;
                            foreach (InventoryItem it in st.Value.List)
                            {
                                if (it == null || it.Object == null) return null;
                                a.Add(Child(it.Object.ObjectId.Value, true, st.Key, at++));
                            }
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

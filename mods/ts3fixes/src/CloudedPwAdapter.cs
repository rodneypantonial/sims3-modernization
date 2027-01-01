#if TS3_PAGEWRITER
// Game side of our own page writer's adapter (CloudedPwAdapterCore.cs). Switch cloudedownpage / kCloudedOwnPage, 0 as shipped.
// Shadow run (cloudedownpageshadow, 0 as shipped): EA's page is used, ours only goes to a file.
using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        delegate string PwGateAsk();

        // what RcOutIter knows about the lot at the end of its frozen steps
        sealed class PwLot { public Lot Lot; public List<ulong> Vector; public Dictionary<ulong, int> Kinds; public PwGateAsk Gates, Release, Confirm; public PwRecordAsk Record; public PwRowIn Rows; public RcSlice Slice; }
        delegate RcSlice PwRecordAsk();          // reads only
        delegate void PwRowIn(RcSlice s);        // our row is in: the rest of the record and its side effects

        sealed class PwPort : IPwPort
        {
            public PwLot L;
            public bool Shadow;   // the port of the shadow run: no gate, no row, no swap
            public long Live, LastUs;
            readonly Dictionary<ulong, RcSlice> mOut = new Dictionary<ulong, RcSlice>();   // swapped, not finished: a booking is asked again in a later take
            PwGameWorld mWorld;
            readonly Dictionary<ulong, long> mUnbooked = new Dictionary<ulong, long>();   // a booking of it threw: wall clock at the first throw (Live stands still while paused or saving)
            public void Whole(ulong lot) { mOut.Remove(lot); mUnbooked.Remove(lot); }   // paged in: nothing is left to book
            public void WorldGone() { mUnbooked.Clear(); mTold.Clear(); if (mRec != null) mRec.Close(); if (mWorld != null) mWorld.Named = null; mWorld = null; L = null; mOut.Clear(); }   // a load abort calls no closer

            public long LiveMs() { return Live / 1000; }
            public long NowUs() { return CbNowUs(); }
            public bool Exempt(ulong lot) { Lot l = LotManager.GetLot(lot); return l == null || FarLotExempt(l); }   // not known = household
            public bool Gone(ulong lot) { Lot l = LotManager.GetLot(lot); return l == null || l.HasBeenDestroyed; }
            public bool Dirty(ulong lot) { return sFpoDirty.ContainsKey(lot); }

            public string Ready(ulong lot)
            {
                if (L == null || L.Lot == null || L.Lot.LotId != lot) return "no-lot";
                if (CloudedIc.Version() < PwNat.kIc) return PwNat.kOld;
                if (Shadow) return PwShadowArm(0) ? null : "shadow-native-missing";
                if (!PwNat.Ready()) return PwNat.kMissing;
                if (!PwPackNat.Ready()) return "pack-icalls-missing";
                return L.Record == null || L.Rows == null ? "no-drop-record" : null;
            }

            public IPwWorld World(ulong lot, PwSnapCount count) { PwGameWorld w = new PwGameWorld(); w.Lot = lot; w.Contexts = PwNat.TaskCtx; w.Records = delegate { return count(); }; w.Named = mRecGame.NamedStatics; ulong[] ids = PageIds(lot); w.States = delegate { return PwCheckCore.TaskStatesOf(w, ids); }; w.Kinds = L.Kinds; return mWorld = w; }
            public object BaseRecord(ulong lot) { return L.Lot; }
            public ulong[] PageIds(ulong lot) { return L.Vector.ToArray(); }

            // ids[from..from+n); states, when given, gets the type and context count of each for the seal
            public PwScript[] Scripts(ulong lot, ulong[] ids, int from, int n, object[] states)
            {
                List<PwScript> all = new List<PwScript>();
                for (int i = from; i < from + n; i++)
                {
                    ulong id = ids[i];
                    GameObject g = RcObj(id);
                    if (g == null) return null;
                    string x = g.GetScriptExecuteType().ToString();
                    int ctx = PwNat.TaskCtx(new ulong[] { id });
                    if (states != null) { states[2 * i] = x; states[2 * i + 1] = ctx; }
                    if (ctx == 0 && (x == "None" || x == "InitFailed")) continue;
                    Type t = g.GetType();
                    PwScript s = new PwScript();
                    s.Id = id; s.Class = t.FullName; s.Assembly = t.Assembly.GetName().Name; s.Base = t.BaseType == null ? "-" : t.BaseType.FullName; s.Script = x;
                    s.Ea = s.Assembly.StartsWith("Sims3GameplaySystems") || s.Assembly.StartsWith("Sims3GameplayObjects") || s.Assembly.StartsWith("Sims3StoreObjects");
                    s.Reason = ctx < 0 ? "context-unknown" : ctx > 0 ? "context" : "execute-type";
                    all.Add(s);
                }
                return all.ToArray();
            }

            public int Doors(ulong lot, byte[] into) { return PwDoorsNat.Take(lot, into); }
            public bool IsDoor(ulong id) { return RcObj(id) is Sims3.Gameplay.Abstracts.Door; }
            // lot entry +0x18 (byte 8) is the calculated door, +0x1C (byte 16) the override (lotfd.cpp LtFrontDoor)
            public ulong EaDoor(ulong lot, int at) { return Sims3.SimIFace.World.GetLotFrontDoor(lot, at == 8 ? Sims3.SimIFace.eFrontDoorType.kFrontDoorTypeCalculated : Sims3.SimIFace.eFrontDoorType.kFrontDoorTypeOverride).Value; }
            public int NatOpen(ulong lot)
            {
                if (Shadow) return Rec().Trapped(delegate { return PwShadowOpen(lot); }, false);
                return Rec().Trapped(delegate { return PwNat.Open(lot); }, false);
            }
            public int NatStart(ulong[] ids) { return Rec().Trapped(delegate { return PwNat.Start(ids); }, false); }
            public void ProvenPass() { mEa.Fresh(); }
            public bool Proven(Type t)
            {
                if (mKeep == null) { int e = CloudedIc.Edition(); mKeep = new PwKeep(e == 1 ? PwKeepList.Steam167 : e == 2 ? PwKeepList.Ea169 : null); }   // retail 1.67: no table
                return mKeep.Proven(t) && mEa.From(t);
            }
            PwKeep mKeep;
            // every assembly the two lists name a type of (1.69 and 1.67); the store objects by name, no reference to them here
            readonly PwEaTypes mEa = new PwEaTypes("Sims3StoreObjects", typeof(object).Assembly, typeof(Stack<object>).Assembly, typeof(ScriptCore.TaskContext).Assembly,
                typeof(Sims3.SimIFace.ObjectGuid).Assembly, typeof(Sims3.UI.StyledNotification).Assembly, typeof(GameObject).Assembly, typeof(Sims3.Gameplay.Objects.Appliances.Clothesline).Assembly);
            public int NatSlice()
            {
                int rc = -100;   // our writer is gone: no EA writer in play
                return mRec != null && mRec.Run(delegate { rc = PwNat.Slice(RecloudCore.kSliceBudgetUs); }) ? rc : -100;   // a refused write names the native step
            }
            public int EaQueued() { return PwRecGame.EaQueued(); }
            public bool NatHand(int take, ulong lot, byte[] doors)
            {
                if (mRec == null || mRec.Page == null) return false;
                List<string> census = RcCensus(lot, null);   // L.Vector is the drop list of the caller
                return PwNat.Hand(take, mRec.Page, doors, census.Count, RecloudCore.Hash(census));
            }
            public int NatSeal(int take) { return Rec().Trapped(delegate { return PwNat.Seal(take); }, Shadow || kSealCounted); }
            public void NatClose() { PwNat.Abort(); }
            // the native seal counts no objects yet (pw-wp1-1231, -22): its session step stays unchecked, so it is refused
            const bool kSealCounted = false;
            readonly PwRecGame mRecGame = new PwRecGame();
            PwRec Rec() { mRecGame.Shadow = Shadow; return mRec ?? (mRec = new PwRec(mRecGame, PwRecGame.Get, PwRecGame.Set, CbNowUs)); }
            PwRec mRec;
            public string RecOpen(ulong lot, RwsHasher hash)
            {
                mRecGame.Lot = lot; mRecGame.Kinds = L.Kinds;
                return Rec().Open(hash);
            }
            public bool RecStep(out string refused) { return mRec.Step(RecloudCore.kSliceBudgetUs, out refused); }
            public string RecSeal(ulong lot) { return mRec.Seal(kSealBudgetUs); }
            public string RecStale(ulong lot) { return mRec.Stale(kSealBudgetUs); }
            const long kSealBudgetUs = 50000;   // one step of the rehash or of the statics compare
            public int RecCount() { return mRec == null ? -1 : mRec.Count; }
            public void RecClose() { if (mRec != null) mRec.Close(); }
            public void FreeBuffers() { PwNat.Abort(); }   // asked only for a sealed page that was not posted: it is given up
            public bool PackPost(int take) { return PwPackNat.Post(take); }
            public int PackPoll(int take, out int bytes) { return PwPackNat.Poll(take, out bytes); }
            public void PackCancel(int take) { PwPackNat.Cancel(take); }
            public string Gates(ulong lot) { return Shadow ? null : L.Gates(); }
            public string Release(ulong lot) { return L.Release(); }
            // before the swap, in the same call as the final check that follows: the drop record, reads only
            public string ConfirmGate(ulong lot)
            {
                L.Slice = null;
                string no = L.Confirm();
                if (no != null) return no;
                // the entry a booking needs is made here too: no memory for it refuses the take while the lot is still loaded
                try { RcSlice s = L.Record(); s.Rec = RcLotOf(s); L.Slice = s; } catch (Exception x) { DiagLine("pw-own drop record threw " + x.GetType().Name + ": " + x.Message); return "drop-record-threw"; }
                return null;
            }

            public bool Swap(int take, ulong lot, PwSnapshot snap)
            {
                RcSlice s = L.Slice;
                if (s == null) return false;
                // a child moved between the plan and Hold passes the check with its new parent while the record has the old one
                foreach (RcKept k in s.Kept)
                    if (!PwCheckCore.HasKid(snap, k.Container, k.Item.ObjectId.Value, k.Kind == RecloudCore.kKeptInventory, k.Slot))
                    {
                        DiagLine("pw-own refused lot=0x" + lot.ToString("X16") + ": kept moved id=" + k.Item.ObjectId.Value.ToString("X16"));
                        return false;
                    }
                mUnbooked.Remove(lot);
                mOut[lot] = s;   // before the row: once it is in, only the end of the drop or a booking lets go of the lot
                try
                {
                    if (!PwPackNat.Row(take, lot)) throw new InvalidOperationException("row refused");
                    L.Rows(s);
                    // Detach is a later call: it compares the lot and the kept objects with these first
                    s.GapKept = RcLayout(s.Kept); s.GapTimers = AcStamp(s.Lot, s.Drop); s.GapIds = RcGapIds(s);   // the Global timers are still held from the freeze; a null stamp cancels at the detach
                }
                catch (Exception x)
                {
                    if (!LotOut(lot)) { mOut.Remove(lot); return false; }
                    // the row is in, whatever the native side answered: booked out, Detach answers failed and HalfOut books again
                    sRcDamaged = true; L.Slice = null;
                    if (s.Vector == null) s.Vector = s.All;   // threw before RcDropRecord: the booking reads it
                    DiagLine("pw-own drop record lot=0x" + lot.ToString("X16") + " FAIL " + x.GetType().Name + ": " + x.Message);
                    try { RcDropThrew(s, x); } catch (Exception y) { DiagLine("pw-own booking threw " + y.GetType().Name + ": " + y.Message); }
                }
                return true;
            }

            public int Detach(ulong lot)
            {
                if (L.Slice == null) return -1;
                if (RcSliceDetach(L.Slice)) return 1;
                mOut.Remove(lot);   // cancelled: the lot stayed in (or RcGapCancel booked it), no half-out drop for it
                return 0;
            }

            public int Drop(ulong lot, bool now)
            {
                if (L.Slice == null) return -1;
                if (!RcSliceTick(L.Slice, now ? long.MaxValue : RecloudCore.kSliceBudgetUs)) return 0;
                RcSliceEnd(L.Slice); mOut.Remove(lot);
                return 1;
            }

            public bool HalfOut(ulong lot)
            {
                RcSlice s;
                // not swapped, or its detach was cancelled: in with no row, or booked by RcGapCancel. Nothing to book
                if (!mOut.TryGetValue(lot, out s)) return !LotOut(lot) || RcIsOut(lot);
                try { RcDropThrew(s, new InvalidOperationException("own page: half out")); }
                catch (Exception) { if (!mUnbooked.ContainsKey(lot)) mUnbooked[lot] = CbNowUs(); throw; }   // still owed (no writer, save warning), tried again
                mOut.Remove(lot);
                return true;
            }

            public bool OutOfPlay() { return false; }   // no known state is wired: EA's writer is never taken
            public PwEvent Compare(int take, out string cause) { cause = null; return PwEvent.Unknown; }   // shadow is not wired: nothing may count as equal
            public PwFacts Facts(ulong lot) { PwFacts f = new PwFacts(); f.Objects = L.Vector.Count; return f; }
            public void Tasks(ulong lot, out int ctx, out int ended) { ctx = ended = -1; }
            public void Reattach(ulong lot) { CiReattach(lot); }
            public int IdsHeld(ulong lot) { List<CloudedIdentityCore.Ref> r; return (sCiOut.TryGetValue(lot, out r) ? r.Count : 0) + (CiUrnsHeld(lot) ? 1 : 0); }
            public long IdsLost() { return sCiDangling + sCiUrnDangling; }
            public bool Dropping(ulong lot) { return mOut.ContainsKey(lot); }
            // a throw after the sRcLots entry stops no page-in; without the entry nothing checks the dropped handles or puts the kept objects back
            public bool Blocks(ulong lot) { return Dropping(lot) && !(mUnbooked.ContainsKey(lot) && RcIsOut(lot)); }
            // past the limit no trip and no other lot's page-in waits for this one. It still does not bind: that could lose the kept objects.
            // Its page row stays, a full copy, and the booking is tried again (PayHalf); once it is in, the lot pages in as usual
            public bool Stuck(ulong lot) { long t; return mUnbooked.TryGetValue(lot, out t) && CbNowUs() - t >= RecloudCore.kDropStuckUs && Blocks(lot); }
            readonly Dictionary<ulong, bool> mTold = new Dictionary<ulong, bool>();   // once per lot in a world session
            public void StuckTell()
            {
                if (mUnbooked.Count == 0) return;
                foreach (ulong lot in new List<ulong>(mUnbooked.Keys))
                    if (!mTold.ContainsKey(lot) && Stuck(lot)) { mTold[lot] = true; SgNotice("This lot cannot be shown yet: " + SgOne(lot) + ". Its contents are kept. The mod keeps trying; you can play on."); }
            }
            public bool LotOut(ulong lot) { return CbIndex(lot) >= 0; }
            public void Log(string line) { DiagLine(line); }
        }

        const int kPwShadowArmed = 0x50575348, kPwShadowStop = -30;
        // Mark op 28: arms the next PwNatOpen as a shadow one for up to pairs pairs; 0 asks and disarms. An older native answers otherwise.
        static bool PwShadowArm(int pairs) { return CloudedIc.Mark(28, 0, 0, (uint)pairs, 0, 0, 0) == kPwShadowArmed; }
        static int PwShadowOpen(ulong lot)
        {
            int max = Instantiator.kCloudedOwnPageShadowPairs;
            if (max <= 0) return kPwShadowStop;   // 0 would disarm: a normal open with EA's page name
            try { return PwShadowArm(max) ? PwNat.Open(lot) : -1; }
            finally { PwShadowArm(0); }
        }

        static PwPort sPwShadowPort;
        static PwShadow sPwShadow;
        static bool sPwShadowSaid;

        static bool PwShadowOn()
        {
            try
            {
            if (!ShortcutOn("cloudedownpageshadow")) return false;   // off: no native call
            if (!sPwShadowSaid) { sPwShadowSaid = true; DiagLine("pw-shadow switch cloudedownpageshadow=1 cloudedownpage=" + (ShortcutOn("cloudedownpage") ? 1 : 0) + " native=" + (PwShadowArm(0) ? 1 : 0) + " ic=" + CloudedIc.Version() + " need=" + PwNat.kIc + " pairs=" + Instantiator.kCloudedOwnPageShadowPairs); }
            return !ShortcutOn("cloudedownpage");
            }
            catch (Sims3.SimIFace.ResetException) { throw; }
            catch (Exception x) { DiagLine("pw-shadow switch threw " + x.GetType().Name); return false; }
        }

        // after EA's page is written, before the drop record. Only a ResetException gets out.
        static void PwShadowRun(Lot lot, List<ulong> vector, Dictionary<ulong, int> kinds, bool partial)
        {
            try
            {
                if (sPwShadow == null) { sPwShadowPort = new PwPort(); sPwShadowPort.Shadow = true; sPwShadow = new PwShadow(sPwShadowPort); }
                if (!sPwShadow.Pending) { PwLot l = new PwLot(); l.Lot = lot; l.Vector = vector; l.Kinds = kinds; sPwShadowPort.L = l; }
                sPwShadow.BoundUs = Instantiator.kCloudedOwnPageShadowMs * 1000L;
                sPwShadow.Run(lot.LotId, partial);
            }
            catch (Sims3.SimIFace.ResetException) { throw; }
            catch (Exception x) { DiagLine("pw-shadow threw " + x.GetType().Name + ": " + x.Message); }
        }

        static void PwShadowTick() { if (sPwShadow != null) sPwShadow.Tick(); }

        static PwPort sPwPort;
        static PwPlay sPwPlay;
        static bool sPwSaid;

        static bool PwOn()
        {
            bool on = ShortcutOn("cloudedownpage");
            if (!sPwSaid) { sPwSaid = true; DiagLine("pw-own switch cloudedownpage=" + (on ? 1 : 0) + (on ? " native=" + (PwNat.Ready() ? 1 : 0) + " pack=" + (PwPackNat.Ready() ? 1 : 0) : "") + " ic=" + CloudedIc.Version() + " need=" + PwNat.kIc); }
            return on;
        }

        // null: the take runs, PwStep until it is false
        static string PwBegin(PwLot l)
        {
            if (sPwPlay == null) { sPwPort = new PwPort(); sPwPlay = new PwPlay(sPwPort); }
            if (sPwPlay.Open) return "busy";
            sPwPort.L = l;
            return sPwPlay.Begin(l.Lot.LotId);
        }

        // sPwPlay first: with the switch never on RcOut asks nothing and no switch line is logged
        static long PwWaitMs(ulong id) { return sPwPlay != null && PwOn() ? sPwPlay.HoldMs(id) : 0; }
        // no: what PwBegin answered. A reader's cancel from inside this step ends the freeze: no writer then
        static bool PwToEa(ulong id, string no) { return sFpoCancelWhy == null && sPwPlay.ToEa(id, no); }
        // from the swap to the end of the drop or its booking: the lot is out, and neither sRcSlice nor sRcLots says so yet
        static bool PwDropping(ulong lot) { return sPwPort != null && sPwPort.Dropping(lot); }
        // the page-in gates and the trip wait: until the lot is booked; PwStuck ends the wait of the others
        static bool PwBlocks(ulong lot) { return sPwPort != null && sPwPort.Blocks(lot); }
        static bool PwStuck(ulong lot) { return sPwPort != null && sPwPort.Stuck(lot); }
        static void PwStuckTell()
        {
            if (sPwPort == null) return;
            try { sPwPort.StuckTell(); }
            catch (Sims3.SimIFace.ResetException) { throw; }
            catch (Exception x) { DiagLine("pw-own stuck notice threw " + x.GetType().Name); }
        }
        static bool PwBroken(ulong lot) { return sPwPlay != null && sPwPlay.Broken(lot); }
        static void PwWhole(ulong lot) { if (sPwPlay != null) sPwPlay.Whole(lot); if (sPwPort != null) sPwPort.Whole(lot); }
        // in but short (-21), row gone: nothing is left to book, and the take core keeps what it owes (not whole)
        static void PwInShort(ulong lot) { if (sPwPort != null && !sPwPort.LotOut(lot)) sPwPort.Whole(lot); }
        static bool PwFlush(ulong lot)
        {
            if (sPwPlay == null || !sPwPlay.Flush(lot)) return false;
            RecloudCore.NoteFlush(sRcFlushedAt, lot, CbNowUs());
            return true;
        }

        // a save or trip: every take ends, what is owed is paid, the rest is counted for the warning
        static partial void PwSavePass(bool travel, ref int broken)
        {
            if (sPwPlay == null) return;
            PwLeave(0, travel ? "travel" : "save");
            broken = sPwPlay.Run.Owed + sPwPlay.Run.HalfOwed;
        }

        static partial void PwSaveLost(ref int lost) { if (sPwPlay != null) lost = sPwPlay.TakeLost(); }

        static bool PwStep() { sPwPlay.Step(); return sPwPlay.Open; }

        // every step in which the game runs: not paused, no save. Outside a take it pays what an earlier one owes.
        static void PwTick()
        {
            if (sPwPlay == null) return;
            long now = CbNowUs();
            sPwPort.Live += Math.Max(0, Math.Min(now - sPwPort.LastUs, 100000));
            sPwPort.LastUs = now;
            if (!sPwPlay.Open) sPwPlay.Step();
        }

        // every way out of the frozen steps; after a take that ended it does nothing
        static void PwLeave(ulong id, string why)
        {
            if (sPwPlay == null) return;
            if (why == "save" || why == "travel")   // every lot, also with no take open: ids and bookings owed from before are paid first
            {
                sPwPlay.Abort(0, why == "save" ? PwEvent.Save : PwEvent.Travel, why);
                if (sPwPlay.Run.Owed + sPwPlay.Run.HalfOwed > 0) DiagLine("pw-own owed at " + why + " ids=" + sPwPlay.Run.Owed + " half=" + sPwPlay.Run.HalfOwed);
                return;
            }
            if (!sPwPlay.Open) return;
            if (why == "frozen-timeout" && sPwPlay.Expire(why)) return;
            PwEvent e = why == "household" ? PwEvent.Household
                : why == "quit" ? PwEvent.Quit : why == "lot-gone" ? PwEvent.LotGone : PwEvent.Arrive;
            sPwPlay.Abort(id, e, why ?? "cancelled");
        }

        // never stops the page-in
        static void PwPageIn() { if (sPwPlay != null) try { sPwPlay.PageIn(); } catch (Exception x) { DiagLine("pw-own page-in " + x.GetType().Name); } }

        static void PwWorldLoad() { if (sPwPlay != null) sPwPlay.Abort(0, PwEvent.Load, "load"); if (sPwPort != null) sPwPort.WorldGone(); if (sPwShadow != null) { sPwShadow.WorldLoad(); sPwShadowPort.WorldGone(); } }
    }
}
#endif

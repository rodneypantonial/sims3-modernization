using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

// node tools/harness/gate-check.ts --run-mutants mods/ts3fixes/src/CloudedSaveGuard.cs --check "node tools/selftest/saveguard/run.ts"
// mutant: ["guard off lists plain rows", "if (sSgOff ? def : ", "if ("]
// mutant: ["carried lot listed as out", "sCarry.ContainsKey(id), def", "false, def"]
// mutant: ["no retry", "while (CloudedCore.SaveRetry(left,", "while (false && CloudedCore.SaveRetry(left,"]
// mutant: ["retry keeps the old count", "left = SgOut().Count; tries++;", "tries++;"]
// mutant: ["one way to page in only", "sRcLots.ContainsKey(id) && tries % 2 == 0", "sRcLots.ContainsKey(id)"]
// mutant: ["retried lot not noted for re-cloud", "paged.Add(id);", ""]
// mutant: ["judged outside a save", "if (!sSaveBarrier || ", "if ("]
// mutant: ["refill row judged", "(k.Flags & CloudedCore.kFlagRefill) != 0 || ", ""]
// mutant: ["pending check not judged", "foreach (CbCheck k in sCbChecks) if", "foreach (CbCheck k in new List<CbCheck>()) if"]
// mutant: ["unreadable lot is written", "catch (Exception x) { bad = true;", "catch (Exception x) { bad = false;"]
// mutant: ["household lot refused", "bool hh = CarryExempt(LotManager.GetLot(e.Id));", "bool hh = false;"]
// mutant: ["travel refused", "Refuses(bad, travel, hh,", "Refuses(bad, false, hh,"]
// mutant: ["last lot decides alone", "refuse |= r;", "refuse = r;"]
// mutant: ["healed lot stays refused", "if (!bad) { sSgShort.RemoveAt(i); sSgAsked.Remove(e.Id); continue; }", "if (!bad) { }"]
// mutant: ["guard off still refuses", "if (sSgOff) return false;", ""]
// mutant: ["mark of another source used", "CloudedCore.ClassCensus(cls) == k.C", "true"]
// mutant: ["mark never used", "CloudedCore.ClassCensus(cls) == k.C", "false"]
// mutant: ["saved census of a re-cloud row not used", "if (sSgSaved != null && sSgSaved.TryGetValue(k.Id, out src)) return src;", ""]
// mutant: ["later loss refuses", "StillLost(lost, e.Lost)", "StillLost(lost, null)"]
// mutant: ["merged trees lost", "List<ulong> gone = CbTreeMergedIds(e.Id, want, ids, new List<ulong>());", "List<ulong> gone = new List<ulong>();"]
// mutant: ["station pieces lost", "gone.AddRange(drop);", ""]
// mutant: ["refused station rule used", "CbStationsNow(e.Id, want, ids, drop) != null", "CbStationsNow(e.Id, want, ids, drop) != drop"]
// mutant: ["boat objects hide or count", "if (sail != null) { src", "if (false) { src"]
// mutant: ["kept set piece not counted", "n += Math.Max(0, SgKeptPieces(e.Id) - paired);", ""]
// mutant: ["paired set piece counted twice", "SgKeptPieces(e.Id) - paired", "SgKeptPieces(e.Id)"]
// mutant: ["waiting check without the pass delta", "CwtPassAdjust(e.Id, st, true);", ""]
// mutant: ["the guard's look takes the pass delta", "CwtPassAdjust(e.Id, st, true);", "CwtPassAdjust(e.Id, st, false);"]
// mutant: ["waiting check without the merged trees", "CbPageInTreeMerged(e.Id, st);", ""]
// mutant: ["waiting check without what a Sim took", "CbLeftDuringWait(e.Id, st);", ""]
// mutant: ["CbFinish's state adjusted twice", "if (st == null)", "if (true)"]
// mutant: ["retry does not refresh the save gate", "SbAlive();   // the retry", "// the retry"]
// mutant: ["every save is the first", "if (!sCarryRedo) sSgSave++;", ""]
// mutant: ["the redo counts as the next save", "if (!sCarryRedo) sSgSave++;", "sSgSave++;"]
// mutant: ["asked in this save counts as asked", "asked < sSgSave", "asked <= sSgSave"]
// mutant: ["a refusal is not remembered", "if (r && !sSgAsked.ContainsKey(e.Id)) sSgAsked[e.Id] = sSgSave;", ""]
// mutant: ["a lot that was only logged counts as asked", "if (r && !sSgAsked", "if (!sSgAsked"]
// mutant: ["the setting is not read", "hh, before, Instantiator.kCloudedSaveRefuseShort", "hh, before, false"]
// mutant: ["a later save is silent", "PatchCounters()[9333]++;", "if (before) continue; PatchCounters()[9333]++;"]
// mutant: ["healed lot still counts as asked", "sSgShort.RemoveAt(i); sSgAsked.Remove(e.Id); continue;", "sSgShort.RemoveAt(i); continue;"]
// mutant: ["healthy page-in drops an unasked loss", "if (!sSgAsked.ContainsKey(id) || ", "if ("]
// mutant: ["healthy page-in keeps an asked loss", "SgHealthy(k.Id); return;", "return;"]
// mutant: ["cleared lot still counts as asked", "sSgAsked.Remove(id);", ""]
// mutant: ["old entry beside the new one", "sSgShort.RemoveAll(o => o.Id == k.Id);", ""]
// mutant: ["short lots kept over a world quit", "sSgShort.Clear(); ", ""]
// mutant: ["asked lots kept over a world quit", "sSgAsked.Clear(); ", ""]
// mutant: ["no setting line", "ShortcutLog(s); DiagLine(s);", ""]
// mutant: ["no load line", "if (ScOn()) return;", "return;"]
// mutant: ["load line always", "if (ScOn()) return;", ""]
namespace Ts3Fixes
{
    // Save guard (docs/handoff/save-empty-lot-1212.md): always on with clouding, no player switch. A normal save is refused as long as a
    // lot is out (its content exists only as our page). A short lot (its page-in lost objects) refuses the first save only; later saves
    // write it, log it and count it, unless kCloudedSaveRefuseShort (test builds). Rules: CloudedSaveGuardCore.
    public static partial class Fixes
    {
        static bool sSgOff, sSgFailIn;   // harness only (saveguard-off / -fail), cleared by saveguard-on; every save logs them
        static int sSgT0;
        // Source = census lines of the page-in's source, null = only the object count N is known; Lost = what was lost at the first look
        sealed class SgEntry { public CbCheck K; public ulong Id; public List<string> Source, Lost; public string What; }
        static readonly List<SgEntry> sSgShort = new List<SgEntry>();   // stays over saves, until the lot is whole again or the world quits
        static Dictionary<ulong, List<string>> sSgSaved;   // sRcSaved as it was before this save

        static readonly Dictionary<ulong, int> sSgAsked = new Dictionary<ulong, int>();   // short lot -> the save that was first refused for it
        static int sSgSave;   // number of this save; the second write of a failed save keeps it

        static void SgShortReset() { sSgShort.Clear(); sSgAsked.Clear(); }

        static void SgBegin()
        {
            sSgT0 = 0;
            if (!sCarryRedo) sSgSave++;
            if (sSgOff || sSgFailIn) { string l = "save-guard: TEST MODE" + (sSgOff ? " guard off" : "") + (sSgFailIn ? " page-ins refused" : ""); ShortcutLog(l); DiagLine(l); }
        }

        // at every world load: the setting, and loud: without save-complete a born or re-clouded lot is never paged in for the save
        static void SgLoadLine()
        {
            if (!ShortcutOn("cloudedborn")) return;
            string s = "save-guard: kCloudedSaveRefuseShort=" + (Instantiator.kCloudedSaveRefuseShort ? "1 (short lot: every save refused)" : "0 (short lot: refused once, then written)");
            ShortcutLog(s); DiagLine(s);
            if (ScOn()) return;
            string l = "save-guard: ERROR kCloudedSaveComplete is OFF: lots that are clouded at a save are not paged in, the save is not complete without this mod. Set it to True.";
            ShortcutLog(l); DiagLine(l);
        }

        // the lots EA would write without their objects (saveguard-off: deferred ones only, the rule before 1212)
        static List<ulong> SgOut()
        {
            List<ulong> r = new List<ulong>();
            if (!CslNative()) return r;
            for (int i = 0; i < CloudedIc.Count(); i++)
            {
                ulong id = CloudedIc.Id(i);
                bool def = CslDeferred(id);
                if (sSgOff ? def : CloudedSaveGuardCore.Out(sCarry.ContainsKey(id), def, CloudedIc.PagedState(Lo(id), Hi(id)), ScOn())) r.Add(id);
            }
            return r;
        }

        // pages in every lot still out until none is left or the ceiling. The flush wait (RecloudCore.kFlushSettleUs) is waited out here,
        // with frames (Sleep(0)): the game finishes a drop's destroys between frames. Returns the lots paged in.
        static int SgRetry(bool travel, List<ulong> paged)
        {
            int n0 = SgOut().Count, left = n0, tries = 0;
            if (n0 == 0) return 0;
            if (sSgT0 == 0) sSgT0 = System.Environment.TickCount | 1;
            while (CloudedCore.SaveRetry(left, travel, unchecked(System.Environment.TickCount - sSgT0)))
            {
                SbAlive();   // the retry can take 30 s, the gate must not look left
                long w0 = CbNowUs();
                while (CbNowUs() - w0 < 50000) { try { Simulator.Sleep(0); } catch (Exception) { } }   // not in a task: wall time only
                foreach (ulong id in SgOut())
                {
                    try
                    {
                        if (sRcLots.ContainsKey(id) && tries % 2 == 0) RcSavePageInLot(id);   // with its keep census
                        else CbPageIn(id, "savecomplete");   // last-try rules (CbClearEnsure)
                        if (CbIndex(id) < 0 && ScOn() && !paged.Contains(id)) paged.Add(id);
                    }
                    catch (Exception x) { ShortcutLog("save-guard: retry lot=0x" + id.ToString("X16") + " threw " + x.GetType().Name); }
                }
                left = SgOut().Count; tries++;
            }
            if (tries > 0) ShortcutLog("cloudedsaveload: save retry tries=" + tries + " left=" + left + " ms=" + unchecked(System.Environment.TickCount - sSgT0));
            return Math.Max(0, n0 - left);
        }

        // a page-in of this save is finished: its lot against its source, once. recloud = the lot's census at its re-cloud, null = a born or
        // deferred row with the check's state st. Never throws into the page-in: an unreadable lot is looked at again right before the write.
        static void SgJudge(CbCheck k, List<string> recloud, CbLotState st, int paired)
        {
            if (!sSaveBarrier || (k.Flags & CloudedCore.kFlagRefill) != 0 || sSgOff) return;   // refill: the old count is stale
            SgEntry e = new SgEntry();
            e.K = k; e.Id = k.Id;
            try
            {
                e.Source = recloud ?? SgSource(k);
                if (!SgIsShort(e, st, paired)) { SgHealthy(k.Id); return; }
                sSgShort.RemoveAll(o => o.Id == k.Id);   // the newest verdict; an unreadable lot is none, its entry comes beside the old one
            }
            catch (Exception x) { ShortcutLog("save-guard: judge lot=0x" + k.Id.ToString("X16") + " threw " + x.GetType().Name); }
            sSgShort.Add(e);
        }

        // a lot that is whole against its newest source. That source may already have the loss in it (lost in play, then re-clouded)
        static void SgHealthy(ulong id)
        {
            if (!sSgAsked.ContainsKey(id) || sSgShort.RemoveAll(e => e.Id == id) == 0) return;   // a loss nobody was asked about stays
            sSgAsked.Remove(id);
            string l = "save-guard: lot=0x" + id.ToString("X16") + " paged in whole, its earlier loss was asked and is dropped";
            ShortcutLog(l); DiagLine(l);
        }

        static List<string> SgSource(CbCheck k)
        {
            List<string> src, cls; List<ulong> ids; RcLot r;
            if (sRcLots.TryGetValue(k.Id, out r)) return r.Census;
            if (sSgSaved != null && sSgSaved.TryGetValue(k.Id, out src)) return src;   // a re-cloud row of the save, reloaded
            // the world mark is this row's source only when the census is the row's (a save-load deferred lot has its own)
            if (!sCbMarkIds.TryGetValue(k.Id, out ids) || !sCbMarkClasses.TryGetValue(k.Id, out cls) || ids.Count != cls.Count || !(CloudedCore.ClassCensus(cls) == k.C)) return null;
            src = new List<string>();
            for (int i = 0; i < ids.Count; i++) src.Add(RecloudCore.CensusLine(ids[i], cls[i]));
            return src;
        }

        static bool SgIsShort(SgEntry e, CbLotState st, int paired)
        {
            if (e.Source == null)
            {   // shortcut: a count hides a loss behind an extra object; the ids of a deferred lot exist only in native (g_clDefIdV, no icall)
                if (st == null)
                {   // the same corrections as CbFinish, in its order; CbSettleKept is left out, it moves objects
                    st = CbStateMk(LotManager.GetLot(e.Id), e.Id, null, null, CbCarryLedger(e.Id));
                    CwtPassAdjust(e.Id, st, true);
                    CbPageInTreeMerged(e.Id, st);
                    CbLeftDuringWait(e.Id, st);
                }
                int n = st.Count;
                n += Math.Max(0, SgKeptPieces(e.Id) - paired);
                e.What = "objects=" + n + " source=" + e.K.N;
                return CloudedSaveGuardCore.Lower(n, e.K.N);
            }
            List<ulong> ids = new List<ulong>();
            List<string> src = e.Source, live = RcCensus(e.Id, ids);
            Dictionary<ulong, bool> sail = HsSkip(e.Id);   // kept and visiting boat objects are out of every compare
            if (sail != null) { src = RecloudCore.WithoutIds(src, sail); live = RecloudCore.WithoutIds(live, sail); }
            List<string> lost = CloudedSaveGuardCore.Lost(src, ids, live, new List<ulong>(), SgValid);
            if (lost.Count > 0)
            {   // what EA itself removed: merged trees, reassembled stations
                List<ulong> want = new List<ulong>(), drop = new List<ulong>();
                ulong id;
                foreach (string s in src) if (CloudedSaveGuardCore.Id(s, out id)) want.Add(id);
                List<ulong> gone = CbTreeMergedIds(e.Id, want, ids, new List<ulong>());
                if (CbStationsNow(e.Id, want, ids, drop) != null) gone.AddRange(drop);
                lost = CloudedSaveGuardCore.Lost(src, ids, live, gone, SgValid);
            }
            e.Lost = lost = CloudedSaveGuardCore.StillLost(lost, e.Lost);
            e.What = "lost=" + lost.Count + " source=" + src.Count + " first " + string.Join(",", lost.GetRange(0, Math.Min(8, lost.Count)).ToArray());
            return lost.Count > 0;
        }

        static bool SgValid(ulong id) { return Sims3.SimIFace.Objects.IsValid(new ObjectGuid(id)); }

        // script-made MovieSetPieces kept on the lot are not in the state's count, the source counted the piece they replaced
        static int SgKeptPieces(ulong id)
        {
            List<ObjectGuid> keep;
            int n = 0;
            if (sCbKept.TryGetValue(id, out keep))
                foreach (ObjectGuid o in keep) { GameObject g = GameObject.GetObject<GameObject>(o); if (g != null && !g.HasBeenDestroyed && g.GetType().FullName == CloudedCore.kMovieSetPiece) n++; }
            return n;
        }

        // right before EA's write: every lot found short, in this save or an earlier one, unless it is whole again by now. No page-in attempt
        // here: a short lot is in, its page is used up (a lot that is out gets its attempts in SgRetry). An unreadable lot counts as short.
        static bool SgRefuse(bool travel, string kind)
        {
            if (sSgOff) return false;
            foreach (CbCheck k in sCbChecks) if (!sSgShort.Exists(e => e.K == k)) SgJudge(k, null, null, 0);   // paged in, check still waiting
            bool refuse = false;
            for (int i = sSgShort.Count - 1; i >= 0; i--)
            {
                SgEntry e = sSgShort[i];
                bool bad;
                try { bad = SgIsShort(e, null, 0); }
                catch (Exception x) { bad = true; e.What = "unreadable (" + x.GetType().Name + ")"; }
                if (!bad) { sSgShort.RemoveAt(i); sSgAsked.Remove(e.Id); continue; }
                bool hh = CarryExempt(LotManager.GetLot(e.Id));
                int asked;
                bool before = sSgAsked.TryGetValue(e.Id, out asked) && asked < sSgSave;
                bool r = CloudedSaveGuardCore.Refuses(bad, travel, hh, before, Instantiator.kCloudedSaveRefuseShort);
                if (r && !sSgAsked.ContainsKey(e.Id)) sSgAsked[e.Id] = sSgSave;
                refuse |= r;
                PatchCounters()[9333]++;
                string l = "save-guard: lot=0x" + e.Id.ToString("X16") + " " + e.What + " kind=" + kind
                    + (travel ? " (travel: not refused)" : hh ? " (household or unknown scope: not refused)" : r ? " (save refused: EA keeps the old file)" : " (refused before: written as it is)");
                ShortcutLog(l); DiagLine(l);
            }
            return refuse;
        }

        static string SgOp(string op)
        {
            if (op == "saveguard-off") sSgOff = true;
            else if (op == "saveguard-fail") sSgFailIn = true;
            else if (op == "saveguard-on") sSgOff = sSgFailIn = false;
            else return "save-guard: unknown op " + op;
            string r = "save-guard: off=" + (sSgOff ? 1 : 0) + " fail=" + (sSgFailIn ? 1 : 0);
            DiagLine(r);
            return r;
        }
    }
}

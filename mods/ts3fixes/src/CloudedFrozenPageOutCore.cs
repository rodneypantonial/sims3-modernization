using System;
using System.Collections.Generic;
using System.Text;

namespace Ts3Fixes
{
    // docs/399 S1 (frozen re-cloud page-out): the pure parts, offline-tested (tools/selftest/frozenpageout). No game types.
    // The managed glue is CloudedFrozenPageOut.cs. Decided 12-09 (Rodney, docs/399 sec. 10): every recommended option.
    public static class FrozenPageOutCore
    {
        // what an interaction run / queued on an object of a lot does
        public const int kActNone = 0;     // not frozen (or the switch is off): today's behaviour
        public const int kActRefuse = 1;   // frozen lot, NPC actor: the insert / run is refused, autonomy picks again
        public const int kActFlush = 2;    // frozen lot, household / selected / unknown-scope actor: vanilla insert, the drop flushes first (the lot waits)

        public const long kCapUs = 30000000L;   // decision 4: freeze cap 30 s of sim-thread time
        public const int kLineMax = 480;        // the diag line cap (docs/370 sec. 114 point 1)

        // actor: 0 = NPC, 1 = household / selected / unknown scope (callers pass IsPlayerSim; a null or gone actor is unknown = 1)
        public static int InsertAct(bool on, bool frozen, bool actorPlayerScope)
        {
            if (!on || !frozen) return kActNone;
            return actorPlayerScope ? kActFlush : kActRefuse;
        }

        public static bool TimedOut(long t0Us, long nowUs) { return nowUs - t0Us > kCapUs; }

        // sim ticks the lot was frozen: what a cancel (and the end of the drop) shifts each lot timer by
        public static long ShiftTicks(long nowTicks, long freezeTicks) { return nowTicks > freezeTicks ? nowTicks - freezeTicks : 0; }

        // the time left of a carried alarm counts from the freeze moment, never from "now" (docs/399 sec. 4)
        public static long TimeLeft(long dueTicks, long freezeTicks, long nowTicks, bool frozen) { return dueTicks - (frozen ? freezeTicks : nowTicks); }

        // the clock the page-in catch-up counts from (RcLot.OutT)
        public static long OutClock(bool frozen, long freezeTicks, long nowTicks) { return frozen ? freezeTicks : nowTicks; }

        // the Hook A decision for the frozen lot's alarm manager: skip unless the lot became household scope (re-read on every call)
        public static bool SkipManager(bool frozen, bool thisLot, bool lotExempt) { return frozen && thisLot && !lotExempt; }

        public class EndResult
        {
            public bool Ok; public int Census, Dropped; public List<string> Lines = new List<string>();
            public List<ulong> Missing = new List<ulong>(), Extra = new List<ulong>();
        }

        // census set C against what is left on the lot after the drop (native object list): every census id must be gone
        // (destroyed set == census set) and nothing outside C may remain (an extra id = something changed on the frozen lot)
        public static EndResult EndCheck(ulong lot, ICollection<ulong> census, ICollection<ulong> leftOnLot)
        {
            EndResult r = new EndResult();
            Dictionary<ulong, bool> c = new Dictionary<ulong, bool>(), left = new Dictionary<ulong, bool>();   // the game's runtime has no HashSet
            foreach (ulong id in census) c[id] = true;
            foreach (ulong id in leftOnLot) left[id] = true;
            foreach (ulong id in c.Keys) if (left.ContainsKey(id)) r.Missing.Add(id);
            foreach (ulong id in left.Keys) if (!c.ContainsKey(id)) r.Extra.Add(id);
            r.Census = c.Count; r.Dropped = c.Count - r.Missing.Count;
            r.Ok = r.Missing.Count == 0 && r.Extra.Count == 0;
            string l = "lot=0x" + lot.ToString("X16"), counts = " census=" + r.Census + " dropped=" + r.Dropped;
            if (r.Ok) { r.Lines.Add("recloud: frozen-check " + l + counts + " ok"); return r; }
            string first = "recloud: FAIL frozen-check " + l + counts, cont = "recloud: FAIL frozen-check+ " + l;
            if (r.Missing.Count > 0) r.Lines.AddRange(Split(first, cont, "missing", r.Missing));
            if (r.Extra.Count > 0) r.Lines.AddRange(Split(r.Missing.Count > 0 ? cont : first, cont, "extra", r.Extra));
            return r;
        }

        // "<first> <name>=[id,id,...]" cut into lines under kLineMax; a continuation line starts <cont> and names "<name>+". Never cuts an id.
        public static List<string> Split(string first, string cont, string name, List<ulong> ids)
        {
            List<string> o = new List<string>();
            StringBuilder sb = new StringBuilder(first + " " + name + "=[");
            int n = 0;
            foreach (ulong id in ids)
            {
                string t = (n > 0 ? "," : "") + id.ToString("X16");
                if (n > 0 && sb.Length + t.Length + 1 > kLineMax) { o.Add(sb.Append(']').ToString()); sb = new StringBuilder(cont + " " + name + "+=["); n = 0; t = id.ToString("X16"); }
                sb.Append(t); n++;
            }
            o.Add(sb.Append(']').ToString());
            return o;
        }

        // "recloud: frozen done|cancel lot=0x.. step=<s> ms=<f> max-slice-ms=<f> why=<w>"
        public static string EndLine(bool cancel, ulong lot, string step, double ms, double maxSliceMs, string why)
        {
            return "recloud: frozen " + (cancel ? "cancel" : "done") + " lot=0x" + lot.ToString("X16") + " step=" + step + " ms=" + ms.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                + " max-slice-ms=" + maxSliceMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + (why != null ? " why=" + why : "");
        }

        public static string PathLine(ulong lot) { return "recloud: frozen path=dirty lot=0x" + lot.ToString("X16"); }   // S1: every lot takes the exact path (clean path = S5)
    }
}

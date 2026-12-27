// Pure part of SaveOwn.cs: no game types, so the selftest compiles it alone.
using System;
using System.Collections;
using System.Collections.Generic;

namespace Ts3Fixes
{
    public static class SaveOwnCore
    {
        public sealed class Taken
        {
            public IList List; public int At; public object Ours, Stand;   // Stand: what the file gets instead, or null
            public Predicate<object> Busy;
        }

        // Takes our entries out of one queue's list for the time of the write. ours: our types. busy: running or in transition,
        // left alone (the Sim's saved task stack holds it anyway, and the loaded task needs it in the queue). stand: the EA
        // interaction that takes its place in the file, or null to leave the entry out.
        public static void Out(IList list, Predicate<object> ours, Predicate<object> busy, Converter<object, object> stand, List<Taken> taken, ref int left)
        {
            for (int i = 0; i < list.Count; i++)
            {
                object o = list[i];
                if (o == null || !ours(o)) continue;
                // mutant: ["running entry taken", "if (busy(o)) { left++; continue; }", ""]
                if (busy(o)) { left++; continue; }
                Taken t = new Taken();
                t.List = list; t.At = i; t.Ours = o; t.Busy = busy;
                // mutant: ["a throwing stand-in keeps our entry", "catch (Exception) { t.Stand = null; }", "catch (Exception) { continue; }"]
                try { t.Stand = stand(o); } catch (Exception) { t.Stand = null; }
                if (t.Stand != null && ours(t.Stand)) t.Stand = null;
                if (t.Stand != null) list[i] = t.Stand;
                else { list.RemoveAt(i); i--; }
                taken.Add(t);
            }
        }

        // newest first, so each index means what it meant when it was recorded. A stand-in that moved, left or started since
        // is EA's now and stays as it is; returns how many of ours were not put back for that reason.
        public static int Back(List<Taken> taken)
        {
            int lost = 0;
            // mutant: ["restored oldest first", "for (int k = taken.Count - 1; k >= 0; k--)", "for (int k = 0; k < taken.Count; k++)"]
            for (int k = taken.Count - 1; k >= 0; k--)
            {
                Taken t = taken[k];
                if (t.Stand == null)
                {
                    if (!t.List.Contains(t.Ours)) t.List.Insert(Math.Min(t.At, t.List.Count), t.Ours);
                    continue;
                }
                // mutant: ["moved stand-in overwritten", "t.At >= t.List.Count || t.List[t.At] != t.Stand", "false"]
                // mutant: ["running stand-in overwritten", "|| t.Busy(t.Stand)", ""]
                if (t.At >= t.List.Count || t.List[t.At] != t.Stand || t.Busy(t.Stand)) { lost++; continue; }
                // mutant: ["stand-in left in the queue", "t.List[t.At] = t.Ours;", ""]
                t.List[t.At] = t.Ours;
            }
            taken.Clear();
            return lost;
        }
    }
}

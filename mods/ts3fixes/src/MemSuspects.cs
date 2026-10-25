using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Sims3.SimIFace;
using Sims3.UI;

namespace Ts3Fixes
{
    // docs/191 module 2 (ts3native [MemDiag] 0.36.74): managed leak-suspect counts for each "diag: mem" sample, read on the
    // sim thread and sent as one "memsus: k=v ..." line over the [UserDiag] text channel (UserDiag.cs DiagLine); ts3native
    // logs it as "diag: memsus #N <tag> ..." with the number of the diag: mem sample it answers. Counts only, no names.
    //   cc      UIManager.mCustomControlInstanceDict.Count (docs/193 L1: wrapped custom controls, removed only on dispose)
    //   ccIcon  ... of which CustomContentIcon (the catalogue badge icons)
    //   ppc     Route.PostPlanCallback invocation list (docs/192 #4: NRaas Overwatch StuckCheck adds one per load)
    //   etRef   ScriptCore.ExceptionTrap.OnLoadReference list (docs/192 #5: NRaas ErrorTrap's own ScriptCore; '-' without it)
    //   gsc     Responder.Instance GameStateChanging list (docs/192 #1: IPlaceableObject_Place adds, never removes)
    //   mapv    CameraController.OnCameraMapViewEnabledCallback list (docs/192 #1)
    //   wq wpl  World world-quit / object-placed-in-lot lists (docs/192 #2 store objects)
    //   ogs     LoadSaveManager ObjectGroupSaving list (docs/192 #2 WalkerClassic)
    //   smh     GameEntryMovingModel.SplitMergeHouseholdsComplete list (docs/192 #3 UniqueObjectSpawner)
    //   gcCnt   GC.CollectionCount(0) (managed view of ts3native's gcN; mem-report cross-checks the two at marks)
    //   rdMs    time this read took (ms)
    // Validation: with [MemDiag] SelfTest=1 ts3native asks (op 5) once per session for MemSusSelfTest: each counter must move
    // by exactly +1 when a known entry is added through the same field and back when the original is put back (a delegate
    // list gets its own first entry appended, then the original delegate object is restored; the dictionary gets one entry
    // under an unused key, then it is removed). Synchronous on the sim thread, no yield in between, so nothing else sees the
    // extra entry. A counter that passed has no suffix, '?' = not validated this session (field empty or self-test not run),
    // '!' = failed. Reads never write; the self-test writes and restores.
    public static partial class Fixes
    {
        static readonly string[] kSusKeys = { "cc", "ccIcon", "ppc", "etRef", "gsc", "mapv", "wq", "wpl", "ogs", "smh" };
        static readonly Dictionary<string, char> sSusMark = new Dictionary<string, char>();  // key -> 'v' passed, '!' failed
        static int sSusGen;
        static bool sSusSelfTestDone;
        const BindingFlags kSusStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        const BindingFlags kSusInst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // Called from Instantiator's world-load handler after DiagWorldLoad: with [MemDiag] on, one task per load polls
        // ts3native every 10 ticks (one GetOption2 call) and answers the wanted sample.
        public static void MemSusWorldLoad()
        {
            if (!DiagSend(3, 0)) return;  // no ts3native, [UserDiag] or [MemDiag] off: nothing to answer, no task
            int gen = ++sSusGen;
            Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(delegate
            {
                while (gen == sSusGen)
                {
                    try { MemSusPoll(); } catch (Exception) { }
                    Simulator.Sleep(10);
                }
            }));
        }

        // Answers a wanted sample now (also called by ts3agent's mem_mark / mem_gc right after the mark, so a mark's counts are
        // read before the agent's next step). Returns true when a line was sent.
        public static bool MemSusPoll()
        {
            if (!sSusSelfTestDone && DiagSend(5, 0)) { sSusSelfTestDone = true; MemSusSelfTest(); }
            if (sSusRetry.Count > 0) MemSusRetry();
            // ts3native 0.36.76 queues wanted samples (oldest first): answer all of them now, so a mark's own line is not
            // left to the next poll behind an older one (8 = native queue size; older ts3native answers one and stops)
            bool sent = false;
            for (int i = 0; i < 8 && DiagSend(4, 0); i++) sent |= DiagLine("memsus: " + MemSusLine());
            return sent;
        }

        static string MemSusLine()
        {
            StopWatch w = StopWatch.Create(StopWatch.TickStyles.Microseconds);
            w.Start();
            StringBuilder b = new StringBuilder();
            foreach (string k in kSusKeys)
            {
                int n = SusCount(k);
                char m;
                b.Append(b.Length > 0 ? " " : "").Append(k).Append('=').Append(n < 0 ? "-" : n.ToString());
                if (n >= 0) b.Append(!sSusMark.TryGetValue(k, out m) ? "?" : m == '!' ? "!" : "");
            }
            b.Append(" gcCnt=").Append(GC.CollectionCount(0));
            w.Stop();
            b.Append(" rdMs=").Append((w.GetElapsedTime() / 1000.0).ToString("0.00"));
            w.Dispose();
            return b.ToString();
        }

        // -1 = not readable here (mod absent, singleton not created, field renamed)
        static int SusCount(string key)
        {
            try
            {
                if (key == "cc" || key == "ccIcon")
                {
                    Dictionary<uint, WindowBase> d = SusDict();
                    if (d == null) return -1;
                    if (key == "cc") return d.Count;
                    int icons = 0;
                    foreach (WindowBase v in d.Values) if (v != null && v.GetType().Name == "CustomContentIcon") icons++;
                    return icons;
                }
                object target;
                FieldInfo f = SusField(key, out target);
                if (f == null) return -1;
                Delegate x = f.GetValue(target) as Delegate;
                return x == null ? 0 : x.GetInvocationList().Length;
            }
            catch (Exception) { return -1; }
        }

        static Dictionary<uint, WindowBase> SusDict()
        {
            FieldInfo f = typeof(UIManager).GetField("mCustomControlInstanceDict", kSusStatic);
            return f == null ? null : f.GetValue(null) as Dictionary<uint, WindowBase>;
        }

        static FieldInfo FieldUp(Type t, string name, BindingFlags b)  // a private backing field may sit in a base class
        {
            for (; t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, b | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        // The delegate field behind a counter, and its owner object (null for a static field).
        static FieldInfo SusField(string key, out object target)
        {
            target = null;
            switch (key)
            {
                case "ppc": return typeof(Sims3.SimIFace.Route).GetField("PostPlanCallback", kSusStatic);
                case "etRef":
                    {
                        Type t = Type.GetType("ScriptCore.ExceptionTrap, ScriptCore");  // only NRaas ErrorTrap's ScriptCore has it
                        return t == null ? null : t.GetField("OnLoadReference", kSusStatic);
                    }
                case "gsc":
                    target = Sims3.UI.Responder.Instance;
                    return target == null ? null : FieldUp(target.GetType(), "GameStateChanging", kSusInst);
                case "mapv": return typeof(CameraController).GetField("OnCameraMapViewEnabledCallback", kSusStatic);
                case "wq": return typeof(World).GetField("sOnWorldQuitEventHandler", kSusStatic);
                case "wpl": return typeof(World).GetField("sOnObjectPlacedInLotEventHandler", kSusStatic);
                case "ogs":
                    {
                        FieldInfo g = typeof(LoadSaveManager).GetField("gLoadSaveManager", kSusStatic);
                        target = g == null ? null : g.GetValue(null);
                        return target == null ? null : FieldUp(target.GetType(), "ObjectGroupSaving", kSusInst);
                    }
                case "smh": return typeof(Sims3.Gameplay.GameEntryMovingModel).GetField("SplitMergeHouseholdsComplete", kSusStatic);
            }
            return null;
        }

        // One known change per counter through the same field the reading uses: +1, then back to the start value.
        static void MemSusSelfTest()
        {
            List<string> pass = new List<string>(), fail = new List<string>(), skip = new List<string>();
            foreach (string k in kSusKeys)
            {
                string why;
                bool? ok = SusTestOne(k, out why);
                if (ok == null) { skip.Add(k + " (" + why + ")"); sSusRetry.Add(k); continue; }
                (ok.Value ? pass : fail).Add(k);
            }
            if (skip.Count > 0) DiagLine("memsus selftest not yet testable (stay '?', retried at each sample): " + string.Join(", ", skip.ToArray()));
            DiagLine(fail.Count > 0 ? "memsus selftest FAIL: " + string.Join(" ", fail.ToArray())
                                    : "memsus selftest PASS (" + string.Join(" ", pass.ToArray()) + ")");
        }

        // Counters that were empty or unreadable at the self-test (no ErrorTrap, no catalogue opened yet) are tested once they
        // have entries; a late result is its own "memsus selftest <key> ..." line.
        static readonly List<string> sSusRetry = new List<string>();
        static void MemSusRetry()
        {
            foreach (string k in sSusRetry.ToArray())
            {
                string why;
                if (SusTestOne(k, out why) != null) sSusRetry.Remove(k);
            }
        }

        static bool? SusTestOne(string k, out string why)
        {
            int up, back, start = SusCount(k);
            bool? ok = k == "cc" || k == "ccIcon" ? SusTestDict(k, start, out up, out back, out why) : SusTestDelegate(k, start, out up, out back, out why);
            if (ok == null) return null;
            sSusMark[k] = ok.Value ? 'v' : '!';
            DiagLine("memsus selftest " + k + " " + start + " -> " + up + " -> " + back + " (want +1, back) " + (ok.Value ? "ok" : "FAIL"));
            return ok;
        }

        // null = cannot be tested now (why says so)
        static bool? SusTestDelegate(string k, int start, out int up, out int back, out string why)
        {
            up = back = -1;
            object target;
            FieldInfo f = SusField(k, out target);
            if (f == null || start < 0) { why = "not readable"; return null; }
            Delegate orig = f.GetValue(target) as Delegate;
            if (orig == null) { why = "empty list"; return null; }
            why = null;
            try
            {
                f.SetValue(target, Delegate.Combine(orig, orig.GetInvocationList()[0]));
                up = SusCount(k);
            }
            finally { f.SetValue(target, orig); }  // the original object back, whatever happened
            back = SusCount(k);
            return up == start + 1 && back == start;
        }

        static bool? SusTestDict(string k, int start, out int up, out int back, out string why)
        {
            up = back = -1;
            Dictionary<uint, WindowBase> d = SusDict();
            if (d == null || start < 0) { why = "not readable"; return null; }
            WindowBase value = null;
            if (k == "ccIcon")
            {
                foreach (WindowBase v in d.Values) if (v != null && v.GetType().Name == "CustomContentIcon") { value = v; break; }
                if (value == null) { why = "no CustomContentIcon entry yet"; return null; }
            }
            uint key = 0xFFFFFFF0;
            while (d.ContainsKey(key)) key--;
            why = null;
            try
            {
                d.Add(key, value);  // ccIcon: a second key for an existing icon; cc: a null entry
                up = SusCount(k);
            }
            finally { d.Remove(key); }
            back = SusCount(k);
            return up == start + 1 && back == start;
        }
    }
}

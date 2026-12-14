using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // swapdelegates (docs/576 §1, ON by default: it repairs a fault of our own swaps, like savedstacks): a saved delegate to
    // a swapped method comes back null, so EA drops the alarm or callback that held it, with every switch off.
    //
    // The save path [verified, ScriptCore decompiled]: DelegateFormatter.Write / MulticastDelegateFormatter.Write store
    // (Target, Method); PersistWriter's MethodInst case writes Method.DeclaringType, Method.Name and the parameter types.
    // MonoMethod.DeclaringType reads the native method's class (MonoMethodInfo.get_method_info -> parent), and SwapMethod
    // copies the hook's class word into the target (the body's tokens resolve through it), so the save names the hook class
    // with the original method name. PersistReader's MethodInst case resolves the class through PersistedClass ->
    // Persist.GetTypeByUnqualifiedName and calls type.GetMethod(name, all | FlattenHierarchy | ExactBinding, types): the hook
    // class has no method of that name (unless it derives from the game class), so the MethodInfo is null, the formatter's
    // Precreate returns null and AlarmManager.Read drops the alarm. Seen: TrickOrTreatSituation.SendNPCTrickOrTreaters
    // (Spooky Day NPC trick-or-treaters), NpcSeasonalPartyManager.ScheduleNpcParty; the full list is docs/576 §1.
    //
    // Fix: EA's own class remap. Persist.GetTypeByUnqualifiedName asks Persist.TypeFound, and the game's handler
    // (Simulator.TypeFoundHandler, registered in Simulator's static ctor) replaces a found type by
    // ScriptProxy.SubstituteClass(FullName), the table ScriptProxy.SetLogicReplacement fills. Each hook class whose swaps all
    // target one game class, and that has no methods besides its hook/stub pairs, is mapped to that game class: the reader
    // then finds the target under its own name, which runs our hook as before the save. The same lookup fixes a saved stack
    // frame in a hook body (it resumes in that body, the one it was saved in). A hook class with targets in two classes or
    // with other methods (helpers, anonymous methods, its own callbacks, which saves name by the hook class) is left alone and
    // listed by SwapDelegatesCheck. Nothing is written differently; saves made without our package are not touched.
    // Counters [2687] hook classes mapped, [2688] hook classes left alone (two owners or other methods).
    public static partial class Fixes
    {
        static readonly Dictionary<Type, List<Type>> sSdOwners = new Dictionary<Type, List<Type>>();
        static readonly Dictionary<Type, List<IntPtr>> sSdOwn = new Dictionary<Type, List<IntPtr>>();
        static readonly Dictionary<Type, string> sSdState = new Dictionary<Type, string>();  // hook -> "mapped Owner" / reason

        // Patch calls this for every swap that went in: owner = the target's class before the swap.
        static readonly List<KeyValuePair<Type, MethodInfo>> sSdTargets = new List<KeyValuePair<Type, MethodInfo>>();  // (hook, target)

        static void SdRecord(Type hook, Type owner, MethodInfo target, MethodBase replacement, MethodBase stub)
        {
            try
            {
                if (hook == null || owner == null) return;
                if (target != null) sSdTargets.Add(new KeyValuePair<Type, MethodInfo>(hook, target));
                List<Type> o;
                if (!sSdOwners.TryGetValue(hook, out o)) { o = new List<Type>(); sSdOwners[hook] = o; }
                if (!o.Contains(owner)) o.Add(owner);
                List<IntPtr> own;
                if (!sSdOwn.TryGetValue(hook, out own)) { own = new List<IntPtr>(); sSdOwn[hook] = own; }
                if (replacement != null) own.Add(replacement.MethodHandle.Value);
                if (stub != null) own.Add(stub.MethodHandle.Value);
                SdSync(hook);
            }
            catch (Exception) { PatchCounters()[2688]++; }
        }

        // Whether a hook class may stand for its game class in a save: one owner, no methods of its own besides the pairs.
        internal static bool SdEligible(int owners, int extraMethods)
        {
            return owners == 1 && extraMethods == 0;
        }

        static int SdExtra(Type hook, List<IntPtr> own)
        {
            int n = 0;
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (MethodInfo m in hook.GetMethods(all))
                if (!own.Contains(m.MethodHandle.Value)) n++;
            return n;
        }

        static void SdSync(Type hook)
        {
            List<Type> owners = sSdOwners[hook];
            int extra = SdExtra(hook, sSdOwn[hook]);
            bool on = ShortcutOn("swapdelegates");
            bool map = on && SdEligible(owners.Count, extra);
            // self = no remap (Simulator.TypeFoundHandler returns false when the name is unchanged)
            ScriptCore.ScriptProxy.SetLogicReplacement(hook.FullName, map ? owners[0].FullName : hook.FullName);
            sSdState[hook] = map ? "mapped " + owners[0].FullName
                : !on ? "off" : owners.Count != 1 ? "left alone: " + owners.Count + " owners" : "left alone: " + extra + " other methods";
            int mapped = 0, left = 0;
            foreach (KeyValuePair<Type, string> kv in sSdState) { if (kv.Value.StartsWith("mapped")) mapped++; else if (kv.Value.StartsWith("left")) left++; }
            int[] c = PatchCounters();
            c[2687] = mapped; c[2688] = left;
        }

        // The formatters every delegate in a save goes through (docs/1016 §5). Writer: a swapped method is named as EA's method,
        // so the save also loads without our package. Reader: a method EA's lookup does not find is looked up in SaveNames, which
        // knows our hook classes (saves of v0.3.0 to v0.3.4) and EA's parameter types. Both follow the switch swapdelegates.
        // Counts are fields of SaveNames (no free counter slot in our range); SwapDelegatesCheck result prints them.
        static void ApplySaveNames()
        {
            Assembly sc = typeof(ScriptCore.PersistWriter).Assembly;
            Type one = sc.GetType("ScriptCore.DelegateFormatter"), many = sc.GetType("ScriptCore.MulticastDelegateFormatter");
            if (one == null || many == null) { AppliedLog().Add("savenames: delegate formatters not found, skipped"); return; }
            Patch(one, "Write", null, typeof(SnOneHook), "WriteHook", null);
            Patch(many, "Write", null, typeof(SnManyHook), "WriteHook", null);
            Patch(one, "Precreate", null, typeof(SnOneHook), "PrecreateHook", "PrecreateOrig");
            Patch(many, "Precreate", null, typeof(SnManyHook), "PrecreateHook", "PrecreateOrig");
        }

        public class SnOneHook
        {
            public void WriteHook(object obj, FastStreamWriter writer, IPersistWriter pw)
            {
                Delegate d = (Delegate)obj;
                object target = d.Target;
                MethodInfo m = SnForSave(d.Method);
                pw.WriteReference(target);
                pw.WriteReference(m);
            }

            public object PrecreateHook(FastStreamReader reader, IPersistReader pr, Type type)
            {
                int at = reader.Position;
                object r = PrecreateOrig(reader, pr, type);
                return r != null ? r : SnReread(reader, pr, type, at, 1, null);
            }
            public object PrecreateOrig(FastStreamReader reader, IPersistReader pr, Type type) { return null; }
        }

        public class SnManyHook
        {
            public void WriteHook(object obj, FastStreamWriter writer, IPersistWriter pw)
            {
                Delegate[] list = ((MulticastDelegate)obj).GetInvocationList();
                ScriptCore.Persist.WriteCompressedUint(writer, (uint)list.Length);
                foreach (Delegate d in list)
                {
                    object target = d.Target;
                    MethodInfo m = SnForSave(d.Method);
                    pw.WriteReference(target);
                    pw.WriteReference(m);
                }
            }

            public object PrecreateHook(FastStreamReader reader, IPersistReader pr, Type type)
            {
                int at = reader.Position;
                object r = PrecreateOrig(reader, pr, type);
                int end = reader.Position;
                try
                {
                    reader.Seek(at, 0);
                    int n = (int)ScriptCore.Persist.ReadCompressedUint(reader), first = reader.Position;
                    reader.Seek(end, 0);
                    if (n == (r == null ? 0 : ((Delegate)r).GetInvocationList().Length)) return r;
                    return SnReread(reader, pr, type, first, n, r);
                }
                catch (Exception) { SaveNames.Errors++; reader.Seek(end, 0); return r; }
            }
            public object PrecreateOrig(FastStreamReader reader, IPersistReader pr, Type type) { return null; }
        }

        static MethodInfo SnForSave(MethodInfo m)
        {
            int errors = SaveNames.Errors;
            MethodInfo r = ShortcutOn("swapdelegates") ? SaveNames.ForSave(m) : m;
            if (SaveNames.Errors != errors) SnLost(false, "write error", m == null ? "?" : m.Name);
            return r;
        }

        // Reads n (target, method) pairs again from `at`, with our names resolved. Returns `had` (EA's result) when nothing more
        // was found or anything fails. The stream ends where EA's read ended.
        static object SnReread(FastStreamReader reader, IPersistReader pr, Type type, int at, int n, object had)
        {
            int end = reader.Position;
            try
            {
                if (!ShortcutOn("swapdelegates")) return had;
                Delegate all = null;
                int got = 0;
                reader.Seek(at, 0);
                for (int i = 0; i < n; i++)
                {
                    object target = pr.ReadReference();
                    int mAt = reader.Position;
                    MethodInfo m = pr.ReadReference() as MethodInfo;
                    int next = reader.Position;
                    if (m == null) { reader.Seek(mAt, 0); m = SnResolve(reader, pr, reader.ReadInt32() - 1); reader.Seek(next, 0); }
                    if (m == null || (target == null && !m.IsStatic)) continue;
                    Delegate d;
                    try { d = Delegate.CreateDelegate(type, target, m); }
                    catch (Exception) { SnLost(true, "signature", m.Name); continue; }
                    if (d == null) continue;
                    all = Delegate.Combine(all, d);
                    got++;
                }
                return got > (had == null ? 0 : ((Delegate)had).GetInvocationList().Length) ? all : had;
            }
            catch (Exception e) { SaveNames.Errors++; SnLost(false, "read error", e.GetType().Name); return had; }
            finally { reader.Seek(end, 0); }
        }

        const BindingFlags kSnField = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly FieldInfo sSnOffsets = typeof(ScriptCore.PersistReader).GetField("mObjectOffsetTables", kSnField);
        static readonly FieldInfo sSnClasses = typeof(ScriptCore.PersistReader).GetField("mClasses", kSnField);
        static FieldInfo sSnFullName;

        // The start of object `index` in the save after its type code, or false (no such entry, read already, another type).
        static bool SnSeek(FastStreamReader reader, int[][] offsets, int index, byte code)
        {
            if (index < 0 || (index >> 8) >= offsets.Length) return false;
            int o = offsets[index >> 8][index & 255];
            if (o < 0) return false;
            reader.Seek(o, 0);
            return reader.ReadByte() == code;
        }

        // Object `index` is a method reference EA's lookup did not find: class, name and parameter types as the save has them.
        static MethodInfo SnResolve(FastStreamReader reader, IPersistReader pr, int index)
        {
            if (index < 0 || sSnOffsets == null || sSnClasses == null) return null;
            int[][] offsets = (int[][])sSnOffsets.GetValue(pr);
            if (!SnSeek(reader, offsets, index, 24)) return null;
            int clsIndex = reader.ReadInt32() - 1;
            string name = pr.ReadReference() as string;
            Type[] types = pr.ReadReferenceForceLive() as Type[];
            string cls = null;
            if (SnSeek(reader, offsets, clsIndex, 26))
            {
                object pc = ((Array)sSnClasses.GetValue(pr)).GetValue((int)ScriptCore.Persist.ReadCompressedUint(reader) - 1);
                if (pc != null && sSnFullName == null) sSnFullName = pc.GetType().GetField("mFullName", kSnField);
                if (pc != null) cls = (string)sSnFullName.GetValue(pc);
            }
            MethodInfo m = SaveNames.Resolve(cls, name, types);
            if (m != null) SaveNames.Mapped++;
            else SnLost(true, "not resolved", (cls ?? "?") + "::" + (name ?? "?"));
            return m;
        }

        static readonly List<string> sSnLost = new List<string>();  // first 64 different lines

        static void SnLost(bool unresolved, string what, string name)
        {
            if (unresolved) SaveNames.Unresolved++;
            string line = "savenames: " + what + " " + name;
            if (sSnLost.Count >= 64 || sSnLost.Contains(line)) return;
            sSnLost.Add(line);
            AppliedLog().Add(line);
        }

        // World load (Instantiator): the tuning is read by now; re-apply the table so a tuning change takes effect for the
        // next load.
        public static void SwapDelegatesWorldLoad()
        {
            try { foreach (Type h in new List<Type>(sSdOwners.Keys)) SdSync(h); }
            catch (Exception) { PatchCounters()[2688]++; }
        }

        // What the save reader resolves for a method the writer saw as (declaringType, name, types): the reader's own lookup,
        // with the class remapped (on) or as written (off).
        internal static MethodInfo SdRead(Type written, Type remapped, string name, Type[] types)
        {
            Type t = remapped ?? written;
            if (t == null || name == null) return null;
            try
            {
                return t.GetMethod(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic
                    | BindingFlags.FlattenHierarchy | BindingFlags.ExactBinding, null, types, null);
            }
            catch (Exception) { return null; }
        }

        static Type[] SdTypes(MethodInfo m)
        {
            ParameterInfo[] ps = m.GetParameters();
            Type[] r = new Type[ps.Length];
            for (int i = 0; i < ps.Length; i++) r[i] = ps[i].ParameterType;
            return r;
        }

        // One save/load round of a delegate's method as PersistWriter/PersistReader do it: true when the reader gets the same
        // method back. remap = the class the live lookup returns for the written class (Persist.GetTypeByUnqualifiedName).
        internal static bool SdRoundTrip(MethodInfo m, bool useRemap, out string written)
        {
            written = "";
            if (m == null) return false;
            Type decl = m.DeclaringType;
            written = (decl == null ? "?" : decl.FullName) + "::" + m.Name;
            Type remap = null;
            if (useRemap && decl != null)
            {
                Type live = ScriptCore.Persist.GetTypeByUnqualifiedName(decl.FullName);
                if (live != null && live != decl) remap = live;
            }
            MethodInfo back = SdRead(decl, remap, m.Name, SdTypes(m));
            return back != null && back.MethodHandle.Value == m.MethodHandle.Value;
        }
    
        // SwapDelegatesCheck run: every swapped target saved and read back as a delegate's method, the way the save does it.
        //   Off: the class is written and resolved as the hook class (EA's path today). On: the live lookup remaps it.
        //   Control: a method that is not swapped (AlarmManager.AddAlarm itself) round-trips both ways.
        //   Lists the targets that still fail with the switch on (their hook class is left alone) and whether EA passes
        //   them as a delegate (docs/576 §1 table).
        public static object SwapDelegatesCheck(string what)
        {
            string counters = "counters: [2687] hook classes mapped=" + PatchCounters()[2687] + ", [2688] left alone=" + PatchCounters()[2688];
            MethodInfo ctl = typeof(Sims3.Gameplay.Utilities.AlarmManager).GetMethod("AddAlarm", new Type[] { typeof(float), typeof(Sims3.Gameplay.Utilities.TimeUnit), typeof(Sims3.Gameplay.Utilities.AlarmTimerCallback), typeof(string), typeof(Sims3.Gameplay.Utilities.AlarmType), typeof(Sims3.Gameplay.Utilities.IAlarmOwner) });
            string missing = (ctl == null ? "AlarmManager.AddAlarm " : "") + (sSdTargets.Count == 0 ? "no swaps recorded" : "");
            missing = missing.Trim();
            if (what == "result")
            {
                List<string> left = new List<string>();
                foreach (KeyValuePair<Type, string> kv in sSdState) if (!kv.Value.StartsWith("mapped")) left.Add(kv.Key.Name + " (" + kv.Value + ")");
                return SaveNames.Line() + "; " + counters + "; members found=" + (missing.Length == 0) + "; left alone: " + string.Join(", ", left.ToArray());
            }
            if (what != "run") return "swapdelegates <run|result>";
            bool on = ShortcutOn("swapdelegates");
            SwapDelegatesWorldLoad();  // the table follows the switch now
            int ok = 0, bad = 0; string w; List<string> fails = new List<string>();
            foreach (KeyValuePair<Type, MethodInfo> kv in sSdTargets)
            {
                if (SdRoundTrip(kv.Value, true, out w)) ok++;
                else { bad++; if (fails.Count < 12) fails.Add(w); }
            }
            // the reported pair: TrickOrTreatSituation.SendNPCTrickOrTreaters when it is swapped, else the first target
            MethodInfo probe = typeof(Sims3.Gameplay.Situations.TrickOrTreatSituation).GetMethod("SendNPCTrickOrTreaters", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (probe == null && sSdTargets.Count > 0) probe = sSdTargets[0].Value;
            bool fixedNow = SdRoundTrip(probe, true, out w);
            string probeName = w;
            bool ctlOk = SdRoundTrip(ctl, true, out w) && SdRoundTrip(ctl, false, out w);
            return "swapdelegates check (switch " + (on ? "on" : "off") + "): saved delegate to " + probeName + " read back=" + fixedNow
                + "; all swapped targets: " + ok + " read back, " + bad + " lost" + (fails.Count > 0 ? " (" + string.Join(", ", fails.ToArray()) + ")" : "")
                + "; control: unswapped AlarmManager.AddAlarm read back=" + ctlOk + "; controls ok=" + ctlOk
                + "; verdict: " + GlVerdict(on, fixedNow, ctlOk, missing.Length == 0) + "; " + counters + "; members found=" + (missing.Length == 0);
        }
    }
}

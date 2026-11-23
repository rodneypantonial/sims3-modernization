using System;
using System.Collections.Generic;
using System.Reflection;

namespace Ts3Fixes
{
    // deadrefdescrev writer guard (docs/336 §11, LC-7b): at the first world load with the switch on, the IL of every loaded
    // assembly that is not EA's core (NRaas, other mods, our own) is scanned for writes to the description references phase 4
    // indexes. A kind with such a writer is "untrusted": every delta run steps that kind on every description (exact, just
    // not faster). Game-independent so tools/selftest/deadrefs compiles it with AutShadowCore.cs (its opcode table and
    // MemberName, the same reader AutShadow's G-M6 IL hashes use: MethodBase.GetMethodBody + GetILAsByteArray + Module.Resolve*).
    // A write is: stfld / stsfld of a target field unless the value is a plain `ldnull` (a removal cannot make a holder
    // stale; not when the store is a branch target, where another path may bring a value); ldflda / ldsflda of a target (a
    // ref can be written through); a list target loaded and not consumed at once by a read (null test, pop, a read-only
    // List / ICollection / IEnumerable member after simple argument loads, the List copy constructor). Anything else after the
    // load (stloc, dup, ret, passing it on) counts as a write: over-counting costs speed, never exactness.
    // Not seen: writes through reflection (FieldInfo.SetValue by name) and code emitted at run time. The 4 h full walk and
    // deadrefdeltaverify stay for those (docs/336 §11.4).
    public static class DescWriterScan
    {
        public const int KCoworkers = 1, KFormerBoss = 2, KChess = 4, KPregnancy = 8, KAll = 15;
        public static readonly string[] KindNames = { "coworkers", "formerboss", "chess", "pregnancy" };

        // throws when the token cannot be resolved: the caller counts the method unreadable
        public delegate MemberInfo Resolver(int token);

        static readonly string[] kReadNames = { "get_Count", "GetEnumerator", "Contains", "IndexOf", "LastIndexOf", "get_Item", "ToArray",
            "Exists", "Find", "FindAll", "FindIndex", "FindLast", "FindLastIndex", "TrueForAll", "CopyTo", "ConvertAll", "GetRange",
            "Remove", "RemoveAt", "RemoveAll", "RemoveRange", "Clear" }; // removals cannot make a holder hold a reference the index lacks
        static readonly string[] kReadTypes = { "System.Collections.Generic.List`1", "System.Collections.Generic.ICollection`1",
            "System.Collections.Generic.IList`1", "System.Collections.Generic.IEnumerable`1", "System.Collections.IEnumerable", "System.Collections.ICollection" };

        static string GenericName(Type t)
        {
            if (t == null) return null;
            if (t.IsGenericType && !t.IsGenericTypeDefinition) t = t.GetGenericTypeDefinition();
            return t.FullName;
        }

        // a read of the list on top of the stack by a member taking `args` more arguments
        static bool ReadUse(MemberInfo mi, int args, bool ctor)
        {
            MethodBase m = mi as MethodBase;
            if (m == null || Array.IndexOf(kReadTypes, GenericName(m.DeclaringType)) < 0) return false;
            if (ctor) return m is ConstructorInfo && args == 0 && m.GetParameters().Length == 1 && GenericName(m.DeclaringType) == "System.Collections.Generic.List`1";
            return !m.IsStatic && !(m is ConstructorInfo) && Array.IndexOf(kReadNames, m.Name) >= 0 && m.GetParameters().Length == args;
        }

        static bool SimplePush(int op)
        {
            return (op >= 0x02 && op <= 0x09) || op == 0x0E || op == 0x11 || op == 0x14 || (op >= 0x15 && op <= 0x23) || op == 0x72 || op == 0xFE09 || op == 0xFE0C;
        }

        // One decoded instruction: offset, opcode (0xFExx for two-byte), token (or 0).
        struct Ins { public int At, Op, Tok; }

        static List<Ins> Decode(byte[] il, Dictionary<int, bool> targets)
        {
            List<Ins> l = new List<Ins>();
            int p = 0;
            while (p < il.Length)
            {
                Ins i = new Ins(); i.At = p;
                int op = il[p++];
                if (op == 0xFE) op = 0xFE00 | il[p++];
                i.Op = op;
                int n = AutShadowCore.Operand(op);
                if (n == -1) { i.Tok = BitConverter.ToInt32(il, p); p += 4; }
                else if (n == -2)
                {
                    int cnt = BitConverter.ToInt32(il, p), end = p + 4 + 4 * cnt;
                    for (int k = 0; k < cnt; k++) targets[end + BitConverter.ToInt32(il, p + 4 + 4 * k)] = true;
                    p = end;
                }
                else
                {
                    if ((op >= 0x2B && op <= 0x37) || op == 0xDE) targets[p + 1 + (sbyte)il[p]] = true;
                    else if ((op >= 0x38 && op <= 0x44) || op == 0xDD) targets[p + 4 + BitConverter.ToInt32(il, p)] = true;
                    p += n;
                }
                if (p > il.Length) throw new InvalidOperationException("IL runs past its end");
                l.Add(i);
            }
            return l;
        }

        // Can the callee write through its argument `fromEnd` places from the last one (list: a list; else a ref)? null = yes.
        public delegate bool Callee(MemberInfo callee, int fromEnd, bool list);

        // The list loaded at ins[x] is only read, removed from, or passed to a callee that does no more (callee check).
        static bool ListSafe(List<Ins> ins, int x, Resolver resolve, Callee callee)
        {
            int y = x + 1, pushes = 0;
            while (y < ins.Count && SimplePush(ins[y].Op) && pushes < 4) { y++; pushes++; }
            if (y >= ins.Count) return false;
            int c = ins[y].Op;
            if (pushes == 0 && (c == 0x2C || c == 0x2D || c == 0x39 || c == 0x3A || c == 0x26)) return true;
            if (pushes == 1 && ins[x + 1].Op == 0x14 && (c == 0xFE01 || c == 0xFE03 || c == 0x2E || c == 0x33 || c == 0x3B || c == 0x40)) return true;
            if (c == 0x73) return ReadUse(resolve(ins[y].Tok), pushes, true);
            if (c != 0x28 && c != 0x6F) return false;
            MemberInfo m = resolve(ins[y].Tok);
            return ReadUse(m, pushes, false) || (callee != null && m != null && callee(m, pushes, true));
        }

        // The ref loaded at ins[x] (ldflda / ldarg of a ref parameter) is only read or cleared: initobj, `ldnull; stind.ref`,
        // ldind.ref, or passed to a callee that does no more.
        static bool RefSafe(List<Ins> ins, int x, Resolver resolve, Callee callee)
        {
            int y = x + 1;
            if (y >= ins.Count) return false;
            int c = ins[y].Op;
            if (c == 0xFE15 || c == 0x50) return true;
            if (c == 0x14 && y + 1 < ins.Count && ins[y + 1].Op == 0x51) return true;
            int pushes = 0;
            while (y < ins.Count && SimplePush(ins[y].Op) && pushes < 4) { y++; pushes++; }
            if (y >= ins.Count || callee == null || (ins[y].Op != 0x28 && ins[y].Op != 0x6F)) return false;
            MemberInfo m = resolve(ins[y].Tok);
            return m != null && callee(m, pushes, false);
        }

        // Kinds this body writes. fields: target "Type::field" name -> kind; lists: the targets that are lists; callee: the
        // check for a target passed on (null: passing it on is a write).
        public static int ScanIl(byte[] il, Resolver resolve, Dictionary<string, int> fields, Dictionary<string, bool> lists, Callee callee)
        {
            Dictionary<int, bool> targets = new Dictionary<int, bool>();
            List<Ins> ins = Decode(il, targets);
            int mask = 0;
            for (int x = 0; x < ins.Count; x++)
            {
                int op = ins[x].Op;
                bool store = op == 0x7D || op == 0x80, addr = op == 0x7C || op == 0x7F, load = op == 0x7B || op == 0x7E;
                if (!store && !addr && !load) continue;
                string name = AutShadowCore.MemberName(resolve(ins[x].Tok));
                int kind;
                if (name == null || !fields.TryGetValue(name, out kind) || (mask & kind) == kind) continue;
                if (store) { if (!(x > 0 && ins[x - 1].Op == 0x14 && !targets.ContainsKey(ins[x].At))) mask |= kind; continue; }
                if (addr) { if (!RefSafe(ins, x, resolve, callee)) mask |= kind; continue; }
                if (lists.ContainsKey(name) && !ListSafe(ins, x, resolve, callee)) mask |= kind;
            }
            return mask;
        }

        static int ArgIndex(int op, byte[] il, int at)
        {
            if (op >= 0x02 && op <= 0x05) return op - 0x02;
            if (op == 0x0E) return il[at + 1];
            if (op == 0xFE09) return BitConverter.ToUInt16(il, at + 2);
            return -1;
        }

        // A callee's body: every use of the argument is safe (ListSafe / RefSafe without a further callee), it is never stored
        // to (starg) or its address taken (ldarga). Only non-virtual (or final) methods with IL, outside EA's core.
        public static bool CalleeKeeps(MemberInfo mi, int fromEnd, bool list, BodyReader body, Dictionary<Module, Dictionary<int, MemberInfo>> cache, Predicate<Assembly> core)
        {
            MethodBase m = mi as MethodBase;
            if (m == null || (m.IsVirtual && !m.IsFinal) || (core != null && core(m.Module.Assembly))) return false;
            MethodInfo gm = m as MethodInfo;
            if (gm != null && gm.IsGenericMethod && !gm.IsGenericMethodDefinition) m = gm.GetGenericMethodDefinition();
            if (NoBody(m)) return false;
            int pos = m.GetParameters().Length - 1 - fromEnd;
            if (pos < 0) return false;
            int arg = pos + (m.IsStatic ? 0 : 1);
            byte[] il = body(m);
            if (il == null) return false;
            List<Ins> ins = Decode(il, new Dictionary<int, bool>());
            Resolver r = For(m, cache);
            for (int x = 0; x < ins.Count; x++)
            {
                int op = ins[x].Op;
                if (op == 0x0F || op == 0xFE0A || op == 0x10 || op == 0xFE0B) { if (ArgIndex(op == 0x0F ? 0x0E : op == 0x10 ? 0x0E : 0xFE09, il, ins[x].At) == arg) return false; continue; }
                if (ArgIndex(op, il, ins[x].At) != arg) continue;
                if (!(list ? ListSafe(ins, x, r, null) : RefSafe(ins, x, r, null))) return false;
            }
            return true;
        }

        // No IL to read (as Fixes.NoBody): abstract, pinvoke, icall / runtime / native.
        public static bool NoBody(MethodBase m)
        {
            return m.IsAbstract || (m.Attributes & MethodAttributes.PinvokeImpl) != 0
                || (m.GetMethodImplementationFlags() & (MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime | MethodImplAttributes.Native)) != 0;
        }

        // Resolver over m's module, members cached per module and token. TS3's mscorlib has no ResolveMember with a generic
        // context, so a token that fails inside a generic type or method is taken as a member of a generic type (its parent
        // spec names a type parameter): never a target, whose declaring types are not generic [inferred: compilers do not
        // emit a TypeSpec parent for a non-generic type]. A failure without a generic context throws (unreadable).
        public static Resolver For(MethodBase m, Dictionary<Module, Dictionary<int, MemberInfo>> cache)
        {
            Module mod = m.Module;
            Dictionary<int, MemberInfo> names;
            if (!cache.TryGetValue(mod, out names)) cache[mod] = names = new Dictionary<int, MemberInfo>();
            Type dt = m.DeclaringType;
            bool generic = (dt != null && (dt.IsGenericType || dt.ContainsGenericParameters)) || m.IsGenericMethod || m.IsGenericMethodDefinition;
            return delegate(int tok)
            {
                MemberInfo mi;
                if (names.TryGetValue(tok, out mi)) return mi;
                try { mi = mod.ResolveMember(tok); }
                catch (Exception) { if (generic) return null; throw; }
                names[tok] = mi;
                return mi;
            };
        }

        public sealed class Result
        {
            public int Mask, Assemblies, Methods, Unreadable;
            public readonly int[] PerKind = new int[4];
            public readonly List<string> Log = new List<string>();
            public void Add(int kinds, string where, int logMax)
            {
                Mask |= kinds;
                for (int k = 0; k < 4; k++) if ((kinds & (1 << k)) != 0) PerKind[k]++;
                if (Log.Count < logMax) Log.Add(where + " writes " + Kinds(kinds));
            }
        }

        public static string Kinds(int mask)
        {
            if (mask == 0) return "none";
            List<string> l = new List<string>();
            for (int k = 0; k < 4; k++) if ((mask & (1 << k)) != 0) l.Add(KindNames[k]);
            return string.Join("+", l.ToArray());
        }

        public delegate byte[] BodyReader(MethodBase m); // null = no body; throws = unreadable

        public static byte[] ReflectionBody(MethodBase m)
        {
            MethodBody b = m.GetMethodBody();
            return b != null ? b.GetILAsByteArray() : null;
        }

        // EA's core assemblies (callees there are not followed); set by the caller
        public static Predicate<Assembly> Core;
        public static string LastError; // the last unreadable method's exception (log)

        // One method: its kinds, or KAll when a method that must have IL cannot be read. A target passed on is followed one
        // call deep (CalleeKeeps); a callee that cannot be read counts as a write of that kind.
        public static int ScanMethod(MethodBase m, BodyReader body, Dictionary<Module, Dictionary<int, MemberInfo>> cache, Dictionary<string, int> fields, Dictionary<string, bool> lists, out bool unreadable)
        {
            unreadable = false;
            try
            {
                if (NoBody(m)) return 0;
                byte[] il = body(m);
                if (il == null) { unreadable = true; LastError = "no IL"; return KAll; }
                return ScanIl(il, For(m, cache), fields, lists, delegate(MemberInfo c, int fromEnd, bool list)
                {
                    try { return CalleeKeeps(c, fromEnd, list, body, cache, Core); }
                    catch (Exception) { return false; }
                });
            }
            catch (Exception ex) { unreadable = true; LastError = ex.GetType().Name + ": " + ex.Message; return KAll; }
        }

        const BindingFlags kAll = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        // Every method and constructor of asm, less skipType's types and allowed "Full.Type::Method" keys. An assembly whose
        // types or methods cannot be listed counts as a writer of every kind.
        public static void ScanAssembly(Assembly asm, Predicate<Type> skipType, Dictionary<string, bool> allowed, BodyReader body,
            Dictionary<string, int> fields, Dictionary<string, bool> lists, Result r, int logMax)
        {
            r.Assemblies++;
            string an = asm.GetName().Name;
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (Exception) { r.Unreadable++; r.Add(KAll, an + " (types unreadable)", logMax); return; }
            ScanTypes(an, types, skipType, allowed, body, fields, lists, r, logMax);
        }

        public static void ScanTypes(string an, Type[] types, Predicate<Type> skipType, Dictionary<string, bool> allowed, BodyReader body,
            Dictionary<string, int> fields, Dictionary<string, bool> lists, Result r, int logMax)
        {
            Dictionary<Module, Dictionary<int, MemberInfo>> cache = new Dictionary<Module, Dictionary<int, MemberInfo>>();
            foreach (Type t in types)
            {
                if (t == null || (skipType != null && skipType(t))) continue;
                List<MethodBase> ms = new List<MethodBase>();
                try { ms.AddRange(t.GetMethods(kAll)); ms.AddRange(t.GetConstructors(kAll)); }
                catch (Exception) { r.Unreadable++; r.Add(KAll, an + " " + t.FullName + " (methods unreadable)", logMax); continue; }
                foreach (MethodBase m in ms)
                {
                    string key = t.FullName + "::" + m.Name;
                    if (allowed != null && allowed.ContainsKey(key)) continue;
                    r.Methods++;
                    bool bad;
                    int k = ScanMethod(m, body, cache, fields, lists, out bad);
                    if (bad) r.Unreadable++;
                    if (k != 0) r.Add(k, an + " " + key + (bad ? " (unreadable: " + LastError + ")" : ""), logMax);
                }
            }
        }
    }
}

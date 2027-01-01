// Which types our page may carry: the list of the running edition (CloudedPwKeepList.cs). No list, a broken list or a type
// not in it: EA's page.
#if TS3_PAGEWRITER
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace Ts3Fixes
{
    // The list compares names only: a mod or a store item can ship a type of the same full name. The type, its element type and
    // its generic arguments must each come from one of EA's assemblies: the very ones given, or the one of the given name.
    // Not caught: a core mod that replaces an EA DLL keeps its assembly name.
    public sealed class PwEaTypes
    {
        readonly string mName; readonly Assembly[] mKnown;
        readonly Dictionary<Type, bool> mTypes = new Dictionary<Type, bool>();
        public PwEaTypes(string name, params Assembly[] known) { mName = name; mKnown = known; }

        public bool From(Type t)
        {
            bool ok;
            if (!mTypes.TryGetValue(t, out ok)) mTypes[t] = ok = Ask(t);
            return ok;
        }

        bool Ask(Type t)
        {
            if (t.IsArray) return From(t.GetElementType());
            if (Array.IndexOf(mKnown, t.Assembly) < 0 && t.Assembly.GetName().Name != mName) return false;
            if (t.IsGenericType) foreach (Type a in t.GetGenericArguments()) if (!From(a)) return false;
            return true;
        }
    }

    public sealed class PwKeep
    {
        readonly Dictionary<string, bool> mNames = new Dictionary<string, bool>(StringComparer.Ordinal);
        readonly Dictionary<Type, bool> mTypes = new Dictionary<Type, bool>();

        public PwKeep(string list)
        {
            string[] l = (list ?? "").Replace("\r", "").Split('\n');
            string[] head = l[0].Split(' ');
            int n;
            if (head.Length != 4 || head[0] != "pagewriter-keep" || head[1] != "1" || !int.TryParse(head[3], out n) || n != l.Length - 1) return;
            for (int i = 1; i < l.Length; i++) mNames[l[i]] = true;
        }

        public bool Proven(Type t)
        {
            bool ok;
            if (!mTypes.TryGetValue(t, out ok)) mTypes[t] = ok = mNames.ContainsKey(Name(t));
            return ok;
        }

        // the tables' spelling: Outer+Nested`1<A,B>, []<Element> for an array of any rank, no assembly names
        public static string Name(Type t)
        {
            if (t.IsArray) return "[]<" + Name(t.GetElementType()) + ">";   // as tools/save-objs.ts reads a page's class table
            if (!t.IsGenericType) return t.FullName ?? "?";
            StringBuilder b = new StringBuilder(t.GetGenericTypeDefinition().FullName).Append('<');
            Type[] a = t.GetGenericArguments();
            for (int i = 0; i < a.Length; i++) b.Append(i == 0 ? "" : ",").Append(Name(a[i]));
            return b.Append('>').ToString();
        }
    }
}
#endif

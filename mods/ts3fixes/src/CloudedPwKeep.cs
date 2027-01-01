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
    // its generic arguments must each come from one of EA's assemblies: the very ones given, or the only loaded one of the given name.
    // Not caught: a mod's assembly that is alone under that name (a core mod that replaces an EA DLL too). The code knows the store
    // assembly's content for 1.67 only (AutShadow kShaOther), and its MVID survives a rewrite.
    public sealed class PwEaTypes
    {
        readonly string mName; readonly Assembly[] mKnown; int mLoaded;
        readonly Dictionary<Type, bool> mTypes = new Dictionary<Type, bool>();
        public PwEaTypes(string name, params Assembly[] known) { mName = name; mKnown = known; }

        // Once per pass over the records: another assembly of the name has loaded since, so the kept answers no longer hold.
        public void Fresh()
        {
            int n = 0;
            foreach (Assembly b in AppDomain.CurrentDomain.GetAssemblies()) if (b.GetName().Name == mName) n++;
            if (n != mLoaded) { mLoaded = n; mTypes.Clear(); }
        }

        public bool From(Type t)
        {
            bool ok;
            if (!mTypes.TryGetValue(t, out ok)) mTypes[t] = ok = Ask(t);
            return ok;
        }

        bool Ask(Type t)
        {
            if (t.IsArray) return From(t.GetElementType());
            if (Array.IndexOf(mKnown, t.Assembly) < 0 && !Only(t.Assembly)) return false;
            if (t.IsGenericType) foreach (Type a in t.GetGenericArguments()) if (!From(a)) return false;
            return true;
        }

        // the one loaded assembly of the name; two of them: neither, nothing tells which is EA's. Read at each new type: it can load late
        bool Only(Assembly a)
        {
            if (a.GetName().Name != mName) return false;
            Assembly one = null;
            foreach (Assembly b in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (b.GetName().Name != mName) continue;
                if (one != null) return false;
                one = b;
            }
            return one == a;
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

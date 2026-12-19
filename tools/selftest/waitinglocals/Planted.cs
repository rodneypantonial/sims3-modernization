// Planted fixtures for tools/waiting-hook-locals.ts (own code, no EA content): each Bad* method must be found, each Ok* must pass.
using System;
using System.Collections.Generic;
namespace Ts3Fixes
{
    public class OwnC { public int X; }
    public struct OkStruct { public int A; public float B; }
    public struct BadStruct { public OwnC C; }
    public enum OkEnum { A, B }
    public static class Planted
    {
        public static int GameOrig() { return 0; }
        static void Take(OwnC c, int i) { }
        static int Use(object o) { return 0; }
        public static int BadLocalClass() { OwnC c = new OwnC(); int r = GameOrig(); return r + c.X; }
        public static int BadClosure(int k) { Func<int> f = () => k + 1; int r = GameOrig(); return r + f(); }
        public static int BadDelegate() { Func<int> f = () => 1; int r = GameOrig(); return r + f(); }
        public static int BadEnumerator(List<int> l) { int r = 0; foreach (int x in l) { r += GameOrig() + x; } return r; }
        public static int BadArg(OwnC c) { return GameOrig() + (c == null ? 0 : 1); }
        public static void BadStack() { Take(new OwnC(), GameOrig()); }
        public static int BadStruct1() { BadStruct s = new BadStruct(); int r = GameOrig(); return r + (s.C == null ? 0 : 1); }
        public static int BadGeneric() { List<OwnC> l = new List<OwnC>(); int r = GameOrig(); return r + l.Count; }
        public static int BadTransitiveInner() { return GameOrig(); }
        public static int BadTransitiveOuter() { OwnC c = new OwnC(); int r = BadTransitiveInner(); return r + c.X; }
        public static int OkPlain(string s, OkStruct o, OkEnum e) { OkStruct t = o; OkEnum u = e; int r = GameOrig(); return r + s.Length + (int)t.A + (int)u; }
        public static int AllowedLocal() { OwnC c = new OwnC(); int r = GameOrig(); return r + c.X; }
        public static int NotAHook() { OwnC c = new OwnC(); return c.X; }
    }
}

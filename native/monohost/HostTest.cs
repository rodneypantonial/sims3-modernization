// Managed side of the monohost selftest (docs/119 §11): our own test code, compiled against the game's mscorlib and
// SimIFace by build.cmd (no EA code here). C# 2 only: Mono 1.2.3's interpreter, no generics or lambdas needed.
using System;
using System.Runtime.InteropServices;
using Sims3.SimIFace;

namespace MonoHostTest
{
    public class Node
    {
        public Node Next;
        public Node[] Kids;
        public int Value;
        public string Tag;
    }

    public class Finalizable
    {
        public static int Finalized;
        public int Id;
        ~Finalizable() { Finalized++; }
    }

    public static class HostTest
    {
        // ---- M1.4: a graph kept alive only through a GC handle ----
        static Node Build(int n, int seed)
        {
            Node root = new Node();
            root.Kids = new Node[n];
            Node prev = null;
            for (int i = 0; i < n; i++)
            {
                Node k = new Node();
                k.Value = seed * 31 + i;
                k.Tag = new string((char)('a' + i % 26), i % 7 + 1);
                k.Kids = new Node[i % 4];
                for (int j = 0; j < k.Kids.Length; j++) { k.Kids[j] = new Node(); k.Kids[j].Value = k.Value ^ j; }
                k.Next = prev;
                prev = k;
                root.Kids[i] = k;
            }
            root.Next = prev;
            return root;
        }

        static int Sum(Node root, int n, int seed)
        {
            if (root == null || root.Kids == null || root.Kids.Length != n) return -1;
            int bad = 0, chain = 0;
            for (int i = 0; i < n; i++)
            {
                Node k = root.Kids[i];
                if (k == null || k.Value != seed * 31 + i || k.Tag == null || k.Tag.Length != i % 7 + 1 || k.Tag[0] != (char)('a' + i % 26)) { bad++; continue; }
                if (k.Kids.Length != i % 4) bad++;
                for (int j = 0; j < k.Kids.Length; j++) if (k.Kids[j] == null || k.Kids[j].Value != (k.Value ^ j)) bad++;
            }
            for (Node c = root.Next; c != null; c = c.Next) chain++;
            if (chain != n) bad++;
            return bad;
        }

        public static IntPtr BuildGraph(int n, int seed) { return GCHandle.ToIntPtr(GCHandle.Alloc(Build(n, seed))); }
        public static IntPtr BuildWeak(int n, int seed) { return GCHandle.ToIntPtr(GCHandle.Alloc(Build(n, seed), GCHandleType.Weak)); }
        public static int CheckGraph(IntPtr h, int n, int seed) { return Sum((Node)GCHandle.FromIntPtr(h).Target, n, seed); }
        public static bool IsAlive(IntPtr h) { return GCHandle.FromIntPtr(h).Target != null; }
        public static void Free(IntPtr h) { GCHandle.FromIntPtr(h).Free(); }

        // garbage only: nothing outlives the call
        public static int Churn(int n)
        {
            int s = 0;
            for (int i = 0; i < n; i++)
            {
                Node x = new Node();
                x.Kids = new Node[8];
                x.Tag = new string('x', 16);
                s += x.Kids.Length + x.Tag.Length;
            }
            return s;
        }

        public static void MakeFinalizable(int n)
        {
            for (int i = 0; i < n; i++) { Finalizable f = new Finalizable(); f.Id = i; }
        }
        public static int FinalizedCount() { return Finalizable.Finalized; }
        public static int Collections() { return GC.CollectionCount(0); }

        // ---- M1.5: a task that yields through Simulator.Sleep ----
        public static int Steps;
        public static ulong[] SeenTask = new ulong[32];
        public static int GetSteps() { return Steps; }
        public static ulong GetSeenTask(int i) { return SeenTask[i]; }

        // Sleeps i + 1 ticks after step i; checks that a local graph and the loop state survive each yield (and the host's
        // collections between ticks). Returns Steps, or a negative error code.
        public static int SleepLoop(int n)
        {
            Node local = Build(50, 7);
            int acc = 0;
            for (int i = 0; i < n; i++)
            {
                Steps++;
                SeenTask[i] = Simulator.CurrentTask.Value;
                acc += i;
                Simulator.Sleep((uint)(i + 1));
                if (Sum(local, 50, 7) != 0) return -100 - i;
                Churn(200);
            }
            if (acc != n * (n - 1) / 2) return -2;
            Steps += 1000;
            return Steps;
        }

        // a yield from a .cctor frame is refused by the interpreter (0xE53550): the task gets NotSupportedException
        public static int SleepInCctor() { return CctorSleeper.X; }
    }

    public class CctorSleeper
    {
        public static int X;
        static CctorSleeper() { Simulator.Sleep(1); X = 5; }
    }
}

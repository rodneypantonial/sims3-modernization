// Managed side of the monohost selftest (docs/119 §11): our own test code, compiled against the game's mscorlib and
// SimIFace by build.cmd (no EA code here). C# 2 only: Mono 1.2.3's interpreter, no generics or lambdas needed.
using System;
using System.Runtime.CompilerServices;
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
        public static int SleepInCctor2() { return CctorSleeper2.X; }  // M5: the same exception task after the arena fix is in

        // ---- M5: jobs for the second managed thread (pure managed work, no internal calls of the game) ----
        public static int LastWorker;  // a static is a root: the host reads the worker's result from here, not from the boxed return
        public static int GetLastWorker() { return LastWorker; }
        public static string LastError = "";  // the worker entry drops managed exceptions; the jobs record theirs here
        public static string GetLastError() { return LastError; }

        // A graph referenced only from this frame, i.e. the worker's stack, while both threads allocate and collect.
        public static int WorkerGraph(int rounds)
        {
            LastError = "";
            try { return WorkerGraphBody(rounds); }
            catch (Exception e) { LastError = e.GetType().FullName + ": " + e.Message + " @ " + e.StackTrace; LastWorker = -1000000; return LastWorker; }
        }
        static int WorkerGraphBody(int rounds)
        {
            Node mine = Build(400, 13);
            int bad = 0;
            for (int r = 0; r < rounds; r++)
            {
                Churn(300);
                if (Sum(mine, 400, 13) != 0) bad++;
                if ((r & 63) == 63) GC.Collect();  // the worker collects too: the main thread's stack then comes from P2
            }
            LastWorker = bad == 0 ? rounds : -bad;
            return LastWorker;
        }

        // Math.Min(float) asks Single.IsNaN through the interpreter's native-to-managed entry 0xD8A8E0 (docs/122 §12)
        public static int MinLoop(int n)
        {
            int bad = 0;
            for (int i = 0; i < n; i++)
            {
                float a = i, b = n - i;
                if (Math.Min(a, b) != (a < b ? a : b)) bad++;
            }
            return bad;
        }
        // F1 (docs/120 §9.4): host internal call that runs MinLoop(n) through ScriptHost_NativeToManaged 0xD8A8E0
        [MethodImpl(MethodImplOptions.InternalCall)]
        public static extern int N2mMinLoop(int n);
        public static int MainN2m(int n) { return N2mMinLoop(n); }
        public static int WorkerN2m(int n)
        {
            LastError = "";
            try { LastWorker = N2mMinLoop(n); }
            catch (Exception e) { LastError = e.GetType().FullName + ": " + e.Message + " @ " + e.StackTrace; LastWorker = -1000000; }
            return LastWorker;
        }
        public static int WorkerMin(int n)
        {
            LastError = "";
            try { LastWorker = MinLoop(n); }
            catch (Exception e) { LastError = e.GetType().FullName + ": " + e.Message + " @ " + e.StackTrace; LastWorker = -1000000; }
            return LastWorker;
        }
    }

    public class CctorSleeper
    {
        public static int X;
        static CctorSleeper() { Simulator.Sleep(1); X = 5; }
    }

    public class CctorSleeper2
    {
        public static int X;
        static CctorSleeper2() { Simulator.Sleep(1); X = 6; }
    }
}

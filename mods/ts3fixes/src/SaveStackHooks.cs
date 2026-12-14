using System;
using System.Collections.Generic;
using System.Reflection;
using ScriptCore;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        static bool sSmWriting;  // EA's task writer runs: only then do the hooks below do anything

        static void ApplySaveStacks()
        {
            if (!Patch(typeof(TaskStateCollection), "Write", null, typeof(SmWriteHook), "WriteHook", "WriteOrig")) SaveStackMap.Refused++;
            if (!Patch(typeof(TaskControl), "GetTaskContext", null, typeof(SmReadHook), "ContextHook", "ContextOrig")) SaveStackMap.Refused++;
        }

        public class SmWriteHook : TaskStateCollection
        {
            public void WriteOrig(FastStreamWriter writer, IPersistWriter pw) { }  // receives EA's Write (docs/242)
            public void WriteHook(FastStreamWriter writer, IPersistWriter pw)
            {
                sSmWriting = true;
                try { WriteOrig(writer, pw); }
                finally { sSmWriting = false; }
            }
        }

        public class SmReadHook
        {
            public static bool ContextOrig(ulong id, bool methodsOnly, out TaskContext c) { c = new TaskContext(); return false; }  // receives EA's GetTaskContext
            public static bool ContextHook(ulong id, bool methodsOnly, out TaskContext c)
            {
                bool ok = ContextOrig(id, methodsOnly, out c);
                if (ok && sSmWriting && !methodsOnly) SaveStackDump(id, ref c);
                return ok;
            }
        }
    }
}

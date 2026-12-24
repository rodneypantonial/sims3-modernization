// Two saves at once: the real SbRun / SbRunRedo / SbRunTwice / SbRunOnce (cut out of CloudedSaveBarrier.cs by run.ts) with the real
// SaveGate, SaveBarrierCore and CloudedSaveGuardCore, on a model world. A save "yields" in its settle pass; there the next one runs.
using System;
using System.Collections.Generic;
using System.Threading;

namespace Sims3.SimIFace
{
    public class ResetException : Exception { }
    public static class LoadSaveManager { public enum eLoadSaveErrorCode { kOtherError = 1, kPreSaveCallbackFailure = 11 } }
}
public static class Simulator { public static Ts3Fixes.SaveBarrierCore.Act OnSleep; public static void Sleep(uint n) { if (OnSleep != null) OnSleep(); } }

namespace Ts3Fixes
{
    public static class Instantiator { public static bool kCloudedSavePageInFirst = true; }
    public static class CloudedIc { public static int Version() { return 0; } public static int Carry(int a, int b, int c) { return 0; } public static uint PageInCost(int a) { return 0; } }
    public class ClearNpcCore
    {
        public delegate uint Run();
        public uint GoRun(object lost, string name, object carry, Run ea, out int res) { res = 1; return ea(); }
        public void Written() { }
        public static string GoText(string n, bool copied) { return n; }
        public static string WroteText(string n) { return n; }
    }

    public static partial class Fixes
    {
        // the model world
        static bool sLotOut;                              // one born lot that is out and stays out
        static readonly List<string> sWritten = new List<string>(), sNotices = new List<string>(), sFiles = new List<string>();
        static readonly Dictionary<string, Act> sYield = new Dictionary<string, Act>();   // save name -> what runs while it waits
        [ThreadStatic] static string sRunning;                           // the save whose own code runs now (info is its own in EA too)
        static string sThrowAt;
        delegate void Act();

        // the game side of SbRun, as far as it reads shared state
        static string sCnAsked, sCnName, sCnLostNow;
        static bool sCnCopy, sCnGo, sSgMove, sSbTravel, sSbDead, sThMoveCancel, sCarryRedo, sSaveBarrier;
        static int sCnGoRes, sCnAttempt, sSbPassN;
        static string sCnWarn;
        static bool sSgOff;
        static readonly ClearNpcCore sCn = new ClearNpcCore();
        static readonly Dictionary<ulong, string> sSbPagedIn = new Dictionary<ulong, string>();
        static Dictionary<ulong, List<string>> sRcSaved = new Dictionary<ulong, List<string>>(), sRcSavedPose = new Dictionary<ulong, List<string>>(), sSgSaved;
        static ulong sRcSavedGuid;
        static readonly List<ulong> sCarry = new List<ulong>();

        static void CnApply(string name, bool gone) { sCnName = name; CloudedSaveGuardCore.TargetGone = gone; }
        static bool CnThere(string name) { return sFiles.Contains(name); }
        static bool CnOn() { return false; }
        static bool HhbOn() { return false; }
        static bool ShortcutOn(string s) { return false; }
        static bool ThOn() { return true; }
        static bool ThTry(string kind) { return true; }
        static void ShortcutLog(string s) { }
        static void DiagLine(string s) { }
        static void SgNotice(string s) { sNotices.Add(s); }
        static void SaveFreeze(string why) { sSaveBarrier = true; }
        static void SaveThaw() { if (!sSbTravel && !SaveGate.Shared()) sSaveBarrier = false; }
        static bool SbBusy() { return SaveGate.Busy(Environment.TickCount); }
        static void SgManifestTell() { }
        static void CarryRedoRefuse(uint r, int c, int b) { }
        static int CslDeferCount() { return 0; }
        static long CbNowUs() { return 0; }
        static void SgDisarm() { }
        static string DsBeforeSave(bool travel, string kind) { return null; }
        static bool DsRefuse(bool travel, string names) { return true; }
        static void DvClear() { }
        static bool DvRecheck(bool b) { return true; }
        static int SbSims() { return 1; }
        static uint DsWriteLinked(SaveBarrierCore.Write w) { return w(); }
        static object CnCarry() { return null; }
        static uint CnCopy(SaveBarrierCore.Write ea) { return 11; }
        static bool CbLive() { return true; }
        static void RsSaveCheck() { }
        static bool SgAskTell(bool refuse) { return refuse; }
        static bool CslSaveRefuse(bool travel, string kind, bool notSettled) { return sLotOut && !CloudedSaveGuardCore.Written(travel, kind); }
        static bool SgRefuse(bool travel, string kind) { return false; }
        static bool BuSaveRefuse(bool travel, string kind) { return false; }
        static uint SgManifestWrite(bool travel, string kind, SaveBarrierCore.Write w) { return w(); }
        static uint SgKeepWrite(bool travel, string kind, SaveBarrierCore.Write w) { return w(); }
        static uint FcL1SaveWrite(SaveBarrierCore.Write w) { return w(); }
        static void RcSaveBegin() { sRcSaved.Clear(); }
        static void SmmSave(bool travel) { }
        static void SgBegin() { }
        static bool SbPass(bool travel, List<ulong> paged)
        {
            Act next;
            if (sYield.TryGetValue(sRunning, out next))
            {
                sYield.Remove(sRunning);
                string me = sRunning; next(); sRunning = me;
            }
            if (sThrowAt == sRunning) throw new Sims3.SimIFace.ResetException();
            return false;
        }
        static void SbNotSettled(int n) { }
        static void DsWatchTick(bool b) { }
        static void SmmCost(int a, object b) { }
        static void SbSnapshot(bool travel, string kind, List<ulong> paged) { sRcSaved[1] = new List<string> { sRunning }; }
        static int SbNet() { return 0; }
        static void CbSnapClear() { }
        static void CslAlarmRepark() { }
        static void ScAfterSave(List<ulong> paged, bool travel, uint r, double ms) { }
        static int CarryBroke() { return 0; }
        static void CarryReset() { }

        static uint Save(string name, bool travel, string kind)
        {
            string before = sRunning; sRunning = name; sCnAsked = name;
            try { return SbRun(travel, kind, delegate { sWritten.Add(name); return 0; }); }
            finally { sRunning = before; }
        }
        static void World()
        {
            SaveGate.Reset(); sYield.Clear(); sWritten.Clear(); sNotices.Clear(); sFiles.Clear(); sRcSaved.Clear();
            sFiles.Add("A"); sFiles.Add("B"); sLotOut = true; sThrowAt = null; sRunning = null;
            // a waiting save cannot sleep here (as outside a task), so its wait is over at once and the 30 s are not spent
            Simulator.OnSleep = delegate { throw new InvalidOperationException(); };
            sCnName = null; CloudedSaveGuardCore.TargetGone = false; CloudedSaveGuardCore.MoveCancels = false; sSaveBarrier = sSbTravel = false;
        }
        static int sBad;
        static void Check(string what, bool ok) { if (!ok) { Console.WriteLine("FAIL " + what); sBad++; } }
        // B arrives while A waits
        static void Over(string a, Act b) { sYield[a] = b; }

        // B waits in its own settle pass while A goes on: the two saves are then interleaved as two game tasks are. Land() ends B.
        static Thread sOver;
        static readonly AutoResetEvent sParked = new AutoResetEvent(false), sGoOn = new AutoResetEvent(false);
        static uint sOverResult;
        static void Over(string a, bool travel, string kind)
        {
            sYield["B"] = delegate { sParked.Set(); sGoOn.WaitOne(10000); };
            sYield[a] = delegate
            {
                sOver = new Thread(delegate()
                {
                    try { sOverResult = Save("B", travel, kind); }
                    catch (Sims3.SimIFace.ResetException) { sOverResult = 1; }
                    finally { sParked.Set(); }
                });
                sOver.Start();
                sParked.WaitOne(10000);
            };
        }
        static void Land() { sGoOn.Set(); sOver.Join(10000); sParked.Reset(); sGoOn.Reset(); }

        public static int Main()
        {
            string g = CloudedSaveGuardCore.kGame, t = "travel save";
            uint ra, rb;

            // B's target is gone, so B goes over the running A. A has a lot out and its file is there
            World(); sFiles.Remove("B");
            Over("A", false, g);
            ra = Save("A", false, g);
            Check("A with a lot out is refused while B (gone target) is on top", ra == 11 && !sWritten.Contains("A"));
            Check("A's refusal is told", sNotices.Count > 0);
            Land();
            Check("B written", sOverResult == 0 && sWritten.Contains("B"));

            // B was written and finished before A resumed: A's refusal keeps B's re-cloud keep data
            World(); sFiles.Remove("B");
            sYield["A"] = delegate { Save("B", false, g); };
            ra = Save("A", false, g);
            Check("A with a lot out is refused after B finished", ra == 11 && !sWritten.Contains("A") && sWritten.Contains("B"));
            Check("A's refusal keeps the keep data of B's good save", sRcSaved.ContainsKey(1) && sRcSaved[1][0] == "B");

            // a travel save goes over A, then throws
            World();
            Over("A", true, t);
            ra = Save("A", false, g);
            sThrowAt = "B"; Land();
            Check("A with a lot out is refused under a travel save that throws", ra == 11 && sWritten.Count == 0);

            // nothing out in A: still not written from B's state
            World(); sFiles.Remove("B"); sLotOut = false;
            Over("A", false, g);
            ra = Save("A", false, g);
            Land();
            Check("A gone over is refused", ra == 11 && !sWritten.Contains("A"));

            // B refused (A still running after B's wait): A keeps its state and is judged by it
            World(); sLotOut = false; rb = 99;
            sYield["A"] = delegate { rb = Save("B", false, g); };
            ra = Save("A", false, g);
            Check("B refused", rb == 11 && !sWritten.Contains("B"));
            Check("A written after B was refused", ra == 0 && sWritten.Contains("A"));
            World();
            sYield["A"] = delegate { Save("B", false, g); };
            Check("A with a lot out is refused after a refused B", Save("A", false, g) == 11 && sWritten.Count == 0);

            // a save that is never refused and was gone over keeps its own name and its own "target gone"
            World(); sFiles.Remove("B");
            Over("A", false, g);
            string nameAtWrite = null; bool goneAtWrite = true;
            sRunning = "A"; sCnAsked = "A";
            ra = SbRun(true, t, delegate { nameAtWrite = sCnName; goneAtWrite = CloudedSaveGuardCore.TargetGone; return 0; });
            Land();
            Check("a travel save gone over is written with its own state", ra == 0 && nameAtWrite == "A" && !goneAtWrite);

            // a town move gone over is judged by its own MoveCancels, and with every lot in it is not cancelled
            World();
            Over("A", true, t);
            ra = Save("A", false, CloudedSaveGuardCore.kMove);
            Land();
            Check("a town move with a lot out is refused under a travel save", ra == 11 && !sWritten.Contains("A"));
            World(); sLotOut = false;
            Over("A", true, t);
            ra = Save("A", false, CloudedSaveGuardCore.kMove);
            Land();
            Check("a town move with every lot in goes on under a travel save", ra == 0 && sWritten.Contains("A"));

            Console.WriteLine(sBad == 0 ? "save overlap ok" : "save overlap FAIL " + sBad);
            return sBad == 0 ? 0 : 1;
        }
    }
}

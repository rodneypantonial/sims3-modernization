using System;
using Sims3.Gameplay;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.GameEntry;

namespace Ts3Fixes
{
    // RecordSkip player path (docs/handoff/recskip-player-path-gates-1224.md): before build / buy / blueprint mode or a bulldoze
    // the lot's skipped records page in; if they cannot, EA's method is not called and the player is told. All Sims' lots alike.
    // Inert while nothing is out (Stat 2 == 0), which is every game without a skip list.
    public static partial class Fixes
    {
        static bool sRsGates;   // every gate patched; no player list is written without them
        const string kRsBlockText = "The lot is still loading its objects. Please try again in a moment.";

        static string sRsLast;   // the last gate answer, for the test op

        static void ApplyRecSkipPlayer()
        {
            Type editTown = typeof(GameStates).Assembly.GetType("Sims3.Gameplay.EditTownModel");   // internal
            bool ok = Patch(typeof(GameStates), "TransitionToBuildMode", new Type[0], typeof(RsGateHooks), "BuildHook", "BuildOrig");
            ok &= Patch(typeof(GameStates), "TransitionToBuildMode", new Type[] { typeof(Lot), typeof(EventArgs) }, typeof(RsGateHooks), "BuildLotHook", "BuildLotOrig");
            ok &= Patch(typeof(GameStates), "TransitionToBuyMode", new Type[0], typeof(RsGateHooks), "BuyHook", "BuyOrig");
            ok &= Patch(typeof(GameStates), "TransitionToBuyMode", new Type[] { typeof(Lot), typeof(EventArgs) }, typeof(RsGateHooks), "BuyLotHook", "BuyLotOrig");
            ok &= Patch(typeof(GameStates), "TransitionToBlueprintMode", new Type[] { typeof(Lot), typeof(bool) }, typeof(RsGateHooks), "BlueprintHook", "BlueprintOrig");
            ok &= Patch(editTown, "BeginPlaceLotContents", new Type[] { typeof(UIBinInfo), typeof(ulong), typeof(int).MakeByRefType() }, typeof(RsGateHooks), "PlaceHook", "PlaceOrig");
            ok &= Patch(typeof(PlayFlowModel), "BeginPlaceLotContents", new Type[] { typeof(IExportBinContents), typeof(ulong), typeof(int).MakeByRefType() }, typeof(RsGateHooks), "NewPlaceHook", "NewPlaceOrig");
            ok &= Patch(editTown, "BeginMoveRotateLotContents", new Type[] { typeof(UIBinInfo), typeof(ulong), typeof(int).MakeByRefType() }, typeof(RsGateHooks), "MoveRotateHook", "MoveRotateOrig");
            ok &= Patch(typeof(Lot), "Bulldoze", new Type[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool) }, typeof(RsGateHooks), "BulldozeHook", "BulldozeOrig");
            sRsGates = ok;
            if (!ok) DiagLine("recskip: gates NOT all patched: no player list is written");
        }

        static int RsOutOf(ulong lot) { return RecSkipNative.Pick(18, Lo(lot), Hi(lot), 0, 0); }

        // lot null = EA picks the lot: every lot pages in
        static bool RsGate(Lot lot, string what)
        {
            ulong id = 0;
            try { if (lot != null) id = lot.LotId; }
            catch (Exception) { }
            return RsGateId(id, what, false);
        }

        // quiet = no message, for a path that runs whatever the answer is (move-in)
        static bool RsGateId(ulong id, string what, bool quiet)
        {
            try { if (!RsNative() || RecSkipNative.Stat(2) == 0) return true; }
            catch (Exception) { return true; }   // no native: nothing was skipped
            bool allow = false;
            int before = 0, epoch = sCbEpoch;
            try
            {
                before = id != 0 ? RsOutOf(id) : RecSkipNative.Stat(2);
                allow = RecSkipEnsureCore.Run(
                    delegate { return RecSkipNative.Pick(17, Lo(id), Hi(id), 0, 0); },
                    delegate { return RecSkipNative.Stat(3); },
                    delegate { return CanYield(); },
                    delegate { Simulator.Sleep(0); },
                    delegate { return DateTime.UtcNow.Ticks / 10000; },
                    delegate { return sCbEpoch != epoch; });
            }
            catch (Exception x) { ShortcutLog("recskip: gate threw " + x.GetType().Name); }
            string s = "recskip: gate " + what + " lot=0x" + id.ToString("X16") + " out=" + before + (allow ? " allow" : " block");
            sRsLast = allow ? "allow" : "block";
            ShortcutLog(s);
            DiagLine(s);
            if (!allow && !quiet) try { StyledNotification.Show(new StyledNotification.Format(kRsBlockText, StyledNotification.NotificationStyle.kSystemMessage)); } catch (Exception) { }
            return allow;
        }

        public class RsGateHooks
        {
            // false = EA's own "could not start" answer: nothing is imported, kicked or changed yet
            public bool PlaceHook(UIBinInfo info, ulong lotId, out int rot) { rot = 0; return RsGateId(lotId, "place", false) && PlaceOrig(info, lotId, out rot); }
            public bool PlaceOrig(UIBinInfo info, ulong lotId, out int rot) { rot = 0; return false; }
            public bool NewPlaceHook(IExportBinContents c, ulong lotId, out int rot) { rot = 0; return RsGateId(lotId, "place", false) && NewPlaceOrig(c, lotId, out rot); }
            public bool NewPlaceOrig(IExportBinContents c, ulong lotId, out int rot) { rot = 0; return false; }
            public bool MoveRotateHook(UIBinInfo info, ulong lotId, out int rot)   // source and target page in before EA kicks the Sims
            {
                rot = 0;
                return (info == null || RsGateId(info.LotId, "move", false)) && RsGateId(lotId, "move", false) && MoveRotateOrig(info, lotId, out rot);
            }
            public bool MoveRotateOrig(UIBinInfo info, ulong lotId, out int rot) { rot = 0; return false; }
            public static void BuildHook() { if (RsGate(null, "build")) BuildOrig(); }
            public static void BuildOrig() { }
            public static void BuildLotHook(Lot lot, EventArgs a) { if (RsGate(lot, "build")) BuildLotOrig(lot, a); }
            public static void BuildLotOrig(Lot lot, EventArgs a) { }
            public static void BuyHook() { if (RsGate(null, "buy")) BuyOrig(); }
            public static void BuyOrig() { }
            public static void BuyLotHook(Lot lot, EventArgs a) { if (RsGate(lot, "buy")) BuyLotOrig(lot, a); }
            public static void BuyLotOrig(Lot lot, EventArgs a) { }
            public static void BlueprintHook(Lot lot, bool buy) { if (RsGate(lot, "blueprint")) BlueprintOrig(lot, buy); }
            public static void BlueprintOrig(Lot lot, bool buy) { }
            public void BulldozeHook(bool destroy, bool restart, bool spawners, bool ensure)   // `this` is the Lot
            {
                if (RsGate((Lot)(object)this, "bulldoze")) BulldozeOrig(destroy, restart, spawners, ensure);
            }
            public void BulldozeOrig(bool destroy, bool restart, bool spawners, bool ensure) { }   // receives Lot.Bulldoze's original body
        }

        // test only (queue arm): the gate on the first listed community lot with records out, through EA's patched entry
        static string RsGateTest(bool bulldoze)
        {
            string op = bulldoze ? "gatebulldoze" : "gatebuy";
            foreach (Lot l in LotManager.AllLots)
            {
                if (!RsLotOk(l) || RsHasPlayerSim(l)) continue;
                int before = RsOutOf(l.LotId);
                if (before <= 0) continue;
                sRsLast = "none";
                if (bulldoze) l.Bulldoze(true, true, false, true); else GameStates.TransitionToBuyMode(l, null);
                string r = "recskip: " + op + " lot=0x" + l.LotId.ToString("X16") + " outbefore=" + before + " outafter=" + RsOutOf(l.LotId) + " gate=" + sRsLast;
                DiagLine(r);
                return r;
            }
            DiagLine("recskip: " + op + " none");
            return "recskip: " + op + " none";
        }
    }
}

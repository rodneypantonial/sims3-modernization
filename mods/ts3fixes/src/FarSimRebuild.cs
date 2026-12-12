using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Services;
using Sims3.SimIFace;
using UD = Ts3Fixes.UnloadDesimCore;

namespace Ts3Fixes
{
    // docs/handoff/far-rebuild-1212.md. All switches default off; household, selected and unknown scope: never (IsPlayerDesc, errors = household).
    //   farrebuildunseen: an NPC we made bodiless goes live at a spot no camera or household Sim sees; a wake that may wait does so for
    //     kFrbWaitS, then the least visible spot is used and logged. A save never waits and never fails because of this.
    //   clouddesimwake: the wake-first hooks (Ft4Wake) also rebuild an NPC the unload stub removed (a claim, sDs).
    // Counters 9300-9307: unseen spot, waits begun, least visible spot, claims woken, claim wakes failed, (9305 free), elders back, of them old enough.
    public static partial class Fixes
    {
        const int kFrb = 9300;
        sealed class FrbWait { public long Since, Next; }
        static readonly Dictionary<ulong, FrbWait> sFrbWaits = new Dictionary<ulong, FrbWait>();
        static int sFrbLines;

        static bool FrbOn() { return ShortcutOn("farrebuildunseen"); }
        static void FrbAdd(int i) { int[] c = PatchCounters(); if (kFrb + i < c.Length) c[kFrb + i]++; }
        static void FrbLog(string s) { if (sFrbLines++ < 200) { ShortcutLog("farrebuild: " + s); DiagLine("farrebuild: " + s); } }
        static void FrbReset() { sFrbWaits.Clear(); sFrbLines = 0; }

        static bool FrbTry(Vector3 p, List<Vector3> seen)
        {
            if (p == Vector3.Zero || p == Vector3.Invalid) return false;
            if (UfPosUnseen(p, kUfSimRadiusM)) return true;
            seen.Add(p);
            return false;
        }

        // squared distance to the nearest of the camera, its target and the household Sims (filled by UfPosUnseen this tick)
        static float FrbNear2(Vector3 p)
        {
            float m = Math.Min((p - sCamPos).LengthSqr(), (p - sCamTarget).LengthSqr());
            for (int i = 0; i < sViewerCount; i++) m = Math.Min(m, (p - sViewers[i]).LengthSqr());
            return m;
        }

        // true = at is unseen; false = at is the least visible candidate (Invalid = none). own: the Sim's own spot, asked first if ownFirst.
        // A home that is out gives no spot on its lot: that would page it in.
        static bool FrbFind(SimDescription d, Vector3 own, bool ownFirst, out Vector3 at)
        {
            List<Vector3> seen = new List<Vector3>();
            Lot home = DsHome(d);
            at = own;
            if (ownFirst && FrbTry(own, seen)) return true;
            if (home != null)
            {
                at = Service.GetPositionInRandomLot(home);   // DsMake's footpath spot
                if (FrbTry(at, seen)) return true;
                if (CbIndex(home.LotId) < 0)
                {
                    at = home.EntryPoint();
                    if (FrbTry(at, seen)) return true;
                    at = own;
                    if (!ownFirst && FrbTry(own, seen)) return true;
                }
            }
            at = Vector3.Invalid;
            float best = -1f;
            foreach (Vector3 p in seen) { float n = FrbNear2(p); if (n > best) { best = n; at = p; } }
            return false;
        }

        // the caller may come back later: true = not now
        static bool FrbWaits(SimDescription d, Vector3 own, bool ownFirst)
        {
            try
            {
                if (!FrbOn() || IsPlayerDesc(d)) return false;
                long us = CbNowUs();
                FrbWait w;
                bool have = sFrbWaits.TryGetValue(d.SimDescriptionId, out w) && us - w.Next < 5000000;   // older = another approach
                if (have && us < w.Next) return true;
                Vector3 at;
                if (!UD.RebuildWaits(FrbFind(d, own, ownFirst, out at), have ? us - w.Since : 0)) { sFrbWaits.Remove(d.SimDescriptionId); return false; }
                if (!have) { w = new FrbWait(); w.Since = us; sFrbWaits[d.SimDescriptionId] = w; FrbAdd(1); FrbLog("wait sim=" + d.FullName); }
                w.Next = us + 500000;
                return true;
            }
            catch (Exception) { return false; }
        }

        // the spot to build at; false = the caller's own (switch off, player scope, no spot, an error)
        static bool FrbAt(SimDescription d, Vector3 own, bool ownFirst, string why, out Vector3 at)
        {
            at = own;
            try
            {
                if (!FrbOn() || IsPlayerDesc(d)) return false;
                if (FrbFind(d, own, ownFirst, out at)) { FrbAdd(0); return true; }
                if (at == Vector3.Invalid) return false;
                FrbAdd(2);
                FrbLog("least-visible sim=" + d.FullName + " why=" + why + " m=" + (int)Math.Sqrt(FrbNear2(at)));
                return true;
            }
            catch (Exception) { at = own; return false; }
        }

        static bool ClwAny() { return sDs.Count != 0 && ShortcutOn("clouddesimwake") && UdOn(); }
        static bool ClwHas(SimDescription d) { return d != null && ClwAny() && sDs.ContainsKey(d.SimDescriptionId); }

        // Ft4Wake for an NPC that is no far record: before EA's code reads the Sim. A Sim still fading counts as there.
        static void ClwWake(SimDescription d, int kind)
        {
            if (!ClwHas(d)) return;
            ulong id = d.SimDescriptionId, was = sDrMaking;
            Sim s = null;
            sNoYield++;
            try
            {
                Lot home = DsHome(d);
                if (!UD.ClaimWakes(d.CreatedSim != null, GameStates.IsGameShuttingDown || GameStates.IsWorldShuttingDown, DrReturnable(d), home != null && UdAway(d, home))) return;
                Vector3 at;
                if (!FrbAt(d, Vector3.Zero, false, "claim wake", out at)) at = Service.GetPositionInRandomLot(home);
                sDrMaking = id;
                s = d.Instantiate(at);
            }
            catch (Exception) { }
            finally { sDrMaking = was; sNoYield--; }
            FrbAdd(s != null ? 3 : 4);
            FrbLog("claim " + (s != null ? "woken" : "wake FAILED, stays a claim") + " sim=" + d.FullName + " age=" + d.Age + " before=" + (kind >= 0 && kind < FarSimT4Core.kK ? FarSimT4Core.kKName[kind] : "liveness"));
        }

        // an elder is back (DsBuilt): EA's day pass sets the old-age alarm again for every listed state, with or without a body
        // [verified, AgingManager.DayPassedCallback]; AddSimDescription only lists a state that is missing.
        static void ClwElder(SimDescription d)
        {
            try
            {
                if (!ShortcutOn("clouddesimwake") || IsPlayerDesc(d) || !d.Elder || d.AgingState == null || AgingManager.Singleton == null) return;
                AgingManager.Singleton.AddSimDescription(d);
                bool old = AgingManager.Singleton.SimIsOldEnoughToTransition(d.AgingState);
                FrbAdd(6); if (old) FrbAdd(7);
                FrbLog("elder back sim=" + d.FullName + " old-enough=" + old);
            }
            catch (Exception) { }
        }
    }
}

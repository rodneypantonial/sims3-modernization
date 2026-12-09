using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Objects.Electronics;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/370 §166: master re-push after a page-in. A wall speaker (IPeripheralStereoSpeaker) sets its own default effect in
    // OnStartup and takes the lot stereo's effect only through Stereo.AddPeripheralStereoSpeaker, which its StereoMaster setter
    // calls only when the master reference changes [verified, decompiled WallMountedSpeaker.StereoMaster / OnStartup /
    // InternalOnSetLotCurrent, Stereo.RankStereosInLot]. A page-in that leaves the reference equal never pushes: EA Starlight Shores
    // lot 0x5DE50042E9F4D110 came back with 3 speakers on ep6SpeakerWallMounted_main (2A7BABD3) instead of the stereo's
    // stereoCheapContemporaryFx (80475205). The other master / dependent relations: docs/370 §166.1 (none else affected).
    //   Fix (kCloudedMasterPush, default off, needs cloudedborn): CbFinish, after EA's post-load step and before the census, replays
    //   EA's own push per dependent (CloudedMasterPushCore.SpeakerReplay picks the whole call or its effect half).
    //   Check (always with cloudedborn, switch or not): the dependent rows (master's effect or not, on, broken, broadcaster, master
    //   live / on / broken) at the mark / re-cloud page-out against the page-in; with the re-push on, the page-out rows as EA's push
    //   leaves them (CloudedMasterPushCore.Expect: a save-loaded game starts with EA's own reload loss, which the re-push repairs);
    //   a difference fails that page-in's census (k.ReplayFail, as a failed replay step).
    // Household / selected / unknown (CloudedMasterPushCore.Scope): the active household's lot and a lot of the selected Sim's
    // household are never re-pushed and not checked (never paged either); a lot with a household while there is no active household
    // yet (unknown scope, a pre-Play page-in) waits: re-pushed and checked once the scope is known (MrpLaterStep, CbStep). Memory only, nothing in a save. Counters 1952-1956.
    public static partial class Fixes
    {
        const int kMrpPushed = 1952, kMrpFxOnly = 1953, kMrpNoMaster = 1954, kMrpScope = 1955, kMrpDiffers = 1956;

        // born marks live as the mark's own class lists (cleared at the next mark pass, FpClear; game 1 marks, game 2 pages in);
        // re-cloud marks live for the world session; Later = page-ins whose scope was unknown (re-pushed once there is an active household)
        static readonly Dictionary<ulong, List<string>> sMrpBorn = new Dictionary<ulong, List<string>>(), sMrpRc = new Dictionary<ulong, List<string>>();
        static readonly List<ulong> sMrpLater = new List<ulong>();
        static FieldInfo sMrpFx, sMrpMasterFx; static bool sMrpFxLooked;

        static bool MrpOn() { return Instantiator.kCloudedMasterPush && ShortcutOn("cloudedborn"); }
        static void MrpWorldReset() { sMrpRc.Clear(); sMrpLater.Clear(); }
        static void MrpBornClear() { sMrpBorn.Clear(); }

        static int MrpScope(Lot lot)
        {
            Household act = Household.ActiveHousehold, h = lot.Household;
            Sim sel = PlumbBob.SelectedActor;
            return CloudedMasterPushCore.Scope(act == null, h != null, h != null && h == act, h != null && sel != null && sel.Household == h);
        }

        // the effect key of a speaker's music effect (mMusicVfxHandle) or of its master's own speaker effect (Stereo
        // mVfxHandleMusicLeftSpeaker, made from the same SpeakerVfxName); the census FX line's key; 0 when none
        static uint MrpFx(object o, bool master)
        {
            if (!sMrpFxLooked)
            {
                sMrpFxLooked = true;
                try { sMrpFx = typeof(WallMountedSpeaker).GetField("mMusicVfxHandle", kInstAll); sMrpMasterFx = typeof(Stereo).GetField("mVfxHandleMusicLeftSpeaker", kInstAll); } catch (Exception) { }
            }
            FieldInfo f = master ? sMrpMasterFx : sMrpFx;
            if (o == null || f == null || !f.DeclaringType.IsInstanceOfType(o)) return 0;
            Sims3.SimIFace.VisualEffect v = f.GetValue(o) as Sims3.SimIFace.VisualEffect;
            if (v == null) return 0;
            try { return (uint)World.ObjectGetProductKey(v.ObjectId).InstanceId; } catch (Exception) { return 0; }
        }

        static bool MrpMasterLive(IStereo m)
        {
            GameObject g = m as GameObject;
            return m != null && (g == null || (!g.HasBeenDestroyed && g.Proxy != null));
        }

        static List<string> MrpRows(Lot lot)
        {
            List<string> r = new List<string>();
            foreach (GameObject g in lot.GetObjects<WallMountedSpeaker>())   // the only IPeripheralStereoSpeaker (§166.1); a typed query, no lot walk
            {
                IPeripheralStereoSpeaker sp = g as IPeripheralStereoSpeaker;
                if (sp == null || g.HasBeenDestroyed) continue;
                IStereo m = sp.StereoMaster;
                bool live = MrpMasterLive(m);
                uint fx = MrpFx(g, false), mfx = live ? MrpFx(m, true) : 0;
                r.Add(CloudedMasterPushCore.Row(g.GetType().Name, fx != 0 && fx == mfx, sp.IsOn, sp.IsBroken, sp.SoundBroadcaster != null, live,
                    live && m.IsTurnedOn(), live && m.Repairable != null && m.Repairable.Broken));
            }
            return r;
        }

        // harness (CloudedBornCheck "masterpush:<hex lot id>", also with clouded off: the vanilla save / reload arm): each wall
        // speaker's row with the raw effect keys (speaker, its master's own speaker effect), logged and returned
        static string MrpOp(string op)
        {
            ulong id; Lot lot = null;
            string hex = op.Substring("masterpush:".Length);
            if (hex.StartsWith("0x")) hex = hex.Substring(2);
            if (ulong.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out id)) lot = LotManager.GetLot(id);
            if (lot == null) return "clouded-masterpush: rows lot=" + op + " REFUSED no such lot";
            List<string> l = new List<string>();
            foreach (GameObject g in lot.GetObjects<WallMountedSpeaker>())
            {
                IPeripheralStereoSpeaker sp = g as IPeripheralStereoSpeaker;
                IStereo m = sp.StereoMaster;
                bool live = MrpMasterLive(m);
                l.Add(g.GetType().Name + " fx=" + MrpFx(g, false).ToString("X8") + " mfx=" + (live ? MrpFx(m, true) : 0).ToString("X8") + " master=" + (live ? m.GetType().Name : "none")
                    + " on=" + (sp.IsOn ? 1 : 0) + " bc=" + (sp.SoundBroadcaster != null ? 1 : 0) + " mon=" + (live && m.IsTurnedOn() ? 1 : 0));
            }
            string r = "clouded-masterpush: rows lot=0x" + id.ToString("X16") + " n=" + l.Count + " fxm=" + MrpRows(lot).FindAll(delegate (string x) { return x.Contains(" fxm=1 "); }).Count + " [" + string.Join("; ", l.ToArray()) + "]";
            DiagLine(r);
            return r;
        }

        // at the born mark (FpMark) and the re-cloud page-out (RcOut, once the row is written): the dependents as they are now
        static void MrpMark(Lot lot, ulong id, bool rc)
        {
            if (lot == null || !ShortcutOn("cloudedborn")) return;
            Dictionary<ulong, List<string>> d = rc ? sMrpRc : sMrpBorn;
            try { List<string> r = MrpRows(lot); if (r.Count > 0) d[id] = r; else d.Remove(id); }
            catch (Exception x) { DiagLine("clouded-masterpush: mark lot=0x" + id.ToString("X16") + " threw " + x.GetType().Name); }
        }

        // CbFinish, after EA's post-load step, before the census: the re-push (switch on), then the dependent check; returns 1 when
        // the check differs (the caller adds it to k.ReplayFail so the census of this page-in fails), else 0
        static int MrpPageIn(Lot lot, ulong id) { return MrpRun(lot, id, false); }

        // CbStep: page-ins whose scope was unknown (no active household yet, the lot has a household) once the scope is known
        static void MrpLaterStep()
        {
            if (sMrpLater.Count == 0 || Household.ActiveHousehold == null) return;
            List<ulong> l = new List<ulong>(sMrpLater); sMrpLater.Clear();
            foreach (ulong id in l)
                try { MrpRun(LotManager.GetLot(id), id, true); }
                catch (Exception x) { DiagLine("clouded-masterpush: later lot=0x" + id.ToString("X16") + " threw " + x.GetType().Name); }
        }

        static int MrpRun(Lot lot, ulong id, bool late)
        {
            if (lot == null) { sMrpBorn.Remove(id); sMrpRc.Remove(id); return 0; }
            int[] c = PatchCounters();
            int pushed = 0, fxOnly = 0, noMaster = 0;
            bool on = MrpOn();
            if (on)
            {
                int scope = MrpScope(lot);
                if (scope == CloudedMasterPushCore.kScopeHousehold)
                {
                    // never paged (household lots stay in); nothing pushed and nothing expected of its speakers
                    c[kMrpScope]++; sMrpBorn.Remove(id); sMrpRc.Remove(id);
                    DiagLine("clouded-masterpush: lot=0x" + id.ToString("X16") + " scope=household pushed=0 check=skipped");
                    return 0;
                }
                if (scope == CloudedMasterPushCore.kScopeLater)
                {
                    if (!sMrpLater.Contains(id)) sMrpLater.Add(id);
                    DiagLine("clouded-masterpush: lot=0x" + id.ToString("X16") + " deferred scope=unknown (no active household yet)");
                    return 0;
                }
                foreach (GameObject g in lot.GetObjects<WallMountedSpeaker>())   // the only IPeripheralStereoSpeaker (§166.1); a typed query, no lot walk
                {
                    IPeripheralStereoSpeaker sp = g as IPeripheralStereoSpeaker;
                    if (sp == null || g.HasBeenDestroyed) continue;
                    try
                    {
                        IStereo m = sp.StereoMaster;
                        bool live = MrpMasterLive(m);
                        int how = CloudedMasterPushCore.SpeakerReplay(m != null, !live, sp.IsOn, sp.IsBroken, sp.SoundBroadcaster != null,
                            live && m.IsTurnedOn(), live && m.Repairable != null && m.Repairable.Broken);
                        if (how == CloudedMasterPushCore.kAdd) { m.AddPeripheralStereoSpeaker(sp); pushed++; }   // EA's master-change push
                        else if (how == CloudedMasterPushCore.kAddDrop)
                        {
                            m.AddPeripheralStereoSpeaker(sp); pushed++;
                            ReactionBroadcaster bc = sp.SoundBroadcaster;   // TurnOff's own cleanup of the broadcaster the push made
                            if (bc != null) { bc.Dispose(); sp.SoundBroadcaster = null; }
                        }
                        else if (how == CloudedMasterPushCore.kFxOnly)
                        {
                            PropertyInfo p = m.GetType().GetProperty("SpeakerVfxName", kInstAll);
                            string name = p != null ? p.GetValue(m, null) as string : null;
                            if (name != null) { sp.SetupEffects(name); fxOnly++; } else noMaster++;   // its effect half
                        }
                        else noMaster++;
                    }
                    catch (Exception x) { DiagLine("clouded-masterpush: lot=0x" + id.ToString("X16") + " " + g.GetType().Name + " threw " + x.GetType().Name); }
                }
                c[kMrpPushed] += pushed; c[kMrpFxOnly] += fxOnly; c[kMrpNoMaster] += noMaster;
                if (pushed + fxOnly + noMaster > 0) DiagLine("clouded-masterpush: lot=0x" + id.ToString("X16") + " pushed=" + pushed + " fx-only=" + fxOnly + " no-master=" + noMaster + (late ? " late=1" : ""));
            }
            List<string> was;
            if (sMrpRc.TryGetValue(id, out was)) sMrpRc.Remove(id);
            else if (sMrpBorn.TryGetValue(id, out was)) sMrpBorn.Remove(id);
            else return 0;
            List<string> d;
            try { d = CloudedMasterPushCore.Diff(on ? CloudedMasterPushCore.Expect(was) : was, MrpRows(lot)); }
            catch (Exception x) { DiagLine("clouded-masterpush: check lot=0x" + id.ToString("X16") + " threw " + x.GetType().Name); return 1; }
            DiagLine("clouded-masterpush: check lot=0x" + id.ToString("X16") + " dependents=" + was.Count + (late ? " late=1" : "") + (d.Count == 0 ? " equal" : " differs [" + string.Join("; ", d.ToArray()) + "]"));
            if (d.Count == 0) return 0;
            c[kMrpDiffers]++;
            return 1;
        }
    }
}

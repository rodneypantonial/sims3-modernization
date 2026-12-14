using System;
using System.Reflection;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // socialworkeronlot (#87, what and why: EaFixes.cs). With the worker already on the lot, EA's WaitToRoute.Init starts
    // RouteToLot at once, inside the situation's constructor. Here the visit stays in WaitToRoute for one sim-minute on EA's
    // own alarm (WaitToRoute.TimeToRoute, always saved), as EA does when the worker is elsewhere. A save made in that minute
    // holds only EA's classes and goes on with or without this mod; EA's CleanUp removes the alarm when the visit ends.
    // TimeToRoute also makes EA's own off-lot checks: an adoption or put-up visit waits again while no teen or older is home.
    public static partial class Fixes
    {
        delegate Situation SwState();

        static Situation sSwHold;  // the visit whose EA WaitToRoute.Init runs now: its RouteToLot must not start yet
        static bool sSwHeld;       // and it did ask to start
        static Situation sSwWait;  // the visit whose new WaitToRoute only gets the alarm

        static void ApplySocialWorkerOnLot()
        {
            Patch(typeof(SocialWorkerChildAbuseSituation.RouteToLot), "Init", typeof(SwAbuseHook), "InitHook", "InitOrig");
            Patch(typeof(SocialWorkerAdoptionSituation.RouteToLot), "Init", typeof(SwAdoptHook), "InitHook", "InitOrig");
            Patch(typeof(SocialWorkerPetAdoptionSituation.RouteToLot), "Init", typeof(SwPetAdoptHook), "InitHook", "InitOrig");
            Patch(typeof(SocialWorkerPetPutUpSituation.RouteToLot), "Init", typeof(SwPutUpHook), "InitHook", "InitOrig");
            Patch(typeof(SocialWorkerChildAbuseSituation.WaitToRoute), "Init", typeof(SwAbuseWaitHook), "InitHook", "InitOrig");
            Patch(typeof(SocialWorkerAdoptionSituation.WaitToRoute), "Init", typeof(SwAdoptWaitHook), "InitHook", "InitOrig");
            Patch(typeof(SocialWorkerPetAdoptionSituation.WaitToRoute), "Init", typeof(SwPetAdoptWaitHook), "InitHook", "InitOrig");
            Patch(typeof(SocialWorkerPetPutUpSituation.WaitToRoute), "Init", typeof(SwPutUpWaitHook), "InitHook", "InitOrig");
        }

        // RouteToLot.Init: true while EA's WaitToRoute.Init of the same visit runs. Every other call runs at once.
        static bool SwHold(Situation parent)
        {
            if (parent == null || sSwHold != parent) return false;
            sSwHeld = true;
            return true;
        }

        static void SwWaitInit(Situation wait, Situation parent, Sim worker, AlarmTimerCallback init, SwState again)
        {
            FieldInfo alarm = wait.GetType().GetField("mAlarmHandle", kInstAll);
            MethodInfo time = wait.GetType().GetMethod("TimeToRoute", kInstAll);
            AlarmManager am = AlarmManager.Global;
            if (parent != null && sSwWait == parent)
            {
                AlarmHandle h = am.AddAlarm(1f, TimeUnit.Minutes, (AlarmTimerCallback)Bind(typeof(AlarmTimerCallback), wait, time), "Ts3Fixes socialworkeronlot", AlarmType.AlwaysPersisted, worker);
                am.AlarmWillYield(h); // the mark is saved with the alarm
                alarm.SetValue(wait, h);
                return;
            }
            bool on = alarm != null && time != null && worker != null && wait.Lot != null && ShortcutOn("socialworkeronlot");
            if (!on || worker.LotCurrent != wait.Lot)
            {
                init();
                // the worker can be on the lot when EA's longer wait ends
                if (on && parent.Child == wait) am.AlarmWillYield((AlarmHandle)alarm.GetValue(wait));
                return;
            }
            sSwHold = parent;
            sSwHeld = false;
            try { init(); }
            finally { sSwHold = null; }
            if (!sSwHeld || parent.SituationExited) return; // EA's Init ended the visit itself
            // SetState cleans up the RouteToLot that never started; child abuse's CleanUp counts the worker's socials down once
            if (parent is SocialWorkerChildAbuseSituation) worker.EnableSocialsOnSim();
            sSwWait = parent;
            try { parent.SetState(again()); }
            finally { sSwWait = null; }
            PatchCounters()[383]++;
        }

        public class SwAbuseHook
        {
            public void InitHook(SocialWorkerChildAbuseSituation parent) { if (!SwHold(parent)) InitOrig(parent); }
            public void InitOrig(SocialWorkerChildAbuseSituation parent) { } // receives RouteToLot.Init's original header
        }
        public class SwAdoptHook
        {
            public void InitHook(SocialWorkerAdoptionSituation parent) { if (!SwHold(parent)) InitOrig(parent); }
            public void InitOrig(SocialWorkerAdoptionSituation parent) { }
        }
        public class SwPetAdoptHook
        {
            public void InitHook(SocialWorkerPetAdoptionSituation parent) { if (!SwHold(parent)) InitOrig(parent); }
            public void InitOrig(SocialWorkerPetAdoptionSituation parent) { }
        }
        public class SwPutUpHook
        {
            public void InitHook(SocialWorkerPetPutUpSituation parent) { if (!SwHold(parent)) InitOrig(parent); }
            public void InitOrig(SocialWorkerPetPutUpSituation parent) { }
        }

        // `this` is really the WaitToRoute. InitOrig is a compiled call: reflection cannot invoke a swapped Init (Mono's
        // InternalInvoke checks the target against the hook class, RefTable.cs).
        public class SwAbuseWaitHook
        {
            public void InitHook(SocialWorkerChildAbuseSituation parent) { SwWaitInit((object)this as Situation, parent, parent.Worker, delegate { InitOrig(parent); }, delegate { return new SocialWorkerChildAbuseSituation.WaitToRoute(parent); }); }
            public void InitOrig(SocialWorkerChildAbuseSituation parent) { } // receives WaitToRoute.Init's original header
        }
        public class SwAdoptWaitHook
        {
            public void InitHook(SocialWorkerAdoptionSituation parent) { SwWaitInit((object)this as Situation, parent, parent.Worker, delegate { InitOrig(parent); }, delegate { return new SocialWorkerAdoptionSituation.WaitToRoute(parent); }); }
            public void InitOrig(SocialWorkerAdoptionSituation parent) { }
        }
        public class SwPetAdoptWaitHook
        {
            public void InitHook(SocialWorkerPetAdoptionSituation parent) { SwWaitInit((object)this as Situation, parent, parent.Worker, delegate { InitOrig(parent); }, delegate { return new SocialWorkerPetAdoptionSituation.WaitToRoute(parent); }); }
            public void InitOrig(SocialWorkerPetAdoptionSituation parent) { }
        }
        public class SwPutUpWaitHook
        {
            public void InitHook(SocialWorkerPetPutUpSituation parent) { SwWaitInit((object)this as Situation, parent, parent.Worker, delegate { InitOrig(parent); }, delegate { return new SocialWorkerPetPutUpSituation.WaitToRoute(parent); }); }
            public void InitOrig(SocialWorkerPetPutUpSituation parent) { }
        }
    }
}
// tools/selftest/socialworker/run.ts
// mutant: ["route state starts inside the constructor","if (parent == null || sSwHold != parent) return false;","return false;"]
// mutant: ["route state never starts","if (parent == null || sSwHold != parent) return false;",""]
// mutant: ["alarm not saved","AlarmType.AlwaysPersisted, worker)","AlarmType.NeverPersisted, worker)"]
// mutant: ["our alarm cannot yield","am.AlarmWillYield(h);",""]
// mutant: ["alarm outlives the visit","alarm.SetValue(wait, h);",""]
// mutant: ["EA's alarm cannot yield","if (on && parent.Child == wait) am.AlarmWillYield(","if (false) am.AlarmWillYield("]
// mutant: ["switch ignored","&& ShortcutOn(\"socialworkeronlot\")",""]
// mutant: ["off the lot waits one minute","if (!on || worker.LotCurrent != wait.Lot)","if (!on)"]
// mutant: ["refused visit waits","if (!sSwHeld || parent.SituationExited) return;",""]
// mutant: ["worker's socials stay off","if (parent is SocialWorkerChildAbuseSituation) worker.EnableSocialsOnSim();",""]
// mutant: ["hold never ends","finally { sSwHold = null; }","finally { }"]
// mutant: ["wait flag never ends","finally { sSwWait = null; }","finally { }"]
// mutant: ["no new wait state","try { parent.SetState(again()); }","try { }"]
// mutant: ["not counted","PatchCounters()[383]++;",""]

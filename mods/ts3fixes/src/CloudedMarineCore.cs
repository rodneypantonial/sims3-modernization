using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // Sharks and dolphins of a dive lot are removed with EA's own Destroy, then the lot clouds (docs/handoff/tasklots-marine-1231.md).
    // Pure: the order of the steps and every refusal. The game side is CloudedMarine.cs.
    public static class CloudedMarineCore
    {
        public const long kFreeUs = 150000;   // the NPC must have let go within this, else the lot stays in and the next scan tries again
        public const long kStepUs = 50000;    // one sim step's budget (target 50 ms, never over 200): the rest goes on in the next step

        public interface IWorld
        {
            long NowUs();
            List<object> Animals();                 // every MarineLifeBase on the lot
            bool PlayerOnLot();                     // household, selected or unknown-scope Sim
            bool EaClass(object animal);            // exactly EA's Shark or Dolphin
            List<object> Users(object animal);      // Sims with an interaction that targets the animal
            bool Player(object sim);                // unknown counts as household
            bool Dying(object sim);
            bool AttackState(object animal);        // IsAttacking, or in an attack state (IsAttacking is false in AttackInit)
            string Line(object animal);             // class, object id, state
            void DisableAttack(object animal);
            void Mark(object animal);               // Destroying: its script idles, so SharkAttack.Cleanup cannot start a route
            void ClearRoute(object animal);
            void Cancel(object sim);
            bool Free(object sim, object animal);
            void Destroy(object animal);
            void DropJigs();                        // attack jigs of the cancelled interactions that are still there
            void Log(string line);
        }

        public static bool Busy(bool attackState, int users) { return attackState || users > 0; }

        // null = the removal may run; checked before anything is changed
        static string Refusal(IWorld w, List<object> animals, List<List<object>> users)
        {
            if (w.PlayerOnLot()) return "a household, selected or unknown Sim is on the lot";
            foreach (object a in animals)
            {
                if (!w.EaClass(a)) return "marine animal of a class that is not EA's: " + w.Line(a);
                List<object> u = w.Users(a);
                foreach (object s in u)
                {
                    if (w.Player(s)) return "a household, selected or unknown Sim uses " + w.Line(a);
                    if (w.Dying(s)) return "a dying Sim uses " + w.Line(a);   // the clouding job's own dying rule decides
                }
                users.Add(u);
            }
            return null;
        }

        sealed class Clock
        {
            public long Start, Max, Total;
            public int Steps = 1;
            public bool Over(long now) { return now - Start >= kStepUs; }
            public void End(long now) { long d = now - Start; Total += d; if (d > Max) Max = d; }
            public void Next(long now) { Start = now; Steps++; }
        }

        // yields = one sim step passed; why[0] != null after the walk = keep the lot in.
        // A marked animal is motionless, so every way out after Mark destroys it (its spawner then makes a new one).
        public static IEnumerator<bool> Run(IWorld w, string[] why)
        {
            Clock c = new Clock(); c.Start = w.NowUs();
            List<object> animals = w.Animals();
            if (animals.Count == 0) yield break;
            List<List<object>> users = new List<List<object>>();
            why[0] = Refusal(w, animals, users);
            if (why[0] != null) { w.Log("kept " + why[0]); yield break; }
            foreach (object a in animals) w.DisableAttack(a);
            List<string> lines = new List<string>();
            bool[] marked = new bool[animals.Count];
            bool cancelled = false;
            for (int i = 0; i < animals.Count; i++)
            {
                if (c.Over(w.NowUs()))
                {
                    c.End(w.NowUs()); yield return false; c.Next(w.NowUs());
                    why[0] = Refusal(w, animals, new List<List<object>>());   // a household Sim can arrive between steps
                    if (why[0] != null) break;
                }
                object a = animals[i];
                bool busy = Busy(w.AttackState(a), users[i].Count);
                lines.Add(w.Line(a) + " busy=" + (busy ? 1 : 0) + " npc-users=" + users[i].Count);
                if (!busy) continue;
                marked[i] = cancelled = true;
                w.Mark(a);
                w.ClearRoute(a);
                foreach (object s in users[i]) w.Cancel(s);
            }
            if (cancelled)
            {
                long t0 = w.NowUs();
                bool free = false;
                while (!free)
                {
                    c.End(w.NowUs()); yield return false; c.Next(w.NowUs());   // at least one step: the cancel and any one-shot route plan end here
                    free = true;
                    for (int i = 0; i < animals.Count; i++)
                        if (marked[i]) foreach (object s in users[i]) if (!w.Free(s, animals[i])) free = false;
                    if (!free && w.NowUs() - t0 >= kFreeUs) { why[0] = "NPC still held by a marine animal (retry)"; break; }
                }
                if (why[0] == null) why[0] = Refusal(w, animals, new List<List<object>>());
            }
            List<object> left = new List<object>(animals);
            for (int i = 0; i < animals.Count; i++)
            {
                if (why[0] != null && !marked[i]) continue;
                if (c.Over(w.NowUs()))
                {
                    c.End(w.NowUs()); yield return false; c.Next(w.NowUs());
                    if (why[0] == null) why[0] = Refusal(w, left, new List<List<object>>());
                    if (why[0] != null && !marked[i]) continue;
                }
                w.Destroy(animals[i]);
                left.Remove(animals[i]);
                w.Log("removed " + lines[i]);
            }
            if (cancelled) w.DropJigs();
            if (why[0] == null && w.Animals().Count > 0) why[0] = "a marine animal is still on the lot after Destroy (retry)";
            if (why[0] != null) w.Log("kept " + why[0]);
            c.End(w.NowUs());
            w.Log("time us=" + c.Max + " total-us=" + c.Total + " steps=" + c.Steps);
        }
    }
}

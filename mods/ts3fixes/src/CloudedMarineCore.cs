using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // Sharks and dolphins of a dive lot are removed with EA's own Destroy, then the lot clouds (docs/handoff/tasklots-marine-1231.md).
    // Pure: the order of the steps and every refusal. The game side is CloudedMarine.cs.
    public static class CloudedMarineCore
    {
        public const long kFreeUs = 150000;   // the NPC must have let go within this, else the lot stays in and the next scan tries again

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

        // yields = one sim step passed; why[0] != null after the walk = keep the lot in
        public static IEnumerator<bool> Run(IWorld w, string[] why)
        {
            List<object> animals = w.Animals();
            if (animals.Count == 0) yield break;
            List<List<object>> users = new List<List<object>>();
            why[0] = Refusal(w, animals, users);
            if (why[0] != null) { w.Log("kept " + why[0]); yield break; }
            foreach (object a in animals) w.DisableAttack(a);
            List<string> lines = new List<string>();
            bool cancelled = false;
            for (int i = 0; i < animals.Count; i++)
            {
                object a = animals[i];
                bool busy = Busy(w.AttackState(a), users[i].Count);
                lines.Add(w.Line(a) + " busy=" + (busy ? 1 : 0) + " npc-users=" + users[i].Count);
                if (!busy) continue;
                w.Mark(a);
                w.ClearRoute(a);
                foreach (object s in users[i]) w.Cancel(s);
                cancelled = true;
            }
            if (cancelled)
            {
                long t0 = w.NowUs();
                bool free = false;
                while (!free)
                {
                    yield return false;   // at least one step: the cancel and any one-shot route plan end here
                    free = true;
                    for (int i = 0; i < animals.Count; i++)
                        foreach (object s in users[i]) if (!w.Free(s, animals[i])) free = false;
                    if (!free && w.NowUs() - t0 >= kFreeUs) { why[0] = "NPC still held by a marine animal (retry)"; w.Log("kept " + why[0]); yield break; }
                }
                // a household Sim can arrive or join during the steps above
                why[0] = Refusal(w, animals, new List<List<object>>());
                if (why[0] != null) { w.Log("kept " + why[0]); yield break; }
            }
            for (int i = 0; i < animals.Count; i++)
            {
                w.Destroy(animals[i]);
                w.Log("removed " + lines[i]);
            }
            if (w.Animals().Count > 0) { why[0] = "a marine animal is still on the lot after Destroy (retry)"; w.Log("kept " + why[0]); }
        }
    }
}

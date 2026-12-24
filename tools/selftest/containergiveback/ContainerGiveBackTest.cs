using System;
using System.Collections.Generic;
using Sims3.Gameplay;

public class ResetException : Exception { }
public interface IGameObject { bool HasBeenDestroyed { get; } void Destroy(); }
public class Obj : IGameObject { public bool Dead; public bool HasBeenDestroyed { get { return Dead; } } public void Destroy() { Dead = true; } }
public class CraftedToyBoxToy : Obj { }

namespace Sims3.Gameplay
{
    public class InventoryItem { public IGameObject Object; public bool InUse; }
    public class InventoryStack { public List<InventoryItem> List = new List<InventoryItem>(); }
    // The order of steps is the game's: listed or unlisted first, listeners after.
    public class Inventory
    {
        public Dictionary<uint, InventoryStack> InventoryItems = new Dictionary<uint, InventoryStack>();
        public IGameObject Bad; public string At = ""; uint next = 1;
        void Hit(string step, IGameObject o) { if (o == Bad && At == step) throw new Exception(step); if (o == Bad && At == step + "-reset") throw new ResetException(); }
        public void Put(IGameObject o, bool inUse) { InventoryStack s = new InventoryStack(); s.List.Add(new InventoryItem { Object = o, InUse = inUse }); InventoryItems[next++] = s; }
        public void RemoveByForce(IGameObject o)
        {
            Hit("before-remove", o);
            foreach (uint k in new List<uint>(InventoryItems.Keys)) if (InventoryItems[k].List[0].Object == o) InventoryItems.Remove(k);
            Hit("after-remove", o);
        }
        public bool TryToAdd(IGameObject o) { if (o == Bad && At == "refuse") return false; Hit("before-add", o); Put(o, false); Hit("after-add", o); return true; }
        public uint CreateNewStack(IGameObject o) { Put(o, false); return next - 1; }
    }
}

public static partial class T
{
    static int Main()
    {
        int bad = 0;
        foreach (string at in new[] { "", "before-remove", "after-remove", "after-remove-reset", "before-add", "before-add-reset", "after-add", "after-add-reset", "refuse" })
        {
            Inventory box = new Inventory(), family = new Inventory();
            Obj[] toys = { new CraftedToyBoxToy(), new CraftedToyBoxToy(), new CraftedToyBoxToy() };
            Obj stock = new Obj();
            foreach (Obj t in toys) box.Put(t, t == toys[2]); // the last one is in use
            box.Put(stock, false);
            box.Bad = family.Bad = toys[1]; box.At = family.At = at;
            bool reset = false; int moved = -1;
            try { moved = CgbMove(box, 2, family, new int[1]); } catch (ResetException) { reset = true; }
            bool stays = at == "before-remove", refused = at == "refuse", ok = reset == at.EndsWith("-reset") && CgbHolds(box, stock) && !CgbHolds(family, stock);
            for (int i = 0; i < 3; i++)
            {
                bool odd = i == 1 && (stays || refused);
                ok &= CgbHolds(family, toys[i]) == !odd && CgbHolds(box, toys[i]) == (i == 1 && stays) && toys[i].Dead == (i == 1 && refused);
            }
            ok &= family.InventoryItems.Count == (stays || refused ? 2 : 3) && (reset || moved == family.InventoryItems.Count);
            Console.WriteLine((ok ? "ok   " : "FAIL ") + (at == "" ? "plain" : at));
            if (!ok) bad++;
        }
        return bad;
    }
}

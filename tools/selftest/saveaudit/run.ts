// Offline self-check of the save fixes from the 12-22 design audit: each case cuts the shipped method, throws or races at
// the point the audit row names, and its mutants (the old code) must fail.   node tools/selftest/saveaudit/run.ts
import { behaviour, failures, fix, method, swap, wiring } from './lib.ts';

// ---- A3: a throw during the re-cloud detach never leaves a container emptied, and the lot is booked as out ----
const rc = fix('CloudedRecloud.cs');
const a3 = method(rc, 'static int RcDetach(') + '\n' + method(rc, 'static void RcEmpty(');
behaviour('a3-detach', (body) => `using System; using System.Collections.Generic; using System.Reflection;
class InventoryStack {} class Inventory { Dictionary<uint, InventoryStack> mItems = new Dictionary<uint, InventoryStack>(); public object CommodityInteractionMap = new object();
  public Inventory() { mItems[1] = new InventoryStack(); } public bool Full { get { return mItems.Count == 1 && CommodityInteractionMap != null; } } public bool Empty { get { return mItems.Count == 0 && CommodityInteractionMap == null; } } }
class Obj { public bool Throws, Out; public void UnParent() { if (Throws) throw new Exception("slot"); Out = true; } }
class RcKept { public int Kind; public Obj Item = new Obj(); public ulong Container; }
static class RecloudCore { public const int kKeptSlotted = 1; }
static class T {
  static FieldInfo sRcItemsField; static Dictionary<ulong, Inventory> sInv = new Dictionary<ulong, Inventory>();
  static Inventory RcContainerInventory(ulong id) { Inventory i; sInv.TryGetValue(id, out i); return i; }
  ${body}
  static RcKept K(ulong c) { RcKept k = new RcKept(); k.Container = c; return k; }
  static RcKept S(bool throws) { RcKept k = new RcKept(); k.Kind = 1; k.Item.Throws = throws; return k; }
  static bool Detach(List<RcKept> l, List<Inventory> e) { try { RcDetach(l, e); return true; } catch (Exception) { return false; } }
  static int Main() {
    sInv[1] = new Inventory(); sInv[2] = new Inventory();
    List<Inventory> e = new List<Inventory>();
    if (Detach(new List<RcKept> { K(1), K(9) }, e) || !sInv[1].Full) return 1;          // second container gone
    if (Detach(new List<RcKept> { K(1), S(false), S(true) }, e) || !sInv[1].Full) return 2;   // UnParent throws after one item
    e.Clear(); RcKept s = S(false);
    if (RcDetach(new List<RcKept> { K(1), K(1), s, K(2) }, e) != 4 || e.Count != 2 || !s.Item.Out || !sInv[1].Full || !sInv[2].Full) return 3;
    RcEmpty(e);
    return sInv[1].Empty && sInv[2].Empty ? 0 : 4;
  }
}`, a3, [['empty-first', swap(a3, 'empty.Add(inv);', 'empty.Add(inv); sRcItemsField.SetValue(inv, new Dictionary<uint, InventoryStack>()); inv.CommodityInteractionMap = null;')]]);

wiring('a3-drop', (s: string) => {
  const e: string[] = [], o = s.slice(s.indexOf('rc = CloudedIc.OutWrite('), s.indexOf('// ---- sliced drop'));
  const rec = o.indexOf('sl.Before = before;'), t = o.indexOf('string dropFail = null;'), hull = o.indexOf('RcHullsOut(rkDrop)'), ring = o.indexOf('RcRingStart(sl);'), emp = o.indexOf('RcEmpty(empty);'), c = o.indexOf('catch (Exception x)\n            {\n                sRcDamaged = true;'), book = o.indexOf('RcDropThrew(sl, x);\n            }');
  if (!(rec > 0 && t > rec && hull > t)) e.push('the drop record is whole before the first step that can throw');
  if (!(ring > t && emp > ring && c > emp && book > c)) e.push('the inventories are emptied last inside the try, whose catch books the lot as out');
  if (o.slice(emp + 'RcEmpty(empty);'.length, c).replace(/\/\/.*|[\s}]/g, '') !== '') e.push('nothing runs after the emptying');
  return e;
}, rc, [
  ['no-book', swap(rc, 'RcDropThrew(sl, x);\n            }', '}')],
  ['empty-early', swap(swap(rc, 'RcEmpty(empty);   //', '//'), 'sl.Detached = RcDetach(kept, empty);', 'sl.Detached = RcDetach(kept, empty); RcEmpty(empty);')],
]);

process.exit(failures() === 0 ? 0 : 1);

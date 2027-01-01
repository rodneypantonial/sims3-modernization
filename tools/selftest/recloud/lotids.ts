// cloudedrecloudlotids: RcLotIds and CbLotIds of the real source run against a fake lot: both arms give the same ids in the same
// order, the on arm in one call; no reader inside the re-cloud's walk or commit goes back to one call per object. Then mutants.
import { execFileSync, CSC } from '../csc-shim.ts';
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const cut = (s: string, head: string) => { const a = s.indexOf(head); if (a < 0) throw new Error('lotids: not found: ' + head); return s.slice(a, s.indexOf('\n        }\n', a) + 11); };
const READERS = ['static List<ulong> RcTaskIds(ulong id,', 'static string RcTaskPre(ulong id)', 'static List<string> RcCensus(ulong id, List<ulong> ids)',
  'static List<string> RcPose(ulong id, Dictionary<ulong, bool> skip)', 'static long RcGen(ulong id)', 'static string RcStale(ulong id, List<ulong> census, long gen, out long g)', 'static IEnumerator<bool> RcOutIter('];

export function lotIds(src: string, out: string): boolean {
  const read = (f: string) => readFileSync(join(src, f), 'utf8').replace(/\r\n/g, '\n');
  const rc = read('CloudedRecloud.cs'), born = read('CloudedBorn.cs');
  const wired = (s: string) => READERS.every(h => { const b = cut(s, h); return b.includes('RcLotIds(id)') && !b.includes('CloudedIc.LotObject('); });
  const runs = (r: string, tag: string): boolean => {
    const cs = join(out, `RecloudLotIds${tag}.cs`), exe = join(out, `RecloudLotIds${tag}.exe`);
    writeFileSync(cs, `using System; using System.Collections.Generic;
static class CloudedIc {
    public static ulong[] Lot = new ulong[0]; public static int One, Bulk; public static bool V8 = true;
    public static int LotCount(uint lo, uint hi) { return Lot.Length; }
    public static ulong LotObject(uint lo, uint hi, int i) { One++; return Lot[i]; }
    public static bool IcV8() { return V8; }
    public static int LotObjects(uint lo, uint hi, ulong[] a) { Bulk++; Array.Copy(Lot, a, a.Length); return Lot.Length; }
}
static class T {
    static bool sOn; static bool ShortcutOn(string n) { return n == "cloudedrecloudlotids" && sOn; }
    static uint Lo(ulong i) { return (uint)i; } static uint Hi(ulong i) { return (uint)(i >> 32); }
    static void CxAdd(string a, long b, long c, long d, long e) { }
${cut(born, 'static ulong[] CbLotIds(ulong id, out int n)')}
${cut(r, 'static List<ulong> RcLotIds(ulong id)')}
    static bool Ask(bool on, bool v8, int one, int bulk) {
        sOn = on; CloudedIc.V8 = v8; CloudedIc.One = CloudedIc.Bulk = 0;
        List<ulong> r = RcLotIds(7);
        if (r.Count != CloudedIc.Lot.Length) return false;
        for (int i = 0; i < r.Count; i++) if (r[i] != CloudedIc.Lot[i]) return false;
        return CloudedIc.One == one && CloudedIc.Bulk == bulk;
    }
    static int Main() {
        if (RcLotIds(7).Count != 0) return 1;
        CloudedIc.Lot = new ulong[] { 5, 0, 0x100000002UL, 5 };   // an unreadable object is 0 and stays in, a double stays double
        return Ask(false, true, 4, 0) && Ask(true, true, 0, 1) && Ask(true, false, 4, 0) ? 0 : 1;
    }
}`);
    execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, cs], { stdio: 'inherit' });
    try { execFileSync(exe, [], { stdio: 'ignore' }); return true; } catch { return false; }
  };
  const swap = (a: string, b: string) => { if (rc.split(a).length !== 2) throw new Error('lotids mutant: not once: ' + a); return rc.replace(a, () => b); };
  if (!wired(rc) || !runs(rc, '')) { console.error('FAIL recloud lotids: ids differ, too many calls, or a reader asks per object'); return false; }
  const bad: string[] = [];
  if (runs(swap('if (ShortcutOn("cloudedrecloudlotids")) return', 'if (n0) return').replace('int n;\n            if (n0)', 'int n; bool n0 = false;\n            if (n0)'), 'M1')) bad.push('switch ignored: per object');
  if (runs(swap('if (ShortcutOn("cloudedrecloudlotids")) return', 'return'), 'M2')) bad.push('switch ignored: always one call');
  if (runs(swap('for (int i = 0; i < n; i++) r.Add(CloudedIc.LotObject(Lo(id), Hi(id), i));', 'for (int i = 1; i < n; i++) r.Add(CloudedIc.LotObject(Lo(id), Hi(id), i));'), 'M3')) bad.push('old arm loses the first id');
  if (wired(swap('                List<ulong> now = RcLotIds(id);', '                List<ulong> now = new List<ulong>(); now.Add(CloudedIc.LotObject(Lo(id), Hi(id), 0));'))) bad.push('commit check asks per object');
  if (wired(swap('ids.AddRange(RcLotIds(id));', 'ids.Add(CloudedIc.LotObject(Lo(id), Hi(id), 0));'))) bad.push('task walk asks per object');
  if (bad.length) { console.error('FAIL recloud lotids mutants survived: ' + bad.join('; ')); return false; }
  console.log('PASS recloud lotids: same ids in one call, 7 readers wired, 5 mutants killed');
  return true;
}

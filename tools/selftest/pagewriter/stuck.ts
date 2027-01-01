// a lot whose booking keeps throwing: the real methods compiled against PwStuckTest.cs, plus mutants
import { readFileSync, writeFileSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { execFileSync, CSC } from '../csc-shim.ts';

export function stuckLot(srcDir: string, out: string, mutate: boolean): boolean {
  const cut = (f: string, from: string, to: string) => {
    const t = readFileSync(join(srcDir, f), 'utf8').replace(/\r\n/g, '\n'), a = t.indexOf(from), b = t.indexOf(to, a);
    if (a < 0 || b < 0) throw new Error('stuck test anchor missing: ' + from);
    return t.slice(a, b);
  };
  const ad = 'CloudedPwAdapter.cs';
  const port = cut(ad, 'readonly Dictionary<ulong, long> mUnbooked', 'public void WorldGone()') + cut(ad, 'public bool HalfOut(', 'public bool OutOfPlay()')
    + cut(ad, 'public string ConfirmGate(', 'public bool Swap(') + cut(ad, 'public bool Dropping(', 'public bool LotOut(');
  const game = cut('CloudedHouseboats.cs', 'static bool HbPageUnit(', '// once per world session in live mode') + cut('CloudedRecloud.cs', 'static RcLot RcLotOf(', '// a drop that threw: its page');
  const stub = readFileSync(join(import.meta.dirname, 'PwStuckTest.cs'), 'utf8');
  const run = (p: string, g: string) => {
    const cs = join(out, 'stuck.cs'), exe = join(out, 'stuck.exe');
    rmSync(exe, { force: true });
    writeFileSync(cs, stub.replace('//PORT', () => p).replace('//GAME', () => g));
    try { execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', '/nowarn:649,169,414', '/define:TS3_PAGEWRITER', `/out:${exe}`, cs, join(srcDir, 'RecloudCore.cs'), join(srcDir, 'CloudedHouseboatsCore.cs')], { stdio: 'pipe' }); }
    catch (e: any) { return 'compile: ' + String(e.stdout ?? e).slice(0, 900); }
    try { execFileSync(exe, [], { stdio: 'pipe', timeout: 30_000 }); return 'pass'; } catch (e: any) { const o = String(e.stdout ?? ''); return /^FAIL /m.test(o) ? 'killed\n' + o : 'run: ' + e.status; }
  };
  const base = run(port, game);
  console.log('stuck lot: ' + base);
  if (base !== 'pass') return false;
  if (!mutate) return true;
  const muts: [string, string, string][] = [
    ['first throw on the live clock', 'mUnbooked[lot] = CbNowUs()', 'mUnbooked[lot] = Live'],
    ['limit on the live clock', 'CbNowUs() - t >=', 'Live - t >='],
    ['a stuck member holds back the unit', '{ held.Add(x); continue; }', '{ }'],
    ['a stuck member is paged in', 'ids.RemoveAll(held.Contains);', ''],
    ['a stuck port lot is left out', 's != null && !s.IsPortLot()', 's != null'],
    ['any waiting member is left out', 'PwStuck(x) ? LotManager.GetLot(x) : null', 'LotManager.GetLot(x)'],
    ['a stuck member is not asked again', 'sCbAfterFlush.Defer(x, why);', ''],
    ['a stuck lot reported as in', 'return ok && !held.Contains(id);', 'return ok;'],
    ['entry not made before the swap', 's.Rec = RcLotOf(s);', ''],
    ['a take whose entry failed goes on', 'return "drop-record-threw";', 'return null;'],
    ['a booking makes the list again', 'if (r.Dropped == null) r.Dropped', 'if (true) r.Dropped'],
    ['the list is filled twice', 'else r.Dropped.Clear();', ''],
    ['told every frame', '!mTold.ContainsKey(lot) && ', ''],
    ['told before the limit', ' && Stuck(lot)) { mTold', ') { mTold'],
    ['never told', 'SgNotice(', 'string.Concat('],
    ['every throw starts the wait again', 'if (!mUnbooked.ContainsKey(lot)) mUnbooked', 'mUnbooked'],
  ];
  let killed = 0;
  for (const [n, a, b] of muts) {
    const r = port.includes(a) ? run(port.replace(a, () => b), game) : game.includes(a) ? run(port, game.replace(a, () => b)) : 'anchor missing';
    if (r.startsWith('killed')) killed++; else console.log(`FAIL stuck mutant ${n}: ${r}`);
  }
  console.log(`stuck mutants: ${killed} of ${muts.length} killed`);
  return killed === muts.length;
}

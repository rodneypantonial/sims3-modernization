// gap cancel behaviour: the real methods from CloudedRecloud.cs compiled against GapStub.cs, plus mutants
import { readFileSync, writeFileSync } from 'node:fs';
import { execFileSync, CSC } from '../csc-shim.ts';
import { join } from 'node:path';

export function gapCancel(here: string, srcDir: string, out: string): boolean {
  const rc = readFileSync(join(srcDir, 'CloudedRecloud.cs'), 'utf8').replace(/\r\n/g, '\n');
  const cut = (from: string, to: string) => { const a = rc.indexOf(from), b = rc.indexOf(to, a); if (a < 0 || b < 0) throw new Error('gap test anchor missing: ' + from); return rc.slice(a, b); };
  const urn = readFileSync(join(srcDir, 'CloudedIdentityUrn.cs'), 'utf8').replace(/\r\n/g, '\n'), ua = urn.indexOf('        static void CiUrnsGone('), ub = urn.indexOf('        // ---- harness "deadrel', ua);
  if (ua < 0 || ub < 0) throw new Error('gap test anchor missing: CiUrnsGone');
  const real = urn.slice(ua, ub)
    + cut('        static List<ulong> RcGapIds(', '        static readonly Predicate<ulong> RcIsHull')
    + cut('        static void RcGapCancel(', '        // ---- sliced drop (docs/370')
    + cut('        static bool RcSliceTick(', '        // a reader of the half-dropped lot')
    + cut('        static bool RcSliceFlush(', '        // docs/370 §114: an interaction run');
  const stub = readFileSync(join(here, 'GapStub.cs'), 'utf8');
  const run = (code: string) => {
    const cs = join(out, 'gap.cs'), exe = join(out, 'gap.exe');
    writeFileSync(cs, stub.replace('//METHODS', () => code));
    execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, cs, join(srcDir, 'RecloudCore.cs'), join(srcDir, 'CloudedIdentityCore.cs')], { stdio: 'pipe' });
    try { execFileSync(exe, [], { stdio: 'pipe' }); return { ok: true, log: '' }; } catch (e: any) { return { ok: false, log: String(e.stdout ?? e) }; }
  };
  let pass = true;
  const base = run(real);
  if (!base.ok) { console.log(base.log); return false; }
  const mutants: [string, string, string][] = [
    ['an object alive off the lot counts as on it', 'return RcLotIds(s.Id).FindAll(o => !dead.ContainsKey(o));', 'List<ulong> x = RcLotIds(s.Id).FindAll(o => !dead.ContainsKey(o)); foreach (ulong v in s.Vector) if (!dead.ContainsKey(v) && !x.Contains(v)) x.Add(v); return x;'],
    ['a moved kept item is not seen', '(k.Kind == RecloudCore.kKeptSlotted && k.Item.Parent != RcObj(k.Container))', 'false'],
    ['timers captured before the gap check', 'bool gap = s.GapIds != null;', 'RcSliceTimers(s); bool gap = s.GapIds != null;'],
    ['timers never captured', 'RcSliceTimers(s);', ''],
    ['timers not released on cancel', 'FpoRelease(id);', ''],
    ['the job stays after a cancel', 'sRcJob = null;', ''],
    ['difference does not cancel', 'if (diff != null) { RcGapCancel(s, diff, was); return false; }', ''],
    ['flush destroys after a cancel', 'if (s.GapIds != null && !RcSliceDetach(s)) return true;', 'if (s.GapIds != null) RcSliceDetach(s);'],
    ['flush runs the end checks after a cancel', 'r = s.GapEnd ?? RcSliceEnd', 'r = RcSliceEnd'],
    ['save waits after a cancel', 'sRcFlushedAt.Remove(id);', ''],
    ['cancel reports flushed', 'return false;\n        }', 'return true;\n        }'],
    ['cancel sets sRcDamaged', 'int lost = sCiDangling', 'sRcDamaged = true; int lost = sCiDangling'],
    ['row not ended', 'CloudedIc.Done(Lo(id), Hi(id), 0, 1);', ''],
    ['row stays unbooked', 'else RcDropThrew(s,', 'else if (false) RcDropThrew(s,'],
    ['ids not reattached', 'CiReattach(id);', ''],
    ['step keeps the slice', 'if (RcSliceDetach(s)) sRcSlice = s; else', 'sRcSlice = s; if (!RcSliceDetach(s))'],
    ['destroyed object not seen', 'if (g == null || g.HasBeenDestroyed) dead[o] = true;', ''],
    ['gone urn stays held', ' CiUrnsGone(id, was); }', ' }'],
    ['row stays: urn freed', 'else RcDropThrew(s,', 'else CiUrnsGone(id, was); if (!s.GapIn) RcDropThrew(s,'],
    ['an urn lost before the commit is freed', 'was.Contains(e.UrnId)', 'true'],
    ['a live urn is freed', 'CiUrnLive(e.UrnId) != null', 'false'],
    ['a born urn is freed', 'sBuParked.ContainsKey(e.UrnId)', 'false'],
    ['a household urn is freed', 'CiPlayer(d) ||', ''],
    ['a related urn is freed', '|| CiRelPlayer(d)', ''],
    ['freed in edit town', 'Sims3.Gameplay.GameStates.IsEditTownState', 'false'],
    ['freed in travel', 'Sims3.Gameplay.GameStates.IsTravelling', 'false'],
    ['a Sim of another urn is disposed', 'u => u.DeadSimsDescription == d', 'u => false'],
    ['a Sim that is out is disposed', 'd.CreatedSim != null ||', ''],
    ['the Sim is not disposed', 'if (!elsewhere) d.Dispose(true, false, false);', ''],
    ['the lookup keeps the Sim', 'sCiHeld.Remove(desc);', ''],
  ];
  let caught = 0;
  for (const [name, a, b] of mutants) {
    if (!real.includes(a)) { console.log('FAIL gap mutant anchor missing: ' + name); pass = false; continue; }
    if (run(real.replace(a, () => b)).ok) { console.log('FAIL gap mutant survived: ' + name); pass = false; } else caught++;
  }
  console.log(`gap cancel: behaviour ok, ${caught}/${mutants.length} mutants caught`);
  return pass;
}

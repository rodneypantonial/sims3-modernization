// Behaviour test of the byte stamp that can replace the second Sim walk of a re-cloud commit, and of refused commits
// (docs/handoff/recloud-stampwalk-1231.md). The walk, CiLate and the gates are pasted from the sources. Windows (.NET Framework csc).
//   node tools/selftest/recloudstampwalk/run.ts [--mutate]
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { testPasses, once, killed } from '../mutant.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest', `recloudstampwalk-${process.pid}`);
mkdirSync(out, { recursive: true });
process.on('exit', () => { try { rmSync(out, { recursive: true, force: true }); } catch { /* a scanner still holds a file: build/ is ignored */ } });
const rd = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/^\uFEFF/, '').replace(/\r\n/g, '\n');
const ci = rd('CloudedIdentity.cs'), rc = rd('CloudedRecloud.cs');

function cut(src: string, start: string, end: string, withEnd = true): string {
  const k = src.indexOf(start), e = k < 0 ? -1 : src.indexOf(end, k);
  if (k < 0 || e < 0) throw new Error(`not found: ${k < 0 ? start : end}`);
  return src.slice(src.lastIndexOf('\n', k) + 1, withEnd ? e + end.length : e);
}
const END = '\n        }\n';
const P = {
  walk: cut(ci, 'sealed class CiWalk\n', END),
  types: cut(ci, 'sealed class CiWalkType {', END),
  cost: cut(ci, 'static int sCiCostLines;', END),
  late: cut(ci, 'static Dictionary<object, object[]> sCiAt;', END),
  on: cut(ci, 'static bool CiObjOn(', END),
  step: cut(ci, 'static void CiStep(Lot lot', END),
  lotIn: cut(ci, 'static void CiLotIn(ulong id, int rc)', END),
  outEnd: cut(ci, 'static void CiOutEnd(ulong id)', END),
  reattach: cut(ci, 'static void CiReattach(ulong lot)', END),
  gates: 'static IEnumerator<bool> Gates(Lot lot, ulong id, int[] c, List<ulong> vector, List<ulong> rkKept, List<ulong> rkDrop, string[] ans)\n{ string why = null; CiWalk ci = null; uint lo = 1, hi = 0;\n'
    + cut(rc, 'if (why == null) why = RhRecloudGate(lot);', 'RcLap("idsrelease");')
    + '\n' + cut(rc, 'string kw = RkRegister(id, rkDrop, rkKept.Count)', 'yield break; }')
    + '\n' + cut(rc, 'int rc = CloudedIc.OutBegin(lo, hi);', 'RcLap("begin");').replace(/ \+ CloudedReentryCore\.BeginRetry\(.*?>= 512\)/, '')
    + '\nans[0] = "out"; yield return true; }\n',
  core: rd('RecloudCore.cs'),
};
type Parts = typeof P;

function run(p: Parts, tag: string): boolean {
  const host = join(out, `host${tag}.cs`), core = join(out, `core${tag}.cs`), exe = join(out, `test${tag}.exe`);
  const { core: coreText, ...glue } = p;
  writeFileSync(core, coreText);
  writeFileSync(host, `using System;\nusing System.Collections.Generic;\nusing System.Reflection;\nnamespace Ts3Fixes {\n static partial class Host {\n${Object.values(glue).join('\n')}\n }\n}\n`);
  // a compile error, start failure, crash or hang throws: never a kill (tools/selftest/mutant.ts)
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', '/nowarn:0649,0169,0414,0162', `/out:${exe}`,
    join(import.meta.dirname, 'StampWalkTest.cs'), host, core, join(SRC, 'CloudedIdentityCore.cs')], { stdio: 'inherit' });
  return testPasses(exe, tag, 60000);
}

let bad = 0;
if (!run(P, '')) bad++;
if (!bad && process.argv.includes('--mutate')) {
  const m = (k: keyof Parts, from: string, to: string): Parts => ({ ...P, [k]: once(P[k], from, to) });
  const ac = cut(rc, 'string acRun = why == null', 'RcLap("acrunning");\n'), gate = cut(rc, 'if (why == null) { RcStage("ids-release")', '\n');
  const muts: [string, Parts][] = [
    ['changed nodes are not walked again', m('walk', 'foreach (int i in changed) roots.Add(hashed[i]);', '')],
    ['the lookup map keeps no entry', m('walk', 'if (Stamped) at[o] = e;', '')],
    ['the re-walk does not expand a claimed node on a shallower path', m('walk', 'sCiAt = rewalk ? at : null;', 'sCiAt = null;')],
    ['moved objects are not asked', m('late', 'moved = w.Moved(again);', 'moved = 0;')],
    ['targets are not kept', m('step', 'sCiTargets.Add(v, key, player);', '{ }')],
    ['career locations are no target', m('step', '(cl != null || g != null &&', '(g != null &&')],
    ['a kept object that moved is a holder', m('walk', 'return RkKeptRef(g, cl) ? null : s;', 'return s;')],
    ['the kept set of now, not of the walk', m('walk', 'sRkKeep = keep;\n                try { return targets', 'sRkKeep = was;\n                try { return targets')],
    ['a household target only hits', m('core', 'if ((bool)e[1]) { if (refuse == null)', 'if (false) { if (refuse == null)')],
    ['one key per moved object', m('core', '(player || (string)e[0] == key)) return;', 'true) return;')],
    ['only the last holder of a moved object', m('core', 'e = (object[])e[2])\n                    {', 'e = null)\n                    {')],
    ['NPC and household holder share an entry', m('core', 'if ((bool)e[1] == player && (player ||', 'if ((player ||')],
    ['an unfinished re-walk refuses', m('late', 'if (again.Unsure)', 'if (false)')],
    ['a failed hash passes', m('walk', 'st[i] = -1;', 'st[i] = 0;')],
    ['a doubt is decided by the stamp', m('walk', 'if (doubt != null) return null;', 'if (doubt != null) { doubt = null; break; }')],
    ['the self-check commit is dropped', m('late', ' || sRcStampDecided++ % 8 == 0', '')],
    ['shadow lets the stamp decide', m('late', 'old = again == null || shadow ||', 'old = again == null ||')],
    ['the re-walk refusal is dropped', m('late', 'w.Refuse = again.Refuse;', '')],
    ['the id release before the alarm check', { ...P, gates: once(once(P.gates, ac, ''), gate, gate + ac.replace('why == null ? AcRunning(lot, vector) ?? AcRefusal(lot) : null', 'AcRunning(lot, vector) ?? AcRefusal(lot)')) }],
    ['the page-out end gives nothing back', m('outEnd', 'CiLotIn(id, -1);', '')],
    ['the reattach is skipped', m('lotIn', 'try { CiReattach(id); }', 'try { }')],
  ];
  let k = 0;
  muts.forEach(([n, p], i) => { if (killed(n, () => run(p, `-m${i}`))) k++; else bad++; });
  console.log(`recloudstampwalk: mutations killed ${k}/${muts.length}`);
}
console.log(bad ? `recloudstampwalk: ${bad} FAIL` : 'recloudstampwalk: ok');
process.exit(bad ? 1 : 0);

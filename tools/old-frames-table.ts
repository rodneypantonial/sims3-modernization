// Every released frame that drops on load in the working tree and is not proven sleep-free: which releases, whether it already
// dropped at an earlier ref, and the shortest call path to a sleep. The path is the call graph's answer (it over-approximates
// virtual calls), so a row says "may be in a save", not "is". `unknown`: an unresolved call, no path. Helpers and lambdas count
// too: tools/selftest/hookbodies compares hook methods only, but any dropped frame ends the task's action.
//   node tools/old-frames-table.ts <earlier ref> > docs/data/old-frames-drops.tsv      (needs game-copy/assemblies)
import { readFileSync } from 'node:fs';
import { loadStandalone, type Index } from './managed-callgraph.ts';
import { buildRef, compareFrames, INDEX, landing, methodsOf } from './old-frames.ts';
import { stableType } from './waiting-hook-locals.ts';
import { analyze } from './waiting-hook-sleep.ts';

const earlierRef = process.argv[2];
if (!earlierRef) { console.error('usage: old-frames-table.ts <earlier ref>'); process.exit(2); }
const ix = JSON.parse(readFileSync(INDEX, 'utf8')) as Index;
const head = methodsOf(buildRef(null), ix), earlier = methodsOf(buildRef(earlierRef), ix);
type Row = { key: string; hook: boolean; drops: string[]; fresh: string[]; sleep: string; why: string };
const rows = new Map<string, Row>();
for (const base of ['v0.3.5', 'v0.3.6']) {
  const dll = buildRef(base), a = loadStandalone(dll, 'Ts3Fixes'), { ownCls } = analyze(a, ix);
  const byId = new Map(a.methods.map(m => [stableType(m.id), m]));
  for (const d of compareFrames(methodsOf(dll, ix), head).dropped) {
    const c = ownCls(byId.get(d.id)!);
    const r = rows.get(d.id) ?? { key: d.key, hook: /Hooks?$/.test(d.type), drops: [], fresh: [], sleep: c.cls, why: c.why };
    r.drops.push(base);
    if (landing(d, earlier)) r.fresh.push(base);
    rows.set(d.id, r);
  }
}
console.log(['method', 'hook class', 'drops frames of', `new since ${earlierRef}`, 'can sleep', 'shortest path'].join('\t'));
for (const r of [...rows.values()].sort((x, y) => x.key < y.key ? -1 : x.key > y.key ? 1 : 0))
  console.log([r.key, r.hook ? 'hook' : 'helper', r.drops.join('+'), r.fresh.join('+') || '-', r.sleep, r.why].join('\t'));

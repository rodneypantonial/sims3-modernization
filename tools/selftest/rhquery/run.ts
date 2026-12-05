// Offline self-check of kCloudedRabbitHoleDeferredQuery (docs/370 sec. 56): CloudedRhQueryCore rules, mutants, and the hook shape
// of CloudedRhQuery.cs / CloudedRabbitHoleLive.cs (the game DLLs are not loadable here, so the hooks are pinned by text).
//   node tools/selftest/rhquery/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const test = join(import.meta.dirname, 'RhQueryTest.cs');
const build = (core: string, exe: string, stdio: 'inherit' | 'ignore') =>
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, test, core], { stdio });
const exe = join(out, 'rhquery-test.exe');
build(join(SRC, 'CloudedRhQueryCore.cs'), exe, 'inherit');
execFileSync(exe, [], { stdio: 'inherit' });

let fails = 0;
const must = (ok: boolean, what: string) => { if (!ok) { fails++; console.log('FAIL ' + what); } };
const q = readFileSync(join(SRC, 'CloudedRhQuery.cs'), 'utf8');
const live = readFileSync(join(SRC, 'CloudedRabbitHoleLive.cs'), 'utf8');
const born = readFileSync(join(SRC, 'CloudedBorn.cs'), 'utf8');
const inst = readFileSync(join(SRC, 'Instantiator.cs'), 'latin1');
const tuning = readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8');
must(/kCloudedRabbitHoleDeferredQuery = false;/.test(inst), 'switch defaults off');
must(/<kCloudedRabbitHoleDeferredQuery value="False" \/>/.test(tuning), 'tuning XML default off');
must(/static bool RhqOn\(\) \{ return RhLiveOn\(\) && Instantiator\.kCloudedRabbitHoleDeferredQuery; \}/.test(q), 'needs kCloudedRabbitHoleLive');
// fail closed: unusable records, unknown type keys, incomplete rows, unclassified callers
must(/sRhqBad = true; ShortcutLog\("rhquery: record type unknown, fail closed"\); return null;/.test(q), 'unknown type key fails closed');
must(/return CloudedRhQueryCore\.Complete\(rows\.Count, with\) \? r : null;/.test(q), 'incomplete records fail closed');
must(/if \(cls != CloudedRhQueryCore\.kCount\) return false;/.test(q), 'only class 1 handled at the engine query');
must(/if \(RhqObjects\(type, out site, out cls\)\) return GetObjectsOrig\(type\);\s*RhqNote\(cls, site, RhqNarrow\(type, RabbitHoleType\.Any/.test(live), 'unhandled query pages in its rows (RhqNarrow)');
must(/if \(outs == null\) RhPageRows\(f => true, why\);/.test(q), 'unusable records: every out row pages in (sec. 55)');
must(/Patch\(typeof\(Sims3\.SimIFace\.Queries\), "CountObjects", new Type\[\] \{ typeof\(Type\) \}/.test(q), 'CountObjects(Type) hooked (the CountObjects<T> path)');
must(/if \(extra >= 0\) return \(obj \? CountObjOrig\(type\) : CountOrig\(type\)\) \+ \(uint\)extra;/.test(live), 'count = loaded + records');
must(/if \(\(pxRec & CloudedReaderProxyCore\.kPxRabbitHole\) != 0\) RhRecMark\(lot\);/.test(born), 'mark writes the records');
must(/if \(op == "rhqstats"\) return RhqStats\(\);/.test(born), 'harness op rhqstats');
must(/"cloudedborn: rhquery: class=" \+ cls \+ " site=" \+ site \+ " pagein=" \+ pageins/.test(q), 'per-site log line');
// pick helpers: each hooked helper falls back to EA's body when the records are unusable
let helpers = 0;
for (const m of q.matchAll(/Patch\(typeof\(RabbitHole\), "(\w+)", typeof\(RhqHelperHook\), "\w+", "(\w+)"\)/g)) {
  helpers++;
  must(q.includes(`if (!RhqLive()) return ${m[2]}(`), `helper ${m[1]}: switch off / no rows out = EA's body`);
}
must(helpers === 2, 'both helper hooks (GetRabbitHolesOfType, GetClosestRabbitHoleOfType)');
must(q.includes('if (outs == null) n = RhqNarrow(typeof(RabbitHole), t, "query closest "'), 'closest: unusable records fail closed');

// mutants of the core: each must make the test fail
const core = readFileSync(join(SRC, 'CloudedRhQueryCore.cs'), 'utf8');
const mutants: [string, string, string][] = [
  ['tie does not page in', 'if (outSq[i] <= b && ', 'if (outSq[i] < b && '],
  ['farther out record pages in', 'if (outSq[i] <= b && (best < 0 || outSq[i] < outSq[best]))', 'if (best < 0)'],
  ['exists ignores loaded', 'return loadedMatches > 0 || outMatches <= 0 ? -1 : 0;', 'return outMatches <= 0 ? -1 : 0;'],
  ['exists pages in nothing', 'return loadedMatches > 0 || outMatches <= 0 ? -1 : 0;', 'return -1;'],
  ['incomplete records accepted', 'return outRows == outRowsWithRecords;', 'return true;'],
  ['unknown site handled', ': kUnknown;', ': kCount;'],
  ['type key 0 allowed', 'return h == 0 ? 1u : h;', 'return 0;'],
  ['random draw unclamped', 'return draw < 0 ? 0 : draw >= n ? n - 1 : draw;', 'return draw;'],
];
let killed = 0;
for (const [name, from, to] of mutants) {
  if (!core.includes(from)) { console.log('FAIL mutant anchor missing: ' + name); process.exit(1); }
  const mf = join(out, 'CloudedRhQueryCore.mutant.cs'), me = join(out, 'rhquery-mutant.exe');
  writeFileSync(mf, core.replace(from, to));
  build(mf, me, 'ignore');
  try { execFileSync(me, [], { stdio: 'ignore' }); console.log('FAIL mutant survived: ' + name); } catch { killed++; }
}
console.log(`rhquery: shape ${fails ? 'FAIL' : 'ok'}, mutations killed ${killed}/${mutants.length}`);
if (fails || killed !== mutants.length) process.exit(1);

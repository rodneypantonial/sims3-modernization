// Offline self-check of kCloudedMapTags (docs/370 sec. 62): CloudedMapTagCore rules, mutants, and the hook shape of
// CloudedMapTag.cs (the game DLLs are not loadable here, so the hooks are pinned by text).
//   node tools/selftest/maptag/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const test = join(import.meta.dirname, 'MapTagTest.cs');
const build = (core: string, exe: string, stdio: 'inherit' | 'ignore') =>
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, test, core], { stdio });
const exe = join(out, 'maptag-test.exe');
build(join(SRC, 'CloudedMapTagCore.cs'), exe, 'inherit');
execFileSync(exe, [], { stdio: 'inherit' });

let fails = 0;
const must = (ok: boolean, what: string) => { if (!ok) { fails++; console.log('FAIL ' + what); } };
const m = readFileSync(join(SRC, 'CloudedMapTag.cs'), 'utf8');
const live = readFileSync(join(SRC, 'CloudedRabbitHoleLive.cs'), 'utf8');
const born = readFileSync(join(SRC, 'CloudedBorn.cs'), 'utf8');
const inst = readFileSync(join(SRC, 'Instantiator.cs'), 'latin1');
const tuning = readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8');
must(/kCloudedMapTags = false;/.test(inst), 'switch defaults off');
must(/<kCloudedMapTags value="False" \/>/.test(tuning), 'tuning XML default off');
must(/if \(Instantiator\.kCloudedMapTags\) ApplyCloudedMapTags\(\);/.test(live), 'hooks only with the switch on');
must(/static bool MtOn\(\) \{ return RhqOn\(\) && Instantiator\.kCloudedMapTags; \}/.test(m), 'needs the deferred query (records) and rh-live');
// mods see EA types only: the clouded tag is EA's RabbitHoleMapTag built by EA's constructor and added through EA's AddTag
must(/new RabbitHoleMapTag\(null, m\.Actor\)/.test(m) && /if \(m\.AddTag\(t\) != t\) sMt\.Remove\(t\);/.test(m), 'EA class, EA AddTag dedupe (no duplicate tag)');
must(!/class \w+ : (Rabbit\w*)?MapTag\b/.test(m), 'no new MapTag subclass');
// unknown access: Target pages in first, then EA's field
must(/if \(r != null\) MtNeed\(t, r, "target"\);\s*return TargetOrig\(t\);/.test(m), 'Target: page-in before the read');
must(/ok = CbPageIn\(r\.Lot, "maptag " \+ what\);/.test(m) && /if \(ok\) MtReattachLot\(r\.Lot\);/.test(m), 'page-in then reattach');
must(/"maptag: unknown caller " : "maptag: needs object "\) \+ "asm=" \+ MtAsm \+ " site=" \+ site \+ " pagein lot="/.test(m), 'log line per site');
// known readers: per-caller flags, no stack read
must(/if \(sMtReset != null && type == typeof\(RabbitHole\) && MtResetQuery\(\)\)/.test(live), 'Reset query answered by flag');
must((m.match(/Patch\(typeof\((MapTag|RabbitHoleMapTag|MapTagsModel|MapTagWin|MapTagManager)\), "/g) || []).length === 16, '16 hooks');
must(/MtDropOwner\(m\.Actor\);/.test(m) && /finally \{ sMtReset = null; sMtAfterRh = false; sMtReplace = null; \}/.test(m), 'Reset: stale entries dropped, flags cleared on every path');
must(/if \(p == null\) return false;/.test(m), 'a type that cannot be served: Reset pages in as before');
// reattach list
must(/sMtTargetField\.SetValue\(t, o\);/.test(m) && /AddEventHandler\(o, MtHandler\(t\)\)/.test(m), 'page-in: target back + destroy re-subscribed');
must(/RemoveEventHandler\(o, MtHandler\(t\)\)/.test(m) && /sMt\[t\] = r;   \/\/ before the field goes/.test(m), 'page-out: unsubscribed before the destroy, key kept');
must(/MtRelease\(lot\);/.test(live) && /\?\? MtRecloudRefusal\(lot\);/.test(live), 're-cloud wired (release + refusal)');
must(/MtSweep\(\);/.test(born), 'sweep each step (any page-in path)');
must(/if \(m\.GetTag\(new ObjectGuid\(r\.Obj\)\) == t\) m\.RemoveTag\(t\);/.test(m), 'dangling: EA tag leaves, EA AddTag remakes');
must(/if \(op == "maptagstats"\) return MtStats\(\);/.test(born) && /if \(op == "maptagprobe"\) return MtProbe\(\);/.test(born), 'harness ops');
must(/static void RhqReset\(\) \{ MtReset\(\); /.test(readFileSync(join(SRC, 'CloudedRhQuery.cs'), 'utf8')), 'reset per world');

const core = readFileSync(join(SRC, 'CloudedMapTagCore.cs'), 'utf8');
const mutants: [string, string, string][] = [
  ['Target served', 'case "get_Target": case "get_HoverText":', 'case "get_HoverText":'],
  ['position not served', 'case "get_UsesCustomPosition": case "get_Position":', 'case "get_UsesCustomPosition":'],
  ['id always hidden', 'return clouded && inMapWin;', 'return clouded;'],
  ['suppress before the query', 'return inReset && afterRhQuery && isLot && lotReplaced;', 'return inReset && isLot && lotReplaced;'],
  ['suppress outside Reset', 'return inReset && afterRhQuery && isLot && lotReplaced;', 'return afterRhQuery && isLot && lotReplaced;'],
  ['overridden tag served', 'return !createMapTagOverridden && tuningRead;', 'return tuningRead;'],
  ['page-out never refuses', 'return otherTags > 0 ?', 'return otherTags > 99 ?'],
  ['mods known', 'site.StartsWith("Sims3.Gameplay.MapTags.") || site.StartsWith("Sims3.UI.")', 'true'],
  ['log every time', 'return n == 0;', 'return true;'],
];
let killed = 0;
for (const [name, from, to] of mutants) {
  if (!core.includes(from)) { console.log('FAIL mutant anchor missing: ' + name); process.exit(1); }
  const mf = join(out, 'CloudedMapTagCore.mutant.cs'), me = join(out, 'maptag-mutant.exe');
  writeFileSync(mf, core.replace(from, to));
  build(mf, me, 'ignore');
  try { execFileSync(me, [], { stdio: 'ignore' }); console.log('FAIL mutant survived: ' + name); } catch { killed++; }
}
console.log(`maptag: shape ${fails ? 'FAIL' : 'ok'}, mutations killed ${killed}/${mutants.length}`);
if (fails || killed !== mutants.length) process.exit(1);

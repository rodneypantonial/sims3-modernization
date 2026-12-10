// Offline self-check of the far-Sim career step (mods/ts3fixes/src/FarCareerCore.cs + FarCareer.cs, docs/406 §8.8).
// Windows (.NET Framework csc).
//   node tools/selftest/farcareer/run.ts            rules (FarCareerTest.cs) + game-side source shape
//   node tools/selftest/farcareer/run.ts --mutate   each mutation of the core must make the rules FAIL (prints survivors)
//   node tools/selftest/farcareer/run.ts --cov      decision coverage of the core: every `if` seen both true and false
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync, existsSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const OUT = join(ROOT, 'build', 'selftest');
mkdirSync(OUT, { recursive: true });
const nl = (t: string) => t.replace(/\r\n/g, '\n');
const core = nl(readFileSync(join(SRC, 'FarCareerCore.cs'), 'utf8'));

function run(src: string, tag: string, extra: string[] = [], env?: Record<string, string>): boolean {
  const c = join(OUT, `farcareer-core${tag}.cs`), exe = join(OUT, `farcareer-test${tag}.exe`);
  writeFileSync(c, src);
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
    join(import.meta.dirname, 'FarCareerTest.cs'), c, ...extra], { stdio: tag ? 'ignore' : 'inherit' });
  try { execFileSync(exe, [], { stdio: tag ? 'ignore' : 'inherit', env: env ? { ...process.env, ...env } : process.env }); return true; } catch { return false; }
}

// mutants: each one alone must make FarCareerTest fail
const MUT: [string, string, string][] = [
  ['player not first in detach', '            if (playerOrUnknown) return RPlayer;\n            if (!on) return ROff;', '            if (!on) return ROff;\n            if (playerOrUnknown) return RPlayer;'],
  ['at-work refusal dropped', '            if (atWork) return RAtWork;\n', ''],
  ['job change not gone', 'if (!descValid || !sameJob) return AGone;', 'if (!descValid) return AGone;'],
  ['player reattach dropped', '            if (playerOrUnknown) return APlayer;\n', ''],
  ['live after released', '            if (hasSim) return ALive;\n            if (!held) return AReleased;', '            if (!held) return AReleased;\n            if (hasSim) return ALive;'],
  ['promote threshold >', 'if (p >= t.Max)', 'if (p > t.Max)'],
  ['demote threshold <', 'else if (p <= t.Min)', 'else if (p < t.Min)'],
  ['promote past headroom', 'if (r.Pending < j.MaxUp)', 'if (r.Pending <= j.MaxUp)'],
  ['demote past level 1', 'if (r.Pending > -j.MaxDown)', 'if (r.Pending >= -j.MaxDown)'],
  ['no perf reset at promotion', 'r.Pending++; s.Promotes++; p = 0f;', 'r.Pending++; s.Promotes++;'],
  ['pre-detach shift paid', '                if (st < r.FromH) continue;', '                if (st < r.FromH - 24) continue;'],
  ['open shift skipped for good', 'if (!close) { next = st; break; }', 'if (!close) { break; }'],
  ['closed shift paid in full', 's.Pay += (long)(j.Pay * (toH - st));', 's.Pay += (long)(j.Pay * j.Length);'],
  ['weekday off by one', '(1 << (int)(day % 7))', '(1 << (int)((day + 1) % 7))'],
  ['record paid not summed', '            r.Paid += s.Pay;\n', ''],
  ['draw ignores day', 'ulong z = id ^ (ulong)day * 0x9E3779B97F4A7C15UL;', 'ulong z = id;'],
  ['bound ignored', 'if (d1 - d0 > t.MaxDays) { d1 = d0 + t.MaxDays; s.Cut = true; }', ''],
  ['perf floor lost at level 1', 'else p = t.Min;', 'else { }'],
];

// game side: pinned by text (the game DLLs are not loadable here)
function shape(): [string, boolean][] {
  const fc = readFileSync(join(SRC, 'FarCareer.cs'), 'utf8'), ud = readFileSync(join(SRC, 'UnloadDesim.cs'), 'utf8');
  const fx = readFileSync(join(SRC, 'Fixes.cs'), 'utf8'), inst = readFileSync(join(SRC, 'Instantiator.cs'), 'latin1');
  const reg = existsSync(join(ROOT, 'docs', 'registry.md')) ? readFileSync(join(ROOT, 'docs', 'registry.md'), 'utf8') : '';
  return [
    ['switch gate farcareer + FS-16', /static bool FcOn\(\) \{ return ShortcutOn\("farcareer"\) && Ft4On\(\) && ShortcutOn\("cloudedborn"\); \}/.test(fc)],
    ['switch default ON (clouding fold) and read', /\[Tunable\] public static bool kFarCareer = true;/.test(inst) && /case "farcareer": return Instantiator\.kFarCareer;/.test(fx)],
    ['player = not Other or IsPlayerDesc (unknown = household)', /static bool FcPlayer\(SimDescription d\) \{ return d == null \|\| FxDescScope\(d\) != FarScope\.Other \|\| IsPlayerDesc\(d\); \}/.test(fc)],
    ['detach rule gets the player answer first', /FC\.DetachRule\(player, true,/.test(fc)],
    ['active household never detached (must-be-0)', /d\.Household == Household\.ActiveHousehold\) \{ FcCount\(FcMust0, 1\); return; \}/.test(fc)],
    ['L1 removes alarms like Career.Cleanup, never the virtual Cleanup', /sFcCleanM\.Invoke\(c, null\)/.test(fc) && /"CleanUpAlarmHandles"/.test(fc) && !/\bc\.Cleanup\(\)/.test(fc)
      && ['mRegularWorkDayHourAfterStartHandle', 'mRegularWorkDayFastWalkHandle', 'mRegularWorkDayRunHandle'].every(f => fc.includes(`"${f}"`))],
    ['pay through EA PayOwnerSim, never to a player', /if \(FcPlayer\(d\)\) FcCount\(FcMust0, 1\);\s*else \{ c\.PayOwnerSim\(/.test(fc)],
    ['performance written into Career.mPerformance', /"mPerformance"/.test(fc) && /sFcPerfF\.SetValue\(c, r\.Perf\)/.test(fc)],
    ['level changes only with a Sim (docs/349 C-b)', /if \(d\.CreatedSim != null && why != FC\.APlayer\)\s*\{\s*for \(int i = 0; i < r\.Pending; i\+\+\) \{ if \(c\.CurLevel\.NextLevels\.Count == 0\) break; c\.PromoteSim\(\);/.test(fc)
      && /if \(c\.CurLevel\.Level <= 1\) break; c\.DemoteSim\(\);/.test(fc)],
    ['re-arm as Career.OnLoadFixup (false), only with a CareerLoc', /if \(c\.CareerLoc != null && d\.Occupation == c\) \{ sFcSetupM\.Invoke\(c, new object\[\] \{ false \}\)/.test(fc)],
    ['ticked from UdTick, reset with UdReset', /FcTick\(\);/.test(ud) && /UdReset\(\) \{ UhReset\(\); FcReset\(\);/.test(ud)],
    ['go-live post-hook after EA Instantiate', /Sim s = PosOrig\([^]{0,200}if \(s != null && sFc\.Count > 0\) FcGoLive\(/.test(ud)],
    ['no save path of ours (runtime records only)', !/SaveGame|Persistable|ISaveable/.test(fc)],
    ['adapter is the only read of FS-16', (fc.match(/sFt4Desc/g) ?? []).length === 2],
    ['counters 6207-6218 in registry', /kFc = 6207/.test(fc) && /kFcN = 12/.test(fc) && /\| 6207-6218 \|/.test(reg)],
    ['no work while paused or saving', /if \(SaveInProgress\(\) \|\| FarHubPaused\(\)\) return;/.test(fc)],
    ['light logging capped', /const int kFcLogCap = 60;/.test(fc)],
  ];
}

const args = process.argv.slice(2);
if (args.includes('--mutate')) {
  const survivors: string[] = [];
  for (const [i, [name, a, b]] of MUT.entries()) {
    if (!core.includes(a)) { console.log(`MUTANT ANCHOR MISSING: ${name}`); survivors.push(name); continue; }
    if (run(core.replace(a, b), `-m${i}`)) survivors.push(name);
  }
  console.log(`farcareer mutation: ${MUT.length - survivors.length}/${MUT.length} killed` + (survivors.length ? '; SURVIVED: ' + survivors.join(', ') : ''));
  process.exit(survivors.length ? 1 : 0);
}
if (args.includes('--cov')) {
  // wrap each `if (COND)` of the core in Cov.B("Lnn", COND); a decision is covered when it was seen both true and false
  let s = '', i = 0, line = 1, n = 0;
  const ids: string[] = [];
  while (i < core.length) {
    const j = core.indexOf('if (', i);
    if (j < 0) { s += core.slice(i); break; }
    for (let k = i; k < j; k++) if (core[k] === '\n') line++;
    let depth = 1, k = j + 4;
    while (depth > 0) { if (core[k] === '(') depth++; else if (core[k] === ')') depth--; k++; }
    const id = `L${line}#${n++}`; ids.push(id);
    s += core.slice(i, j) + `if (Cov.B("${id}", ${core.slice(j + 4, k - 1)}))`;
    i = k;
  }
  const cov = join(OUT, 'farcareer-cov.cs'), outf = join(OUT, 'farcareer-cov.txt');
  writeFileSync(cov, `namespace Ts3Fixes { public static class Cov {
  static readonly System.Collections.Generic.Dictionary<string, int> s = new System.Collections.Generic.Dictionary<string, int>();
  static Cov() { System.AppDomain.CurrentDomain.ProcessExit += delegate { var l = new System.Collections.Generic.List<string>(); foreach (var e in s) l.Add(e.Key); System.IO.File.WriteAllText(System.Environment.GetEnvironmentVariable("COV_OUT"), string.Join("\\n", l.ToArray())); }; }
  public static bool B(string id, bool v) { s[id + (v ? ":T" : ":F")] = 1; return v; } } }`);
  if (!run(s, '-cov', [cov], { COV_OUT: outf })) { console.log('coverage build FAILED the rules'); process.exit(1); }
  const seen = new Set(readFileSync(outf, 'utf8').split('\n'));
  const half = ids.filter(d => !(seen.has(d + ':T') && seen.has(d + ':F')));
  console.log(`farcareer decision coverage: ${ids.length - half.length}/${ids.length} decisions both ways` + (half.length ? '; one-way: ' + half.map(d => d + (seen.has(d + ':T') ? '(T only)' : seen.has(d + ':F') ? '(F only)' : '(never)')).join(', ') : ''));
  process.exit(half.length ? 1 : 0);
}
let bad = 0;
for (const [name, ok] of shape()) if (!ok) { bad++; console.log('FAIL shape: ' + name); }
console.log(`farcareer shape: ${shape().length - bad}/${shape().length}`);
if (!run(core, '')) bad++;
process.exit(bad ? 1 : 0);

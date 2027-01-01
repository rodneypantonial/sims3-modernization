// Offline self-check of cloudedrecloudmarine (mods/ts3fixes/src/CloudedMarine*.cs). Windows (.NET Framework csc).
//   node tools/selftest/marine/run.ts [--mutate [--only <mutant index>]]
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest', 'marine');
mkdirSync(out, { recursive: true });
const rd = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');
const core = rd('CloudedMarineCore.cs');
let bad = 0;
const fail = (m: string) => { console.log('FAIL ' + m); bad++; };

function run(src: string, tag: string): boolean {
  const cf = join(out, `core-${tag}.cs`), exe = join(out, `test-${tag}.exe`);
  writeFileSync(cf, src);
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'MarineTest.cs'), cf], { stdio: 'inherit' });
  try { execFileSync(exe, [], { stdio: tag === 'base' ? 'inherit' : 'pipe', timeout: 60000 }); return true; } catch { return false; } // selftest-pure-ok: a hang limit only
}

if (!run(core, 'base')) fail('core test failed');

// wiring pins: the step runs before the census, the pre-check passes EA's animals, the final check stays strict, shipped off
const rc = rd('CloudedRecloud.cs');
const at = rc.indexOf('CloudedMarineCore.Run(');
if (at < 0 || at > rc.indexOf('RcStage("census ')) fail('marine step is not before the census');
if (!rc.includes('RcTaskRefusal(id, null, McOmit(id, omit))')) fail('pre-check does not pass the animals');
if (!rc.includes('RcTaskRefusal(id, kinds, sHsKeepPort.ContainsKey(id) ? rkKept : null)')) fail('final check changed');
if (!rd('Instantiator.cs').includes('kCloudedRecloudMarine = false;')) fail('switch is not off');

if (process.argv.includes('--mutate')) {
  const mutants: [string, string][] = [
    ['w.Mark(a);', ''],                                                        // mark skipped
    ['if (!w.Free(s, animals[i])) free = false;', ''],                         // NPC not free
    ['if (w.Player(s)) return', 'if (false) return'],                          // household Sim in the queue
    ['if (!w.EaClass(a)) return', 'if (false) return'],                        // mod subclass
    ['if (w.PlayerOnLot()) return', 'if (false) return'],
    ['return attackState || users > 0;', 'return users > 0;'],
    ['if (w.Dying(s)) return', 'if (false) return'],
    ['yield return false; c.Next(w.NowUs());   // at least one step', 'c.Next(w.NowUs());   //'],
    ['if (why[0] != null && !marked[i]) continue;\n                if (c.Over', 'if (why[0] != null) continue;\n                if (c.Over'],   // shark left motionless
    ['if (cancelled) w.DropJigs();', ''],
    ['return now - Start >= kStepUs;', 'return false;'],
    ['if (why[0] == null) why[0] = Refusal(w, left', 'if (false) why[0] = Refusal(w, left'],
    ['if (why[0] != null) break;\n', '\n'],                                  // household between cancels
    ['if (why[0] == null) why[0] = Refusal(w, animals, new List<List<object>>());\n            }', '\n            }'],
    ['w.Animals().Count > 0)', 'w.Animals().Count < 0)'],
  ];
  const only = process.argv.includes('--only') ? Number(process.argv[process.argv.indexOf('--only') + 1]) : -1;
  mutants.forEach(([a, b], i) => {
    if (only >= 0 && i !== only) return;
    if (core.split(a).length !== 2) fail(`mutant ${i}: pattern not unique`);
    else if (run(core.replace(a, b), `m${i}`)) fail(`mutant ${i} survived: ${a}`);
  });
  console.log(`mutants: ${only >= 0 ? `only ${only} of ` : ''}${mutants.length}`);
}
process.exit(bad ? 1 : 0);

// Offline self-check of clouded stable ids and the central reattach list (mods/ts3fixes/src/CloudedIdentityCore.cs, docs/370 §58).
// Windows (.NET Framework csc).
//   node tools/selftest/cloudedidentity/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const test = join(import.meta.dirname, 'CloudedIdentityTest.cs'), coreFile = join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedIdentityCore.cs');
const exe = join(out, 'cloudedidentity-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, test, coreFile], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

// glue shape (game DLLs not loadable here)
const src = (f: string) => readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', f), 'utf8');
const glue = src('CloudedIdentity.cs'), born = src('CloudedBorn.cs'), hb = src('CloudedHouseboats.cs'), inst = src('Instantiator.cs');
const need: [string, string, string][] = [
  [inst, 'public static bool kCloudedStableIds = false;', 'switch default off'],
  [glue, 'Instantiator.kCloudedStableIds', 'switch gate'],
  [glue, 'if (!CiOn()) return null;', 'off: page-out unchanged'],
  [glue, 'if (IsPlayerDesc(d)) return "household or unknown Sim works here";', 'household / selected / unknown never released'],
  [glue, 'if (d.CreatedSim != null) return "a live Sim works here";', 'live Sim never released'],
  [glue, 'foreach (Career c in careers) sCiCareerLoc.SetValue(c, null);', 'release after the plan passed (all or nothing)'],
  [born, 'CiMark(lot.LotId, st.Ids);', 'ids recorded at the mark'],
  [hb, 'CiMark(id, r.St.Ids);', 'houseboat unit ids recorded at the mark'],
  [born, 'CiPageIn(lot, id, st.Ids, st.Classes, "pagein");', 'ids checked at page-in'],
  [born, 'CiPageIn(lot, lot.LotId, st.Ids, st.Classes, "roundtrip");', 'ids checked in the round trip'],
  [born, 's.Ids.Add(g.ObjectId.Value);', 'ids counted as the check counts objects'],
];
let bad = 0;
for (const [s, n, w] of need) if (!s.includes(n)) { console.log('FAIL glue missing: ' + w); bad++; }
const rel = glue.indexOf('string why = CloudedIdentityCore.Refuse('), set = glue.indexOf('sCiCareerLoc.SetValue(c, null)');
if (rel < 0 || set < rel) { console.log('FAIL release before the refusal check'); bad++; }
if (bad) process.exit(1);
console.log(`glue shape ok (${need.length + 1})`);

// mutations: each must turn the selftest red
const core = readFileSync(coreFile, 'utf8');
const mutants: [string, string, string][] = [
  ['unknown holder allowed', 'bool ok = h != null && (', 'bool ok = h == null || ('],
  ['custom holder always allowed', '(h.Kind != kCustom || (liveCustom', '(true || (liveCustom'],
  ['no walk allowed', 'if (hits == null) return "no reference walk";', 'if (hits == null) return null;'],
  ['stale ref kept', 'else if (dangling != null) dangling.Add(r);', 'else refs.Add(r);'],
  ['new id unseen', 'else extra.Add(v); }', '}'],
  ['remade across classes', 'if (goneCls.TryGetValue(cls, out g) && g > 0)', 'if (goneCls.TryGetValue(cls, out g) && g > -1)'],
  ['lost object not counted', 'foreach (int g in goneCls.Values) unpaired += g;', ''],
  ['lost id unseen', 'for (int i = 0; i < kv.Value; i++) gone.Add(kv.Key);', ''],
  ['collision without holder check', 'if (inNow.ContainsKey(old) || !heldElsewhere(old)) continue;', 'if (inNow.ContainsKey(old)) continue;'],
  ['collision paired across classes', '&& nowCls[j] == refCls[i]) nu = nowIds[j];', ') nu = nowIds[j];'],
  ['remap rewrites every ref', 'if (refs[i].Id == oldId) {', 'if (true) {'],
  ['urn inventory not skipped', 'if (inInventory) return kUrnSkip;', 'if (inInventory) { }'],
  ['urn ghost out released', 'if (ghostOut) return', 'if (false) return'],
  ['urn player desc released', 'if (descPlayer) return', 'if (false) return'],
  ['urn claimed checked after empty', 'if (claimedBySim) return', 'if (claimedBySim && hasDesc) return'],
  ['dead homeless unknown active', 'if (!activeKnown) return true;', ''],
  ['relhash order kept', 's.Sort(string.CompareOrdinal);', ''],
  ['relhash ignores content', 'h ^= c; h *= 16777619;', 'h *= 16777619;'],
];
let killed = 0;
for (const [name, from, to] of mutants) {
  if (!core.includes(from)) { console.log('FAIL mutant anchor missing: ' + name); process.exit(1); }
  const mf = join(out, 'CloudedIdentityCore.mutant.cs'), me = join(out, 'cloudedidentity-mutant.exe');
  writeFileSync(mf, core.replace(from, to));
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${me}`, test, mf], { stdio: 'ignore' });
  try { execFileSync(me, [], { stdio: 'ignore' }); console.log('FAIL mutant survived: ' + name); } catch { killed++; }
}
if (killed !== mutants.length) process.exit(1);
console.log(`mutations killed ${killed}/${mutants.length}`);

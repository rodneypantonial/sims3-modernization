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
// ghost rule (docs/370 §58.11): EA cancel before the shared UnloadDesim fade, no dispose of the description, ghosts start only
// after every urn passed, the re-cloud retries any op in flight, the page-in keeps EA's required-idle alarm
const urn = src('CloudedIdentityUrn.cs'), rc = src('CloudedRecloud.cs');
need.push(
  [urn, 'd != null && d.IsPlayableGhost, UdOn());', 'ghost rule reads playable ghost + unloaddesim'],
  [urn, 'foreach (Urnstone u in ghosts) CiGhostOut(u);', 'ghost desims start after the urn loop'],
  [urn, 'bool onScreen = !alive || player || UcOnScreen(w.G);', 'ghost on-screen test (unknown = seen)'],
  [rc, 'if (r != null && r.Contains("desim in flight") && CbNowUs() - sRcNpcT0 < 60000000L)', 're-cloud retries a ghost in flight'],
  [urn, 'sCiGhostAlarm.SetValue(u, u.AddAlarm((float)idle, TimeUnit.Hours, u.CreateAlarmSpawnGhost,', 'page-in re-adds the required-idle alarm'],
  [src('UnloadDesim.cs'), 'if (CiGhostTake(s)) return true;', 'UnloadDesim hands urn ghosts to the ghost rule (no walk-off, no pop)'],
  [src('UnloadDesim.cs'), 'foreach (CiGhostWait w in sCiGhosts)', 'a waiting urn ghost holds its lot'],
  // §58.8 managed reserve wiring
  [born, 'extern int Reserve(int op, uint lo, uint hi);', 'Reserve icall declared'],
  [born, 'CiResWorld(n > 0);', 'reserve cleared + born mark ids at world load'],
  [born, 'CiResWorld(false);', 'reserve cleared at world quit'],
  [rc, 'CiResAdd(id, vector);', 're-cloud page ids reserved after the write'],
  [glue, 'CiResPageIn(id);   // §58.8', 'page-in: ids leave the set, pairs remap'],
  [glue, 'h += CloudedIdentityCore.Remap(refs, o, nu);', 'pairs feed Remap'],
  [glue, 'if (n > 0) CloudedNative.Reserve(10, 0, 0);', 'pairs dropped once read'],
);
{
  const pin = glue.indexOf('CiResPageIn(id);   // §58.8'), att = glue.indexOf('CiReattach(id);', pin);
  if (pin < 0 || att < 0) { console.log('FAIL reserve: remap must run before the reattach'); process.exit(1); }
  const w = rc.indexOf('CiResAdd(id, vector);'), wr = rc.indexOf('rc = CloudedNative.OutWrite(');
  if (w < wr) { console.log('FAIL reserve: re-cloud ids reserved before the page was written'); process.exit(1); }
}
{
  const step = urn.slice(urn.indexOf('static bool CiGhostStep('), urn.indexOf('static void CiGhostTick('));
  const cancel = step.indexOf('CancelAllInteractions()'), fade = step.indexOf('UdFade(w.G)');
  if (cancel < 0 || fade < 0 || fade < cancel) { console.log('FAIL ghost: EA cancel must run before the fade'); process.exit(1); }
  if (/Dispose\(/.test(step)) { console.log('FAIL ghost: the description must not be disposed'); process.exit(1); }
}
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
  ['urn ghost out released', 'if (ghostOut) return kUrnGhostDesim;', ''],
  ['playable ghost de-instantiated', 'if (ghostOut && playableGhost) return', 'if (false) return'],
  ['ghost de-instantiated with unloaddesim off', 'if (ghostOut && !desimOn) return', 'if (false) return'],
  ['household ghost de-instantiated', 'if (descPlayer) return "urnstone: household', 'if (descPlayer && !ghostOut) return "urnstone: household'],
  ['ghost popped in view', 'if (!onScreen) return kGhostDesim;', 'return kGhostDesim;'],
  ['player ghost de-instantiated', 'if (player) return kGhostRefuse;', ''],
  ['seen ghost waits forever', 'if (waitedS >= ceilingS) return kGhostGiveUp;', ''],
  ['pair low half sign-extended', '(ulong)(uint)lo |', '(ulong)lo |'],
  ['pair high half dropped', '| (ulong)(uint)hi << 32;', '| 0UL;'],
  ['idle alarm dropped at page-in', 'return left > 0 ? left : 0;', 'return 0;'],
  ['idle time out not counted', 'double left = idleLeftAtOut - hoursOut;', 'double left = idleLeftAtOut;'],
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

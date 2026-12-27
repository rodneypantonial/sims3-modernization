// Offline self-check of the far-events interface (docs/1064 F0a): FarEventCore.cs (pure, seeded state(t)) with hand
// mutants, then source rules (all switches default off, stubs answer "as today"). Windows csc, or TS3_CSC (csc-shim).
//   node tools/selftest/farevents/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const read = (...p: string[]) => readFileSync(join(ROOT, ...p), 'latin1');
const fail = (m: string) => { console.error('FAIL ' + m); process.exit(1); };
const core = read('mods', 'ts3fixes', 'src', 'FarEventCore.cs').replace(/^.*\/\/ mutant:.*$/gm, '');
const run = (cs: string, name: string, quiet: boolean) => {
  const src = join(out, name + '.cs'), exe = join(out, name + '.exe');
  writeFileSync(src, cs, 'latin1');
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', '/nowarn:649', `/out:${exe}`, src, join(import.meta.dirname, 'FarEventCoreTest.cs')], { stdio: 'inherit' });
  execFileSync(exe, [], { stdio: quiet ? 'pipe' : 'inherit' });
};
run(core, 'farevents-core', false);

const mutants: [string, string, string][] = [
  ['seed ignores the world', 'Mix(0, world)', 'Mix(0, 0)'],
  ['seed ignores the start', 'unchecked((ulong)start)', '0'],
  ['state ignores the seed', 'Mix(r.Seed, ids[i])', 'Mix(0, ids[i])'],
  ['no arrival window', 'Math.Max(0, t.ArriveMin * t.Minute) + 1', '1'],
  ['no leaving window', 'Math.Max(0, t.LeaveMin * t.Minute) + 1', '1'],
  ['never ends', 'now >= r.End ?', 'now > r.End ?'],
  ['ignores slots', 'unchecked((ulong)slot) + 2', '2'],
  ['draw ignores weights', 'x >= Math.Max(0, t.Weight[k])', 'x >= 99'],
  ['household may always be held', 'return now < r.Start - leadTicks;', 'return true;'],
  ['roll ignores the seed', 'Mix(r.Seed, 0x526F6C6CUL)', 'Mix(0, 0x526F6C6CUL)'],
  ['roll ignores the salt', 'unchecked((ulong)salt)', '0'],
  ['every sub clashes', 'return a == b || a < 0 || b < 0;', 'return true;'],
  ['wildcard never clashes', 'return a == b || a < 0 || b < 0;', 'return a == b;'],
  ['null table throws', 'if (t == null) t = kNoTable;', ''],
  ['negative window', 'Math.Max(0, t.ArriveMin * t.Minute)', 't.ArriveMin * t.Minute'],
  ['short activity list', 'Math.Min(t.Activity.Length, t.Weight.Length)', 't.Weight.Length'],
  ['lead edge', 'now < r.Start - leadTicks', 'now <= r.Start - leadTicks'],
  ['ended may be held', 'if (r.Phase == FevPhase.Ended) return false;', ''],
  ['add overwrites', 'if (mRecs.ContainsKey(r.Key)) return false;', ''],
  ['key ignores sub', 'Mix(r.Seed, unchecked((ulong)r.Sub))', 'Mix(r.Seed, 0)'],
  ['unheld events are due', 'r.Phase == FevPhase.Held && now >= r.End', 'now >= r.End'],
  ['due late', 'now >= r.End) l.Add(r);', 'now > r.End) l.Add(r);'],
  ['unviewed holds', '(r.Flags & FevFlags.Viewed) != 0 && ', ''],
  ['list ignores room', 'l.RemoveRange(', 'l.GetRange('],
  ['list builds absent guests', 'g.Here && g.Id != r.Host', 'g.Id != r.Host'],
  ['room ignores built', 'n -= r.Built;', 'n -= 0;'],
  ['live-only never holds', '(r.Flags & FevFlags.Hh) != 0 && now >= r.Start - leadTicks', 'false'],
  ['participant ignores phase', '(r.Phase == FevPhase.Held || r.Phase == FevPhase.Staging)', 'true'],
  ['until 0 keeps the claim', 'if (i >= 0) l.RemoveAt(i);', ';'],
  ['another event releases the claim', 'if (i >= 0) l.RemoveAt(i);', 'l.Clear();'],
  ['another event overwrites the claim', 'while (i >= 0 && l[i].Ev != ev) i--;', ';'],
  ['own claim counts as another', 'l[Math.Max(0, i)].Ev != ev', 'true'],
  ['the later claim owns the Sim', 'l[Math.Max(0, i)].Ev', 'l[l.Count - 1].Ev'],
  ['a future event blocks a running one', 't.From <= now', 'true'],
  ['start time forgotten', 't.From = from;', 't.From = 0;'],
  ['a dropped event keeps the host', 'Claim(r.Host, 0, key);', ';'],
  ['a dropped event keeps the guests', 'Claim(id, 0, key);', ';'],
  ['an over event takes the stage', 'now < r.End && may(r)', 'may(r)'],
  ['an unparked event takes the stage', 'r.Phase == FevPhase.Held && now >= r.Start', 'now >= r.Start'],
  ['the stage ignores the game test', '&& may(r)) return r;', ') return r;'],
  ['renewal cuts the claim', '!(ev == 0 || until > l[i].Until)', 'false'],
  ['no event keeps the claim', 'ev == 0 || ', ''],
  ['claim never runs out', 'return now >= t.Until;', 'return false;'],
  ['waiting bodies not counted', 'kD6MaxViewGuests - waiting', 'kD6MaxViewGuests'],
  ['claimed body taken', 'claimed ? kBackDrop : kBackTake', 'kBackTake'],
  ['wanted body shown early', 'wanted ? kBackWait : ', ''],
  ['foreign body given back', '!mine ? kBackDrop : ', ''],
];
for (const [name, from, to] of mutants) {
  if (!core.includes(from)) fail('mutant text gone: ' + name);
  let lived = true;
  try { run(core.replace(from, to), 'farevents-mutant', true); } catch { lived = false; }
  if (lived) fail('mutant survived: ' + name);
}

// lane F3 pure decision, with its hand mutants
const npcRules = read('mods', 'ts3fixes', 'src', 'FarEventNpcRules.cs').replace(/^.*\/\/ mutant:.*$/gm, '');
const runNpc = (rules: string, name: string, quiet: boolean) => {
  const c = join(out, name + '-core.cs'), r = join(out, name + '.cs'), exe = join(out, name + '.exe');
  writeFileSync(c, core, 'latin1');
  writeFileSync(r, rules, 'latin1');
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', '/nowarn:649', `/out:${exe}`, c, r, join(import.meta.dirname, 'NpcRulesTest.cs')], { stdio: 'inherit' });
  execFileSync(exe, [], { stdio: quiet ? 'pipe' : 'inherit' });
};
runNpc(npcRules, 'farevents-npc', false);
for (const [name, from, to] of [
  ['resumed', 'phase != FevPhase.Held && phase != FevPhase.Staging', 'false'], ['household', 'if (hh || ', 'if ('], ['ceiling', '|| now >= ceiling', ''],
  ['shown', '!shown || far', 'true'], ['after load', '|| far', ''], ['staging', 'phase == FevPhase.Staging || ', '']]) {
  if (!npcRules.includes(from)) fail('npc mutant text gone: ' + name);
  let lived = true;
  try { runNpc(npcRules.replace(from, to), 'farevents-npc-mutant', true); } catch { lived = false; }
  if (lived) fail('npc mutant survived: ' + name);
}

const src = (f: string) => read('mods', 'ts3fixes', 'src', f);
const fx = src('Fixes.cs'), fe = src('FarEvent.cs').replace(/^.*\/\/ mutant:.*$/gm, ''), inst = src('Instantiator.cs');
const bf = read('tools', 'setup', 'build-fixes.ts'), ph = read('mods', 'ts3agent', 'src', 'plugin', 'Handlers', 'PatchHandlers.cs');
for (const s of ['', 'Wedding', 'Festival', 'NpcParty', 'PlayerParty', 'Show', 'Crowd', 'School', 'Misc', 'Trouble', 'Gather', 'Guests', 'Night', 'Future', 'Hold', 'Recloud']) {
  const k = s ? 'kFarEv' + s : 'kFarEvents', n = s ? 'farev' + s.toLowerCase() : 'farevents';
  if (!inst.includes(`public static bool ${k} = false;`)) fail(k + ' default is not false in Instantiator.cs');
  if (!bf.includes(`<${k} value="False" />`)) fail(k + ' is not False in build-fixes.ts');
  if (!fx.includes(`case "${n}": return Instantiator.${k};`)) fail('no ShortcutOn case ' + n);
  if (!ph.includes(`"${n}"`)) fail(n + ' missing in PatchHandlers names');
}
if (!/\n\s+ApplyFarEvents\(\);/.test(fx.slice(fx.indexOf('internal static void ApplyTuned(')))) fail('ApplyFarEvents is not called from ApplyTuned');
// hand mutants of the staging list and the holds are in the list above; these are the game-side source rules
for (const a of ['if (FevHh(r) || (shown && !load)) { FevUnpark(a, r); return; }', 'r.Far = load && !near;', 'if (near) FevStart(r, true);', 'bool back = st.R.Far && !FevHh(st.R);', 'if (st.Next < st.Want.Count && !FevHh(st.R))', 'if (st.Done) { if (st.Shown) FevReveal(p.Key); continue; }', '&& !IsPlayerSim(s);', 'if (sFevStages.ContainsKey(r.Lot)) return;', 'sFevBook.Room(now, waiting)', 'if (!CbLive()) { FevUnpark(a, r); return; }', 'finally { FevUnhide(st.Ids[i], st.Flags[i]); }', 'FevUnhide(b.G, b.Flags); sFevBack.Remove(p.Key); FevFail', 'catch (Exception e) { sFevErrors++; if (!sFevStuck.ContainsKey(g)) FevFail("unhide", e); sFevStuck[g] = was; }', 'else if (r.Phase == FevPhase.Held) FevHeldSweep(r);', 'try { return a.Table(r); }', 'try { FevFinishShown(id); }', 'if (r.Phase == FevPhase.Staging && !sFevStages.ContainsKey(id))', 'long from = r.Phase == FevPhase.Staging ? 0 : r.Start;', 'sFevBook.Stageable(lot, now,', 'FevRetryUnhide();\n', 'if (stay && s.LotCurrent != lot) return;', 'try { FevPlace(lotId, st.Ids[i], st.Shown && st.Left); }', 'FevStart(r, true); continue; }', 'sFevAtLoad = true;', 'sFevNotHeld++;', 'if (IsPlayerDesc(d)) { st.Next++; return; }', 'if (d == null || d.CreatedSim != null || IsPlayerDesc(d)) continue;',
  'if (d == null || d.CreatedSim != null || IsPlayerDesc(d)) return false;', 'FevSetHidden(g);                                     // owned even if the write fails', 'World.ObjectSetHiddenFlags(g, now | (uint)HiddenFlags.Model);', 'sFevOffLot++;', 'foreach (FevStage h in sFevStages.Values) FevRehide(h);', 'FevBackStep();', 'if (HlCamNear(LotManager.GetLot(lotId))) r.Flags |= FevFlags.Viewed;',
  'else if (!hh) { r.Phase = FevPhase.Ended;', 'if (FevHh(r)) { FevGo(r); return; }', 'if (r.Phase == FevPhase.Held && !FevHh(r) && SimClock.CurrentTicks < r.Start) continue;', 'foreach (FevBack b in sFevBack.Values) FevSetHidden(b.G);', 'r.Built = st.Want.Count;', '(why = FevNoBody(d, st.R)) == null',
  'if (Household.ActiveHousehold == null) { sFevLoadPending |= sFevAtLoad; return; }',
  'catch (Exception) { return true; }                  // unknown counts as household',
  'if (!sCbSaveHooked) {'])
  if (!fe.replace(/\r/g, '').includes(a)) fail('rule gone: ' + a);
if (fe.split('.Table(r)').length !== 2) fail('Table() called outside FevTableOf');
for (const [f, a] of [['CloudedSliced.cs', 'FevHolds(id) ? "far-event"'], ['CloudedSliced.cs', 'FevOnView(id);'], ['CloudedSliced.cs', 'FevReveal(id);'],
  ['CloudedBorn.cs', 'FevStageStep();'], ['CloudedSaveBarrier.cs', 'FevBeforeSave();'], ['CloudedBorn.cs', 'FevShown(k.Id);'], ['CloudedBorn.cs', 'FevShownStep();'], ['DesimSave.cs', 'FevMoodBack(d);'], ['FarSimT4.cs', 'sFt4AsPlaced != id && FrbAt(d, p.Position,'], ['EventCrowd.cs', '|| FevHolds(l.LotId)) continue;'], ['EventCrowd.cs', 'if (FevClaimed(s.SimDescription.SimDescriptionId))']])
  if (!src(f).includes(a)) fail('consumer gone in ' + f + ': ' + a);
for (const a of ["case FevKind.Alien: return \"farevnight\";", "FevNightRegister(all);", "if (ShortcutOn(\"farevfuture\"))", "if (ShortcutOn(\"farevhold\"))"])
  if (!fe.includes(a)) fail("lane wiring changed: " + a);
// lane F3 source rules (game types: not run offline)
const np = src('FarEventNpcParty.cs').replace(/^.*\/\/ mutant:.*$/gm, '');
for (const a of ['if (IsPlayerDesc(d) && (d.CreatedSim == null || !d.CreatedSim.IsSelectable))', 'if (extra >= room)', '|| sFnParty.GetValue(null) != (object)p',
  'sFnBring.Invoke(p, null);', 'if (d == null || IsPlayerDesc(d)) return false;', 'if (child == null || sFnPending.GetValue(p) != null) return false;',
  'sFevNpcHeld = null;   // released', 'return true;   // put off', 'FevNpcRules.Stopped(r.Phase, FevHh(r), CbIndex(r.Lot) < 0, r.Far,', 'if (!FevNpcStopped(p) || (object)p.Child != child) return false;', 'if (FevNpcStopped((NpcParty)(object)this)) return;', '"PulseHook", "PulseOrig"', 'if (c != sFnDisplay.DeclaringType && c != sFnSoon.DeclaringType) return false;', 'public override void View(FevRec r) { FevNpcBring(r); }', 's.LotCurrent == lot || IsPlayerDesc(d)', 'if ((r.Flags & FevFlags.Viewed) == 0) return true;', 'if (p == null) return true;'])
  if (!np.includes(a)) fail('npc party rule gone: ' + a);
console.log(`farevents ok (${mutants.length} mutants killed, switches default off)`);

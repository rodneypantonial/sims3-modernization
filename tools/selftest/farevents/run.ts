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
// lane F3's pure D6 cap, compiled with the core
const npcSrc = read('mods', 'ts3fixes', 'src', 'FarEventNpcParty.cs');
const npcCap = '\nnamespace Ts3Fixes { static class NpcCap {\n' + npcSrc.slice(npcSrc.indexOf('// pure-begin'), npcSrc.indexOf('// pure-end')) + '\n} }\n';
const run = (cs: string, name: string, quiet: boolean) => {
  const src = join(out, name + '.cs'), exe = join(out, name + '.exe');
  writeFileSync(src, cs + npcCap, 'latin1');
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
  ['an unparked event takes the stage', 'r.Phase <= FevPhase.Held && now >= r.Start', 'now >= r.Start'],
  ['the stage ignores the game test', '&& may(r)) return r;', ') return r;'],
  ['renewal cuts the claim', '!(ev == 0 || until > l[i].Until)', 'false'],
  ['no event keeps the claim', 'ev == 0 || ', ''],
  ['claim never runs out', 'return now >= t.Until;', 'return false;'],
  ['no deadline for a live event', 'live ? kLiveCapUs : kStageCapUs', 'kStageCapUs'],
  ['a failed hold is staged', 'live == true', 'live != false'],
  ['an unstaged event keeps its claims', 'Release(r, r.Key);', ';'],
  ['an unstaged event keeps its places', 'r.Built = 0; r.Phase', 'r.Phase'],
  ['a planned record never takes the stage', 'r.Phase <= FevPhase.Held && now >= r.Start', 'r.Phase == FevPhase.Held && now >= r.Start'],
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
// both refusal sites of a parked lot let an arriving guest through
const linkOk = (g: string) => g.includes('f.Linked = !f.Player && (HhLinkedNpc(a, ii) || FevArriving(a, vl));');
const gate = src('CloudedVenueGate.cs');
if (!linkOk(gate) || !src('CloudedSliced.cs').includes('FevArriving(a, lot)')) fail('a parked lot refuses the event guests');
// an arriving NPC guest gives a parked lot its footprints back and walks, hidden; nothing sleeps. A household Sim keeps the
// old path, and a live stage it is involved in builds on behind the shown lot.
const bare = (n: string) => src(n).replace(/^\s*\/\/.*\r?\n/gm, '');
const sl = bare('CloudedSliced.cs'), arr = bare('CloudedArrive.cs'), vg = bare('CloudedVenueGate.cs');
if (/FevGuestWait/.test(sl)) fail('an event guest still sleeps');
for (const [text, a] of [
  [sl, 'FevArriving(a, lot)) { SpiFootprints(lot.LotId); return true; }'],
  [sl, 'World.ObjectSetHiddenFlags(g, f.Flags[i] | model);'],
  [sl, ' || (f.Foot && now == (f.Flags[i] | (uint)HiddenFlags.Model))'],
  [vg, 'if (!IsPlayerSim(a) && FevStaging(vl.LotId)) { SpiFootprints(vl.LotId); return; }'],
  [vg, 'CbFirst(vl, "fev guest");'],
  [arr, 'if (!IsPlayerSim(sim) && FevWalkIn(sim, lot)) return;'],
  [arr, '!IsPlayerSim(w.S) && FevWalkIn(w.S, w.L)) { sCaWaits.RemoveAt(i); continue; }'],
  [fe, '!FevStaging(lot.LotId) || !SpiLoading(lot.LotId)'],
  [fe, '{ was = w; Walk.Remove(g); }'],
  [fe, 'st.Walk[g] = was; FevSetHidden(g);'],
  [fe, 'if ((was & (uint)HiddenFlags.Model) != 0) return true;'],
  [fe, 'LotId == st.R.Lot && !IsPlayerSim(s);'],
  [fe, 'bool mine = s != null && !s.HasBeenDestroyed && !IsPlayerSim(s);'],
  [fe, 'if (keep) FevSetHidden(p.Key); else { st.Walk.Remove(p.Key); FevUnhide(p.Key, p.Value); }'],
  [fe, '                    foreach (KeyValuePair<ObjectGuid, uint> p in st.Walk) FevUnhide(p.Key, p.Value);'],
  [fe, 'return !st.Sims.Contains(id) && (id == st.R.Host'],
  [fe, 'st.Hh = st.Live && FevComing(r);'],
  [fe, '!st.Done && !st.Hh; }'],
  [fe, 'return SpiWaitState(lot) == 0 && sFevStages.TryGetValue(lot, out st)'],   // a household Sim on the way never waits
  [fe, 'if (hh && !(live && Household.ActiveHousehold != null)) return;'],
  [fe, 'if (hh) return;'],
  [fe, 'if (keep && st.Hh) keep = !HhLinkedNpc(s, s.CurrentInteraction);'],
  [fe, 'AppliedLog().Add("tuned: " + line); DiagLine(line);'],
  [fe, 'if (sFevMissed.ContainsKey(what)) return;'],
] as [string, string][]) if (!text.includes(a)) fail('walk-in / household rule: ' + a);
if (!/sFevStages\.Remove\(lotId\);\s*foreach \(KeyValuePair<ObjectGuid, uint> p in st\.Walk\) FevUnhide/.test(fe)) fail('the reveal keeps a walker hidden');
if (!/if \(\(r\.Flags & FevFlags\.Own\) != 0 && r\.Phase == FevPhase\.Staging\)[^\n]*\n\s*\{\s*r\.Phase = FevPhase\.Live;\s*if \(!FevViewable\(r\) \|\| !HlCamNear\(LotManager\.GetLot\(lotId\)\)\) continue;[\s\S]{0,200}?o\.View\(r\);[\s\S]{0,120}?FevPoseAll\(o, r\);\s*continue;/.test(fe.replace(/^\s*\/\/.*\r?\n/gm, ''))) fail('Own record at a reveal: Live, View and Pose');
if (!fe.includes('if (st.Live) FevShowNow(st, "deadline"); else FevWithdraw(st, "ceiling"')) fail('the deadline does not show a live build');
if (!/for \(int i = st\.Next; i < st\.Want\.Count; i\+\+\) FevRelease\(st\.Want\[i\], st\.R\.Key\);/.test(fe)) fail('an early show keeps claims on unbuilt guests');
if (!fe.includes('if ((r.Flags & FevFlags.Own) != 0) sFevBook.Unstage(r);')) fail('a failed Own record keeps its claims');
// UdTied (re-cloud route fade, frozen page-out, walk-off end) keeps a claimed body; the claim is timed, so it leaves after the event
if (!/bool UdTied\(Sim s\)\s*\{\s*if \(s\.SimDescription != null && FevClaimed\(s\.SimDescription\.SimDescriptionId\)\) return true;/.test(src('FarSimRebuild.cs'))) fail('UdTied does not honour the claim');
if (!/\n\s+ApplyFarEvents\(\);/.test(fx.slice(fx.indexOf('internal static void ApplyTuned(')))) fail('ApplyFarEvents is not called from ApplyTuned');
// hand mutants of the staging list and the holds are in the list above; these are the game-side source rules
for (const a of ['if (FevHh(r) || (shown && !load)) { FevUnpark(a, r); return; }', 'r.Far = load && !near;', 'if (near) FevStart(r, true);', 'bool back = st.R.Far && !FevHh(st.R);', 'if (st.Next < st.Want.Count && (st.Live || !FevHh(st.R)))', 'if (st.Done) { if (st.Shown) FevReveal(p.Key); continue; }', '&& !IsPlayerSim(s);', 'if (sFevStages.ContainsKey(r.Lot)) return false;', 'sFevBook.Room(now, waiting)', 'if (!CbLive()) { FevUnpark(a, r); return; }', 'finally { FevUnhide(st.Ids[i], st.Flags[i]); }', 'FevUnhide(b.G, b.Flags); sFevBack.Remove(p.Key); FevFail', 'catch (Exception e) { sFevErrors++; if (!sFevStuck.ContainsKey(g)) FevFail("unhide", e); sFevStuck[g] = was; }', 'else if (r.Phase == FevPhase.Held) FevHeldSweep(r);', 'try { return a.Table(r); }', 'try { FevFinishShown(id); }', 'if (r.Phase == FevPhase.Staging && !sFevStages.ContainsKey(id))', 'long from = r.Phase == FevPhase.Staging ? 0 : r.Start;', 'sFevBook.Stageable(lot, now,', 'FevRetryUnhide();\n', 'if (stay && s.LotCurrent != lot) return;', 'try { FevPlace(lotId, st.Ids[i], st.Shown && st.Left); }', 'FevStart(r, true); continue; }', 'sFevAtLoad = true;', 'sFevNotHeld++;', 'if (IsPlayerDesc(d)) { st.Next++; return; }', 'if (d == null || d.CreatedSim != null || IsPlayerDesc(d)) continue;',
  'if (d == null || d.CreatedSim != null || IsPlayerDesc(d)) return false;', 'FevSetHidden(g);                                     // owned even if the write fails', 'World.ObjectSetHiddenFlags(g, now | (uint)HiddenFlags.Model);', 'sFevOffLot++;', 'foreach (FevStage h in sFevStages.Values) FevRehide(h);', 'FevBackStep();', 'if (HlCamNear(LotManager.GetLot(lotId))) r.Flags |= FevFlags.Viewed;',
  'else if (!hh) { r.Phase = FevPhase.Ended;', 'if (FevHh(r)) { FevGo(r); return; }', 'if (r.Phase == FevPhase.Held && !FevHh(r) && SimClock.CurrentTicks < r.Start) continue;', 'foreach (FevBack b in sFevBack.Values) FevSetHidden(b.G);', 'r.Built = st.Want.Count;', '(why = FevNoBody(d, st.R)) == null',
  'if (Household.ActiveHousehold == null) { sFevLoadPending |= sFevAtLoad; return; }',
  'catch (Exception) { return true; }                  // unknown counts as household',
  'if (!sCbSaveHooked) {', 'st.Tries = 0; FevRelease(id, st.R.Key);', '!sFevStages.ContainsKey(lot) && !FevHolds(lot) && !sFevBook.Running(lot, SimClock.CurrentTicks)', '|| FevLiveOf(a, r) != null) return;', 'if (st.Live && s != null) { st.Next++; st.Tries = 0; return; }', 'return !st.Sims.Contains(id) && (id == st.R.Host',
  '|| !FevSeen(p.Key))', 'if (FevAlive(st.R)) sFevBook.Unstage(st.R); else sFevBook.Drop(st.R.Key);', 'if (!st.Hh && FevComing(st.R)) st.Hh = true;', 'if (st.Live) FevShowNow(st, "error");',
  '|| CbIndex(r.Lot) >= 0) sFevBook.Unstage(r);', 'if (st.Live) { st.Next++; st.Tries = 0;',
  // the page hold asks Alive, a throwing Alive ends that hold only, and logs once per record
  'FevCore.HoldsPageIn(x.Phase, live, FevAlive(x, false), FevHh(x)', 'static bool FevAlive(FevRec r, bool ifThrows = true)', 'return ifThrows;',
  'if (!sFevAliveThrew.ContainsKey(r.Key)) { sFevAliveThrew[r.Key] = true; FevFail(', 'sFevAliveThrew.Clear();'])
  if (!fe.replace(/\r/g, '').includes(a)) fail('rule gone: ' + a);
if (fe.split('.Table(r)').length !== 2) fail('Table() called outside FevTableOf');
for (const [f, a] of [['CloudedSliced.cs', 'FevHolds(id) ? "far-event"'], ['CloudedSliced.cs', 'FevOnView(id);'], ['CloudedSliced.cs', 'FevReveal(id);'],
  ['CloudedBorn.cs', 'FevStageStep();'], ['CloudedSaveBarrier.cs', 'FevBeforeSave();'], ['CloudedBorn.cs', 'FevShown(k.Id);'], ['CloudedBorn.cs', 'FevShownStep();'], ['DesimSave.cs', 'FevMoodBack(d);'], ['FarSimT4.cs', 'sFt4AsPlaced != id && FrbAt(d, p.Position,'], ['EventCrowd.cs', '|| FevOwnsLot(l.LotId)) continue;'], ['Liveness.cs', 'if (FevOwnsLot(l.LotId)) continue;'], ['Liveness.cs', 'CbOut(l) || FevOwnsLot(l.LotId)) continue;'], ['FarScene.cs', '&& !FevOwnsLot(sVwLots[i].LotId)) lot'], ['FarSceneYard.cs', '&& !FevOwnsLot(sYrdLots[i].LotId)) lot'], ['FarWalk.cs', '|| FevOwnsLot(l.LotId)) continue;'], ['EventCrowd.cs', 'if (FevClaimed(s.SimDescription.SimDescriptionId))'],
  ['CloudedSliced.cs', 'if (n.Preload && FevPageHold(n.Id)) { sSpiQueue.RemoveAt(k); PlDropRequested(n.Id); SpiAskEnd(n.Id, "dropped:far-event-hold"); return false; }'],   // a held lot's queued preload or fill never starts, a must-load does
  ['CloudedPreload.cs', '!SpiLoading(p.Id) && FevPageHold(p.Id)) { PsCancel(p.Id);'],
  ['CloudedPreload.cs', 'if (sPlLots.TryGetValue(id, out p) && p.State == PreloadCore.kRequested) { PsCancel(id); sPlLots.Remove(id); }']])   // and gives its ring cap slot back
  if (!src(f).includes(a)) fail('consumer gone in ' + f + ': ' + a);
for (const a of ["case FevKind.Alien: return \"farevnight\";", "FevNightRegister(all);", "if (ShortcutOn(\"farevfuture\"))", "if (ShortcutOn(\"farevhold\"))"])
  if (!fe.includes(a)) fail("lane wiring changed: " + a);
// lane F3 source rules (game types: not run offline)
const np = src('FarEventNpcParty.cs').replace(/^.*\/\/ mutant:.*$/gm, '');
for (const a of ['FevNpcRoom(sFevBook, r, sFevBack.Keys,', 'if (d == null || !all.Contains(d)) continue;', 'bring.Count + (r.Host != 0 ? 1 : 0)', 'if (IsPlayerDesc(d)) { PatchCounters', 'if (pass == 1 && bring.Count >= room)', 'return FevNpcOwes(r);', 'SimClock.CurrentTicks >= r.Start && FevNpcOwed(r) != null', '|| sFnParty.GetValue(null) != (object)p', 'sFnBring.Invoke(p, null);',
  'public override bool Hold(FevRec r) { return false;', 'public override void View(FevRec r) { FevNpcBring(r); }', 'if (p == null) return true;'])
  if (!np.includes(a)) fail('npc party rule gone: ' + a);
const once = np.indexOf('r.Tried = true;');   // one bring per party
if (!np.includes('|| r.Tried) return null;') || once < 0 || once > np.indexOf('sFnBring.Invoke(p, null);')) fail('npc party bring can repeat');
if (!np.slice(np.indexOf('static NpcParty FevNpcOwed('), np.indexOf('static bool sFev')).includes('if (FevNpcHhGuest(p)) return null;')) fail('npc party brought while a household guest is invited');
if (!np.includes('child.GetType() != sFnWait || p.SomeGuestsHaveArrived ||') || np.includes('"PartyStartingSoon"')) fail('npc party bring outside WaitForSelectableGuestToArrive, or a second one');
if (np.includes('ForcePlaceSim", place') || np.includes('PlaceHook') || !np.includes('Simulator.YieldingDisabled = true;') || !np.includes('Simulator.YieldingDisabled = yield;') || !np.includes('"fevnpc: yieldctx="')) fail('npc party bring may sleep, or the ForcePlaceSim hook is back');
// EA's bring is never invoked in a yielding context, and the smoke fails without a bring
const ctxStop = np.indexOf('if (ctx) return;');
if (ctxStop < 0 || ['sFnGuests.SetValue(p, bring);', 'r.Tried = true;', 'sFnBring.Invoke(p, null);', 'r.Built = Math.Max('].some(a => np.indexOf(a) < ctxStop)) fail('npc party bring in a yielding context');
if (!np.includes('"fevnpc: brought="')) fail('npc party bring is not logged');
const smoke = JSON.parse(read('tools', 'harness', 'queues', 'far-events-npcparty-smoke-ea169.json'));
if (!smoke.jobs.some((j: any) => j.logRequire?.['fevnpc: brought=[1-9]'])) fail('the smoke passes with no bring');
// a held stage already shown gives its hidden bodies back when nobody looks
if (!fe.includes('if (st.Shown) FevWithdraw(st, "away", 0); else FevLookAway(st); continue; }')) fail('hidden bodies stay on a shown lot');
for (const a of ['DoDisplayInvitation', '"Pulse"', 'AlarmManager', '.Exit();\n                PatchCounters'])
  if (np.includes(a)) fail('npc party writes EA state: ' + a);
console.log(`farevents ok (${mutants.length} mutants killed, switches default off)`);

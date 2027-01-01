// Offline self-check of the sliced lot write core (RecloudWriteSliceCore.cs and RecloudWriteSliceRecords.cs, not connected to the
// game yet). Windows (.NET Framework csc).
//   node tools/selftest/recloudwriteslice/run.ts            rules
//   node tools/selftest/recloudwriteslice/run.ts --mutate   each mutant must compile, start and fail a check. A compile error, crash or
//                                                          timeout without a FAIL line is "not proven"; it and a survivor exit nonzero
import { execFileSync, CSC } from '../csc-shim.ts';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
// EA's assemblies are not in git: a worktree finds them through TS3_REF_DIR or in the main checkout, elsewhere the shape test is skipped
const main = (() => { try { return resolve(execFileSync('git', ['-C', ROOT, 'rev-parse', '--path-format=absolute', '--git-common-dir']).toString().trim(), '..'); } catch { return ROOT; } })();
const EA = [...new Set([process.env.TS3_REF_DIR ?? '', join(main, 'game-copy', 'assemblies-ea169'), join(main, 'game-copy', 'assemblies')])].filter((d) => d && existsSync(join(d, 'ScriptCore.dll')));
if (!EA.length) console.log('SKIP ea shape: no ScriptCore.dll');

// 'pass', 'failed' (a check said FAIL) or why nothing is proven
function run(core: string, tag: string, records = adapter, pw = session, rg = game, pp = port, sd = seedSrc): string {
  const r = join(out, `recloudwriteslice-records${tag}.cs`), c = join(out, `recloudwriteslice-core${tag}.cs`), exe = join(out, `recloudwriteslice-test${tag}.exe`);
  writeFileSync(c, core);
  writeFileSync(r, records);
  const p = join(out, `recloudwriteslice-pw${tag}.cs`);
  writeFileSync(p, pw);
  const g = join(out, `recloudwriteslice-game${tag}.cs`), o = join(out, `recloudwriteslice-port${tag}.cs`);
  writeFileSync(g, rg);
  const seedFile = join(out, `recloudwriteslice-seed${tag}.cs`);
  writeFileSync(seedFile, sd);
  writeFileSync(o, 'using System;\nusing System.Collections.Generic;\nnamespace Ts3Fixes { public static partial class Fixes { sealed class PortSlice : IPortSlice {\npublic readonly PortLot L = new PortLot();\npublic bool Shadow;\n' + pp + '} } }\n');
  try {
    execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', `/out:${exe}`, join(import.meta.dirname, 'SliceTest.cs'), join(import.meta.dirname, 'AdapterTest.cs'), join(import.meta.dirname, 'PwTest.cs'), join(import.meta.dirname, 'GameTest.cs'), join(SRC, 'DelegateBind.cs'), c, r, p, g, o, seedFile], { stdio: tag ? 'pipe' : 'inherit', timeout: 60000 });
    // one process per game version: both have the same assembly names
  } catch (e: any) { return 'compile: ' + (/error CS\d+[^\r\n]*/.exec(String(e.stdout ?? '') + e.message)?.[0] ?? 'failed'); }
  try {
    for (const ea of tag ? [EA.slice(0, 1)] : EA.length ? EA.map((d) => [d]) : [[]]) execFileSync(exe, ea, { stdio: tag ? 'pipe' : 'inherit', timeout: 60000 }); // a mutant may loop for ever
    return 'pass';
  } catch (e: any) { return !tag || /^FAIL /m.test(String(e.stdout)) ? 'failed' : `no FAIL line, exit ${e.status ?? e.code}`; }
}

const adapter = readFileSync(join(SRC, 'RecloudWriteSliceRecords.cs'), 'utf8').replace(/\r\n/g, '\n');
const session = readFileSync(join(SRC, 'CloudedPwRecords.cs'), 'utf8').replace(/\r\n/g, '\n');
const core = readFileSync(join(SRC, 'RecloudWriteSliceCore.cs'), 'utf8').replace(/\r\n/g, '\n');
const game = readFileSync(join(SRC, 'CloudedPwRecGame.cs'), 'utf8').replace(/\r\n/g, '\n');
// PwPort's members from NatSlice to RecClose, as they are in the source
const port = (() => {
  const s = readFileSync(join(SRC, 'CloudedPwAdapter.cs'), 'utf8').replace(/\r\n/g, '\n');
  const a = s.indexOf('public int NatSlice()'), b = s.indexOf('public void RecClose()');
  if (a < 0 || b < a) throw new Error('PwPort.NatSlice..RecClose not found');
  return s.slice(a, s.indexOf('\n', b) + 1);
})();
// RcSeed's gone(), the marshaler's answer and RcOwnRecheck, cut out of CloudedRecloud.cs
const seedSrc = (() => {
  const s = readFileSync(join(SRC, 'CloudedRecloud.cs'), 'utf8').replace(/\r\n/g, '\n');
  const cut = (from: string, to: string) => {
    const a = s.indexOf(from), b = s.indexOf(to, a);
    if (a < 0 || b < 0) throw new Error(`not found in CloudedRecloud.cs: ${from}`);
    return s.slice(a, b + to.length) + '\n';
  };
  const kinds = readFileSync(join(SRC, 'RecloudCore.cs'), 'utf8').match(/public const int kTokObject = .*/)![0];
  return `using System;
using System.Collections.Generic;
using Ts3Fixes;
namespace SeedSrc {
public class GameObject { public ulong Id; public bool HasBeenDestroyed; }
public class Lot { }
public class RcPage { }
public class RcToken { public int Kind; public ulong Id; }
public static class RecloudCore { ${kinds}
}
static class FrozenPageOutCore { public static bool SameIds(List<ulong> a, List<ulong> b) { return string.Join(",", a.ConvertAll(i => i.ToString()).ToArray()) == string.Join(",", b.ConvertAll(i => i.ToString()).ToArray()); } }
public static class Fixes {
public static Dictionary<ulong, object> sRcTokObject, sRcTokSim, sRcTokLot;
public static int sRead, sUnresolved;
static string sFirstUnresolved;
static readonly int[] sUnresKind = new int[10];
static readonly List<object[]> sUnresFirst = new List<object[]>();
public static List<ulong> Now;
public static void Reset() { sRcTokObject = new Dictionary<ulong, object>(); sRcTokSim = new Dictionary<ulong, object>(); sRcTokLot = new Dictionary<ulong, object>(); }
static object RcResolve(int kind, ulong id, string type, string field, string key) { return null; }
static List<ulong> RcLotIds(ulong id) { return new List<ulong>(Now); }
static void RkTrim(ulong id, List<ulong> ids) { }
static void MgMovedNote(ulong id) { }
static string RcPageRecheck(List<ulong> pageVec, List<ulong> all, RcPage page) { return null; }
static string RcPetSettle(ulong id, Lot lot) { return null; }
public static string Recheck(List<ulong> vector) { return RcOwnRecheck(1, null, vector, null, null, null); }
public static object Read(int kind, ulong id) { string type = "", field = "", key = "";
${cut('object o = null;\n            if (kind ==', 'return o;')}}
public static RwsSeedName Gone(Dictionary<GameObject, RcToken> given) {
${cut('RwsSeedName gone = delegate', 'k.Kind = RecloudCore.kTokGone;\n            };')}return gone; }
${cut('static string RcOwnRecheck(', '\n        }')}} }
`;
})();
if (!process.argv.includes('--mutate')) process.exit(run(core, '') === 'pass' ? 0 : 1);

const coreMutants: [string, string][] = [
  ['i < kCount; i++) if (!ReferenceEquals', 'i < 1; i++) if (!ReferenceEquals'],
  ['if (!ReferenceEquals(get(i), mine[i])) return false;', 'if (!ReferenceEquals(get(i), mine[i])) return true;'],
  ['if (state != kIdle) return false;', ''],
  ['now - t0 < budgetUs', 'now - t0 <= budgetUs'],
  ['(now == t0 || now - t0 < budgetUs)', '(now - t0 < budgetUs)'],
  ['state = kAborted;                   // until complete', ''],
  ['stale == null || stale() ||', 'stale != null && stale() ||'],
  [' || !Unchanged(t0, budgetUs)', ''],
  [' || !Unchanged(0, long.MaxValue)', ''],
  ['if (blind) return false;', ''],
  ['if (!read) return false;', ''],
  ['r.Hashes(first, h)', 'r.Hashes(0, h)'],
  ['HashUs += hashed - now;', ''],
  ['now = hashed;', ''],
  ['if (next == Late) {', 'if (false) {'],
  ['if (Strict) throw; ', ''],
  ['stale == null || blind || Late', 'blind || Late'],
  [' || Late >= r.Count', ''],
  ['i < 0 || i >= written.Count', 'i < 0'],
  ['i < 0 || ', ''],
  [' || i == Late', ''],
  [' || r.Reference(i) >= 0', ''],
  ['if (!r.PreSave(i)) return false;', ''],
  ['if (!r.PreSave(i)) return false;', 'r.PreSave(i);'],
  ['r.SetPosition(i, r.Position);', ''],
  ['written[i] = h[0];', ''],
  ['r.SetPosition(Late, r.Position);', ''],
  ['r.Save(Late);\n                Rest();', 'r.Save(Late);'],
  ['return !blind && !stale();', 'return !blind;'],
  ['r.Written != r.Count || !Unchanged(t0', '!Unchanged(t0'],
  ['if (!blind) written.Add(0); ', ''],
  ['if (checkedTo < Late && end > Late) end = Late;', ''],
  ['while (done-- > 0) set(done, theirs[done]);', ''],
  ['for (int i = 0; i < kCount; i++) theirs[i] = get(i);\n                while (done < kCount) { set(done, ours[done]); done++; }', 'for (; done < kCount; done++) { theirs[done] = get(done); set(done, ours[done]); }\n                if (false) { }'],
  ['now[i] != written[checkedTo + i]', 'now[i] != now[i]'],
  ['else blind = true;', ';'],
  ['if (r.Written != r.Count) return false;', ''],
  ['if (Strict) throw; r.Rewind(pos); r.SaveNull(next);', 'if (Strict) throw; r.SaveNull(next);'],
  ['if (why == null || state != kRecords && state != kSealing) return null;', 'if (why == null) return null;'],
  ['on && hooked && !worldLot', 'hooked && !worldLot'],
  ['on && hooked && !worldLot', 'on && !worldLot'],
  ['on && hooked && !worldLot', 'on && hooked'],
  ['if (depth > 1) depth = 1;', ''],
  ['open = true;', 'open = false;'],
  ['if (open) return false;\n', '\n'],
  ['released = false;\n', '\n'],
  ['why == null || !open || ending', 'why == null || ending'],
  ['why == null || !open || ending', 'why == null || !open'],
  ['finally { End(); ending = false; }', 'finally { ending = false; }'],
  ['finally { End(); ending = false; }', 'finally { End(); }'],
  ['try { cancel(); }', 'try { }'],
  ['catch (Exception x) { why += " cancel-threw " + x.GetType().Name; }', ''],
  ['(flags & (1 << i)) != 0', '(flags & (1 << i)) == 0'],
  ['handle != 0 && !released', '!released'],
  ['handle != 0 && !released', 'handle != 0'],
  ['released = true;', ''],
  ['try { release(handle); } catch (Exception) { }', 'release(handle);'],
  ['try { release(handle); } catch (Exception) { }', ''],
  ['if (depth++ > 0) return;', 'depth++;'],
  ['--depth > 0) return;', 'depth-- < 0) return;'],
  ['depth == 0 || ', ''],
  ['set(done, ours[done]); done++;', 'set(done, theirs[done]); done++;'],
  ['ours[i] = get(i); ', ''],
  ['set(i, theirs[i]); ', ''],
  ['Array.Clear(ours, 0, kCount);\n            open = false', 'open = false'],
  ['open = false;', 'open = true;'],
  ['!open || ', ''],
  ['kind != RecloudWriteSliceCore.kEndAbort', 'kind == RecloudWriteSliceCore.kEndNormal'],
  ['i == 0 ? null : ', ''],
  ['set(i, null);', ''],
  ['try { d.Dispose(); } catch (Exception) { }', 'd.Dispose();'],
  ['finally { Leave(); }', 'finally { }'],
  ['return true;\n        }\n    }', 'return false;\n        }\n    }'],
];
const trapMutants: [string, string][] = [
  ['set(1, trap[0]); set(2, trap[1]);', ''],
  ['ReferenceEquals(w, trap[0]) && ', ''],
  [' && ReferenceEquals(t, trap[1])', ''],
  ['sessionCounted && w == null', 'w == null'],
  ['w == null && t == null', 'w == null'],
  [' && game.Held(trap) == 0', ''],
  ['finally { set(1, writer); set(2, tasks); game.Drop(trap); }', 'finally { game.Drop(trap); }'],
  ['catch (Exception) { return kTrapNone; }', 'catch (InvalidCastException) { return kTrapNone; }'],
];
const b0 = run(core, '-base');
if (b0 !== 'pass') { console.log(`unmutated test does not pass (${b0}): no mutant proves anything`); process.exit(1); }
let survived = 0, unproven = 0, i = 0;
function judge(kind: string, a: string, b: string, got: string) {
  if (got === 'pass') { console.log(`SURVIVED ${kind}: ${a} => ${b}`); survived++; }
  else if (got !== 'failed') { console.log(`NOT PROVEN ${kind}: ${a} => ${b} (${got})`); unproven++; }
}
for (const [a, b] of trapMutants) {
  if (!session.includes(a)) { console.log(`NOMATCH trap: ${a}`); survived++; continue; }
  judge('trap', a, b, run(core, `-m${i++}`, adapter, session.replace(a, b)));
}
for (const [a, b] of coreMutants) {
  if (!core.includes(a)) { console.log(`NOMATCH core: ${a}`); survived++; continue; }
  judge('core', a, b, run(core.replace(a, b), `-m${i++}`));
}
const recordMutants: [string, string][] = [
  ['if (status[i] != 0) { Unreadable++; return false; }', ''],
  ['Marshaled++; MarshaledType = o == null ? "null" : o.GetType().Name; return false;', ''],
  ['&& !token', ''],
  ['into[slot[i]] = (ulong)hashes[i];', ''],
  ['if (HasChar(t, 0))', 'if (false)'],
  ['return t.GetElementType() == typeof(char);', 'return false;'],
  ['if (a == typeof(char)) return true;', ';'],
  ['if (code == 4) return true;', ''],
  ['(code == 16 || code == 22) &&', 'code == 22 &&'],
  ['Position - start != 6', 'false && start != 6'],
  ['p.PersistPreSave();', ''],
  ['if (p == null) return false;', 'if (p == null) return true;'],
  ['.SetValue(table, pos, new object[] { i })', '.GetValue(table, new object[] { i })'],
  ['(done & 0xFF) == 0 || ', ''],
  ['(done & 0xFF) == 0', 'done == 0'],
  [' || Position != end', ''],
  ['k = fast.Length;', ''],
  ['if (Convert.ToInt32(code) == kObjectInst) WriteObject(v);\n                else ', ''],
  ['if (fFormatter.GetValue(pc) != null)\n', 'if (false)\n'],
  ['if (o is Type) return 4;', ''],
  ['if (o is MethodInfo) return 5;', ''],
  ['t.IsPrimitive || t.IsEnum ? 0 : 3', '0'],
  ['hashes[i] * 31 + objs[i].GetType().TypeHandle.Value.ToInt64()', 'hashes[i] * 31'],
  ['Write", kAll, null, new Type[] { s }, null)', 'Write", kAll)'],
  ['Field(order, "Count")', 'Field(order, "mCount")'],
  [' || seed.Count != now.Count', ''],
  [' || name(now[e.Key]) != name(e.Value)', ''],
  [' || seedUnread != 0 || nowUnread != 0) return 0;', ') return 0;'],     // unknown treated as same
  ['return SameStatics(seed, now, name) ? 1 : -1;', 'return SameStatics(seed, now, name) || now.Count > seed.Count ? 1 : -1;'],     // added name not seen
];
for (const [a, b] of recordMutants) {
  if (!adapter.includes(a)) { console.log(`NOMATCH records: ${a}`); survived++; continue; }
  judge('records', a, b, run(core, `-m${i++}`, adapter.replace(a, b)));
}
const pwMutants: [string, string][] = [
  ['if (ours != null && !more) return "records-open";', ''],
  ['if (ours != null && !more)', 'if (ours != null)'],
  ['if (first && pre == null) return "presave-type";', ''],
  ['if (n == 1) Page = bytes;', 'Page = bytes;'],
  ['return n == 1 ? "same" : n == -1', 'return n != -1 ? "same" : n == -1'],
  ['catch (Exception) { n = 0; }', 'catch (Exception) { n = 1; }'],
  ['if (bytes == null) return "unknown";', ''],
  [' bytes = null;', ''],
  ['return bytes == null ? "records-bytes" : null;', 'return null;'],
  ['game.Free(o);', ''],
  ['string No(string why) { Close(); return why; }', 'string No(string why) { return why; }'],
  ['driver.Strict = true;', ''],
  ['driver.Late = late;', ''],
  ['try { w(); Same(); }', 'try { w(); }'],
  ['                Same();\n', ''],
  ['return ok && Refused == null;', 'return ok;'],
  ['late < 0 || ', ''],
  ['for (int i = 0; i < RwsStatics.kCount; i++) set(i, ours[i]);', ''],
  ['catch (Exception x) { Refused = Why(x); }\n            finally { statics.Leave(); if (Refused != null) statics.End(); }\n            return', 'finally { statics.Leave(); }\n            return'],
  ['catch (Exception x) { Refused = Why(x); }\n            finally { statics.Leave(); if (Refused != null) statics.End(); }\n        }', 'catch (Exception x) { Refused = Why(x); }\n        }'],
  ['try { statics.Enter(); }', 'try { }'],   // the first: SeedOn's
  ['try { statics.Enter(); }\n            catch (Exception x) { Refused = Why(x); return; }', 'try { }\n            catch (Exception x) { Refused = Why(x); return; }'],
  ['Refused = "changed"', 'Refused = null'],
  ['Refused = why;', ''],
  ['x is System.Reflection.TargetInvocationException', 'false'],
  ['body |= c != kTaskNone', 'body |= c > 0'],
  ['body |= c != kTaskNone', 'body = c != kTaskNone'],
  ['taskCodes == null;', 'false; if (taskCodes == null) taskCodes = new int[0];'],
  ['Refused = "task-body"; statics.End(); return false;', 'Refused = "task-body"; return false;'],
];
for (const [a, b] of pwMutants) {
  if (!session.includes(a)) { console.log(`NOMATCH pw: ${a}`); survived++; continue; }
  judge('pw', a, b, run(core, `-m${i++}`, adapter, session.replace(a, b)));
}
// the game side: PwRecGame, then PwPort's members
const gameMutants: [string, string][] = [
  ['sRcTokLot = lot; sRcTokPruned = pruned;', 'sRcTokLot = lot;'],
  ['finally\n                {\n                    if (Shadow)', 'catch { throw; }\n                {\n                    if (Shadow)'],
  ['if (!Shadow) TkpSeedLot(Lot);', 'TkpSeedLot(Lot);'],
  ['if (more) return PwRecordWrite.kSeedMore;', ''],
  ['myObj = sRcTokObject; ', ''],
  ['w.Begin();', ''],
  ['return Queued(trap[0], "mObjectsInOrder") + ', 'return '],
  [' + Queued(trap[1], "mTasks"); }', '; }'],
  ['catch (Exception) { return -1; }\n            }\n\n            public void Drop', 'catch (Exception) { return 0; }\n            }\n\n            public void Drop'],
  ['Quiet(delegate { ((ScriptCore.PersistWriter)trap[0]).Dispose(); });', '((ScriptCore.PersistWriter)trap[0]).Dispose();'],
  ['Quiet(delegate { ((ScriptCore.TaskStateCollection)trap[1]).Dispose(); });', ''],
  ['writer.Begin();', ''],
  ['Queued(w, "mObjectsInOrder") + ', ''],
  [' + Queued(t, "mTasks")', ''],
  ['if (w == null && t == null) return 0;', ''],
  ['w == null || t == null ? -1 :', 'w == null || t == null ? 0 :'],
  ['if (native == 0) throw new InvalidOperationException("no native writer");', ''],
  ['records.Checked = true;', ''],
  ['records.OwnToken = typeof(RcToken);', ''],
  ['return new object[] { new ScriptCore.NativePersistWriter(native), writer, tasks };', 'return new object[] { new ScriptCore.NativePersistWriter(native), tasks, writer };'],
  ['catch { Free(null); throw; }', 'catch { throw; }'],
  ['if (Kinds == null) throw new InvalidOperationException("no page set");', ''],
  ['records.WriteHeader();', ''],
  ['TkpSeedLot(Lot);', ''],
  ['seeding = RcSeedSteps(Kinds, new long[3], new string[1], RecloudCore.kSliceBudgetUs);', 'seeding = RcSeedSteps(Kinds, new long[3], new string[1], long.MaxValue);'],
  ['return writer.AddObject(tasks);', 'writer.AddObject(tasks); return 0;'],
  ['sRcStatics = map; ', ''],
  ['t == typeof(ScriptCore.VisualEffect) || ', ''],
  [' || t == typeof(Sims3.Gameplay.Core.PersistableStopWatch)', ''],
  ['return t == typeof(ScriptCore.VisualEffect) ||', 'return true || t == typeof(ScriptCore.VisualEffect) ||'],
  ['t == typeof(ScriptCore.VisualEffect)', 't.Name == "VisualEffect"'],
  ['t == typeof(Sims3.Gameplay.Core.PersistableStopWatch)', 't.Name == "PersistableStopWatch"'],
  ['if (list == null) return null;', 'if (list == null) return new int[0];'],
  ['count != null && ', 'count == null || '],
  ['== 0 ? new int[0] : null', '>= 0 ? new int[0] : null'],
  ['return stream.ToArray();', 'return new byte[0];'],
  ['sDestroy.Invoke(null, new object[] { native });', ''],
  ['writer.Dispose();', ''],
  ['stream.Dispose();', ''],
  ['tasks.Dispose();', ''],
  ['native = 0; writer = null;', 'writer = null;'],
  ['if (!Shadow) Quiet(RcDropTokensIdle);', ''],
  ['Quiet(RcDropTokensIdle);', 'RcDropTokensIdle();'],
  ['catch (Exception x) { DiagLine(', 'catch (Exception x) { throw; DiagLine('],
  ['lsm.GetField("sNativeWriter", kPrivate), lsm.GetField("mObjectGroupWriter", kPrivate)', 'lsm.GetField("mObjectGroupWriter", kPrivate), lsm.GetField("sNativeWriter", kPrivate)'],
  ['sStatics[i].SetValue(null, value);', ''],
];
for (const [a, b] of gameMutants) {
  if (!game.includes(a)) { console.log(`NOMATCH game: ${a}`); survived++; continue; }
  judge('game', a, b, run(core, `-m${i++}`, adapter, session, game.replace(a, b)));
}
const portMutants: [string, string][] = [
  ['}) ? rc : -100;', '}) ? rc : rc;'],
  ['return mRec != null && mRec.Run(delegate { rc = PwNat.Slice(RecloudCore.kSliceBudgetUs); }) ? rc : -100;', 'return PwNat.Slice(RecloudCore.kSliceBudgetUs);'],
  ['mRec ?? (mRec = new PwRec(mRecGame, PwRecGame.Get, PwRecGame.Set, CbNowUs))', '(mRec = new PwRec(mRecGame, PwRecGame.Get, PwRecGame.Set, CbNowUs))'],
  ['mRecGame.Lot = lot; ', ''],
  ['mRecGame.Kinds = L.Kinds;', ''],
  ['return Rec().Open(hash);', 'Rec().Open(hash); return null;'],
  ['return mRec.Step(RecloudCore.kSliceBudgetUs, out refused);', 'refused = null; return true;'],
  ['return mRec.Seal(kSealBudgetUs);', 'return null;'],
  ['return mRec.Stale(kSealBudgetUs);', 'return "same";'],
  ['return mRec == null ? -1 : mRec.Count;', 'return mRec == null ? 0 : mRec.Count;'],
  ['if (mRec != null) mRec.Close();', ''],
  ['if (mRec != null) mRec.Close();', 'mRec.Close();'],
];
for (const [a, b] of portMutants) {
  if (!port.includes(a)) { console.log(`NOMATCH port: ${a}`); survived++; continue; }
  judge('port', a, b, run(core, `-m${i++}`, adapter, session, game, port.replace(a, b)));
}
// the sliced seed, one per rule: a created, b destroyed (four), c not named between parts, e households last
const stepsMutants: [string, string][] = [
  ['foreach (object o in world()) if (o != null && !seen.ContainsKey(o)) name(o);', ''],
  ['foreach (object o in seen.Keys) gone(o);', ''],
  ['{ yield return true; cut = true; t0 = us(); }', '{ yield return true; foreach (object n in world()) name(n); cut = true; t0 = us(); }'],
  ['\n            rest();\n', '\n'],
  ['bool cut = false;', 'bool cut = false; rest();'],
];
for (const [a, b] of stepsMutants) {
  if (!core.includes(a)) { console.log(`NOMATCH steps: ${a}`); survived++; continue; }
  judge('steps', a, b, run(core.replace(a, b), `-m${i++}`));
}
// d and the destroyed object's token
const seedMutants: [string, string][] = [
  ['!FrozenPageOutCore.SameIds(vector, now)', 'false'],
  ['byRef.Remove(k.Id);', ';'],
  ['k.Kind = RecloudCore.kTokGone;\n', ';\n'],
  ['if (kind == RecloudCore.kTokGone) { sRead++; return null; }', ''],
  ['if (kind == RecloudCore.kTokGone) { sRead++; return null; }', 'if (kind == RecloudCore.kTokGone) { sRead++; sUnresolved++; return null; }'],
];
for (const [a, b] of seedMutants) {
  if (!seedSrc.includes(a)) { console.log(`NOMATCH seed: ${a}`); survived++; continue; }
  judge('seed', a, b, run(core, `-m${i++}`, adapter, session, game, port, seedSrc.replace(a, b)));
}
const total = [stepsMutants, seedMutants, trapMutants, coreMutants, recordMutants, pwMutants, gameMutants, portMutants].reduce((n, m) => n + m.length, 0);
console.log(`mutants: ${total - survived - unproven} killed, ${unproven} not proven, ${survived} survived`);
process.exit(survived || unproven ? 1 : 0);

// Offline check of the page writer's final check (native/ts3native/clouded-pw-check.inl). Windows + MSVC.
//   node tools/selftest/pwcheck/run.ts [--bench] [--mutate [--grep <text>] [--managed]]
// --bench: ms for 1, 2, 4 and 8 threads on a made-up heap (not a game measurement). --mutate: every mutant must be caught.
import { execFileSync, spawnSync } from 'node:child_process';
import { CSC } from '../csc-shim.ts';
import { copyFileSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const NAT = join(ROOT, 'native', 'ts3native');
const OUT = join(ROOT, 'build', 'selftest', 'pwcheck');
mkdirSync(OUT, { recursive: true });
const HASH = 'clouded-writehash.inl', CHECK = 'clouded-pw-check.inl';
const vs = execFileSync(join(process.env['ProgramFiles(x86)']!, 'Microsoft Visual Studio/Installer/vswhere.exe'),
  ['-latest', '-products', '*', '-requires', 'Microsoft.VisualStudio.Component.VC.Tools.x86.x64', '-property', 'installationPath'], { encoding: 'utf8', windowsHide: true }).trim();
copyFileSync(join(import.meta.dirname, 'pwcheck-test.cpp'), join(OUT, 'pwcheck-test.cpp'));
writeFileSync(join(OUT, 'b.cmd'), `@call "${vs}\\VC\\Auxiliary\\Build\\vcvars32.bat" >nul 2>nul\r\n@cd /d "%~dp0"\r\n@cl /nologo /O2 /MT /W4 /WX /wd4505 /wd4100 /wd4189 /wd4702 /Fet.exe pwcheck-test.cpp\r\n`);

function run(edit: (file: string, src: string) => string, args: string[]) {
  for (const f of [HASH, CHECK]) writeFileSync(join(OUT, f), edit(f, readFileSync(join(NAT, f), 'utf8').replace(/\r\n/g, '\n')));
  const b = spawnSync('cmd.exe', ['/d', '/c', join(OUT, 'b.cmd')], { encoding: 'utf8', windowsHide: true, timeout: 120e3 });
  if (b.status !== 0) return { built: false, rc: -1, text: b.stdout };
  const r = spawnSync(join(OUT, 't.exe'), args, { encoding: 'utf8', windowsHide: true, timeout: 60e3 });
  return { built: true, rc: r.status, text: r.stdout };
}
const base = run((_f, s) => s, process.argv.includes('--bench') ? ['--bench'] : []);
console.log(base.text.trim());
let bad = base.rc === 0 ? 0 : 1;

const muts: [string, string, string, string][] = [
  ['hash is a constant', HASH, '    return h;\n}\n', '    return h * 0 + 1;\n}\n'],
  ['object fields not hashed', HASH, 'o.hash = ClRwhMix(o.hash, obj + 4, size - 4), ', ''],
  ['array elements not hashed', HASH, 'a + 4, 8), a + 16, n)', 'a + 4, 8), a + 16, 0)'],
  ['array bounds and length not hashed', HASH, 'ClRwhMix(o.hash, a + 4, 8)', 'o.hash'],
  ['arrays behind arrays not followed', HASH, 'const uintptr_t w = *(const unsigned*)(a + 16 + at);', 'const uintptr_t w = 0;'],
  ['type and method records refused', HASH, ' && fmt != kRwhFmtType && fmt != kRwhFmtMethod) return', ') return'],
  ['an unread format is accepted', HASH, 'fmt != kRwhFmtMethod) return kRwhFormatter;', 'fmt != kRwhFmtMethod && fmt != 3) return kRwhFormatter;'],
  ['the handle is not followed', HASH, 'if (fmt == kRwhFmtType || fmt == kRwhFmtMethod) {\n            const int st', 'if (false) {\n            const int st'],
  ['the method name is not hashed', HASH, 'o.hash = ClRwhMix(o.hash, name, n + 1), ', ''],
  ['the method signature is hashed', HASH, '? 8 : 12;', '? 8 : 16;'],
  ['the method signature is required', HASH, 'if (!*(const unsigned*)(h + 8)) return', 'if (!*(const unsigned*)(h + 8) || !*(const unsigned*)(h + 0xC)) return'],
  ['the method token is not hashed', HASH, 'o.hash = ClRwhMix(o.hash, h, head), o.bytes += head;', 'o.hash = fmt == kRwhFmtType ? ClRwhMix(o.hash, h, head) : ClRwhMix(ClRwhMix(o.hash, h, 4), h + 8, 4), o.bytes += head;'],
  ['the class is not compared', CHECK, '    o.hash = ClRwhMix(o.hash, (const u8*)&vt, 4);\n', ''],
  ['a string as a plain object passes', CHECK, "    if ((k[0xA6] == 0x0E) != (fmt == kRwhFmtString)) return kRwhFormatter;\n", ''],
  ['unreadable counts as same', CHECK, 'if (o.status != kRwhOk) return o.status;', 'if (o.status != kRwhOk) return kRwhOk;'],
  ['the compare is skipped', CHECK, 'o[i].hash == was[i]', 'true'],
  ['the last record is not compared', CHECK, 'for (unsigned i = 0; i < n; i++) {\n', 'for (unsigned i = 0; i + 1 < n; i++) {\n'],
  ['the last changed record is named', CHECK, 'if (rc++) continue;', 'rc++;'],
  ['a record is lost with 8 threads', CHECK, 'wide, (int)n, o,', 'wide, (int)n - (threads > 4), o,'],
  ['odd classes ignored', CHECK, 'if (!rc && g_clRwhOdd)', 'if (!rc && g_clRwhOdd && !n)'],
  ['no records is equal', CHECK, '|| !n || n > 4000000', '|| n > 4000000'],
  ['missing GC block test passes', CHECK, '    if (!g_clRwhRoom) return ClPwFail(kPwNoRoom);', '    '],
  ['a fault is equal', CHECK, 'rc = ClPwFail(kPwFault);', 'rc = 0;'],
  ['an ambiguous field is named', CHECK, 'if (found != kPwFieldUnknown) return kPwFieldUnknown;', ''],
  ['a static slot is not compared', CHECK, '|| *slots[i] != was[i]', ''],
  ['an unreadable static slot is equal', CHECK, '    } __except (EXCEPTION_EXECUTE_HANDLER) {\n        return (int)i + 1;', '    } __except (EXCEPTION_EXECUTE_HANDLER) {\n        return 0;'],
  ['icall takes a longer count', CHECK, '&& (unsigned)n <= *(const unsigned*)(a + 8)', ''],
  ['equal statics answer 0', CHECK, 'r == 0 ? n :', 'r == 0 ? 0 :'],
  ['changed statics answer no answer', CHECK, 'r > 0 ? -r : 0;', '0;'],
  ['stamp slice starts at 0', CHECK, '(uint64_t*)(was + 16) + from', '(uint64_t*)(was + 16)'],
];
if (process.argv.includes('--mutate') && !process.argv.includes('--managed')) {
  let killed = 0;
  const at = process.argv.indexOf('--grep'), only = at < 0 ? muts : muts.filter((m) => m[0].includes(process.argv[at + 1]));
  for (const [name, file, from, to] of only) {
    let hits = 0;
    const r = run((f, s) => { if (f !== file) return s; hits = s.split(from).length - 1; return s.replace(from, () => to); }, []);
    const ok = hits === 1 && r.built && r.rc !== 0;
    if (ok) killed++; else bad++;
    if (!ok) console.log(`${hits !== 1 ? `BAD PATTERN (${hits})` : !r.built ? 'DOES NOT BUILD' : 'SURVIVED'}: ${name}`);
  }
  console.log(`pwcheck mutants: ${killed}/${only.length} killed`);
}

// the managed half: CloudedPwCheckCore.cs on a made-up world
const CORE = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedPwCheckCore.cs'), 'utf8').replace(/\r\n/g, '\n');
function runCs(src: string) {
  const cs = join(OUT, 'CloudedPwCheckCore.cs'), exe = join(OUT, 'm.exe');
  writeFileSync(cs, src);
  const b = spawnSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'PwCheckTest.cs'), cs, join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedRhCloudCore.cs')], { encoding: 'utf8', windowsHide: true, timeout: 120e3 });
  if (b.status !== 0) return { built: false, rc: -1, text: b.stdout };
  const r = spawnSync(exe, [], { encoding: 'utf8', windowsHide: true, timeout: 60e3 });
  return { built: true, rc: r.status, text: r.stdout };
}
const cbase = runCs(CORE);
console.log(cbase.text.trim());
if (cbase.rc !== 0) bad++;
// the game side needs the game's assemblies, so its source is only read here
if (!readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedPwCheck.cs'), 'utf8').includes('return Named == null ? 0 : Named();')) { console.log('FAIL: no named statics source must answer 0'); bad++; }

for (const [file, text] of [['CloudedPwAdapter.cs', 'w.Kinds = L.Kinds;'], ['CloudedPwAdapter.cs', 'mRecGame.Kinds = L.Kinds;'], ['CloudedPwCheck.cs', 'CloudedRhCloudCore.Trim(l, sRkKeep);'],
  ['CloudedPwCheck.cs', 'kind == (inventory ? RecloudCore.kKeptInventory : RecloudCore.kKeptSlotted)']])
  if (!readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', file), 'utf8').includes(text)) { console.log(`FAIL: ${file} lost: ${text}`); bad++; }

const cmuts: [string, string, string][] = [
  ['a child of another object counts', 'c.Id == child && c.Inventory == inventory', 'c.Inventory == inventory'],
  ['a moved slot counts', '(inventory || c.Place == place)', 'true'],
  ['inventory and slot are one', 'c.Inventory == inventory && (', '('],
  ['no budget', 'if (v.UsExpected > kLastUs) return', 'if (v.UsExpected < 0) return'],
  ['the budget itself refused', 'v.UsExpected > kLastUs', 'v.UsExpected >= kLastUs'],
  ['seal time not counted', 's.UsSeal = w.NowUs() - t0;', ''],
  ['hold time not counted', ' s.UsHold += w.NowUs() - t;', ''],
  ['stamp time not counted', ' s.UsStamp += w.NowUs() - t;', ''],
  ['children not compared', 'if (!same) return', 'if (k == null) return'],
  ['children by count only', 'same = SameChild(s, s.Kids[i][j], k[j]);', 'same = true;'],
  ['kept child not compared', '(!s.Kept.ContainsKey(a.Id)\n', '(a.Id != 0 || !s.Kept.ContainsKey(a.Id)\n'],
  ['kept place not compared', 'a.Place == b.Place && ', ''],
  ['kept order not compared', 'a.Order == b.Order && ', ''],
  ['kept slot or inventory not compared', 'a.Inventory == b.Inventory && ', ''],
  ['kept object not compared', ' && ReferenceEquals(a.Obj, b.Obj)', ''],
  ['unknown child accepted', ' || !w.Kept(c.Id, c.Inventory)', ''],
  ['kept child without an object accepted', 'c.Obj == null || ', ''],
  ['pending destroy of a kept child', 's.Dead.ContainsKey(c.Id) || ', ''],
  ['kept child held twice', ' || s.Kept.ContainsKey(c.Id)', ''],
  ['destroy of a kept child ignored', ' || s.Kept.ContainsKey(id)', ''],
  ['unknown children at check', 'if (k == null) return Say', 'if (k == null) k = s.Kids[i]; if (k == null) return Say'],
  ['half held checked', 'if (s.Held != s.PageIds.Length) return', 'if (s.Held < 0) return'],
  ['child outside the page held', ' || !Array.TrueForAll(k, delegate (PwChild c) { return Take(w, s, c); })', ''],
  ['child limit off', ' || k.Length > kKids', ''],
  ['failed hold forgotten', 's.Bad = true;\n            return false;\n        }\n\n        static bool Take', 'return false;\n        }\n\n        static bool Take'],
  ['hold gap taken', 'from == s.Held && ', ''],
  ['children not sorted', 'Array.Sort(c, delegate (PwChild x, PwChild y) { return x.Id.CompareTo(y.Id); });', ''],
  ['gate skipped', 'bool gate = Gate(w, s.PageIds, v, null);', 'bool gate = true;'],
  ['gate not first', 'bool gate = Gate(w, s.PageIds, v, null);', 'w.RecordCount(); bool gate = Gate(w, s.PageIds, v, null);'],
  ['no gate at seal', 'if (!Gate(w, pageIds, v, tasks)) return null;', ''],
  ['any execute type passes', 'if (type != "None" && type != "InitFailed")', 'if (type == null)'],
  ['InitFailed is a task', '&& type != "InitFailed"', ''],
  ['only the first object asked', 'i < ids.Length; i++', 'i < 1; i++'],
  ['native contexts ignored', 'if (n != 0)', 'if (n > 99)'],
  ['unknown contexts pass', 'if (n != 0)', 'if (n > 0)'],
  ['a throwing gate passes', 'v.Reason = "task-gate threw " + x.GetType().Name; return false;', 'return true;'],
  ['record count not compared', 'if (count != s.Records.Length) return', 'if (count < 0) return'],
  ['unknown record count', 'if (count <= 0) return', 'if (count < -9) return'],
  ['sim stamp not compared', 'if (w.SimStamp() != s.SimStamp)', 'if (w.SimStamp() == 0)'],
  ['recloud gen not compared', 'if (gen != s.RecloudGen)', 'if (gen == 99)'],
  ['unknown gen at check', 'if (gen == 0 || gen == -1) return', 'if (gen == 99) return'],
  ['unknown gen at seal', 'if (s.RecloudGen == 0 || s.RecloudGen == -1)', 'if (s.RecloudGen == 99)'],
  ['changed statics ignored', 'if (named == -1) return', 'if (named == -99) return'],
  ['changed statics pass', 'if (named == -1) return Say(v, PwResult.Changed, "statics");', 'if (named == -1) named = 1;'],
  ['unknown statics are the same', 'if (named != 1) return', 'if (named > 99) return'],
  ['hash info not preset', 'new int[] { -1, 0, 0, 0, 0 }', 'new int[5]'],
  ['zero is Same', '{ Unknown, TaskHit, Changed, Same }', '{ Same, TaskHit, Changed, Unknown }'],
  ['named statics time not kept', 's.UsNamed = w.NowUs() - t;', ''],
  ['named statics not in the budget', ' + s.UsNamed;', ';'],
  ['task states not compared', 'if (!SameValue(s.Tasks[i], now[i]))', 'if (now[i] == null)'],
  ['task states: a value never equals itself', 'a[2 * i] = type;', 'a[2 * i] = new object();'],
  ['task states: execute type dropped', 'a[2 * i] = type;', 'a[2 * i] = string.Empty;'],
  ['task states: context count dropped', 'a[2 * i + 1] = n;', 'a[2 * i + 1] = 0;'],
  ['task states: unknown count passes', 'if (type == null || n < 0) return null;', 'if (type == null) return null;'],
  ['task states: unknown type passes', 'if (type == null || n < 0) return null;', 'if (n < 0) return null;'],
  ['task states: a throw answers no tasks', 'catch (Exception) { return null; }   // task states', 'catch (Exception) { return new object[0]; }   // task states'],
  ['last task state not compared', 'i < now.Length; i++)\n                    if (!SameValue', 'i < now.Length - 1; i++)\n                    if (!SameValue'],
  ['task count not compared', 'if (now.Length != s.Tasks.Length) return', 'if (now.Length == 0) return'],
  ['task bytes not copied', 'if (c[i] is byte[]) c[i] = ((byte[])c[i]).Clone();', ';'],
  ['float by value', 'if (t == typeof(float)) return', 'if (t == typeof(float)) return (float)a == (float)b || false &&'],
  ['double by value', 'if (t == typeof(double)) return', 'if (t == typeof(double)) return (double)a == (double)b || false &&'],
  ['byte[] by length only', 'if (x[i] != y[i]) return false;', ';'],
  ['byte[] length ignored', 'if (x.Length != y.Length) return false;', 'if (x.Length > y.Length) return false;'],
  ['type ignored', 'if (b.GetType() != t) return false;', ''],
  ['unlisted type is same', 'if (!t.IsValueType || t.IsPrimitive) return false;', 'if (!t.IsValueType || t.IsPrimitive) return true;'],
  ['enum changed', 'if (!t.IsValueType || t.IsPrimitive) return false;', 'if (t.IsEnum) return true; if (!t.IsValueType || t.IsPrimitive) return false;'],
  ['struct fields not compared', '|| !SameValue(x, f.GetValue(b))', ''],
  ['array in a struct passes', 'x is Array || ', ''],
  ['private struct fields skipped', ' | BindingFlags.NonPublic', ' | BindingFlags.Static'],
  ...['int', 'uint', 'long', 'ulong', 'short', 'ushort', 'byte', 'sbyte', 'char', 'bool', 'string', 'IntPtr'].map((k): [string, string, string] => [k + ' not listed', `typeof(${k})`, 'typeof(PwVerdict)']),
  ['lot list length not compared', 'if (now.Length != s.LotIds.Length) return', 'if (now.Length > s.LotIds.Length) return'],
  ['lot list ids not compared', 'if (now[i] != s.LotIds[i]) return', 'if (now[i] == 0) return'],
  ['unknown lot list at check', 'if (now == null) return No(v, PwResult.Unknown, "lot-ids");', 'if (now == null) now = s.LotIds;'],
  ['objects not compared at check', 'if (!Objects(w, s, v, out creates, out destroys)) return v;', 'Objects(w, s, v, out creates, out destroys);'],
  ['pending destroy at seal', 'if (!Objects(w, s, v, out c, out d)) return null;', 'Objects(w, s, v, out c, out d);'],
  ['no look before the seal', 'Math.Max(0, s.DestroyAt - kPending)', 's.DestroyAt'],
  ['pending look one short', 'Math.Max(0, s.DestroyAt - kPending)', 'Math.Max(0, s.DestroyAt - kPending + 1)'],
  ['pending look below 0', 'Math.Max(0, s.DestroyAt - kPending)', 's.DestroyAt - kPending'],
  ['destroyed page object passes', 'if (s.Known.ContainsKey(id) || s.Kept.ContainsKey(id)) return Lose(s, v, PwResult.Changed, "destroyed id="', 'if (s.Kept.ContainsKey(id)) return Lose(s, v, PwResult.Changed, "destroyed id="'],
  ['last destroy record not read', 'q < destroys; q++', 'q < destroys - 1; q++'],
  ['reused page id passes', 'if (s.Known.ContainsKey(id)) return Lose(s, v, PwResult.Changed, "id-reused id="', 'if (id == 1) return Lose(s, v, PwResult.Changed, "id-reused id="'],
  ['last create record not read', 'q < creates; q++', 'q < creates - 1; q++'],
  ['destroy ring overflow passes', 'if (id == 0) return Lose(s, v, PwResult.Unknown, "destroy-ring");', ''],
  ['create ring overflow passes', 'if (id == 0) return Lose(s, v, PwResult.Unknown, "create-ring");', 'if (id == 0) continue;'],
  ['holder in the page ignored', 'if (s.Known.ContainsKey(up)) return', 'if (up == 1) return'],
  ['only the first holder asked', 'at = up;', '{ at = up; break; }'],
  ['lot of the object, not of its holder', 'ulong lot = w.LotOf(at);', 'ulong lot = w.LotOf(id);'],
  ['holder loop end is fine', 'if (++steps > kHolders) return No(v, PwResult.Unknown, "holders id=" + id.ToString("X"));', 'if (++steps > kHolders) break;'],
  ['made on this lot passes', 'if (lot == w.LotId()) return', 'if (lot == 1) return'],
  ['made on another lot refused', 'if (lot != 0) continue;', ''],
  ['made and destroyed refused (the old rule)', '|| left == 0) return', '|| left != -1) return'],
  ['made and not found passes', '|| !gone.TryGetValue(id, out left) || left == 0)', '|| (!gone.TryGetValue(id, out left) && left > 0))'],
  ['made again counts as gone', 'gone[id] = left - 1; ', ''],
  ['held by an unknown object passes', 'if (at != id || ', 'if ('],
  ['destroys counted once', 's.Gone[id] = n + 1;', 's.Gone[id] = 1;'],
  ['a destroy before the seal counts', 'if (q >= s.DestroyAt) {', 'if (q >= 0) {'],
  ['made and gone not counted', 'v.MadeGone++;', ''],
  ['made and gone not logged', '" made-gone=" + MadeGone', '" made-gone=" + 0'],
  ['create ring head not checked', 'if (creates < s.CreateRead || ', 'if ('],
  ['destroy ring head not checked', 'destroys < s.DestroyRead || destroys < s.DestroyAt', 'destroys < -9'],
  ['creates during the hash', 'if (w.CreateHead() != creates || w.DestroyHead() != destroys) return Say(v, PwResult.Changed, "ring-moved");   //', 'if (w.DestroyHead() != destroys) return Say(v, PwResult.Changed, "ring-moved");   //'],
  ['destroys during the hash', ' || w.DestroyHead() != destroys) return Say(v, PwResult.Changed, "ring-moved");   //', ') return Say(v, PwResult.Changed, "ring-moved");   //'],
  ['lot object missing from the page', 'if (!s.Known.ContainsKey(id)) {', 'if (id == 1) {'],
  ['unknown lot list at seal', 'if (s.LotIds == null) { v.Reason = "lot-ids"; return null; }', ';'],
  ['a lost ring is forgotten', 'if (s.Lost != null) return Say(v, s.LostAs, s.Lost);', ''],
  ['a failed read is not kept', 's.Lost = reason; ', ''],
  ['slices do not read the rings', 'try { int c, d; return s.Lost == null && Read(w, s, v, out c, out d); }', 'try { return s.Lost == null; }'],
  ['destroy cursor not advanced', 's.DestroyRead = destroys;', ''],
  ['create cursor not advanced', 's.CreateRead = creates;', ''],
  ['check counts gone once', 'new Dictionary<ulong, int>(s.Gone)', 's.Gone'],
  ['no lot id', 's.Lot == 0 || ', ''],
  ['no lot object at seal', ' || s.World == null', ''],
  ['another lot checked', 'if (w.LotId() != s.Lot) return', 'if (w.LotId() == 1) return'],
  ['another world checked', 'if (!ReferenceEquals(w.LotObject(), s.World)) return', 'if (w.LotObject() == null) return'],
  ['create events not armed', 'if (w.ArmCreates() != 1)', 'if (w.ArmCreates() == 99)'],
  ['create events unknown', 'w.ArmCreates() != 1', 'w.ArmCreates() == 0'],
  ['no create ring at seal', 'if (s.CreateFrom < 0 || ', 'if ('],
  ['hash skipped', 'int rc = w.Hash(s.Records, s.Fmts, s.Was, s.Loc, v.Threads, info);', 'int rc = 0;'],
  ['hash changes are same', 'if (rc == 0 && info[0] == 0)', 'if (rc >= 0)'],
  ['hash reason ignored', 'if (rc == 0 && info[0] == 0)', 'if (rc == 0)'],
  ['hash no answer is changed', 'if (rc < 0 || info[0] < 0) return', 'if (rc < -9) return'],
  ['threads not capped', 'threads > 8 ? 8 : threads', 'threads'],
  ['half stamped checked', 'if (s.Bad || s.Stamped != s.Records.Length)', 'if (s.Bad)'],
  ['failed stamp forgotten', 's.UsStamp += w.NowUs() - t; return true; }\n            }\n            catch (Exception) { }\n            s.Bad = true;', 's.UsStamp += w.NowUs() - t; return true; }\n            }\n            catch (Exception) { }\n'],
  ['failed stamp counted', 'w.Stamp(s.Records, s.Fmts, s.Was, s.Loc, from, n) == 0', 'w.Stamp(s.Records, s.Fmts, s.Was, s.Loc, from, n) >= 0'],
  ['stamp gap taken', 'from == s.Stamped && ', ''],
  ['old ts3native used', 'w.IcVersion() >= kIcVersion', 'w.IcVersion() >= 0'],
  ['ic version 6 is enough', 'kIcVersion = 7', 'kIcVersion = 6'],
  ['magic not asked', ' && w.PwCap() == kPwCap', ''],
  ['any magic', 'w.PwCap() == kPwCap', 'w.PwCap() != 0'],
  ['records not copied', 's.Records = (object[])records.Clone();', 's.Records = records;'],
  ['null record sealed', '|| Array.IndexOf(records, null) >= 0', ''],
  ['a throw is same', 'info[4]);\n            }\n            catch (Exception x) { return Say(v, PwResult.Unknown, "threw "', 'info[4]);\n            }\n            catch (Exception x) { return Say(v, PwResult.Same, "threw "'],
];
// the game glue is compiled by no test here, so its side-effect rule is read from the source: the check must not write ts3fixes state
const glue = readFileSync(join(ROOT, 'mods/ts3fixes/src/CloudedPwCheck.cs'), 'utf8');
if (!/RecloudGen\(\) \{ return RcGenQuiet\(Lot\); \}/.test(glue)) { bad++; console.log('FAIL: the check reads the recloud stamp with its writing form'); }
const rc = readFileSync(join(ROOT, 'mods/ts3fixes/src/CloudedRecloud.cs'), 'utf8');
const inl = (f: string) => readFileSync(join(NAT, f), 'utf8');
if (!/if \(op == 4\) return ClPwCap\(\);\s+if \(!g_clDrOn\)/.test(inl('clouded-destroyrec.inl')) || !/int ClPwCap\(\) \{ return 0x50574331; \}/.test(inl(CHECK))
  || !/PwCap\(\) \{ return CloudedIc\.DestroyRec\(4, 0\); \}/.test(glue)) { bad++; console.log('FAIL: the check magic is not wired through'); }
if (!/if \(!note\) return h;\s+if \(sRcGenParts/.test(rc) || !/finally \{ sWsRawEnd = end; sPfFar = far; \}/.test(rc)) { bad++; console.log('FAIL: RcGenQuiet writes ts3fixes state'); }
if (process.argv.includes('--mutate')) {
  let killed = 0;
  const at = process.argv.indexOf('--grep'), only = at < 0 ? cmuts : cmuts.filter((m) => m[0].includes(process.argv[at + 1]));
  for (const [name, from, to] of only) {
    const hits = CORE.split(from).length - 1;
    const r = runCs(CORE.replace(from, () => to));
    const ok = hits === 1 && r.built && r.rc !== 0 && r.rc !== null;
    if (ok) killed++; else bad++;
    if (!ok) console.log(`${hits !== 1 ? `BAD PATTERN (${hits})` : !r.built ? 'DOES NOT BUILD' : 'SURVIVED'}: ${name}`);
  }
  console.log(`pwcheck managed mutants: ${killed}/${only.length} killed`);
}
process.exit(bad ? 1 : 0);

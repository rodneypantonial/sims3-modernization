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
  ['-latest', '-products', '*', '-requires', 'Microsoft.VisualStudio.Component.VC.Tools.x86.x64', '-property', 'installationPath'], { encoding: 'utf8' }).trim();
copyFileSync(join(import.meta.dirname, 'pwcheck-test.cpp'), join(OUT, 'pwcheck-test.cpp'));
writeFileSync(join(OUT, 'b.cmd'), `@call "${vs}\\VC\\Auxiliary\\Build\\vcvars32.bat" >nul 2>nul\r\n@cd /d "%~dp0"\r\n@cl /nologo /O2 /MT /W4 /WX /wd4505 /wd4100 /wd4189 /wd4702 /Fet.exe pwcheck-test.cpp\r\n`);

function run(edit: (file: string, src: string) => string, args: string[]) {
  for (const f of [HASH, CHECK]) writeFileSync(join(OUT, f), edit(f, readFileSync(join(NAT, f), 'utf8').replace(/\r\n/g, '\n')));
  const b = spawnSync('cmd.exe', ['/d', '/c', join(OUT, 'b.cmd')], { encoding: 'utf8', timeout: 120e3 });
  if (b.status !== 0) return { built: false, rc: -1, text: b.stdout };
  const r = spawnSync(join(OUT, 't.exe'), args, { encoding: 'utf8', timeout: 60e3 });
  return { built: true, rc: r.status, text: r.stdout };
}
const base = run((_f, s) => s, process.argv.includes('--bench') ? ['--bench'] : []);
console.log(base.text.trim());
let bad = base.rc === 0 ? 0 : 1;

const muts: [string, string, string, string][] = [
  ['hash is a constant', HASH, '    return h;\n}\nstatic int ClRwhHashBody', '    return h * 0 + 1;\n}\nstatic int ClRwhHashBody'],
  ['object fields not hashed', HASH, 'o.hash = ClRwhMix(o.hash, obj + 4, size - 4), ', ''],
  ['array elements not hashed', HASH, 'a + 4, 8), a + 16, n)', 'a + 4, 8), a + 16, 0)'],
  ['array bounds and length not hashed', HASH, 'ClRwhMix(o.hash, a + 4, 8)', 'o.hash'],
  ['arrays behind arrays not followed', HASH, 'const uintptr_t w = *(const unsigned*)(a + 16 + at);', 'const uintptr_t w = 0;'],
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
  const b = spawnSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'PwCheckTest.cs'), cs], { encoding: 'utf8', timeout: 120e3 });
  if (b.status !== 0) return { built: false, rc: -1, text: b.stdout };
  const r = spawnSync(exe, [], { encoding: 'utf8', timeout: 60e3 });
  return { built: true, rc: r.status, text: r.stdout };
}
const cbase = runCs(CORE);
console.log(cbase.text.trim());
if (cbase.rc !== 0) bad++;

const cmuts: [string, string, string][] = [
  ['gate skipped', 'bool gate = Gate(w, s.PageIds, v);', 'bool gate = true;'],
  ['gate not first', 'bool gate = Gate(w, s.PageIds, v);', 'w.RecordCount(); bool gate = Gate(w, s.PageIds, v);'],
  ['no gate at seal', 'if (!Gate(w, pageIds, v)) return null;', ''],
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
  ['statics not compared', 'if (slot > 0)', 'if (slot > 99)'],
  ['statics no answer passes', 'if (slot < 0) return', 'if (slot < -9) return'],
  ['empty statics sealed', 'values.Length == 0 || ', ''],
  ['task states not compared', 'if (!SameValue(s.Tasks[i], now[i]))', 'if (now[i] == null)'],
  ['last task state not compared', 'i < now.Length; i++', 'i < now.Length - 1; i++'],
  ['task count not compared', 'if (now.Length != s.Tasks.Length) return', 'if (now.Length == 0) return'],
  ['task bytes not copied', 'if (c[i] is byte[]) c[i] = ((byte[])c[i]).Clone();', ';'],
  ['float by value', 'if (t == typeof(float)) return', 'if (t == typeof(float)) return (float)a == (float)b || false &&'],
  ['double by value', 'if (t == typeof(double)) return', 'if (t == typeof(double)) return (double)a == (double)b || false &&'],
  ['byte[] by length only', 'if (x[i] != y[i]) return false;', ';'],
  ['byte[] length ignored', 'if (x.Length != y.Length) return false;', 'if (x.Length > y.Length) return false;'],
  ['type ignored', 'if (b.GetType() != t) return false;', ''],
  ['unlisted type is same', 'return a.Equals(b);\n            return false;', 'return a.Equals(b);\n            return true;'],
  ...['int', 'uint', 'long', 'ulong', 'short', 'ushort', 'byte', 'sbyte', 'char', 'bool', 'string', 'IntPtr'].map((k): [string, string, string] => [k + ' not listed', `typeof(${k})`, 'typeof(PwVerdict)']),
  ['hash skipped', 'int rc = w.Hash(s.Records, s.Fmts, s.Was, s.Loc, v.Threads, info);', 'int rc = 0;'],
  ['hash changes are same', 'if (rc == 0 && info[0] == 0)', 'if (rc >= 0)'],
  ['hash reason ignored', 'if (rc == 0 && info[0] == 0)', 'if (rc == 0)'],
  ['hash no answer is changed', 'if (rc < 0) return', 'if (rc < -9) return'],
  ['threads not capped', 'threads > 8 ? 8 : threads', 'threads'],
  ['half stamped checked', 'if (s.Bad || s.Stamped != s.Records.Length)', 'if (s.Bad)'],
  ['failed stamp forgotten', 's.Bad = true;\n            return false;', 'return false;'],
  ['failed stamp counted', 'w.Stamp(s.Records, s.Fmts, s.Was, s.Loc, from, n) == 0', 'w.Stamp(s.Records, s.Fmts, s.Was, s.Loc, from, n) >= 0'],
  ['stamp gap taken', 'from == s.Stamped && ', ''],
  ['old ts3native used', 'w.IcVersion() >= kIcVersion', 'w.IcVersion() >= 0'],
  ['version 22 is enough', 'kIcVersion = 23', 'kIcVersion = 22'],
  ['records not copied', 's.Records = (object[])records.Clone();', 's.Records = records;'],
  ['null record sealed', '|| Array.IndexOf(records, null) >= 0', ''],
  ['a throw is same', 'return Say(v, PwResult.Unknown, "threw "', 'return Say(v, PwResult.Same, "threw "'],
];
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

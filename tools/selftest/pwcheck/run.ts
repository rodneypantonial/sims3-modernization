// Offline check of the page writer's final check (native/ts3native/clouded-pw-check.inl). Windows + MSVC.
//   node tools/selftest/pwcheck/run.ts [--bench] [--mutate [--grep <text>]]
// --bench: ms for 1, 2, 4 and 8 threads on a made-up heap (not a game measurement). --mutate: every mutant must be caught.
import { execFileSync, spawnSync } from 'node:child_process';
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
if (process.argv.includes('--mutate')) {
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
process.exit(bad ? 1 : 0);

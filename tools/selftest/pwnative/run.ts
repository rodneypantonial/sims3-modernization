// Offline test of the page writer's native frame (native/ts3native/clouded-pw-native.inl). Windows + MSVC.
//   node tools/selftest/pwnative/run.ts [--mutate]
import { execFileSync, spawnSync } from 'node:child_process';
import { copyFileSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const OUT = join(ROOT, 'build', 'selftest', 'pwnative');
const FILE = 'clouded-pw-native.inl';
const SRC = readFileSync(join(ROOT, 'native', 'ts3native', FILE), 'utf8').replace(/\r\n/g, '\n');
mkdirSync(OUT, { recursive: true });
const vs = execFileSync(join(process.env['ProgramFiles(x86)']!, 'Microsoft Visual Studio/Installer/vswhere.exe'),
  ['-latest', '-products', '*', '-requires', 'Microsoft.VisualStudio.Component.VC.Tools.x86.x64', '-property', 'installationPath'], { encoding: 'utf8' }).trim();
copyFileSync(join(import.meta.dirname, 'pwnative-test.cpp'), join(OUT, 'pwnative-test.cpp'));
writeFileSync(join(OUT, 'b.cmd'), `@call "${vs}\\VC\\Auxiliary\\Build\\vcvars32.bat" >nul 2>nul\r\n@cd /d "%~dp0"\r\n@cl /nologo /O2 /MT /EHsc /W4 /WX /wd4505 /wd4100 /wd4189 /wd4456 /wd4457 /wd4702 /Fet.exe pwnative-test.cpp\r\n`);

function run(src: string) {
  writeFileSync(join(OUT, FILE), src);
  const b = spawnSync('cmd.exe', ['/d', '/c', join(OUT, 'b.cmd')], { encoding: 'utf8', timeout: 120e3 });
  if (b.status !== 0) return { built: false, rc: -1, text: b.stdout };
  const r = spawnSync(join(OUT, 't.exe'), [], { encoding: 'utf8', timeout: 20e3 });
  return { built: true, rc: r.status, text: r.stdout };
}
const base = run(SRC);
console.log(base.text.trim().slice(0, 3000));
let bad = base.rc === 0 ? 0 : 1;

const muts: [string, string, string][] = [
  ['count of all objects', 'if (r) t->written++;', 't->written++; if (r) ;'],
  ['refused record stays', 'else if (!t->o.seek(t->o.g, at))', 'else if (!at)'],
  ['block size off by 4', 'end - t->atBlock - 4', 'end - t->atBlock'],
  ['handle table offset wrong', 't->atHandles, h)', 't->atHandles, h - 4)'],
  ['handle table size wrong', 't->atSize, he - h)', 't->atSize, he)'],
  ['no return to the end after a patch', ' && t->o.seek(t->o.g, end);', ';'],
  ['task flag left 0 in a record', 't->o.skipTask(t->o.g, true);', ''],
  ['task flag left 1 after a slice', 't->o.skipTask(t->o.g, false);', ''],
  ['a lost write is a page', 'if (!t->o.ok(t->o.g)) return kPwNatStream;', ''],
  ['a lost write in the tail is a page', 'he - h) || !o.ok(o.g)', 'he - h)'],
  ['changed lot in a slice', 'if (t->o.lotCount(t->o.g) != t->n) return PwNatEnd(t, kPwNatLot);', ''],
  ['changed lot at the seal', 'if (o.lotCount(o.g) != t->n) return PwNatEnd(t, kPwNatLot);', ''],
  ['budget ignored', '- t0 < budgetUs', '- t0 < budgetUs + 1000000'],
  ['group index 0', 'PwNatU32(t, 0xFFFFFFFF, NULL)', 'PwNatU32(t, 0, NULL)'],
  ['failed sections pass', 'if (!o.sections(o.g))', 'if (!o.sections(o.g) && !t->n)'],
  ['failed handle table passes', 'if (!o.handles(o.g))', 'if (!o.handles(o.g) && !t->n)'],
  ['sealed twice', 't->phase = 3;', ''],
  ['parentless object made visible', ' || !hasParent', ''],
  ['visible bit set too', 'body[0] |= 0x10', 'body[0] |= 0x11'],
  ['task context not counted', '{ hits++; break; }', 'break;'],
  ['task id by its low half', ' && e[1] == (uint32_t)(ids[i] >> 32)', ''],
  ['task map read 8 too far', 'host + 0xB84)', 'host + 0xB8C)'],
  ['only the first context of a chain', 'e = (const uint32_t*)(uintptr_t)e[4]', 'e = NULL'],
  ['a ring means no task', 'if (++guard > 65536) return -1;', 'if (++guard > 65536) break;'],
  ['an unreadable map means no task', '__except (EXCEPTION_EXECUTE_HANDLER) { return -1; }', '__except (EXCEPTION_EXECUTE_HANDLER) { return 0; }'],
  ['no map means no task', 'if (!buckets || !cnt) return -1;', 'if (!buckets || !cnt) return 0;'],
];
if (process.argv.includes('--mutate')) {
  let killed = 0;
  for (const [name, from, to] of muts) {
    const hits = SRC.split(from).length - 1, r = run(SRC.replace(from, () => to));
    // only a failed check counts, not a crash or a time-out
    if (hits === 1 && r.built && r.rc === 1 && r.text.includes('FAIL line')) { killed++; continue; }
    bad++;
    console.log(`${hits !== 1 ? `BAD PATTERN (${hits})` : !r.built ? 'DOES NOT BUILD' : `SURVIVED rc=${r.rc}`}: ${name}`);
  }
  console.log(`pwnative mutants: ${killed}/${muts.length} killed`);
}
process.exit(bad ? 1 : 0);

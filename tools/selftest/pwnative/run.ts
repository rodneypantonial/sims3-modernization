// Offline test of the page writer's native frame (native/ts3native/clouded-pw-native.inl). Windows + MSVC.
//   node tools/selftest/pwnative/run.ts [--mutate]
import { execFileSync, spawnSync } from 'node:child_process';
import { copyFileSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const OUT = join(ROOT, 'build', 'selftest', 'pwnative');
const FILES = ['clouded-pw-native.inl', 'clouded-pw-seal.inl', 'clouded-pw-pack.inl'];
const read = (f: string) => readFileSync(join(ROOT, 'native', 'ts3native', f), 'utf8').replace(/\r\n/g, '\n');
const SRC = FILES.map(read);
// what the packer and the seal use of the real sources: from the line that starts so to the end of its braces
const DEPS: [string, string[]][] = [
  ['clouded.cpp', ['typedef unsigned __int64 ClU64;', 'struct ClLot {', 'static int ClFind(', 'static const DWORD CL_KEEPS', 'static const DWORD CL_PAGED', 'static DWORD ClPageRowFlags(', 'static LONGLONG ClQpc()', 'static DWORD ClUs(', 'static const DWORD CL_TABLE_GROUP',
    'static void ClPageName(', 'struct ClPageHdr {', 'static const DWORD CL_HDR_MAGIC', 'struct ClCrcTable', 'static const ClCrcTable', 'static const DWORD* const g_clCrcTab',
    'static DWORD ClCrc32(', 'static void ClHdrSeal(', 'static int ClDbpf(', 'static void* (*g_clReadAlloc)', 'static u8* ClReadAll(', 'static bool ClStat(',
    'struct ClIdsHdr {', 'static const DWORD CL_IDS_MAGIC']],
  ['decompress.cpp', ['int __cdecl RefpackRef(', 'static __forceinline void Copy16(', 'static __forceinline void Copy8(', 'static int __cdecl RefpackFast(']],
  ['clouded-carry.inl', ['static inline int ClCarryUnpack(']],
  ['clouded-offload.inl', ['struct CoJob {', 'static DWORD CoCrcStep(']],
  ['saveslim.cpp', ['static const int kHeldTries', 'static volatile ULONGLONG g_heldFrom', 'static volatile LONG g_heldSpent', 'static bool HeldWait(', 'static bool MoveHeld(']],
];
function cut(text: string, start: string) {
  const at = text.startsWith(start) ? 0 : text.indexOf('\n' + start) + 1;
  if (!at && !text.startsWith(start)) throw new Error(`not found: ${start}`);
  let depth = 0, out = '';
  for (const line of text.slice(at).split('\n')) {
    out += line + '\n';
    for (const c of line.replace(/\/\/.*/, '').replace(/'[{}]'/g, '')) depth += c === '{' ? 1 : c === '}' ? -1 : 0;
    if (!depth) return out;
  }
  throw new Error(`no end: ${start}`);
}
mkdirSync(OUT, { recursive: true });
const vs = execFileSync(join(process.env['ProgramFiles(x86)']!, 'Microsoft Visual Studio/Installer/vswhere.exe'),
  ['-latest', '-products', '*', '-requires', 'Microsoft.VisualStudio.Component.VC.Tools.x86.x64', '-property', 'installationPath'], { encoding: 'utf8', windowsHide: true }).trim();
copyFileSync(join(import.meta.dirname, 'pwnative-test.cpp'), join(OUT, 'pwnative-test.cpp'));
writeFileSync(join(OUT, 'pwnative-deps.inl'), DEPS.flatMap(([f, names]) => names.map((n) => cut(read(f), n))).join(''));
writeFileSync(join(OUT, 'b.cmd'), `@call "${vs}\\VC\\Auxiliary\\Build\\vcvars32.bat" >nul 2>nul\r\n@cd /d "%~dp0"\r\n@cl /nologo /O2 /MT /EHsc /W4 /WX /wd4505 /wd4100 /wd4127 /wd4189 /wd4456 /wd4457 /wd4702 /Fet.exe pwnative-test.cpp\r\n`);

function run(src: string[]) {
  FILES.forEach((f, i) => writeFileSync(join(OUT, f), src[i]));
  const b = spawnSync('cmd.exe', ['/d', '/c', join(OUT, 'b.cmd')], { encoding: 'utf8', windowsHide: true, timeout: 120e3 });
  if (b.status !== 0) return { built: false, rc: -1, text: b.stdout };
  const r = spawnSync(join(OUT, 't.exe'), [], { encoding: 'utf8', windowsHide: true, timeout: 20e3 });
  return { built: true, rc: r.status, text: r.stdout };
}
const base = run(SRC);
console.log(base.text.trim().slice(0, 3000));
let bad = base.rc === 0 ? 0 : 1;

const muts: [string, string, string][] = [
  ['no session begun at the seal', 's->ea.scriptBegin(s->ea.g);', ''],
  ['a handle left behind passes', 'if (rc >= 0 && s->ea.scriptLeft(s->ea.g)) rc = kPwNatScript;', ''],
  ['writer stays on after a bad end', 's->off = true;', 's->off = false;'],
  ['switched-off writer opens', 'if (s->off) return kPwNatOff;', ''],
  ['count of all objects', 'if (r) t->written++;', 't->written++; if (r) ;'],
  ['refused record stays', 'else if (!t->o.seek(t->o.g, at))', 'else if (!at)'],
  ['block size off by 4', 'end - t->atBlock - 4', 'end - t->atBlock'],
  ['handle table offset wrong', 't->atHandles, at)', 't->atHandles, at - 4)'],
  ['handle table size wrong', 't->atSize, he - t->handles)', 't->atSize, he)'],
  ['no return to the end after a patch', ' && t->o.seek(t->o.g, end);', ';'],
  ['task flag left 0 in a record', 't->o.skipTask(t->o.g, true);', ''],
  ['task flag left 1 after a slice', 't->o.skipTask(t->o.g, false);', ''],
  ['a lost write is a page', 'if (!t->o.ok(t->o.g)) return kPwNatStream;', ''],
  ['a lost write in the tail is a page', 'he - t->handles) || !o.ok(o.g)', 'he - t->handles)'],
  ['changed lot in a slice', 'if (t->o.lotCount(t->o.g) != t->n) return PwNatEnd(t, kPwNatLot);', ''],
  ['changed lot at the seal', 'if (o.lotCount(o.g) != t->n) return PwNatEnd(t, kPwNatLot);', ''],
  ['budget ignored', '- t0 < budgetUs', '- t0 < budgetUs + 1000000'],
  ['group index 0', 'PwNatU32(t, 0xFFFFFFFF, NULL)', 'PwNatU32(t, 0, NULL)'],
  ['failed sections pass', 'if (!o.sections(o.g))', 'if (!o.sections(o.g) && !t->n)'],
  ['failed handle table passes', 'if (!o.handles(o.g))', 'if (!o.handles(o.g) && !t->n)'],
  ['failed persist passes', 'if (!o->persist(o->g)) return PwNatEnd(t, kPwNatPersist);', 'o->persist(o->g);'],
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
  ['row 0 accepted', 'if (!ea->rows[i]) return kPwNatRow;', 'if (false) return kPwNatRow;'],
  ['busy ignored', 'if (ea->busy(ea->g)) return kPwNatBusy;', ''],
  ['opened twice', 'if (s->depth || s->stage) return kPwNatBusy;', ''],
  ['failed step not undone', '            PwNatClose(s);\n            return rc;', '            return rc;'],
  ['step closed twice', 's->ea.step[i].close(s->ea.g);', 's->ea.step[i].close(s->ea.g), s->ea.step[i].close(s->ea.g);'],
  ['seal while recording', 's->depth != kPwSteps || t->phase != (s->part ? 4 : 2) ||', 's->depth != kPwSteps ||'],
  ['script left open is a page', 'if (rc >= 0 && s->ea.scriptOpen(s->ea.g)) rc = kPwNatScript;', ''],
  ['handle table part unchecked', 'return rc >= 0 && (s->ea.scriptOpen(s->ea.g) || s->ea.scriptLeft(s->ea.g)) ? kPwNatScript : rc;', 'return rc;'],
  ['failed finish is a page', 'return s->ea.finish(s->ea.g) ? kPwNatMore : kPwNatStream;', 'return s->ea.finish(s->ea.g), kPwNatMore;'],
  ['failed commit is a page', 'return s->ea.commit(s->ea.g) ? kPwNatMore : kPwNatStream;', 'return s->ea.commit(s->ea.g), kPwNatMore;'],
  ['package closed before commit', 'PwNatPop(s, kPwOpenPkg + 1);', 'PwNatPop(s, 0);'],
  ['failed seal stays open', 'if (rc < 0) return PwNatClose(s), t->phase = rc;\n        if', 'if (rc < 0) return t->phase = rc;\n        if'],
  ['time in the sections lost', 's->endUs = s->sealing->o.us(g) - t0, s->ended = true;', 's->ended = true;'],
  ['a Sim object passes', 'uint32_t why = mask & simBit ? kPwWhySim : 0', 'uint32_t why = 0'],
  ['a Sim component passes', 'if (save == fn[0]) why |= kPwWhySim;', 'if (save == fn[0]) why |= 0;'],
  ['a keyless material passes', 'if (m && !*(const uint32_t*)(m + 0x10))', 'if (m && !m)'],
  ['any model refused', 'if (m && !*(const uint32_t*)(m + 0x10))', 'if (m)'],
  ['a running clock passes', 'why |= kPwWhyAnim;', 'why |= 0;'],
  ['minus zero is a clock', '(*(const uint32_t*)(l + 0x30) << 1)', '*(const uint32_t*)(l + 0x30)'],
  ['an empty slot passes', 'if (!c) return why | kPwWhyNoRead;', 'if (!c) continue;'],
  ['an unreadable object passes', '__except (EXCEPTION_EXECUTE_HANDLER) { return kPwWhyNoRead; }', '__except (EXCEPTION_EXECUTE_HANDLER) { return 0; }'],
  ['guard not asked', 'if (t->o.guard(t->o.g, obj)) return kPwNatGuard;', ''],
  ['start off thread', 'if (!PwNatMine()) return kPwNatThread;  // t untouched', ''],
  ['step off thread', 'budgetUs) {\n    if (!PwNatMine()) return kPwNatThread;', 'budgetUs) {'],
  ['finish off thread', 'PwNatFinish(PwNat* t) {\n    if (!PwNatMine()) return kPwNatThread;', 'PwNatFinish(PwNat* t) {'],
  ['seal off thread', 'PwNat* t) {\n    if (!PwNatMine()) return kPwNatThread;\n    if (g_pwNatDrop && t->phase > 0) return PwNatClose', 'PwNat* t) {\n    if (g_pwNatDrop && t->phase > 0) return PwNatClose'],
  ['abort off thread closes', 'if (g_pwNatIn || !PwNatMine()) return;', 'if (g_pwNatIn) return;'],
  ['abort under EA code closes', 'if (g_pwNatIn || !PwNatMine()) return;', 'if (!PwNatMine()) return;'],
  ['dropped take starts', 'if (g_pwNatDrop) return PwNatEnd(t, kPwNatDropped);\n', ''],
  ['dropped take steps', 'budgetUs) {\n    if (!PwNatMine()) return kPwNatThread;\n    if (g_pwNatDrop && t->phase > 0)', 'budgetUs) {\n    if (!PwNatMine()) return kPwNatThread;\n    if (false)'],
  ['dropped take seals', 'if (g_pwNatDrop && t->phase > 0) return PwNatClose', 'if (false) return PwNatClose'],
  ['abort in the seal ignored', 'if (rc >= 0 && g_pwNatDrop) rc = kPwNatDropped;  // the pkg', '// the pkg'],
  ['abort in a slice ignored', 'if (g_pwNatDrop) rc = kPwNatDropped;\n    if (rc < 0)', 'if (rc < 0)'],
  ['sealed page kept', '    PwNatDiscard(s);\n    g_pwNatTid', '    g_pwNatTid'],
  ['chunk over 256 KB', 'n <= PW_SCRIPT_CHUNK', 'n <= PW_SCRIPT_CHUNK + 1'],
  ['exactly 256 KB refused', 'n <= PW_SCRIPT_CHUNK', 'n < PW_SCRIPT_CHUNK'],
  ['0 byte chunk', 'p && n > 0', 'p'],
  ['total too big', 'total < PW_SCRIPT_MAX', 'total <= PW_SCRIPT_MAX'],
  ['chunk without session', 's->depth == kPwSteps && !s->stage && !s->part', '!s->stage && !s->part'],
  ['wrong take accepted', 's->take == take && ', ''],
  ['wrong total accepted', 's->total == (uint32_t)total && ', ''],
  ['over total accepted', ' && (uint32_t)n <= s->total - s->got', ''],
  ['chunk appended at the start', 's->script + s->got, p', 's->script, p'],
  ['refused chunk keeps the take', '    PwNatDrop(s);\n    return false;', '    return false;'],
  ['chunk off thread ends the take', 'int total) {\n    if (!PwNatMine()) return false;', 'int total) {'],
  ['partial buffer sealed', ' || s->got != s->total : t->phase', ' : t->phase'],
  ['partial buffer handed out', ' || s->got != s->total) return NULL;', ') return NULL;'],
  ['unsealed buffer handed out', '!s->sealed || !s->script', '!s->script'],
  ['close keeps the buffer', 'PwNatFree(s), s->stage = s->part = 0;\n', 's->stage = s->part = 0;\n'],
  ['seal runs in one step', 's->stage++, s->part = 0;\n    return kPwNatMore;', 's->stage++, s->part = 0;\n    return PwNatSeal(s, t);'],
  ['a part is not counted', 's->part++;', 's->part += 2;'],
  ['the seal never stops in a step', 'if (now - t0 >= PW_SEAL_US) return kPwNatMore;', ''],
  ['every part stops', 'if (now - t0 >= PW_SEAL_US) return kPwNatMore;', 'return kPwNatMore;'],
  ['a stop with the script session open', 'if (rc == kPwNatMore && s->ea.scriptOpen(s->ea.g)) {', 'if (false) {'],
  ['long parts not logged', 'if (now - at > PW_SEAL_US)', 'if (false)'],
  ['parts carried into the next step', 's->stage++, s->part = 0;', 's->stage++;'],
  ['close keeps the part', 's->stage = s->part = 0;', 's->stage = 0;'],
  ['chunk in a half done step', ' && !s->part && p', ' && p'],
  ['abort between steps leaves the temp', 'return PwNatClose(s), PwNatDiscard(s), t->phase = kPwNatDropped;', 'return PwNatClose(s), t->phase = kPwNatDropped;'],
  ['chunk between steps', ' && !s->stage && !s->part && p', ' && !s->part && p'],
  ['close keeps the step', 'PwNatFree(s), s->stage = s->part = 0;\n}', 'PwNatFree(s), s->part = 0;\n}'],
  ['lost objects pass', 'return s->ea.objectsOk(s->ea.g) ? kPwNatDone : kPwNatCount;', 'return s->ea.objectsOk(s->ea.g), kPwNatDone;'],
  ['deleted twice', 's->sealed = false;\n    s->ea.discard', 's->ea.discard'],
  ['unsealed file deleted', 'if (!s->sealed) return;', ''],
  ['open between steps', 'if (s->depth || s->stage) return', 'if (s->depth) return'],
  ['missing key table accepted', 'if (!rc && !j.res[2]) rc = kPwNatKeys, why = "key table missing, empty or bad, found";', 'if (!rc && !j.res[2]) j.n = 2;'],
  ['foreign take accepted', 'have ? PwSealMeta(take, id, gen) : ', 'have ? NULL : '],
  ['foreign lot accepted', 'if (!why && s->job.lotId != id)', 'if (false)'],
  ['foreign generation accepted', 'if (!why && s->job.gen != gen)', 'if (false)'],
  ['key table of another group', ' || PwSealIndex(p, type, inst, NULL, 0) != group', ''],
  ['old page touched on failure', 'if (s->made & (1 << f)) {', '{'],
  ['failed take not cancelled', 'if (s->take && s->ea.cancel) s->ea.cancel(s->ea.g, s->take);', ''],
  ['finished page cancelled', 'else s->stage = 0;', 'else PwNatClose(s);'],
  ['abort in the pack step ignored', 'if (rc >= 0 && g_pwNatDrop) rc = kPwNatDropped;\n', '\n'],
  ['two records accepted', 'if (h[3] != 1)', 'if (h[3] != 1 && h[3] != 2)'],
  ['no record accepted', 'if (h[3] != 1)', 'if (h[3] > 1)'],
  ['missing script resource accepted', 'why = "script resource missing or empty"', 'why = NULL'],
  ['header read past the end', 'if (len < sizeof h) return "shorter than its header";', ''],
  ['record table read past the end', ' || h[5] > len - 4', ''],
  ['key table read past the end', ' || h[6] > len - 4', ''],
  ['key count overflows', '16ull * keys', '16u * keys'],
  ['class table not checked', 'if (h[4] != h[5] + 4 * h[3])', 'if (false)'],
  ['first record not checked', 'if (first != sizeof h)', 'if (false)'],
  ['any memory size', ' || loc[1] >= (DWORD)PW_SCRIPT_MAX) why', ') why'],
  ['short unpack accepted', '!= (int)loc[1] ? "bad packing"', '< 0 ? "bad packing"'],
  ['temp kept beside the page', '    PwNatDiscard(s);  // forgets', '    PwNatFree(s);  // forgets'],
];
const only = process.argv.find((a) => a.startsWith('--only='))?.slice(7).split(',');  // mutant names
if (process.argv.includes('--mutate') && !bad) {  // on a failing base every mutant would look killed
  const list = muts.filter((m) => !only || only.includes(m[0]));
  if (only && list.length !== only.length) throw new Error('unknown mutant name in --only');
  let killed = 0;
  for (const [name, from, to] of list) {
    const hits = SRC.join('\0').split(from).length - 1, r = run(SRC.map((s) => s.replace(from, () => to)));  // in one of the files
    // only a failed check counts, not a crash or a time-out
    if (hits === 1 && r.built && r.rc === 1 && r.text.includes('FAIL line')) { killed++; continue; }
    bad++;
    console.log(`${hits !== 1 ? `BAD PATTERN (${hits})` : !r.built ? 'DOES NOT BUILD' : r.rc === 3 ? 'HARNESS FILE ERROR, not proven' : `SURVIVED rc=${r.rc}`}: ${name}`);
  }
  console.log(`pwnative mutants: ${killed}/${list.length} killed`);
}
process.exit(bad ? 1 : 0);

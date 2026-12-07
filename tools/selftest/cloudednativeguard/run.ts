// Static self-check (docs/370 §113): Ts3Fixes.CloudedNative.* is called only by the guard itself: CbLive() (asks native's
// viewer code 38 first) and the CloudedIc wrappers, each of which checks CbLive() before its icall. ts3native registers the
// CloudedNative icalls only when [Clouded] Born=1 went live; an unregistered icall jumps to address 0 (C0000005 at EIP 0,
// try/catch cannot catch it). Every other file calls CloudedIc.*.
//   node tools/selftest/cloudednativeguard/run.ts            scan the repo
//   node tools/selftest/cloudednativeguard/run.ts --self-test the scanner's own cases, then the repo scan
// shortcut: inside CloudedIc "before the call" is textual; each wrapper is one line, so review sees it.
import { readdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const GUARD = /\bCbLive\(\)/;
const ALLOW = 'CbLive';  // the guard itself calls CloudedNative.Version() after native's viewer code 38 said "registered"
const WRAP = 'CloudedIc';  // the guarded wrappers
const NOT_METHOD = /\b(if|for|foreach|while|switch|catch|using|lock|fixed|delegate)\s*\(/;

// blank comments and string/char literal contents (newlines kept), so only code is scanned
export function codeOnly(s: string): string {
  const o = s.split('');
  let i = 0;
  const blank = (a: number, b: number) => { for (let k = a; k < b; k++) if (o[k] !== '\n') o[k] = ' '; };
  while (i < s.length) {
    const c = s[i], n = s[i + 1];
    if (c === '/' && n === '/') { let j = s.indexOf('\n', i); if (j < 0) j = s.length; blank(i, j); i = j; }
    else if (c === '/' && n === '*') { let j = s.indexOf('*/', i + 2); j = j < 0 ? s.length : j + 2; blank(i, j); i = j; }
    else if (c === '@' && n === '"') { let j = i + 2; while (j < s.length && !(s[j] === '"' && s[j + 1] !== '"')) j += s[j] === '"' ? 2 : 1; blank(i + 2, j); i = j + 1; }
    else if (c === '"' || c === "'") { let j = i + 1; while (j < s.length && s[j] !== c && s[j] !== '\n') j += s[j] === '\\' ? 2 : 1; blank(i + 1, j); i = j + 1; }
    else i++;
  }
  return o.join('');
}

// innermost enclosing block whose header is a method signature (not a control statement, lambda or type)
function enclosingMethod(code: string, at: number): { name: string; open: number; type: string } | null {
  const stack: number[] = [];
  for (let i = 0; i < at; i++) { if (code[i] === '{') stack.push(i); else if (code[i] === '}') stack.pop(); }
  for (let k = stack.length - 1; k >= 0; k--) {
    const open = stack[k];
    let h = open - 1;
    while (h >= 0 && !';{}'.includes(code[h])) h--;
    const head = code.slice(h + 1, open).trim();
    if (!/\)\s*$/.test(head) || /=>\s*$|=>\s*\(/.test(head) || /\b(class|struct|interface|namespace)\b/.test(head)) continue;
    const m = /(\w+)\s*\([^()]*(\([^()]*\)[^()]*)*\)\s*$/.exec(head);
    if (!m || NOT_METHOD.test(head.slice(m.index))) continue;
    if (/=\s*delegate\b|\bnew\s+\w+\s*$/.test(head.slice(0, m.index))) continue;
    let type = '';
    for (let j = k - 1; j >= 0 && !type; j--) {
      let g = stack[j] - 1;
      while (g >= 0 && !';{}'.includes(code[g])) g--;
      type = /\b(?:class|struct)\s+(\w+)/.exec(code.slice(g + 1, stack[j]))?.[1] ?? '';
    }
    return { name: m[1], open, type };
  }
  return null;
}

export function scan(file: string, text: string): string[] {
  const code = codeOnly(text), bad: string[] = [];
  const re = /\bCloudedNative\s*\.\s*(\w+)/g;
  for (let m; (m = re.exec(code));) {
    const line = code.slice(0, m.index).split('\n').length;
    const meth = enclosingMethod(code, m.index);
    if (!meth) { bad.push(`${file}:${line}: CloudedNative.${m[1]} outside a method`); continue; }
    if (meth.name === ALLOW) continue;
    if (meth.type !== WRAP) bad.push(`${file}:${line}: CloudedNative.${m[1]} in ${meth.name}(): call CloudedIc.${m[1]} (guarded) instead`);
    else if (!GUARD.test(code.slice(meth.open, m.index))) bad.push(`${file}:${line}: CloudedIc.${meth.name}() calls CloudedNative.${m[1]} without CbLive() before it`);
  }
  return bad;
}

function selfTest(): number {
  const cases: [string, number][] = [
    ['class CloudedIc { public static int Count() { return Fixes.CbLive() ? CloudedNative.Count() : 0; } }', 0],
    ['class CloudedIc { public static int Count() { return CloudedNative.Count(); } }', 1],
    ['class CloudedIc { public static int Count() { // CbLive()\n return CloudedNative.Count(); } }', 1],
    ['class CloudedIc { public static int Count() { Log("CbLive()"); return CloudedNative.Count(); } }', 1],
    ['class CloudedIc { public static int Count() { int n = CloudedNative.Count(); return CbLive() ? n : 0; } }', 1],
    ['class Fixes { static int A() { if (!CbLive()) return -1; return CloudedNative.Count(); } }', 1],
    ['class Fixes { static int A() { return CloudedIc.Count(); } }', 0],
    ['class Fixes { static int A() { Log("CloudedNative.Count()"); return 0; } }', 0],
    ['class Fixes { static bool CbLive() { return CloudedNative.Version() >= 1; } }', 0],
    ['class Fixes { static void A() { l.ForEach(delegate(int i) { CloudedNative.Id(i); }); } }', 1],
    ['class Fixes { sealed class CloudedIc2 { static void A() { if (CbLive()) CloudedNative.Id(0); } } }', 1],
    ['class Fixes { class CloudedIc { static void A() { if (CbLive()) { foreach (int i in l) { CloudedNative.Id(i); } } } } }', 0],
  ];
  let fail = 0;
  cases.forEach(([src, want], i) => {
    const got = scan('case', src).length;
    if (got !== want) { fail++; console.log(`FAIL case ${i}: want ${want} got ${got}: ${src}`); }
  });
  console.log(`cloudednativeguard self-test: ${cases.length - fail}/${cases.length} cases`);
  return fail;
}

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
let fail = process.argv.includes('--self-test') ? selfTest() : 0;
let sites = 0;
const bad: string[] = [];
for (const f of readdirSync(SRC).filter(f => f.endsWith('.cs')).sort()) {
  const text = readFileSync(join(SRC, f), 'utf8');
  sites += (codeOnly(text).match(/\bCloudedNative\s*\.\s*\w+/g) ?? []).length;
  bad.push(...scan(f, text));
}
for (const b of bad) console.log(`FAIL ${b}`);
fail += bad.length;
console.log(`cloudednativeguard: ${sites} CloudedNative call sites, ${bad.length} unguarded`);
process.exit(fail ? 1 : 0);

// Household lint + constant asserts (rules-to-code L8, 2026-12-21). CLAUDE.md "Hard constraints" household rule (Rodney 2026-12-17):
// household, selected and unknown-scope Sims are exempt ONLY from teleports, faked results and paths that change save data. Throttles,
// caps, deadlines, skips, relaxed routing, cached answers, go-live paths and EA bug fixes apply to all Sims. Site table: docs/1024.
//   node tools/hh-lint.ts --self-test            lint rules + the constant asserts on the real tree
//   node tools/hh-lint.ts [--base master]        lint the added lines of the working tree vs the base (what gate-check row 5 does)
//   node tools/hh-lint.ts --consts               the constant asserts only
// Lint (added lines of mods/native .cs/.cpp/.h, window = 30 lines each side):
//   1. TELEPORT/FAKE/SAVE site (teleport, snap-to-position, fake result, save write) with no exemption token in the window -> finding.
//   2. EXEMPTION CREEP: an exemption token on a line whose window names a cap/skip/throttle/deadline/defer/go-live kind and no
//      teleport/fake/save kind -> finding (the 12-17 rule forbids new household exemptions there).
//   Both silenced by `hh-allow: <reason>` in the window (the reason is the site table row; an empty reason does not count).
//   Site and exemption words are matched on the code with comments, strings and char literals blanked (F4, 2026-12-22, docs/1024
//   "hh-lint false hits"): a site word must start at a word or camel-case boundary and not sit in a switch constant; SnapToFloor and the
//   save timing names are not sites; a listed scope helper (SCOPE_HELPERS) called by the site's method counts as its exemption.
//   Creep keeps its kind words on the raw window (comments name the kind); only its exemption token must be code.
// shortcut: regex scope matching and a brace scan for methods, not a C#/C++ parse; tune the word lists per FAIL round (docs/1024 table).
import { strict as assert } from 'node:assert';
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

// mutant: ["window before off by one", "a.line - 31", "a.line - 30"]
// mutant: ["window after off by one", "a.line + 30;", "a.line + 29;"]
// mutant: ["window before too wide", "a.line - 31", "a.line - 32"]
// mutant: ["window after too wide", "a.line + 30;", "a.line + 31;"]
// mutant: ["hh-allow ignored", "if (ALLOW.test(raw)) continue;", "if (false) continue;"]
// mutant: ["hh-allow matches anywhere in the file", "if (ALLOW.test(raw))", "if (ALLOW.test(lines.join('\\n')))"]
// mutant: ["hh-allow without a reason", "const ALLOW = /hh-allow:\\s*\\S/;", "const ALLOW = /hh-allow:/;"]
// mutant: ["teleport kind dropped", "(teleport\\w*|", "("]
// mutant: ["snap kind dropped", "SnapTo(?!Floor)\\w*|SnapSim\\w*|", ""]
// mutant: ["fake kind dropped", "FakeResult\\w*|FakedResult\\w*|FakeFinish\\w*|", ""]
// mutant: ["save-write kind dropped", "|WriteSave\\w*|SaveWrite(Hook|Orig)?\\b)", ")"]
// mutant: ["site words case-sensitive", "(Hook|Orig)?\\b)/i;", "(Hook|Orig)?\\b)/;"]
// mutant: ["site without exemption passes", "if (siteWord(t) && !EXEMPT.test(w)", "if (siteWord(t) && EXEMPT.test(w)"]
// mutant: ["IsPlayerSim not an exemption", "const EXEMPT = /\\b(IsPlayerSim|", "const EXEMPT = /\\b("]
// mutant: ["HhExempt not an exemption", "const EXEMPT = /\\b(IsPlayerSim|HhExempt|", "const EXEMPT = /\\b(IsPlayerSim|"]
// mutant: ["HouseholdExempt not an exemption", "|HhExempt|HouseholdExempt)\\b/;", "|HhExempt)\\b/;"]
// mutant: ["creep: soft kind inverted", "SOFT.test(raw) && !TELE.test(raw)", "!SOFT.test(raw) && !TELE.test(raw)"]
// mutant: ["creep: teleport kind inverted", "SOFT.test(raw) && !TELE.test(raw)", "SOFT.test(raw) && TELE.test(raw)"]
// mutant: ["creep check dropped", "else if (EXEMPT.test(t) &&", "else if (false &&"]
// mutant: ["skip not a soft kind", "(cap|skip|", "(cap|"]
// mutant: ["throttle not a soft kind", "skip|throttle|", "skip|"]
// mutant: ["deadline/defer not soft kinds", "deadline|defer|", ""]
// mutant: ["go-live/relax/unseen not soft kinds", "|golive|go-live|relax|unseen)", ")"]
// mutant: ["comment lines linted", "if (c === '/' && d === '/')", "if (false)"]
// mutant: ["predicate definitions linted", "if (DEFN.test(t)) continue;", "if (false) continue;"]
// mutant: ["seatsnap default not checked", "kSeatSnapHh\\s*=\\s*true;", "kSeatSnapHh\\s*=\\s*\\w+;"]
// mutant: ["seatsnap unseen text not checked", "[^\\n]*unseen at the Sim and at the seat/", "/"]
// mutant: ["kWwCap floor lowered", "+cap[1] < 400", "+cap[1] < 40"]
// mutant: ["kWwCap 400 refused", "+cap[1] < 400", "+cap[1] <= 400"]
// mutant: ["missing kWwCap passes", "if (!cap || +cap[1]", "if (cap && +cap[1]"]
// mutant: ["wish edit call not seen", "\\b(Remove|Cancel|Clear|Delete)\\w*Wish\\w*\\s*\\(|", ""]
// mutant: ["wish member call not seen", "|\\bWish\\w*\\.(Remove|Clear|Cancel|Delete)\\w*\\s*\\(/", "/"]
// mutant: ["clouding files not scanned", "/Cloud\\w*\\.cs$/.test(f)", "/Cloud\\w*\\.cpp$/.test(f)"]
// mutant: ["comments not stripped before the wish scan", ".replace(/\\/\\/[^\\n]*/g, '')", ""]
// F4 (2026-12-22, comments/strings blanked, word boundaries, scope helpers):
// mutant: ["block comments not blanked", "else if (c === '/' && d === '*')", "else if (false)"]
// mutant: ["verbatim strings parsed as normal strings", "else if (c === '@' && d === '\"')", "else if (false)"]
// mutant: ["string escapes not skipped", "if (src[j] === '\\\\') j++;", ""]
// mutant: ["char literals not blanked", "c === '\"' || c === \"'\"", "c === '\"'"]
// mutant: ["site matched on the raw line", "const t = code[a.line - 1] ?? '';", "const t = a.text;"]
// mutant: ["exemption window on the raw text", "w = code.slice(lo, hi)", "w = lines.slice(lo, hi)"]
// mutant: ["camel boundary ignored", "if (/[A-Za-z0-9]/.test(p) &&", "if (false &&"]
// mutant: ["camel-case join refused", " && !(/[a-z0-9]/.test(p) && /[A-Z]/.test(c))) continue;", ") continue;"]
// mutant: ["switch constants counted", "if (/[A-Z]/.test(c) && /\\bk(", "if (false && /\\bk("]
// mutant: ["bare k prefix not a constant", "/\\bk([A-Z]\\w*)?$/", "/\\bk[A-Z]\\w*$/"]
// mutant: ["SnapToFloor counted", "SnapTo(?!Floor)\\w*", "SnapTo\\w*"]
// mutant: ["save timing names counted", "SaveWrite(Hook|Orig)?\\b", "SaveWrite\\w*"]
// mutant: ["trampoline not a save site", "SaveWrite(Hook|Orig)?\\b", "SaveWrite(Hook)?\\b"]
// mutant: ["scope helper not consulted", " && !byHelper(a.line))", ")"]
// mutant: ["helper through one method not followed", "(calls(own) || [...own.calls]", "(calls(own) || false && [...own.calls]"]
// mutant: ["outermost span taken", ".sort((x, y) => (x.end - x.start) - (y.end - y.start))[0]", ".sort((x, y) => (y.end - y.start) - (x.end - x.start))[0]"]
// mutant: ["keyword blocks taken as methods", "if (m && !KEYWORD.test(m[1]) &&", "if (m &&"]
// mutant: ["span starts at the brace line", "start = line - (text.slice(last + m.index, i).split('\\n').length - 1);", "start = line;"]
// mutant: ["span calls not collected", "s.calls.add(m[1]);", "s.calls.size;"]
// mutant: ["any method with the token is a helper", "Object.keys(SCOPE_HELPERS).filter(", "spans.map(s => s.name).filter("]
// mutant: ["helper body not verified", ".filter(h => named(h).some(", ".filter(h => true || named(h).some("]
// mutant: ["helper one-hop verification dropped", "|| [...s.calls].some(x => x !== h &&", "|| false && [...s.calls].some(x => x !== h &&"]
const TELE = /(teleport\w*|SnapTo(?!Floor)\w*|SnapSim\w*|FakeResult\w*|FakedResult\w*|FakeFinish\w*|WriteSave\w*|SaveWrite(Hook|Orig)?\b)/i;
const SOFT = /\b(cap|skip|throttle|deadline|defer|golive|go-live|relax|unseen)\w*/i;
const EXEMPT = /\b(IsPlayerSim|HhExempt|HouseholdExempt)\b/;
const ALLOW = /hh-allow:\s*\S/;
const DEFN = /\b(bool|static|inline|BOOL)\b[^;=]*\b(IsPlayerSim|HhExempt|HouseholdExempt)\s*\(/;

// Comments, string and char literals blanked to spaces (C# and C++: //, /* */, "..." with escapes, @"..." with "", '.'), newlines kept
// so line numbers stay; quotes stay so the code keeps its shape. The lint matches site, exemption and helper words on this text only.
export function blankCode(src: string): string {
  const out: string[] = [], n = src.length, sp = (a: number, b: number) => src.slice(a, b).replace(/[^\n]/g, ' ');
  let i = 0, k = 0;  // k: start of the code run not yet copied
  while (i < n) {
    const c = src[i], d = src[i + 1];
    let j = -1, q = '';
    if (c === '/' && d === '/') { j = src.indexOf('\n', i); if (j < 0) j = n; }
    else if (c === '/' && d === '*') { j = src.indexOf('*/', i + 2); j = j < 0 ? n : j + 2; }
    else if (c === '@' && d === '"') {
      for (j = i + 2; j < n; j++) if (src[j] === '"') { if (src[j + 1] === '"') j++; else break; }
      out.push(src.slice(k, i), '@"', sp(i + 2, j), j < n ? '"' : ''); i = k = Math.min(n, j + 1); continue;
    } else if (c === '"' || c === "'") {
      for (j = i + 1; j < n && src[j] !== c && src[j] !== '\n'; j++) if (src[j] === '\\') j++;
      q = j < n && src[j] === c ? c : '';
      out.push(src.slice(k, i), c, sp(i + 1, j), q); i = k = j + q.length; continue;
    }
    if (j < 0) { i++; continue; }
    out.push(src.slice(k, i), sp(i, j)); i = k = j;
  }
  out.push(src.slice(k));
  return out.join('');
}

// Methods of a blanked file: name, first line (the name's line) and last line, 1-based; plus the names each span calls.
// shortcut: a header is the text since the last ; { } before a { that ends in a ) whose ( follows a name (not a keyword, not after new/.)
const KEYWORD = /^(if|for|foreach|while|switch|catch|using|lock|fixed|return|delegate|sizeof|typeof|checked|unchecked|when|base|this|new|else|do|try)$/;
export function methodSpans(code: string[]): { name: string; start: number; end: number; calls: Set<string> }[] {
  const text = code.join('\n'), spans: { name: string; start: number; end: number; calls: Set<string> }[] = [];
  const stack: { name: string; start: number }[] = [];
  let last = 0, line = 1;
  for (let i = 0; i < text.length; i++) {
    const ch = text[i];
    if (ch === '\n') line++;
    else if (ch === ';') last = i + 1;
    else if (ch === '}') { const t = stack.pop(); if (t && t.name) spans.push({ name: t.name, start: t.start, end: line, calls: new Set() }); last = i + 1; }
    else if (ch === '{') {
      const h = text.slice(last, i).replace(/\s*:\s*(base|this)\s*\([^]*\)\s*$/, '').replace(/\s+$/, ''); let name = '', start = line;
      if (h.endsWith(')')) {
        let d = 0, k = h.length - 1;
        for (; k >= 0; k--) { if (h[k] === ')') d++; else if (h[k] === '(' && --d === 0) break; }
        const m = /(\w+)\s*$/.exec(h.slice(0, Math.max(0, k)));
        if (m && !KEYWORD.test(m[1]) && !/(\bnew|\.)\s*$/.test(h.slice(0, m.index))) { name = m[1]; start = line - (text.slice(last + m.index, i).split('\n').length - 1); }
      }
      stack.push({ name, start }); last = i + 1;
    }
  }
  for (const s of spans) for (const m of code.slice(s.start - 1, s.end).join('\n').matchAll(/\b(\w+)\s*\(/g)) s.calls.add(m[1]);
  return spans;
}

// Scope helpers (fix c, 2026-12-22): a method that answers the household / selected / unknown-scope test for a teleport. A site counts as
// exempt when its own method calls one, directly or through one same-file method, and the helper is defined in the same file with
// IsPlayerSim/HhExempt/HouseholdExempt in its body or in one same-file callee. Explicit list, not every method that holds the token
// (UfWhyCut reaches the same body with the household line cut, docs/1024 §1); never by distance alone.
export const SCOPE_HELPERS: Record<string, string> = { CpScope: 'mods/ts3fixes/src/CrowdPort.cs', UfWhy: 'mods/ts3fixes/src/UnseenFallback.cs' };
type Span = ReturnType<typeof methodSpans>[number];
export function scopeHelpers(code: string[], spans: Span[]): string[] {
  const named = (n: string) => spans.filter(s => s.name === n), body = (s: Span) => code.slice(s.start - 1, s.end).join('\n');
  return Object.keys(SCOPE_HELPERS).filter(h => named(h).some(s => EXEMPT.test(body(s)) || [...s.calls].some(x => x !== h && named(x).some(t => EXEMPT.test(body(t))))));
}

export function lintHousehold(path: string, lines: string[], added: { line: number; text: string }[]): string[] {
  const out: string[] = [], code = blankCode(lines.join('\n')).split('\n');
  let spans: Span[] | undefined, helpers: string[] = [];
  const byHelper = (at: number) => {
    if (!spans) { spans = methodSpans(code); helpers = scopeHelpers(code, spans); }
    const own = spans.filter(s => s.start <= at && at <= s.end).sort((x, y) => (x.end - x.start) - (y.end - y.start))[0];
    const calls = (s: Span) => helpers.some(h => s.calls.has(h));
    return !!own && (calls(own) || [...own.calls].some(x => spans!.some(s => s.name === x && s !== own && calls(s))));
  };
  for (const a of added) {
    const t = code[a.line - 1] ?? '';
    if (DEFN.test(t)) continue;
    const lo = Math.max(0, a.line - 31), hi = a.line + 30;
    const raw = lines.slice(lo, hi).join('\n'), w = code.slice(lo, hi).join('\n');
    if (ALLOW.test(raw)) continue;
    const at = `${path}:${a.line}: ${a.text.trim().slice(0, 90)}`;
    if (siteWord(t) && !EXEMPT.test(w) && !byHelper(a.line)) out.push(`${at}  [teleport/fake/save site without IsPlayerSim/HhExempt/HouseholdExempt within 30 lines or a scope helper call in its method]`);
    else if (EXEMPT.test(t) && SOFT.test(raw) && !TELE.test(raw)) out.push(`${at}  [exemption creep: household exemption next to a cap/skip/throttle kind; add "hh-allow: <reason>" only for a docs/1024 row]`);
  }
  return out;
}

// Fix b (2026-12-22): a site word starts at a word or camel-case boundary (UfTeleport yes, "nonteleport" no) and is not inside a switch
// constant (kUnseenFallbackTeleport: reading a switch is not the act); SnapToFloor is a height query; the save kind is the write itself
// (SaveWriteHook, g_saveWriteOrig), not the names that time or describe it (SaveWriteText, SaveWriteResolve, SaveWriteYieldToApex).
function siteWord(t: string): boolean {
  for (const m of t.matchAll(new RegExp(TELE.source, TELE.flags + 'g'))) {
    const i = m.index, p = t[i - 1] ?? '', c = t[i];
    if (/[A-Za-z0-9]/.test(p) && !(/[a-z0-9]/.test(p) && /[A-Z]/.test(c))) continue;
    if (/[A-Z]/.test(c) && /\bk([A-Z]\w*)?$/.test(t.slice(0, i))) continue;
    return true;
  }
  return false;
}

// Constants of the household decisions that survived the 12-17 narrowing (memory household-still-valid-decisions), asserted on source text.
export function constAsserts(root: string): string[] {
  const rd = (p: string) => readFileSync(join(root, p), 'utf8');
  const bad: string[] = [];
  const inst = rd('mods/ts3fixes/src/Instantiator.cs');
  // seatsnap (Rodney 2026-11-28): household snaps onto a seat only when unseen at the Sim AND at the seat; the switch is ON
  if (!/kSeatSnapHh\s*=\s*true;[^\n]*unseen at the Sim and at the seat/.test(inst)) bad.push('seatsnaphh: kSeatSnapHh must default true and keep "unseen at the Sim and at the seat" (Instantiator.cs)');
  // woohootywait ceiling stays long (docs/289; also in tools/selftest/hhaudit)
  const hh = rd('mods/ts3fixes/src/HhAuditCore.cs'), cap = /kWwCap\s*=\s*(\d+)/.exec(hh);
  if (!cap || +cap[1] < 400) bad.push('woohootywait: kWwCap must be >= 400 (long hard ceiling, HhAuditCore.cs)');
  // household wishes never cancelled by clouding (Rodney 2026-12-10): no wish edit call in clouding source
  for (const f of execFileSync('git', ['-C', root, 'ls-files', 'mods/ts3fixes/src'], { encoding: 'utf8', windowsHide: true }).split('\n').filter(f => /Cloud\w*\.cs$/.test(f))) {
    const m = /\b(Remove|Cancel|Clear|Delete)\w*Wish\w*\s*\(|\bWish\w*\.(Remove|Clear|Cancel|Delete)\w*\s*\(/.exec(rd(f).replace(/\/\/[^\n]*/g, ''));
    if (m) bad.push(`wishes: clouding code edits a wish (${f}: ${m[0]}): household wishes are never cancelled`);
  }
  return bad;
}

function selfTest(root: string) {
  const L = (...t: string[]) => t.map((text, i) => ({ line: i + 1, text }));
  const run = (lines: string[], idx = lines.length) => lintHousehold('a.cs', lines, L(...lines).slice(idx - 1, idx));
  assert.equal(run(['Teleport(sim, pos);']).length, 1, 'teleport without exemption');
  assert.equal(run(['if (Fixes.IsPlayerSim(sim)) return;', 'Teleport(sim, pos);']).length, 0, 'teleport with exemption');
  assert.equal(run(['// Teleport(sim)']).length, 0, 'comment');
  assert.equal(run(['int cap = 5;']).length, 0, 'a plain cap needs no exemption any more');
  assert.equal(run(['int cap = 5;', 'if (HhExempt(sim)) return;'], 2).length, 1, 'exemption creep next to a cap');
  assert.equal(run(['int cap = 5;', 'if (HhExempt(sim)) return; // hh-allow: docs/1024 row 3'], 2).length, 0, 'hh-allow with reason');
  assert.equal(run(['int cap = 5;', 'if (HhExempt(sim)) return; // hh-allow:'], 2).length, 1, 'hh-allow needs a reason');
  assert.equal(run(['Teleport(sim);', 'if (HhExempt(sim)) { skipCount++; }'], 2).length, 0, 'exempt line beside a teleport is the allowed kind');
  assert.equal(run(['static bool HouseholdExempt(Sim s) { return cap; }']).length, 0, 'predicate definition');
  assert.equal(run(['x = SetFakeResult(a);']).length, 1, 'fake result');
  assert.deepEqual(constAsserts(root), [], 'real tree constants');
  // L8 mutation kills (test-only, 2026-12-21): window edges, hh-allow scope, every site kind and soft kind, constant asserts on a fake tree
  const pad = (n: number) => Array.from({ length: n }, () => 'int x = 1;');
  assert.equal(run(['if (HhExempt(sim)) return;', ...pad(29), 'Teleport(sim, pos);'], 31).length, 0, 'exemption exactly 30 lines before counts');
  assert.equal(run(['if (HhExempt(sim)) return;', ...pad(30), 'Teleport(sim, pos);'], 32).length, 1, 'exemption 31 lines before does not');
  assert.equal(run(['Teleport(sim, pos);', ...pad(29), 'if (HhExempt(sim)) return;'], 1).length, 0, 'exemption exactly 30 lines after counts');
  assert.equal(run(['Teleport(sim, pos);', ...pad(30), 'if (HhExempt(sim)) return;'], 1).length, 1, 'exemption 31 lines after does not');
  assert.equal(run(['// hh-allow: docs/1024 row 9', ...pad(40), 'Teleport(sim, pos);']).length, 1, 'hh-allow far away does not silence');
  assert.equal(run(['Teleport(sim, pos); // hh-allow: docs/1024 row 9']).length, 0, 'hh-allow on a teleport line silences');
  assert.equal(run(['if (HhExempt(sim)) return;', 'Teleport(sim, pos);']).length, 0, 'HhExempt is an exemption');
  assert.equal(run(['if (Fixes.HouseholdExempt(sim)) return;', 'Teleport(sim, pos);']).length, 0, 'HouseholdExempt is an exemption');
  for (const t of ['SnapToSeat(sim, seat);', 'SnapSimHome(sim);', 'r = FakedResult(sim);', 'FakeFinish(sim);', 'WriteSaveBlock(pkg);', 'SaveWriteHook(pkg);', 'sim.teleportTo(pos);'])
    assert.equal(run([t]).length, 1, `site kind: ${t}`);
  for (const k of ['skip', 'throttle', 'deadline', 'defer', 'golive', 'go-live', 'relax', 'unseen'])
    assert.equal(run([`Note("${k}");`, 'if (HhExempt(sim)) return;'], 2).length, 1, `exemption creep next to ${k}`);
  const fs = process.getBuiltinModule('node:fs') as typeof import('node:fs'), os = process.getBuiltinModule('node:os') as typeof import('node:os');
  const tree = (files: Record<string, string>) => {
    const d = fs.mkdtempSync(join(os.tmpdir(), 'hhlint-'));
    for (const [f, t] of Object.entries(files)) { fs.mkdirSync(join(d, f, '..'), { recursive: true }); fs.writeFileSync(join(d, f), t); }
    execFileSync('git', ['-C', d, 'init', '-q'], { windowsHide: true }); execFileSync('git', ['-C', d, 'add', '-A'], { windowsHide: true });
    try { return constAsserts(d); } finally { fs.rmSync(d, { recursive: true, force: true }); }
  };
  const S = 'mods/ts3fixes/src/';
  const good: Record<string, string> = { [S + 'Instantiator.cs']: 'public static bool kSeatSnapHh = true;  // household snaps only when unseen at the Sim and at the seat\n',
    [S + 'HhAuditCore.cs']: 'public const int kWwCap = 400;\n', [S + 'CloudSweep.cs']: '// never call RemoveWish( here\nint a = 1;\n', [S + 'Other.cs']: 'sim.RemoveWish(w);\n' };
  const bad = (f: string, t: string) => tree({ ...good, [S + f]: t });
  assert.deepEqual(tree(good), [], 'fake tree: good constants pass (kWwCap 400 ok, wish words in comments and outside Cloud*.cs ignored)');
  assert.equal(bad('Instantiator.cs', 'public static bool kSeatSnapHh = false;  // unseen at the Sim and at the seat\n').length, 1, 'kSeatSnapHh false');
  assert.equal(bad('Instantiator.cs', 'public static bool kSeatSnapHh = true;  // household snaps\n').length, 1, 'kSeatSnapHh text gone');
  assert.equal(bad('HhAuditCore.cs', 'public const int kWwCap = 399;\n').length, 1, 'kWwCap 399');
  assert.equal(bad('HhAuditCore.cs', 'public const int kWw = 9;\n').length, 1, 'kWwCap missing');
  assert.equal(bad('CloudSweep.cs', 'sim.RemoveWish(w);\n').length, 1, 'clouding RemoveWish call');
  assert.equal(bad('CloudSweep.cs', 'Wishes.Remove(w);\n').length, 1, 'clouding Wishes.Remove call');
  // F4 (2026-12-22): each fix drops its false hit and keeps the true one
  // (a) comments, strings and char literals blanked
  assert.equal(run(['bool hhOn = true;  // docs/1024: wait resolution, no teleport']).length, 0, 'teleport word in a trailing comment');
  assert.equal(run(['Teleport(sim, pos);  // note']).length, 1, 'teleport call before a trailing comment still hits');
  assert.equal(run(['string[] n = { "savestackmap", "teleportcommunitylot" };']).length, 0, 'teleport word in a string');
  assert.equal(run(['Log("a \\"teleport\\" b");']).length, 0, 'escaped quotes stay inside the string');
  assert.equal(run(['string p = @"C:\\x\\"; Teleport(sim);']).length, 1, 'verbatim string ends at its quote (no escapes)');
  assert.equal(run(['string p = @"say ""teleport"" now";']).length, 0, 'verbatim string with doubled quotes');
  assert.equal(run(["char q = '\"'; Teleport(sim);"]).length, 1, 'char literal holding a quote');
  assert.equal(run(['/* start', 'Teleport(sim) */', 'int a = 1;'], 2).length, 0, 'teleport inside a block comment');
  assert.equal(run(['/* c */ Teleport(sim);']).length, 1, 'teleport after a block comment still hits');
  assert.equal(run(['Log("[SaveWrite] write phase");', '#include "savewrite.cpp"'], 1).length, 0, 'C++ log string');
  assert.equal(run(['*(LONG*)(code + 4) = (LONG)((uintptr_t)SaveWriteHook - 5);']).length, 1, 'C++ line starting with * is code');
  assert.equal(run(['// IsPlayerSim(sim) is checked by the caller', 'Teleport(sim, pos);']).length, 1, 'exemption only in a comment does not count');
  assert.equal(run(['Log("HhExempt(sim)");', 'Teleport(sim, pos);']).length, 1, 'exemption only in a string does not count');
  assert.equal(run(['int cap = 5;', 'Log("HhExempt(sim) " + n);'], 2).length, 0, 'creep: exemption word only in a string');
  // (b) word boundaries
  assert.equal(run(['int nonteleportable = 1;']).length, 0, 'teleport inside another word');
  assert.equal(run(['return UfTeleport(sim, dest, out r, false);']).length, 1, 'camel-case teleport name still hits');
  assert.equal(run(['[Tunable] public static bool kUnseenFallbackTeleport = true;']).length, 0, 'switch constant');
  assert.equal(run(['case "teleportcommunitylot": return Instantiator.kTeleportCommunityLot;']).length, 0, 'switch constant read');
  assert.equal(run(['if (Instantiator.kTeleportCommunityLot) Teleport(sim);']).length, 1, 'teleport behind a switch still hits');
  assert.equal(run(['Vector3 s0 = World.SnapToFloor(p0);']).length, 0, 'SnapToFloor is a height query');
  for (const t of ['SaveWriteResolve(g_st);', 'n = SaveWriteText(b, 16, t);', 'if (SaveWriteYieldToApex()) return;', 'typedef DWORD(__fastcall* SaveWriteFn)(void* p);'])
    assert.equal(run([t]).length, 0, `save timing name: ${t}`);
  assert.equal(run(['const DWORD r = g_saveWriteOrig(lsm, NULL, pkg, flag);']).length, 1, 'call of the save write trampoline still hits');
  // (c) scope helper in the site's method (helpers 31+ lines away, so the window alone cannot see them)
  const far = pad(31);
  const helperFile = (helper: string, mid: string[], method: string[]) => ['class C', '{', ...helper.split('\n'), ...far, ...mid, ...far, ...method, '}'];
  const site = (f: string[]) => lintHousehold('a.cs', f, L(...f).filter(x => /Teleport\(/.test(x.text)));
  const CP = 'static bool CpScope(Sim s) { return ShortcutOn("crowdporthh") || !IsPlayerSim(s); }';
  const DEC = ['static int Decide(Sim s) { return CpScope(s) ? 1 : 0; }'];
  assert.equal(site(helperFile(CP, [], ['static int In(Sim s)', '{', '    if (!CpScope(s)) return 0;', '    Teleport(s);', '    return 1;', '}'])).length, 0, 'helper called by the site method');
  assert.equal(site(helperFile(CP, DEC, ['static int In(Sim s)', '{', '    if (Decide(s) == 0) return 0;', '    Teleport(s);', '    return 1;', '}'])).length, 0, 'helper through one same-file method (CrowdPort shape)');
  assert.equal(site(helperFile(CP, ['static int D2(Sim s) { return Decide(s); }', ...DEC], ['static int In(Sim s)', '{', '    if (D2(s) == 0) return 0;', '    Teleport(s);', '}'])).length, 1, 'helper two methods away does not count');
  assert.equal(site(helperFile(CP, [], ['static int In(Sim s)', '{', '    Teleport(s);', '}'])).length, 1, 'helper in the file but not called by the method: distance alone does not count');
  assert.equal(site(helperFile(CP.replace(/CpScope/g, 'CpOther'), [], ['static int In(Sim s)', '{', '    if (!CpOther(s)) return 0;', '    Teleport(s);', '}'])).length, 1, 'a helper not on the list does not count');
  assert.equal(site(helperFile('static bool CpScope(Sim s) { return Ready(s); }', [], ['static int In(Sim s)', '{', '    if (!CpScope(s)) return 0;', '    Teleport(s);', '}'])).length, 1, 'listed helper without the exemption in its body does not count');
  assert.equal(site(['class C', '{', ...far, 'static int In(Sim s)', '{', '    if (!CpScope(s)) return 0;', '    Teleport(s);', '}', '}']).length, 1, 'listed helper defined in another file does not count');
  const UW = ['static int UfWhy(Sim s)', '{', '    return UfWhyBody(s, false);', '}', 'static int UfWhyBody(Sim s, bool cut)', '{', '    if (!cut && IsPlayerSim(s)) return 2;', '    return 0;', '}'].join('\n');
  assert.equal(site(helperFile(UW, [], ['bool UfTeleport(Sim sim, Vector3 dest)', '{', '    if (UfWhy(sim) != 0) return false;', '    return true;', '}'])).length, 0, 'definition line (Allman) of a method gated by a one-hop helper (UfWhy shape)');
  assert.equal(site(helperFile(UW, [], ['void Outer(Sim s)', '{', '    if (UfWhy(s) != 0) return;', '    Action a = delegate { };', '    void Inner(Sim x)', '    {', '        Teleport(x);', '    }', '}'])).length, 1, 'a local function that does not call the helper itself');
  assert.equal(site(helperFile(UW, [], ['void Outer(Sim s)', '{', '    if (s == null) {', '        Teleport(s);', '    }', '    if (UfWhy(s) != 0) return;', '}'])).length, 0, 'if-block inside the gated method is not a method');
  // the real tree: every listed helper still holds the exemption in its own file (a stale list entry fails here)
  for (const [h, f] of Object.entries(SCOPE_HELPERS)) {
    const code = blankCode(readFileSync(join(root, f), 'utf8')).split('\n');
    assert.ok(scopeHelpers(code, methodSpans(code)).includes(h), `scope helper ${h} no longer holds the exemption in ${f}`);
  }
  // true leftovers stay: StairDup82 shape (household gate on HouseholdExempt alone, next to a wait clamp) is still exemption creep
  assert.equal(run(['float every = StairWaitEndCore.Clamp(Instantiator.kStairWaitEndHhMinutes);  // cap', 'if (s != null && ShortcutOn("stairwaitend") && HouseholdExempt(s))'], 2).length, 1, 'StairDup82 shape still creep');
  console.log('hh-lint self-test ok');
}

const root = resolve(import.meta.dirname, '..');
if (process.argv.includes('--self-test')) selfTest(root);
else if (process.argv.includes('--consts')) { const b = constAsserts(root); console.log(b.join('\n') || 'consts ok'); process.exit(b.length ? 2 : 0); }
else if (process.argv[1] && resolve(process.argv[1]) === resolve(import.meta.filename)) {
  const bi = process.argv.indexOf('--base'), base = bi > 0 ? process.argv[bi + 1] : 'master', bad: string[] = [];
  const git = (...a: string[]) => execFileSync('git', ['-C', root, ...a], { encoding: 'utf8', windowsHide: true, maxBuffer: 1 << 28 });
  for (const f of git('diff', '--name-only', '--diff-filter=AM', base).split('\n').filter(f => /^(mods|native)\/.*\.(cs|cpp|h)$/.test(f))) {
    const added: { line: number; text: string }[] = []; let n = 0;
    for (const l of git('diff', '-U0', base, '--', f).split('\n')) {
      const h = /^@@ -\S+ \+(\d+)/.exec(l); if (h) { n = +h[1]; continue; }
      if (l.startsWith('+') && !l.startsWith('+++')) added.push({ line: n++, text: l.slice(1) });
    }
    bad.push(...lintHousehold(f, readFileSync(join(root, f), 'utf8').split('\n'), added));
  }
  console.log(bad.join('\n') || 'hh-lint: clean'); process.exit(bad.length ? 2 : 0);
}

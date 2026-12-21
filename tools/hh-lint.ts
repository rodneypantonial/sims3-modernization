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
// shortcut: regex scope matching, not a C#/C++ parse; tune the word lists after the first FAIL round (docs/1024 table).
import { strict as assert } from 'node:assert';
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const TELE = /(teleport\w*|SnapTo\w*|SnapSim\w*|FakeResult\w*|FakedResult\w*|FakeFinish\w*|WriteSave\w*|SaveWrite\w*)/i;
const SOFT = /\b(cap|skip|throttle|deadline|defer|golive|go-live|relax|unseen)\w*/i;
const EXEMPT = /\b(IsPlayerSim|HhExempt|HouseholdExempt)\b/;
const ALLOW = /hh-allow:\s*\S/;
const DEFN = /\b(bool|static|inline|BOOL)\b[^;=]*\b(IsPlayerSim|HhExempt|HouseholdExempt)\s*\(/;
const COMMENT = /^\s*(\/\/|\*|\/\*)/;

export function lintHousehold(path: string, lines: string[], added: { line: number; text: string }[]): string[] {
  const out: string[] = [];
  for (const a of added) {
    if (COMMENT.test(a.text) || DEFN.test(a.text)) continue;
    const w = lines.slice(Math.max(0, a.line - 31), a.line + 30).join('\n');
    if (ALLOW.test(w)) continue;
    const at = `${path}:${a.line}: ${a.text.trim().slice(0, 90)}`;
    if (TELE.test(a.text) && !EXEMPT.test(w)) out.push(`${at}  [teleport/fake/save site without IsPlayerSim/HhExempt/HouseholdExempt within 30 lines]`);
    else if (EXEMPT.test(a.text) && SOFT.test(w) && !TELE.test(w)) out.push(`${at}  [exemption creep: household exemption next to a cap/skip/throttle kind; add "hh-allow: <reason>" only for a docs/1024 row]`);
  }
  return out;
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

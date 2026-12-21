// PreToolUse hook for Write and Edit (Rodney 2026-12-21: "add hooks to enforce the rules in status.md"). Enforces (rules moved here from the handoff skill):
//   STATUS.md: <= 12288 bytes, exactly the sections Standing, Now, After v0.3.6 (## headings), exactly one "### " block under "## Now".
//   memory handoff-live.md (inside a memory folder): <= 4096 bytes.
// Archive copies (.claude/status-archive-*) are never checked. An Edit that only shrinks an already too big file passes on the size rule.
// Auto-clear mod: status-trim.ts only moves "### " blocks out of STATUS.md (never grows it, keeps the sections), so it needs no check of its own.
// shortcut: Bash/PowerShell redirects (>, tee, cp) into these files are not checked; the house has no shell write matcher for files, add one if agents start doing it.
// Registered in .claude/settings.json (matcher Write|Edit), resolved via the git common dir like memory-guard.ts.  node .claude/hooks/handoff-size-guard.ts --self-check  (--self-test too)
// Fail open on a hook error (bad input).
import { strict as assert } from 'node:assert';
import { readFileSync, existsSync } from 'node:fs';
import { resolve } from 'node:path';

export const STATUS_CAP = 12288;
export const LIVE_CAP = 4096;
const SECTIONS = ['Standing', 'Now', 'After v0.3.6'];
const FIX = 'Archive the old file to .claude/status-archive-<MMDD>-<HHMM>.md first (never git add it), then REPLACE the ## Now block with the one new handoff; keep STATUS.md <= 12 KB. See .claude/skills/handoff/SKILL.md "Writing a handoff".';

export const kind = (p: string): 'status' | 'live' | null => {
  const q = p.replace(/\\/g, '/');
  if (/\/status-archive-[^/]*$/i.test(q)) return null;
  if (/(^|\/)STATUS\.md$/.test(q)) return 'status';
  if (/\/memory\/handoff-live\.md$/.test(q)) return 'live';
  return null;
};

// rule violation of the final text, or null
export function check(k: 'status' | 'live', text: string): string | null {
  const size = Buffer.byteLength(text);
  if (k === 'live') return size > LIVE_CAP ? `handoff-live.md would be ${size} bytes, limit ${LIVE_CAP}. It holds only the auto-clear line, loops, running agents, half-done steps and new decisions; do not repeat STATUS.md.` : null;
  if (size > STATUS_CAP) return `STATUS.md would be ${size} bytes, limit ${STATUS_CAP}. ${FIX}`;
  let fence = false, sec = '', blocks = 0;
  const heads: string[] = [];
  for (const line of text.split(/\r?\n/)) {
    if (/^\s*(```|~~~)/.test(line)) fence = !fence;
    if (fence) continue;
    if (/^## /.test(line)) { heads.push(line.slice(3).trim()); sec = heads[heads.length - 1]; }
    else if (/^### /.test(line) && sec.startsWith('Now')) blocks++;
  }
  const ok = heads.length === SECTIONS.length && SECTIONS.every((s, i) => heads[i].startsWith(s));
  if (!ok) return `STATUS.md needs exactly the sections "## Standing", "## Now", "## After v0.3.6" in that order; found [${heads.join(' | ')}]. ${FIX}`;
  if (blocks !== 1) return `STATUS.md has ${blocks} "### " blocks under "## Now", it must have exactly 1. ${FIX}`;
  return null;
}

export function decide(tool: string, input: { file_path?: string; content?: string; old_string?: string; new_string?: string; replace_all?: boolean }, current: () => string | null): string | null {
  if ((tool !== 'Write' && tool !== 'Edit') || !input.file_path) return null;
  const k = kind(input.file_path);
  if (!k) return null;
  const cur = tool === 'Edit' ? current() : null;
  let text: string;
  if (tool === 'Write') text = input.content ?? '';
  else {
    const o = input.old_string ?? '';
    if (cur === null || !o || !cur.includes(o)) return null; // the tool itself fails on this
    const n = input.new_string ?? '';
    text = input.replace_all ? cur.split(o).join(n) : cur.replace(o, () => n);
  }
  const why = check(k, text);
  if (why && cur !== null && Buffer.byteLength(text) < Buffer.byteLength(cur) && /bytes, limit/.test(why)) return null; // shrinking edit
  return why ? `Handoff rule: ${why}` : null;
}

function selfCheck() {
  const good = '# S\n\n## Standing\nx\n\n## Now\n\n### 2026-12-21 10:00 UTC, t\nbody\n\n## After v0.3.6\ny\n';
  const run = (tool: string, p: string, extra: object, cur: string | null = null) => decide(tool, { file_path: p, ...extra }, () => cur);
  const S = 'C:\\repo\\STATUS.md';
  const L = 'C:\\Users\\x\\.claude\\projects\\C--Users-x-IdeaProjects-sims-3-modernization\\memory\\handoff-live.md';
  assert.equal(run('Write', S, { content: good }), null, 'valid allowed');
  assert.ok(run('Write', S, { content: good + 'x'.repeat(STATUS_CAP) })?.includes('limit 12288'), 'oversize blocked');
  assert.ok(run('Write', S, { content: good.replace('body\n', 'body\n\n### 2026-12-21 11:00 UTC, u\nz\n') })?.includes('2 "### "'), 'two blocks blocked');
  assert.ok(run('Write', S, { content: good.replace('## After v0.3.6\ny\n', '') })?.includes('sections'), 'missing section blocked');
  assert.ok(run('Write', S, { content: good.replace('## Standing', '## Standing now') }) === null, 'prefix match ok');
  assert.equal(run('Write', S, { content: good.replace('body', '```\n## fake\n### fake\n```') }), null, 'fenced headings ignored');
  assert.ok(run('Edit', S, { old_string: 'body', new_string: 'x'.repeat(STATUS_CAP) }, good)?.includes('limit'), 'edit over limit blocked');
  assert.equal(run('Edit', S, { old_string: 'x'.repeat(100), new_string: '' }, good + 'x'.repeat(STATUS_CAP)), null, 'shrinking edit passes');
  assert.ok(run('Edit', S, { old_string: 'body', new_string: 'a\n### b', replace_all: true }, good)?.includes('2 "### "'), 'edit adding block blocked');
  assert.equal(run('Write', 'C:\\repo\\.claude\\status-archive-1221-1000.md', { content: 'x'.repeat(50000) }), null, 'archive allowed');
  assert.equal(run('Write', 'C:\\repo\\docs\\STATUS-template.md', { content: 'x'.repeat(50000) }), null, 'template untouched');
  assert.ok(run('Write', L, { content: 'x'.repeat(5000) })?.includes('limit 4096'), 'handoff-live 5 KB blocked');
  assert.equal(run('Write', L, { content: 'x'.repeat(4096) }), null, 'handoff-live at cap');
  assert.equal(run('Write', 'C:\\repo\\handoff-live.md', { content: 'x'.repeat(5000) }), null, 'outside memory folder untouched');
  assert.equal(decide('Read', { file_path: S }, () => null), null);
  assert.equal(decide('Write', {}, () => null), null, 'no path');
  console.log('handoff-size-guard self-check ok');
}

if (process.argv.includes('--self-check') || process.argv.includes('--self-test')) selfCheck();
else if (process.argv[1] && resolve(process.argv[1]) === resolve(import.meta.filename)) {
  try {
    const input = JSON.parse(readFileSync(0, 'utf8'));
    const ti = input.tool_input ?? {};
    const reason = decide(input.tool_name, ti, () => (ti.file_path && existsSync(ti.file_path) ? readFileSync(ti.file_path, 'utf8') : null));
    if (reason) process.stdout.write(JSON.stringify({ hookSpecificOutput: { hookEventName: 'PreToolUse', permissionDecision: 'deny', permissionDecisionReason: reason } }));
  } catch (e) {
    process.stderr.write(`handoff-size-guard: hook error, allowing: ${(e as Error).message}\n`);
  }
}

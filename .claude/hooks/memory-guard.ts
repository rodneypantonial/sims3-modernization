// PreToolUse hook for Write and Edit (Rodney 2026-12-21, rules-to-code lane L3): memory holds handoffs only. Rules live in code (hooks, git hooks,
// audit rules), in the agent definition that needs a judgment, or in AGENTS.md / docs; a rule written to memory is read by every session and goes stale.
// Any write under <home>/.claude/projects/<slug containing sims-3-modernization>/memory/ is refused unless the file is MEMORY.md, handoff-live.md,
// handoff-live-prev.md, auto-handoff.md, auto-handoff/** or inbox.md. Same code on both laptops: the path is matched, not built from a home dir.
//   inbox.md: holding place for something just said that is not converted yet; cap INBOX_CAP bytes.
//   MEMORY.md: index of the handoffs; cap INDEX_CAP bytes (target 1024 once the phase-B purge has removed the topic files).
// Shell writes to the folder bypass this (accepted): the auto-handoff SessionStart count check is the net for those.
//   Registered in .claude/settings.json (matcher Write|Edit), resolved via the git common dir like orchestrator-guard.ts.
//   node .claude/hooks/memory-guard.ts --self-check
// Fail open on a hook error (bad input).
import { strict as assert } from 'node:assert';
import { readFileSync, existsSync, statSync } from 'node:fs';
import { resolve } from 'node:path';

export const INBOX_CAP = 2048;
export const INDEX_CAP = 4096; // phase A: MEMORY.md still indexes the files that wait for phase B; lower to 1024 then
export const REASON = 'Rules do not go to memory. Mechanizable: add a hook row / git hook / audit rule. Judgment: one line in the agent definition or AGENTS.md. Not sure yet: append to inbox.md (cap 2 KB). Memory holds MEMORY.md, handoff-live.md, handoff-live-prev.md, auto-handoff.md, auto-handoff/ and inbox.md only. State (what runs, what is next) goes to handoff-live.md, written only at auto-clear or when Rodney asks. Do not retry this write under another file name.';

// the part of the path after .../memory/ for this project's memory folder, else null
export const memoryRel = (p: string): string | null => {
  const m = /\/\.claude\/projects\/[^/]*sims-3-modernization[^/]*\/memory\/(.+)$/i.exec(p.replace(/\\/g, '/'));
  return m ? m[1] : null;
};
const ALLOWED = new Set(['MEMORY.md', 'handoff-live.md', 'handoff-live-prev.md', 'auto-handoff.md', 'inbox.md']);
export const allowedRel = (rel: string) => ALLOWED.has(rel) || rel.startsWith('auto-handoff/');
// resulting size of the file after the tool call; `existing` = current size in bytes (Edit)
export const resultSize = (tool: string, input: { content?: string; old_string?: string; new_string?: string }, existing: number) =>
  tool === 'Write' ? Buffer.byteLength(input.content ?? '') : existing + Buffer.byteLength(input.new_string ?? '') - Buffer.byteLength(input.old_string ?? '');

export function decide(tool: string, input: { file_path?: string; content?: string; old_string?: string; new_string?: string }, existing: () => number): string | null {
  if (tool !== 'Write' && tool !== 'Edit') return null;
  const rel = input.file_path ? memoryRel(input.file_path) : null;
  if (rel === null) return null;
  if (!allowedRel(rel)) return REASON;
  const cap = rel === 'inbox.md' ? INBOX_CAP : rel === 'MEMORY.md' ? INDEX_CAP : 0;
  const size = cap ? resultSize(tool, input, existing()) : 0; // a write that shrinks an over-cap file passes
  if (cap && size > cap && size > existing()) return `${REASON} (${rel} cap is ${cap} bytes)`;
  return null;
}

function selfCheck() {
  const base = 'C:\\Users\\x\\.claude\\projects\\C--Users-x-IdeaProjects-sims-3-modernization\\memory\\';
  const run = (tool: string, name: string, extra: object = {}, size = 0) => decide(tool, { file_path: base + name, ...extra }, () => size);
  assert.equal(run('Write', 'new-rule.md', { content: 'x' }), REASON, 'new rule file refused');
  assert.equal(run('Edit', 'old-fact.md', { old_string: 'a', new_string: 'b' }), REASON, 'edit of a legacy fact file refused');
  assert.equal(run('Write', 'handoff-live.md', { content: 'x'.repeat(50000) }), null, 'handoff has no cap');
  assert.equal(run('Write', 'handoff-live-prev.md', { content: 'x' }), null);
  assert.equal(run('Write', 'auto-handoff.md', { content: 'x' }), null);
  assert.equal(run('Write', 'auto-handoff/2026-12-21.md', { content: 'x' }), null, 'auto-handoff folder allowed');
  assert.equal(run('Write', 'auto-handoff-notes.md', { content: 'x' }), REASON, 'prefix alone is not the folder');
  assert.equal(run('Write', 'inbox.md', { content: 'x'.repeat(INBOX_CAP) }), null, 'inbox at cap');
  assert.ok(run('Write', 'inbox.md', { content: 'x'.repeat(INBOX_CAP + 1) })?.includes('cap'), 'inbox over cap');
  assert.ok(run('Edit', 'inbox.md', { old_string: '', new_string: 'x'.repeat(100) }, INBOX_CAP - 50)?.includes('cap'), 'edit grows inbox over cap');
  assert.equal(run('Edit', 'inbox.md', { old_string: 'x'.repeat(100), new_string: '' }, INBOX_CAP + 500), null, 'edit shrinking passes');
  assert.ok(run('Write', 'MEMORY.md', { content: 'x'.repeat(INDEX_CAP + 1) })?.includes('cap'), 'index over cap');
  assert.equal(run('Write', 'MEMORY.md', { content: '- [h](handoff-live.md)' }), null);
  assert.equal(decide('Write', { file_path: '/home/y/.claude/projects/-home-y-code-sims-3-modernization--claude-worktrees-a/memory/rule.md' }, () => 0), REASON, 'linux path, worktree slug');
  assert.equal(decide('Write', { file_path: 'C:/Users/x/.claude/projects/C--Users-x-IdeaProjects-other/memory/rule.md' }, () => 0), null, 'other project untouched');
  assert.equal(decide('Write', { file_path: 'C:/repo/docs/memory/rule.md' }, () => 0), null, 'a docs folder named memory untouched');
  assert.equal(decide('Read', { file_path: base + 'rule.md' }, () => 0), null, 'reads untouched');
  assert.equal(decide('Write', {}, () => 0), null, 'no path');
  console.log('memory-guard self-check ok');
}

if (process.argv.includes('--self-check')) selfCheck();
else if (process.argv[1] && resolve(process.argv[1]) === resolve(import.meta.filename)) {
  try {
    const input = JSON.parse(readFileSync(0, 'utf8'));
    const ti = input.tool_input ?? {};
    const reason = decide(input.tool_name, ti, () => (ti.file_path && existsSync(ti.file_path) ? statSync(ti.file_path).size : 0));
    if (reason) process.stdout.write(JSON.stringify({ hookSpecificOutput: { hookEventName: 'PreToolUse', permissionDecision: 'deny', permissionDecisionReason: reason } }));
  } catch (e) {
    process.stderr.write(`memory-guard: hook error, allowing: ${(e as Error).message}\n`);
  }
}

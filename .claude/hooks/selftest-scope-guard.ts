// PreToolUse hook for Bash and PowerShell (2026-12-18, "fast RC gating"): lanes test only what changed. Denied, unless the hook's own
// environment has TS3_SELFTEST_FULL=1 (set by the main session for a fold, master or release gate; an inline `TS3_SELFTEST_FULL=1 node ...`
// in the command does not count):
//   - `selftest-all ... --full`            (the full selftest)
//   - `run-mutants` / `gate-check --run-mutants` without --dry   (mutant runs)
// Denied always: an external `timeout` / wait-process wrapper around selftest-all (it kills the child checks: fake FAILs; use --max-hours / --lock-timeout).
//   Registered in .claude/settings.json (matcher Bash|PowerShell), resolved via the git common dir like orchestrator-guard.ts.
//   node .claude/hooks/selftest-scope-guard.ts --self-check
// Fail open on a hook error (bad input).
import { strict as assert } from 'node:assert';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const INCR = 'Run the incremental selftest instead: `node tools/selftest-all.ts` (default scope = git diff vs the merge base; add --failed to rerun only what failed). ';
// mutant: ["timeout wrapper allowed", "const wrapped = /(?:\\btimeout\\b|\\bwait-process\\b)[^|\\n]*\\bselftest-all\\b/i.test(c);", "const wrapped = false;"]
// mutant: ["full allowed without gate", "if (full && !gate)", "if (false)"]
// mutant: ["mutants allowed without gate", "if (mutants && !gate)", "if (false)"]
export function decide(tool: string | undefined, command: string | undefined, env: NodeJS.ProcessEnv): string | null {
  if ((tool !== 'Bash' && tool !== 'PowerShell') || !command) return null;
  const c = command, gate = env.TS3_SELFTEST_FULL === '1';
  const st = /\bselftest-all\b/.test(c);
  const wrapped = /(?:\btimeout\b|\bwait-process\b)[^|\n]*\bselftest-all\b/i.test(c);
  if (wrapped) return `selftest scope guard: no external timeout around selftest-all (it kills the child checks, fake FAILs). Use --max-hours / --lock-timeout. ${INCR}`;
  const full = st && /(?:^|\s)--full(?![\w-])/.test(c);
  if (full && !gate) return `selftest scope guard: the full selftest (--full) is for the main session at a fold, master or release gate (TS3_SELFTEST_FULL=1 in its environment). ${INCR}`;
  const mutants = /\brun-mutants\b/.test(c) && !/(?:^|\s)--(?:dry|self-check)(?![\w-])/.test(c);
  if (mutants && !gate) return `selftest scope guard: mutant runs are a release / master-gate job (TS3_SELFTEST_FULL=1 in the main session's environment); lanes run no mutants. Test only what changed.`;
  return null;
}

function selfCheck() {
  const on = { TS3_SELFTEST_FULL: '1' }, off = {};
  const blocked = (cmd: string, env: NodeJS.ProcessEnv = off, tool = 'Bash') => assert.ok(decide(tool, cmd, env), `should block: ${cmd}`);
  const allowed = (cmd: string, env: NodeJS.ProcessEnv = off, tool = 'Bash') => assert.equal(decide(tool, cmd, env), null, `should allow: ${cmd}`);
  // block
  blocked('node tools/selftest-all.ts --full');
  blocked('node tools/selftest-all.ts --full --timing');
  blocked('cd x && node tools/selftest-all.ts --timing --full --max-hours 2');
  blocked('TS3_SELFTEST_FULL=1 node tools/selftest-all.ts --full');   // inline env is not the gate
  blocked('$env:TS3_SELFTEST_FULL=1; node tools/selftest-all.ts --full', off, 'PowerShell');
  blocked('node tools/harness/gate-check.ts --run-mutants tools/x.ts');
  blocked('node tools/harness/run-mutants.ts tools/x.ts');
  blocked('node tools/selftest-all.ts --full', { TS3_SELFTEST_FULL: '0' });
  blocked('timeout 600 node tools/selftest-all.ts');
  blocked('timeout 900 node tools/selftest-all.ts --failed');
  blocked('timeout 600 node tools/selftest-all.ts --full', on);      // the wrapper is blocked even with the gate
  blocked('wait-process 123 && node tools/selftest-all.ts');
  // allow
  allowed('node tools/selftest-all.ts');
  allowed('node tools/selftest-all.ts --failed');
  allowed('node tools/selftest-all.ts --changed --base master --max-hours 1');
  allowed('node tools/selftest-all.ts --only tools/x.ts --lock-timeout 30');
  allowed('node tools/selftest-all.ts --self-check');
  allowed('node tools/selftest-all.ts --list');
  allowed('node tools/harness/run-mutants.ts tools/x.ts --dry');
  allowed('node tools/harness/run-mutants.ts --self-check');
  allowed('git log --full-history', off);
  allowed('node tools/selftest-all.ts --full', on);
  allowed('node tools/harness/gate-check.ts --run-mutants tools/x.ts', on);
  allowed('node tools/selftest-all.ts --full', on, 'PowerShell');
  allowed('node tools/selftest-all.ts --full', off, 'Read');
  allowed(undefined as unknown as string, off);
  console.log('selftest-scope-guard self-check ok');
}

if (process.argv.includes('--self-check')) selfCheck();
else if (process.argv[1] && resolve(process.argv[1]) === resolve(import.meta.filename)) {
  try {
    const input = JSON.parse(readFileSync(0, 'utf8'));
    const reason = decide(input.tool_name, input.tool_input?.command, process.env);
    if (reason) process.stdout.write(JSON.stringify({ hookSpecificOutput: { hookEventName: 'PreToolUse', permissionDecision: 'deny', permissionDecisionReason: reason } }));
  } catch (e) {
    process.stderr.write(`selftest-scope-guard: hook error, allowing: ${(e as Error).message}\n`);
  }
}

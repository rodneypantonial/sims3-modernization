// Claude Code hook (SessionStart + UserPromptSubmit; rules-to-code F7): print "chain X: n untriaged" while probe-out/chain/attention.json
// (written by tools/harness/chain.ts, acknowledged by verdict.ts or `node tools/harness/attention.ts ack <chain>`) has open entries.
// Same pattern as pr3-news.ts: fast, never blocks, exits 0 on any error, prints nothing when nothing is open. Entries are data for a human.
//   node .claude/hooks/chain-attention.ts --self-check
import { strict as assert } from 'node:assert';
import { execFileSync } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';

type Att = { chain: string; queue: string; kind: string; why: string; ack?: string };
export function lines(file: string): string {
  let a: Att[] = []; try { const j = JSON.parse(readFileSync(file, 'utf8')); a = Array.isArray(j) ? j : []; } catch { return ''; }
  const open = new Map<string, Att[]>(); for (const x of a) if (x && !x.ack && x.chain) open.set(x.chain, [...(open.get(x.chain) ?? []), x]);
  return [...open].map(([c, v]) => `chain ${c}: ${v.length} untriaged (${[...new Set(v.map(x => x.kind))].join(', ')}; ${String(v[0].queue).slice(0, 60)}: ${String(v[0].why).slice(0, 90)}). Triage with verdict.ts, then: node tools/harness/attention.ts ack ${c}`).join('\n');
}

function selfCheck() {
  const d = mkdtempSync(join(tmpdir(), 'chain-att-')), f = join(d, 'attention.json');
  try {
    assert.equal(lines(f), '', 'no file: nothing printed'); writeFileSync(f, '{bad'); assert.equal(lines(f), '', 'garbage: nothing printed');
    writeFileSync(f, JSON.stringify([{ chain: 'c1', queue: 'qa', kind: 'FAIL', why: 'exit 1' }, { chain: 'c1', queue: 'qb', kind: 'STALE-PIN', why: 'w' }, { chain: 'c2', queue: 'qc', kind: 'FAIL', why: 'x', ack: '2026-12-21' }]));
    const t = lines(f); assert.match(t, /^chain c1: 2 untriaged \(FAIL, STALE-PIN; qa: exit 1\)/); assert.doesNotMatch(t, /c2/, 'acknowledged entries are silent'); assert.match(t, /attention\.ts ack c1$/);
  } finally { rmSync(d, { recursive: true, force: true }); }
  console.log('chain-attention self-check ok');
}

if (process.argv.includes('--self-check')) selfCheck();
else {
  try {
    const input = (() => { try { return JSON.parse(readFileSync(0, 'utf8') || '{}'); } catch { return {}; } })();
    const main = dirname(execFileSync('git', ['rev-parse', '--path-format=absolute', '--git-common-dir'], { cwd: input.cwd || process.cwd(), encoding: 'utf8', windowsHide: true, timeout: 5000, stdio: ['ignore', 'pipe', 'ignore'] }).trim());
    const f = join(main, 'probe-out', 'chain', 'attention.json'), t = existsSync(f) ? lines(f) : '';
    if (t) process.stdout.write(t + '\n');
  } catch { /* never blocks */ }
}

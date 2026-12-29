// Agent reports for the main session, batched by the report-batch mod (.claude/mods/report-batch).
//   node tools/report.ts add --task "<what>" --status ok|fail|partial --result "<one line>"
//        [--decisions "<question for Rodney>"] [--next "<next step>"] [--details <path>] [--urgent fail|crash|security|dataloss|question|slot]
//   node tools/report.ts --self-check
// The mod sets TS3_REPORT_FILE and TS3_REPORT_AGENT on the agent's shell call. Without them nothing is written and the agent is told to
// report in its final message (the normal notification). Agents never read the file.
import { appendFileSync, mkdirSync, mkdtempSync, readFileSync } from 'node:fs'
import { spawn } from 'node:child_process'
import { tmpdir } from 'node:os'
import { dirname, join } from 'node:path'

export const CAPS = { task: 120, result: 400, decisions: 300, next: 200, details: 200 } as const
export const URGENT = ['fail', 'crash', 'security', 'dataloss', 'question', 'slot'] as const
export type Report = { at: number; agent: string; task: string; status: string; result: string; decisions: string; next: string; details: string; urgent: string }

const cut = (s: unknown, n: number) => { const t = String(s ?? '').replace(/\s+/g, ' ').trim(); return t.length > n ? `${t.slice(0, n - 1)}…` : t }

/** One report from the flags, each field cut to its cap; a failure or an open decision is urgent by itself. */
export function build(flags: Record<string, string>, agent: string, now: number): Report {
  const status = ['ok', 'fail', 'partial'].includes(flags.status ?? '') ? flags.status! : 'partial'
  const decisions = cut(flags.decisions, CAPS.decisions)
  const asked = (URGENT as readonly string[]).includes(flags.urgent ?? '') ? flags.urgent! : ''
  const urgent = asked || (status === 'fail' ? 'fail' : decisions && !/^(none|-|no)$/i.test(decisions) ? 'question' : '')
  return { at: now, agent: cut(agent, 40), task: cut(flags.task, CAPS.task), status, result: cut(flags.result, CAPS.result), decisions, next: cut(flags.next, CAPS.next), details: cut(flags.details, CAPS.details), urgent }
}

/** One line, one write call on a file opened for append: whole or absent, also with several writers (line is under 4 KB). */
export function append(file: string, r: Report): void {
  mkdirSync(dirname(file), { recursive: true })
  appendFileSync(file, `${JSON.stringify(r)}\n`)
}

function flagsOf(argv: readonly string[]): Record<string, string> {
  const f: Record<string, string> = {}
  for (let i = 0; i < argv.length; i++) if (argv[i]!.startsWith('--')) f[argv[i]!.slice(2)] = argv[i + 1]?.startsWith('--') ? '' : argv[++i] ?? ''
  return f
}

async function selfCheck(): Promise<void> {
  const assert = (ok: boolean, what: string) => { if (!ok) throw new Error(`self-check failed: ${what}`); console.log(`ok ${what}`) }
  const dir = mkdtempSync(join(tmpdir(), 'ts3-report-'))
  const file = join(dir, 'reports', 's1.jsonl')
  // parallel appends: 12 processes, 25 reports each, every field at its cap
  const big = 'x'.repeat(2000)
  const kids = Array.from({ length: 12 }, (_, k) => new Promise<number>(done => {
    const code = `import('${import.meta.url}').then(async m => { for (let i = 0; i < 25; i++) m.append(process.env.F, m.build({ task: 'k${k} ' + i, status: 'ok', result: '${big}', next: '${big}', decisions: '' }, 'agent${k}', Date.now())) })`
    spawn(process.execPath, ['--input-type=module', '-e', code], { env: { ...process.env, F: file }, stdio: 'inherit' }).on('exit', c => done(c ?? 1))
  }))
  assert((await Promise.all(kids)).every(c => c === 0), 'parallel writers exit 0')
  const lines = readFileSync(file, 'utf8').split('\n').filter(Boolean)
  const parsed = lines.map(l => { try { return JSON.parse(l) as Report } catch { return null } })
  assert(lines.length === 300 && parsed.every(Boolean), `parallel appends: 300 whole lines (got ${lines.length})`)
  assert(new Set(parsed.map(r => `${r!.agent} ${r!.task}`)).size === 300, 'parallel appends: none lost, none doubled')
  assert(Math.max(...lines.map(l => Buffer.byteLength(l))) < 1500, 'size cap: a line stays under 1500 bytes')
  assert(build({ status: 'fail' }, 'a', 1).urgent === 'fail' && build({ status: 'ok', decisions: 'merge now?' }, 'a', 1).urgent === 'question', 'urgent: failure and open decision')
  assert(build({ status: 'ok', decisions: 'none' }, 'a', 1).urgent === '' && build({ status: 'ok', urgent: 'slot' }, 'a', 1).urgent === 'slot', 'urgent: none, and a free slot')
}

if (process.argv[1]?.replace(/\\/g, '/').endsWith('tools/report.ts')) {
  const [cmd, ...rest] = process.argv.slice(2)
  if (cmd === '--self-check') await selfCheck()
  else if (cmd === 'add') {
    const { TS3_REPORT_FILE: file, TS3_REPORT_AGENT: agent } = process.env
    const r = build(flagsOf(rest), agent ?? '', Date.now())
    if (!r.task || !r.result) { console.error('report: --task and --result are needed'); process.exit(2) }
    if (!file || !agent) console.log('report: batching is off here. Nothing was stored: give this report as your final message.')
    else { append(file, r); console.log(`report: stored${r.urgent ? ` (urgent: ${r.urgent})` : ''}. End with one line: "Reported." Do not repeat the report.`) }
  } else { console.error('usage: node tools/report.ts add --task .. --status ok|fail|partial --result .. [--decisions ..] [--next ..] [--details <path>] [--urgent ..] | --self-check'); process.exit(2) }
}

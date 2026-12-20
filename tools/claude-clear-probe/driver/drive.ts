// Drives one interactive Claude Code session in a pseudo-console it owns, with the probe mod loaded.
// Usage: node drive.ts <scenario> <run-folder>   (scenarios: see the table below; the folder is made fresh)
import { cpSync, mkdirSync, writeFileSync, readFileSync, existsSync, rmSync } from 'node:fs'
import { execFileSync } from 'node:child_process'
import { dirname, join, resolve } from 'node:path'
import { homedir } from 'node:os'
import { createRequire } from 'node:module'
const require = createRequire(import.meta.url)
const pty = require('@lydell/node-pty')
const { Terminal } = require('@xterm/headless')

const [scenario, dir] = process.argv.slice(2)
const cwd = resolve(dir)
if (existsSync(cwd)) throw new Error(`${cwd} exists: give a new folder`)
const mod = join(dirname(import.meta.dirname), 'mod')
mkdirSync(join(cwd, '.claude/skills/handoff'), { recursive: true })
writeFileSync(join(cwd, '.claude/skills/handoff/SKILL.md'), '---\nname: handoff\ndescription: Probe handoff.\n---\nReply with exactly: HANDOFF-RAN $ARGUMENTS\nUse no tools.\n')
writeFileSync(join(cwd, 'wait.cjs'), "const s=+process.argv[2];setTimeout(()=>console.log('waited',s),s*1000)\n")

const env = Object.fromEntries(Object.entries(process.env).filter(([k]) => !/^(CLAUDE|ANTHROPIC_MODEL)/.test(k)))
// auto*: the real auto-clear mod next to the probe, with a scratch copy of the hook (AUTO_HANDOFF_HOOK=<path to auto-handoff.ts>)
const isAuto = scenario.startsWith('auto')
const memory = join(homedir(), '.claude/projects', cwd.replace(/[^a-zA-Z0-9]/g, '-'), 'memory')
if (isAuto) {
  const hook = readFileSync(process.env.AUTO_HANDOFF_HOOK!, 'utf8').replace(/MAIN_SLUG = '[^']*'/, `MAIN_SLUG = '${cwd.replace(/[^a-zA-Z0-9]/g, '-')}'`)
  mkdirSync(join(cwd, '.claude/hooks'), { recursive: true })
  writeFileSync(join(cwd, '.claude/hooks/auto-handoff.ts'), hook)
  const run = [{ hooks: [{ type: 'command', command: 'node "$CLAUDE_PROJECT_DIR/.claude/hooks/auto-handoff.ts"', timeout: 20 }] }]
  writeFileSync(join(cwd, '.claude/settings.json'), JSON.stringify({ hooks: { Stop: run, SessionEnd: run, SessionStart: run } }))
  execFileSync('git', ['init', '-q'], { cwd })
  mkdirSync(memory, { recursive: true }); writeFileSync(join(memory, 'MEMORY.md'), '- [Old](old.md) fact\n')
  // 1000 tokens: every session is over the limit, the new one after the clear too
  Object.assign(env, { AUTO_CLEAR_TOKENS: '1000', AUTO_CLEAR_WINDOW_MS: '10000', AUTO_CLEAR_RETRY_MS: '20000' })
}
const term = new Terminal({ cols: 140, rows: 45, allowProposedApi: true })
const t0 = Date.now()
const say = (s: string) => console.log(`[${new Date().toISOString().slice(11, 23)}] ${s}`)
const start = (extra: string[]) => {
  const p = pty.spawn(execFileSync('where', ['claude'], { encoding: 'utf8' }).split(/\r?\n/)[0],
    ['--model', 'haiku', '--strict-mcp-config', '--permission-mode', 'default', '--debug-file', join(cwd, 'debug.log'),
      '--allowedTools', 'Bash(node wait.cjs:*)', 'Agent', 'CronCreate', 'CronList', ...(isAuto ? ['--plugin-dir', resolve(import.meta.dirname, '../../../.claude/mods/auto-clear')] : []), ...extra],
    { cwd, env, cols: 140, rows: 45, name: 'xterm-256color' })
  p.onData((d: string) => term.write(d))
  term.onData((d: string) => p.write(d)) // answers to terminal queries
  return p
}
const sleep = (ms: number) => new Promise(r => setTimeout(r, ms))
const screen = () => Array.from({ length: 45 }, (_, i) => term.buffer.active.getLine(term.buffer.active.baseY + i)?.translateToString(true) ?? '').filter(l => l.trim()).join('\n')
const rows = () => existsSync(join(cwd, 'probe.log')) ? readFileSync(join(cwd, 'probe.log'), 'utf8').trim().split('\n').map(l => JSON.parse(l)) : []
async function until(name: string, test: () => boolean, s = 60) {
  for (const end = Date.now() + s * 1000; Date.now() < end; await sleep(250)) if (test()) { say(`ok: ${name}`); return true }
  say(`TIMEOUT: ${name}\n${screen()}`)
  return false
}
const count = (what: string, f = (_: any) => true) => rows().filter(r => r.what === what && f(r.data)).length
async function cmd(op: string, args?: unknown) {
  writeFileSync(join(cwd, 'probe-cmd.json'), JSON.stringify({ op, args }))
  await until(`mod took ${op}`, () => !existsSync(join(cwd, 'probe-cmd.json')), 10)
}
async function type(text: string, enter = true) { say(`type: ${text}`); p.write(text); await sleep(600); if (enter) p.write('\r') }
async function turn(text: string, s = 90) {
  const n = count('turn.complete', d => !d.agentId)
  await type(text)
  return until('main turn done', () => count('turn.complete', d => !d.agentId) > n, s)
}
const agentPrompt = (s: number) => `Call the Agent tool once with run_in_background true, subagent_type general-purpose, description "probe-agent", prompt "Run this one Bash command in the foreground with timeout 120000: node wait.cjs ${s} . Then reply AGENT-DONE." Then end your turn at once with the word LAUNCHED. Do not wait for it.`

const scenarios: Record<string, () => Promise<unknown>> = {
  async smoke() { await turn('Reply with the word PONG.'); await cmd('snap'); await sleep(1500) },
  // Q1: a clear (or session.load) while a background agent runs; then handoff
  async clear() { await swap('clear') },
  async load() { await swap('load') },
  // Q2: the veto, on an idle session and on a clear already queued behind a running turn
  async veto() {
    await turn('Remember the word KIWI. Reply OK.')
    for (const op of ['clear', 'load']) {
      await cmd('veto', true); await cmd(op)
      await until(`${op} settled`, () => count(`${op} resolved`) + count(`${op} rejected`) > 0, 15)
    }
    await cmd('veto', false)
    await type('Run this Bash command in the foreground: node wait.cjs 12 . Then reply DONE.')
    await until('turn runs', () => count('turn.start', d => !d.agentId) > 1, 20); await sleep(4000)
    await cmd('load'); await sleep(1000) // under a turn
    await cmd('clear'); await sleep(1500); await cmd('veto', true)
    await until('queued clear settled', () => count('clear resolved') + count('clear rejected') > 1, 60)
    await turn('Which word did I ask you to remember? One word.')
    await type('/clear'); await sleep(3000) // typed by the person, veto still on
    say(`screen:\n${screen()}`)
    await cmd('veto', false); await cmd('clear')
    await until('unvetoed clear ran', () => count('session.end') > 1, 20); await sleep(2000)
    await turn('Which word did I ask you to remember? One word, or NONE.')
  },
  // The whole cycle, with a loop and a running agent; then no second clear although the new session is over the limit
  async auto() {
    await type('Use CronCreate (load it with ToolSearch if needed) once: cron "7 3 * * *", recurring true, prompt "CRON-PROBE". Then: ' + agentPrompt(90))
    await until('cleared', () => count('session.end', d => d.reason === 'clear') > 0, 200)
    await until('handoff turn done', () => count('turn.complete', d => /HANDOFF-RAN/.test(d.answer)) > 0, 60)
    await sleep(45000)
    say(`clears: ${count('session.end', d => d.reason === 'clear')} (want 1)`)
    say(`screen:\n${screen()}`)
    const live = join(memory, 'handoff-live.md')
    say(`handoff-live.md:\n${existsSync(live) ? readFileSync(live, 'utf8') : 'MISSING'}\nMEMORY.md:\n${readFileSync(join(memory, 'MEMORY.md'), 'utf8')}`)
  },
  // A draft holds the countdown; a prompt after the last check is caught by the veto
  async autoveto() {
    const clears = () => count('session.end', d => d.reason === 'clear')
    await turn('Remember the word KIWI. Reply OK.')
    await until('handoff saved', () => count('turn.complete', d => /READY/.test(d.answer)) > 0, 90); await sleep(3000)
    await type('Reply with the word PONG.', false); await sleep(15000)
    say(`draft: clears ${clears()} (want 0)`)
    for (let i = 0; i < 30; i++) p.write('\x7f')
    await cmd('slow', true)
    await until('clear called', () => count('command.run', d => d.command === 'clear') > 0, 40)
    await type('Reply with the word PONG.'); await sleep(12000)
    say(`prompt while the clear is pending: clears ${clears()} (want 0)\nscreen:\n${screen()}`)
  },
  // Is the cleared conversation resumable?
  async resume() {
    await turn('Remember the word KIWI. Reply OK.')
    await cmd('clear')
    await until('cleared', () => count('session.end') > 0, 20); await sleep(1500)
    const old = rows().find(r => r.what === 'session.end').data.id
    stop(); await sleep(2000); term.reset()
    p = start(['--plugin-dir', mod, '--resume', old])
    await until('resumed', () => count('classic.SessionStart', d => d.source === 'resume') > 0, 60); await sleep(2000)
    await turn('Which word did I ask you to remember? One word, or NONE.')
  },
  // Started without the mod; it is added to the project's .claude/skills, then /reload-plugins
  async reload() {
    await type('Remember the word KIWI. Reply OK.'); await sleep(8000)
    cpSync(mod, join(cwd, '.claude/skills/clear-probe'), { recursive: true })
    await sleep(10000); say(`loaded without /reload-plugins: ${count('session.start') > 0}`)
    await type('/reload-plugins'); await sleep(8000)
    say(`screen:\n${screen()}`)
    await turn('Reply PONG.', 30)
    await cmd('snap'); await sleep(1500); await cmd('clear'); await sleep(5000)
    say(`screen:\n${screen()}`)
  },
  // Extras: draft read, waiting state on an open question
  async extras() {
    await turn('Reply OK.')
    await type('half typed dra', false); await cmd('snap'); await sleep(1000)
    for (let i = 0; i < 14; i++) p.write('\x7f')
    await type('Use the AskUserQuestion tool to ask me: tea or coffee? Options tea and coffee.')
    await until('question shown', () => /coffee/i.test(screen()) && /Esc to cancel|Enter to select/i.test(screen()), 60)
    await cmd('snap'); await cmd('clear'); await sleep(6000); await cmd('snap'); await sleep(1500)
    say(`screen:\n${screen()}`)
    p.write('\x1b'); await sleep(5000); await cmd('snap'); await sleep(1500)
    await type('draft kept', false); await cmd('clear'); await sleep(2000); await cmd('snap'); await sleep(1500)
  },
}
async function swap(op: string) {
  await turn('Use CronCreate (load it with ToolSearch if needed) once: cron "7 3 * * *", recurring true, prompt "CRON-PROBE". Reply with its id.')
  await turn(agentPrompt(60))
  await cmd('snap'); await sleep(800)
  await cmd(op)
  await until(`${op} settled`, () => count(`${op} resolved`) + count(`${op} rejected`) > 0, 120)
  await cmd('snap')
  await cmd('handoff', 'probe-args')
  await until('handoff turn done', () => count('turn.complete', d => /HANDOFF-RAN/.test(d.answer)) > 0, 60)
  await until('agent finished', () => count('turn.complete', d => d.agentId) > 0, 100)
  await sleep(12000); await cmd('snap')
  await turn('Use CronList and reply with the ids it lists. Then say if you got any notification from a background agent.')
  say(`screen:\n${screen()}`)
}

const isLate = scenario === 'reload'
let p = start(isLate ? [] : ['--plugin-dir', mod])
let isTrusted = false
const stop = () => { if (!(p.pid > 0)) return p.kill(); try { execFileSync('taskkill', ['/T', '/F', '/PID', String(p.pid)], { stdio: 'ignore' }) } catch {} }
setTimeout(() => { say('hard stop after 10 min'); stop(); process.exit(1) }, 480_000)
try {
  for (let i = 0; i < 40 && !(p.pid > 0); i++) await sleep(250) // ConPTY gives the pid late
  say(`pid ${p.pid}`)
  for (let i = 0; i < (isLate ? 30 : 240) && !count('session.start'); i++) {
    await sleep(500)
    if (!isTrusted && /Trust this folder/.test(screen())) {
      if (!screen().replace(/\s/g, '').includes(cwd.replace(/\s/g, ''))) throw new Error(`trust prompt for another folder:\n${screen()}`)
      // early keys are dropped
      for (let k = 0; k < 8 && !/❯ Yes, I trust/.test(screen()); k++) { await sleep(1000); if (/❯ No, exit/.test(screen())) p.write('\x1b[B'); await sleep(500) }
      if (!/❯ Yes, I trust/.test(screen())) throw new Error(`trust prompt not as expected:\n${screen()}`)
      say('trusting the run folder'); p.write('\r'); isTrusted = true
    }
  }
  if (!isLate && !(await until('session.start', () => count('session.start') > 0, 20))) throw new Error('no session')
  await sleep(2000)
  await scenarios[scenario]()
} finally {
  say('log:'); for (const r of rows()) console.log(`${r.t.slice(11, 23)} ${r.boot} ${r.what} ${JSON.stringify(r.data)}`)
  stop(); say(`end ${Math.round((Date.now() - t0) / 1000)}s`)
}
process.exit(0)

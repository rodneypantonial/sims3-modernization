import type { Register } from 'claude-code'

// Safe automatic "/clear, then /handoff". Design and test results: docs/handoff/auto-clear-mod-1220.md
// Off: "/auto-clear off" (kept across sessions), or AUTO_CLEAR=0 before starting claude. Cancel one clear: Esc at the prompt or "/auto-clear cancel".
const HEADINGS = ['Loops', 'Agents', 'Open questions', 'Half-done', 'Next']
const TICK_MS = 1000
const QUIET_MS = 5000 // after a main turn, so a queued prompt or notification goes first
const MAX_FAILS = 3

type Job = { id: string; what: string }
type Phase = 'idle' | 'asked' | 'verify' | 'countdown' | 'clearing' | 'resuming'
type Paths = { memory: string; live: string; prev: string; hook: string; index: string }

// Module variables outlive a /clear; a reload drops them, and with them any pending clear.
let phase: Phase = 'idle'
let limits = { tokens: 140_000, windowMs: 60_000, retryMs: 600_000 }
let isOn = false
let isTicking = false
let isMainTurn = false
let isArmed = true // one clear per crossing: set again once the context is seen below the limit
let tokens = 0
let lastActivity = 0
let retryAt = 0
let fails = 0
let deadline = 0
let seq = 0 // goes up on everything that makes a saved handoff stale
let seqAtSave = -1
let seqAtAsk = -1
let seqAtHold = -1 // after HOLD, ask again only once something happened
let isOwnPrompt = false
let ownTurn = ''
let askedAt = 0
let stopAt = 0 // start of the last main Stop: the hook's save must not be older
let marker = ''
let sessionId = ''
let jobs: Job[] | null = null // null: not reported, so not known
let isTypedClear = false // the user's own /clear is running right now
let isPending = false // our clear is called and not settled
let hasPassed = false // our clear went through its last check: no way back
let trimmed = '' // what the STATUS.md trim said; empty when there was nothing to do
let hasToldOwner = false
let hasShownStatus = false
let oldSession = ''

/** What a saved handoff lacks; empty when it is complete. */
export function lacks(text: string, mark: string, live: readonly Job[]): string[] {
  const out = text.includes(mark) ? [] : ['the marker line of this session']
  const parts = text.split(/^## +/m).slice(1)
  for (const h of HEADINGS) {
    const part = parts.find(p => p.toLowerCase().startsWith(h.toLowerCase()))
    if (!part || !part.slice(part.indexOf('\n') + 1).trim() || !part.includes('\n')) out.push(`section "${h}"`)
  }
  for (const j of live) if (!text.includes(j.id)) out.push(`${j.what} ${j.id}`)
  return out
}

async function paths($: any): Promise<Paths> {
  const dir = `${String((await $.session.info()).transcriptPath).replace(/\\/g, '/').replace(/\/[^/]*$/, '')}/memory`
  return { memory: dir, live: `${dir}/handoff-live.md`, prev: `${dir}/handoff-live-prev.md`, hook: `${dir}/auto-handoff.md`, index: `${dir}/MEMORY.md` }
}
async function read($: any, file: string): Promise<string> {
  return (await $.fs.exists(file)) ? String(await $.fs.read(file)) : ''
}
function tell($: any, text: string) {
  $.ui.toast(`auto-clear: ${text}`, { timeoutMs: 15_000 })
  $.ui.log(`auto-clear: ${text}`)
}
function status($: any, text?: string) {
  if (!text && !hasShownStatus) return
  hasShownStatus = !!text
  $.ui.status(text)
}
function reset($: any, pauseMs: number) {
  phase = 'idle'
  ownTurn = ''
  isOwnPrompt = false
  retryAt = Date.now() + pauseMs
  status($)
}
function fail($: any, why: string) {
  fails++
  reset($, limits.retryMs)
  if (fails >= MAX_FAILS) isArmed = false
  tell($, `NOT cleared, ${why}. ${isArmed ? 'Will try again later.' : 'Giving up for now: write a handoff and /clear yourself, or type /auto-clear on.'}`)
}
/** Files of this session in the hook's index (docs/handoff/auto-handoff-v2-1220.md, "Interface for the auto-clear mod"). */
export function hookKeys(index: string, id: string): string[] {
  return [...index.matchAll(/^- session (\S+) pid \d+ savedAt \S+: auto-handoff\/([\w-]+)\.md /gm)].filter(m => m[1] === id).map(m => m[2]!)
}
/** The hook's saved state belongs to this session; `since`: and was saved after that time. */
async function hookState($: any, since = 0): Promise<string> {
  const p = await paths($)
  const id = await $.session.id()
  // The index only names the files: another session may rewrite it from an older read. After --resume two processes can have this session id.
  const keys = hookKeys(await read($, p.hook), id)
  let best: { key: string; savedAt: string; liveAt: number } | undefined
  for (const key of keys) {
    const raw = await read($, `${p.memory}/auto-handoff/${key}.json`)
    const s = raw && JSON.parse(raw)
    if (s && s.session === id && (!best || s.savedAt > best.savedAt)) best = { key, savedAt: s.savedAt, liveAt: s.liveAt }
  }
  if (!best) return 'the auto-handoff hook has saved nothing for this session'
  const at = Date.parse(best.savedAt)
  if (!(at >= since)) return 'the auto-handoff hook has not saved this turn'
  if (since && best.liveAt !== at) return 'the auto-handoff hook could not confirm the running loops and agents'
  return (await read($, `${p.memory}/auto-handoff/${best.key}.md`)).includes(`\nsavedAt: ${best.savedAt}\n`) ? '' : 'the auto-handoff file is not complete'
}
/** Someone is here or something waits: hold, the handoff stays good. */
async function held($: any): Promise<string> {
  const state = (await $.session.info()).state
  if (state?.status === 'waiting') return `waiting for you (${state.waitingFor ?? 'a question'})`
  if ((await $.prompt.read()).text.trim()) return 'there is a half-typed prompt'
  return ''
}
/** Why a clear now could lose something; empty when it is safe. */
async function unsafe($: any): Promise<string> {
  if (!isOn) return 'switched off'
  if (isMainTurn) return 'a turn is running'
  if (seq !== seqAtSave) return 'something happened after the handoff was saved'
  if ((await $.session.id()) !== sessionId) return 'the session changed'
  const hold = await held($)
  if (hold) return hold
  if (!jobs) return 'running loops and agents are not known'
  const p = await paths($)
  const gaps = lacks(await read($, p.live), marker, jobs)
  if (gaps.length) return `the handoff lacks ${gaps.join(', ')}`
  if (!(await read($, p.index)).includes('handoff-live.md')) return 'MEMORY.md does not point to handoff-live.md'
  const hook = await hookState($, Math.max(askedAt, stopAt))
  if (hook) return hook
  // Again after the awaits above: a turn may have started meanwhile.
  return isMainTurn || seq !== seqAtSave ? 'a turn started' : ''
}

/** Moves old blocks out of STATUS.md, which the next session reads in full. Never throws: the clear goes on without it. */
async function trimStatus($: any): Promise<string> {
  try {
    const file = `${await $.session.root()}/STATUS.md`
    if (!(await $.fs.exists(file))) return ''
    const r = await $.process.run(['node', `${$.plugin.root}/status-trim.ts`, file], { timeoutMs: 10_000 })
    // The script says everything on stdout; stderr also gets warnings of node itself.
    return (r.stdout || (r.exitCode === 0 ? '' : `STATUS.md not trimmed: ${r.stderr}`)).trim().slice(0, 300)
  } catch (err) {
    return `STATUS.md not trimmed: ${String(err).slice(0, 200)}`
  }
}

async function ask($: any) {
  const other = await hookState($)
  if (other) {
    retryAt = Date.now() + 60_000
    if (!hasToldOwner) tell($, `context is at ${Math.round(tokens / 1000)}k, but this session cannot be cleared safely: ${other}.`)
    hasToldOwner = true
    return
  }
  const p = await paths($)
  sessionId = await $.session.id()
  const old = await read($, p.live)
  if (old) await $.fs.write(p.prev, old)
  marker = `auto-clear ${sessionId} ${Math.random().toString(36).slice(2, 8)}`
  askedAt = Date.now()
  phase = 'asked'
  deadline = askedAt + 60_000
  seqAtAsk = seq
  isOwnPrompt = true
  status($, 'auto-clear: saving a handoff')
  const list = jobs === null ? '- not known: call CronList and ListAgents' : jobs.map(j => `- ${j.what}: ${j.id}`).join('\n') || '- none'
  const text = `The context is nearly full. Save a handoff now: this conversation will be cleared right after it, and a new one continues from the file only.
Use only Read, Write and Edit (plus CronList and ListAgents), no other tools and no agents.
1. Write ${p.live} (if it exists, Read it first with limit 200, then replace all of it). Its first line is exactly:
${marker}
Then these five headings, each with content or "none": ${HEADINGS.map(h => `"## ${h}"`).join(', ')}.
Loops: id, schedule, the full exact prompt, end condition. Agents: id, task, branch or files it owns, what to do with its result. Half-done: work in progress with paths, branches and shas. Next: the next steps in order, and decisions the user made.
These still run and their ids must all be in the file:
${list}
2. In ${p.index}, keep exactly one line that points to it, near the top: "- [Live handoff](handoff-live.md) — READ FIRST (newest)". Change no other line.
3. If STATUS.md exists in the repo root, update it briefly with Edit, never Write: correct outdated facts in place and leave every other line as it is (old blocks are archived for you).
No secrets in any file. Then answer with the one word READY.
But if you asked the user something and they have not answered yet, do none of this and answer HOLD and the open question instead.`
  $.prompt.submit({ text }).catch((err: unknown) => {
    if (phase === 'asked') fail($, `the handoff request was refused (${String(err).slice(0, 120)})`)
  })
}

async function clear($: any) {
  phase = 'clearing'
  isPending = true
  hasPassed = false
  trimmed = ''
  oldSession = sessionId
  status($, 'auto-clear: clearing')
  let said = ''
  try {
    // Queued if a turn starts first; the session.load hook below then refuses it.
    said = (await $.command.run({ command: 'clear' }))?.text ?? ''
  } catch (err) {
    said = String(err).slice(0, 200)
  }
  isPending = false
  const isSame = (await $.session.id()) === oldSession
  if (isSame || !hasPassed) {
    if (phase !== 'clearing') return // cancelled, or the user's own /clear took over
    reset($, limits.retryMs)
    if (!isSame) return // the user switched the session
    tell($, `not cleared now (${said || 'no reason given'}). Will try again later.${trimmed && ` ${trimmed}`}`)
    return
  }
  if (trimmed) tell($, `cleared; ${trimmed}`)
  isArmed = false
  fails = 0
  phase = 'resuming'
  deadline = Date.now() + 60_000
  status($, 'auto-clear: continuing from the handoff')
  const p = await paths($)
  isOwnPrompt = true
  $.command.run({ command: 'handoff', args: `Automatic clear (${marker}). Read ${p.live} first: it is the newest handoff. The old conversation: claude --resume ${oldSession}` })
    .catch((err: unknown) => lost($, String(err).slice(0, 120)))
}
function lost($: any, why: string) {
  if (phase !== 'resuming') return
  reset($, limits.retryMs)
  tell($, `cleared, but /handoff did not run (${why}). Type /handoff and name handoff-live.md. Old conversation: claude --resume ${oldSession}`)
}

async function tick($: any) {
  if (isTicking || (!isOn && phase === 'idle')) return
  isTicking = true
  try {
    const now = Date.now()
    if (phase === 'idle') {
      if (!isArmed || tokens < limits.tokens || isMainTurn || now < retryAt || seq === seqAtHold || now - lastActivity < QUIET_MS) return
      if (!(await held($)) && !isMainTurn) await ask($)
    } else if (phase === 'asked') {
      if (now > deadline && !isMainTurn && !ownTurn) fail($, 'the handoff request did not start')
    } else if (phase === 'verify') {
      const why = await unsafe($)
      const hold = why && (await held($))
      if (phase !== 'verify') return // cancelled meanwhile
      if (!why || hold) {
        phase = 'countdown'
        deadline = now + limits.windowMs
        if (!why) tell($, `handoff saved. Clearing in ${Math.round(limits.windowMs / 1000)} s. Esc at the prompt or /auto-clear cancel stops it.`)
      } else if (now > deadline) fail($, why)
    } else if (phase === 'countdown') {
      const hold = await held($)
      if (phase !== 'countdown') return // cancelled meanwhile
      if (hold) { // the full window starts again once it is gone
        deadline = now + limits.windowMs
        status($, `auto-clear: on hold, ${hold}`)
        return
      }
      if (now < deadline) return status($, `auto-clear in ${Math.ceil((deadline - now) / 1000)} s · Esc at the prompt cancels`)
      const why = await unsafe($)
      if (phase !== 'countdown') return
      if (why) fail($, why)
      else void clear($)
    } else if (phase === 'resuming' && now > deadline && !isMainTurn) lost($, 'no turn started')
  } catch (err) {
    if (phase !== 'clearing' && phase !== 'resuming') fail($, `a check failed (${String(err).slice(0, 120)})`)
  } finally {
    isTicking = false
  }
}
/** Work by others: the saved handoff is stale. */
function foreign($: any) {
  seq++
  lastActivity = Date.now()
  if (phase === 'verify' || phase === 'countdown') {
    reset($, limits.retryMs)
    $.ui.toast('auto-clear: postponed, the session is in use')
  }
}
function isPast() {
  return phase === 'resuming' || (phase === 'clearing' && hasPassed)
}
function cancel($: any) {
  if (phase === 'idle' || isPast()) return false
  reset($, 0)
  isArmed = false
  tell($, 'cancelled. "/auto-clear on" starts it again.')
  return true
}

export const register: Register = on => {
  on('session.start', async ($, e, next) => {
    const r = await next(e)
    if (!e.isInteractive || (await $.env.get('AUTO_CLEAR')) === '0') return r
    limits = {
      tokens: Number(await $.env.get('AUTO_CLEAR_TOKENS')) || limits.tokens,
      windowMs: Number(await $.env.get('AUTO_CLEAR_WINDOW_MS')) || limits.windowMs,
      retryMs: Number(await $.env.get('AUTO_CLEAR_RETRY_MS')) || limits.retryMs,
    }
    isOn = (await $.store.get('off')) !== true
    await $.command.register({ name: 'auto-clear', description: 'Automatic clear and handoff: on, off, cancel, status' })
    $.clock.every(TICK_MS, () => void tick($))
    return r
  })

  on('command.run', { command: 'auto-clear' }, async ($, e) => {
    const arg = e.args.trim()
    if (arg === 'cancel') return { text: cancel($) ? 'Cancelled.' : 'Nothing to cancel.' }
    if (arg === 'off') {
      isOn = false
      if (!isPast()) reset($, 0)
      await $.store.set('off', true)
    } else if (arg === 'on') {
      await $.store.set('off', false)
      isOn = isArmed = true
      fails = retryAt = 0
      seqAtHold = -1
    }
    return { text: `auto-clear is ${isOn ? 'on' : 'off'}${isOn && !isArmed ? ' (waits until the context was below the limit)' : ''}: ${Math.round(tokens / 1000)}k of ${limits.tokens / 1000}k tokens, ${phase}.` }
  })
  on('command.run', { command: 'clear' }, async ($, e, next) => {
    if (e.origin.kind === 'plugin') return next(e)
    isTypedClear = true
    if (!isPast()) reset($, 0)
    try {
      return await next(e)
    } finally {
      isTypedClear = false
    }
  })

  on('session.load', async ($, e, next) => {
    // Only our own pending clear: not the user's /clear, /resume or rewind.
    if (isPending && !isTypedClear && !e.id && !e.messages?.length) { // a clear comes with messages: []
      const why = await unsafe($)
      if (why || phase !== 'clearing') return { skip: `auto-clear: ${why || 'cancelled'}` }
      hasPassed = true
      trimmed = await trimStatus($) // only here: no cancel can come any more
    }
    return next(e)
  }).catch(($, e, next) => (isPending && !isTypedClear && !next.called ? { skip: 'auto-clear: its check failed' } : next(e)))

  on('session.end', ($, e, next) => {
    tokens = 0
    jobs = null
    hasToldOwner = false
    return next(e)
  })

  on('prompt.submit', ($, e, next) => {
    foreign($) // our own prompts do not come through here
    return next(e)
  })
  on('prompt.edit', ($, e, next) => {
    if (phase === 'countdown') deadline = Date.now() + limits.windowMs
    // Enter while a clear is pending raises no prompt.submit until after it, so the typing has to count.
    if (phase === 'clearing') seq++
    return next(e)
  })
  // session.stop is not raised by an Esc with no turn running, which is the normal case in the countdown.
  on('ui.key', { component: 'Prompt', key: 'escape' }, ($, e, next) => {
    if (!isMainTurn) cancel($)
    return next(e)
  })
  on('session.stop', ($, e, next) => {
    cancel($)
    return next(e)
  })
  on('turn.start', ($, e, next) => {
    if (!e.agentId) {
      isMainTurn = true
      if (isOwnPrompt && e.text.includes(marker)) {
        isOwnPrompt = false
        ownTurn = e.turnId
      } else foreign($)
    }
    return next(e)
  })
  on('classic.Stop', ($, e, next) => {
    if (!e.agent_id) {
      stopAt = Date.now()
      const crons = e.session_crons
      const tasks = e.background_tasks
      jobs = crons && tasks
        ? [...crons.map(c => ({ id: c.id, what: `loop "${c.schedule}"` })), ...tasks.map(t => ({ id: t.id, what: `${t.type} "${t.description}"` }))]
        : null
    }
    return next(e)
  })
  on('turn.complete', async ($, e, next) => {
    const r = await next(e)
    if (e.agentId) return r
    isMainTurn = false
    lastActivity = Date.now()
    if (phase === 'resuming') deadline = lastActivity + 60_000 // /handoff may have waited for this turn
    const used = (await $.session.usage()).context?.tokens // left out until a response reported it: unknown is not "below the limit"
    tokens = used ?? tokens
    if (used !== undefined && used < limits.tokens) {
      isArmed = true
      fails = 0
    }
    if (e.turnId !== ownTurn) return r
    ownTurn = ''
    if (phase === 'resuming') {
      if (e.reason === 'answer') reset($, 0)
      else lost($, `the turn ended with ${e.reason}`)
    } else if (phase === 'asked') {
      if (e.reason === 'aborted') cancel($)
      else if (e.reason !== 'answer') fail($, `the handoff turn ended with ${e.reason}`)
      else if (/\bHOLD\b/.test(e.answer)) {
        reset($, limits.retryMs)
        seqAtHold = seq
        tell($, 'not cleared: a question to you is still open. Answer it first.')
      } else if (seq !== seqAtAsk) { // a message came into the handoff turn: it may not be in the file
        reset($, limits.retryMs)
        $.ui.toast('auto-clear: postponed, the session is in use')
      }
      else {
        phase = 'verify' // the hook may need a moment to save
        seqAtSave = seq
        deadline = Date.now() + 30_000
      }
    }
    return r
  })
}

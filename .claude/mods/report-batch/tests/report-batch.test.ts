import { expect, mock, test } from 'claude-code/testing'
import { DEFAULTS, due, kindOf, pending } from '../hooks/report-batch'

const note = (id: string, summary: string, status = 'completed') => `<task-notification>\n<task-id>${id}</task-id>\n<status>${status}</status>\n<summary>${summary}</summary>\n<result>Reported.</result>\n</task-notification>`
const rep = (agent: string, more: object = {}) => JSON.stringify({ at: Date.now(), agent, task: `task of ${agent}`, status: 'ok', result: 'done', decisions: '', next: '', details: '', urgent: '', ...more })

function world($: any, on: any) {
  mock.clock(on)
  mock.env(on, {})
  const value = (v?: unknown) => ({ value: v })
  const norm = (p: string) => p.replace(/\\/g, '/').replace(/^[A-Za-z]:/, '')
  const w: any = { files: new Map<string, string>(), turns: [] as string[], id: 's1', brief: '', agents: [] as { id: string; status: string }[], commands: [] as string[],
    say: (text: string) => $.prompt.submit({ text, origin: { kind: 'task-notification' }, wait: false }),
    file: () => `/r/.claude/reports/${w.id}.jsonl`,
    add: (line: string, file = w.file()) => w.files.set(file, (w.files.get(file) ?? '') + line + '\n'),
    settle: async () => { for (let i = 0; i < 2000; i++) await Promise.resolve() } }
  on('agent.spawn', (_: any, e: any) => { w.brief = e.prompt; return { model: 'm' } })
  on('session.start', (_: any, e: any) => ({ cwd: e.cwd }))
  on('session.id', () => value(w.id))
  on('session.root', () => value('/r'))
  on('agent.list', () => value(w.agents))
  on('prompt.submit', (_: any, e: any) => { w.turns.push(e.text); return { text: e.text } })
  on('tool.call', (_: any, e: any) => { w.commands.push(e.command); return { result: '' } })
  for (const n of ['ui.status', 'ui.log']) on(n, () => value())
  on('fs.read', (_: any, e: any) => { return value(w.files.get(norm(e.path)) ?? '') })
  on('fs.write', (_: any, e: any) => { w.files.set(norm(e.path), e.text); return value() })
  on('fs.list', () => value([...w.files.keys()].map(p => ({ name: p.replace(/.*\//, ''), kind: 'file', size: 1, mtimeMs: 0 }))))
  return w
}
const start = ($: any) => $.session.start({ isInteractive: true, source: 'startup', cwd: '/r' })

test('pure rules: limits, urgent, damaged line, notification kinds', () => {
  const it = (n: number, more: object = {}, at = 1000) => pending('f', Array.from({ length: n }, (_, i) => JSON.stringify({ at, agent: `a${i}`, urgent: '', ...more })).join('\n'), 0)
  expect(due([], 9e9, 0)).toBe('')
  expect(due(it(2), 1000 + DEFAULTS.waitMs - 1, 1)).toBe('')
  expect(due(it(2), 1000 + DEFAULTS.waitMs, 1)).toBe('waited 120 s')
  expect(due(it(3), 1000, 1)).toBe('3 reports')
  expect(due(it(1), 1000, 0)).toBe('no other agent is running')
  expect(due(it(1, { urgent: 'security' }), 1000, 5)).toBe('urgent: security')
  expect(due(pending('f', '{"at":1,"agent":"a"}\n{"at":1,"age', 0), 1, 5)).toBe('damaged report line')
  expect(pending('f', 'a\nb\nc\n', 2).length).toBe(1)
  expect(kindOf(note('x1', 'Agent "b" is waiting on its own background work')).kind).toBe('waiting')
  expect(kindOf(note('x1', 'Agent "b" finished'))).toEqual({ kind: 'finished', id: 'x1' })
  expect(kindOf(note('x1', 'Agent "b" failed: API error', 'failed')).kind).toBe('other')
  expect(kindOf(note('x1', 'Background command "b" completed (exit code 0)')).kind).toBe('other')
})

test('three reports make one turn, each delivered once; waiting notices start none', async ($: any, on: any) => {
  const w = world($, on)
  await start($)
  w.agents = [{ id: 'z9', status: 'running' }]
  expect((await w.say(note('a1', 'Agent "x" is waiting on its own background work'))).drop).toMatch(/waits on its own/)
  for (const a of ['a1', 'a2']) { w.add(rep(a)); expect((await w.say(note(a, 'Agent "x" finished'))).drop).toMatch(/held/) }
  await w.settle()
  expect(w.turns.length).toBe(0)
  w.add(rep('a3'))
  await w.say(note('a3', 'Agent "x" finished'))
  await w.settle()
  expect(w.turns.length).toBe(1)
  expect(w.turns[0]).toMatch(/count="3"[\s\S]*agent a1 \(finished\)[\s\S]*agent a3/)
  expect(w.files.get(`${w.file()}.done`)).toBe('3')
  expect((await w.say(note('a3', 'Agent "x" finished'))).drop).toBe(undefined) // delivered already: a later notification is a normal one
  expect(w.turns.length).toBe(2)
})

test('a dead agent (no report) and a failure pass as normal notifications', async ($: any, on: any) => {
  const w = world($, on)
  await start($)
  w.agents = [{ id: 'z9', status: 'running' }]
  w.add(rep('a1'))
  expect((await w.say(note('dead1', 'Agent "x" finished'))).drop).toBe(undefined)
  expect((await w.say(note('a1', 'Agent "x" failed: terminated early', 'failed'))).drop).toBe(undefined)
  expect(w.turns.length).toBe(2)
})

test('an urgent report wakes at once, from the report call itself, with the shell call given file and agent', async ($: any, on: any) => {
  const w = world($, on)
  await start($)
  w.agents = [{ id: 'a1', status: 'running' }, { id: 'z9', status: 'running' }]
  w.add(rep('a1', { urgent: 'dataloss', status: 'fail' }))
  await $.tool.call({ tool: 'Bash', command: 'node tools/report.ts add --task t --result r', agentId: 'a1' })
  await w.settle()
  expect(w.commands[0]).toBe(`export TS3_REPORT_FILE='/r/.claude/reports/s1.jsonl' TS3_REPORT_AGENT='a1'; node tools/report.ts add --task t --result r`)
  expect(w.turns.length).toBe(1)
  expect(w.turns[0]).toMatch(/may still run[\s\S]*URGENT dataloss/)
  await $.agent.spawn({ prompt: 'do x', description: 'd', subagentType: 'general-purpose' })
  expect(w.brief).toMatch(/^do x\n\nReporting \(report-batch\): .*tools\/report.ts add/)
})

test('a clear with undelivered reports: they go to the new conversation, once', async ($: any, on: any) => {
  const w = world($, on)
  await start($)
  w.agents = [{ id: 'z9', status: 'running' }]
  w.add(rep('a1'))
  await w.say(note('a1', 'Agent "x" finished'))
  await w.settle()
  expect(w.turns.length).toBe(0)
  const old = w.file()
  w.id = 's2' // /clear
  w.agents = []
  w.add(rep('a2'))
  await w.say(note('a2', 'Agent "x" finished'))
  await w.settle()
  expect(w.turns.length).toBe(1)
  expect(w.turns[0]).toMatch(/count="2"[\s\S]*agent a1[\s\S]*agent a2/)
  expect([w.files.get(`${old}.done`), w.files.get(`${w.file()}.done`)]).toEqual(['1', '1'])
  await w.say(note('zz', 'Agent "x" is waiting on its own background work'))
  await w.settle()
  expect(w.turns.length).toBe(1)
})

test('after a crash: reports of a dead session and a damaged line are delivered by the next session', async ($: any, on: any) => {
  const w = world($, on)
  w.add(rep('a1'), '/r/.claude/reports/dead.jsonl')
  w.add('{"at":17,"agent":"a2","resu', '/r/.claude/reports/dead.jsonl')
  w.id = 's3'
  await start($)
  await $.tool.call({ tool: 'Bash', command: 'node tools/report.ts add', agentId: 'a9' })
  await w.settle()
  expect(w.turns.length).toBe(1)
  expect(w.turns[0]).toMatch(/damaged report line[\s\S]*agent a1[\s\S]*unreadable report line/)
  expect(w.files.get('/r/.claude/reports/dead.jsonl.done')).toBe('2')
})

import { expect, mock, test } from 'claude-code/testing'

// At the hard limit: one clear after READY without the countdown, and nothing that came in between is lost.
async function play($: any, on: any, o: { tokens?: number; noDisk?: boolean; during?: (x: any) => Promise<unknown>; after?: (x: any) => Promise<unknown>; questions?: string }) {
  const clock = mock.clock(on)
  mock.store(on)
  mock.env(on, {})
  const files = new Map([['/p/memory/MEMORY.md', '- [Live](handoff-live.md)\n']])
  const norm = (p: string) => p.replace(/\\/g, '/').replace(/^[A-Za-z]:/, '')
  const value = (v?: unknown) => ({ value: v })
  const saved = () => {
    const at = new Date().toISOString()
    files.set('/p/memory/auto-handoff.md', `- session s1 pid 1 savedAt ${at}: auto-handoff/1-1.md (0 loops)\n`)
    files.set('/p/memory/auto-handoff/1-1.json', JSON.stringify({ session: 's1', savedAt: at, liveAt: Date.parse(at), loops: [] }))
    files.set('/p/memory/auto-handoff/1-1.md', `x\nsavedAt: ${at}\n`)
  }
  const sent: any[] = []
  const entered: string[] = []
  const x = { $, sent, entered, files, handoff: '', args: '', draft: '', clears: 0, say: (text: string, kind = 'composer', more = {}) => $.prompt.submit({ text, origin: { kind }, wait: false, ...more }) }
  let id = 's1'
  on('session.start', (_: any, e: any) => ({ cwd: e.cwd }))
  on('session.info', () => value({ transcriptPath: '/p/s1.jsonl' }))
  on('session.id', () => value(id))
  on('session.root', () => value('/r'))
  on('session.usage', () => value({ context: { tokens: o.tokens ?? 190_000 } }))
  on('session.load', () => ({ skip: 'bottom' }))
  on('classic.Stop', () => ({}))
  on('prompt.read', () => value({ text: x.draft }))
  on('prompt.submit', (_: any, e: any) => { (e.origin?.kind === 'plugin' || !e.origin ? sent : entered).push(e.origin?.kind === 'plugin' || !e.origin ? e : e.text); return { text: e.text } })
  on('turn.start', (_: any, e: any) => ({ turnId: e.turnId }))
  on('turn.complete', () => ({ text: '' }))
  for (const n of ['command.register', 'ui.toast', 'ui.log', 'ui.status']) on(n, () => value())
  on('fs.exists', (_: any, e: any) => value(files.has(norm(e.path))))
  on('fs.read', (_: any, e: any) => value(files.get(norm(e.path))))
  on('fs.write', (_: any, e: any) => { if (o.noDisk && e.path.includes('held-')) throw new Error('disk'); files.set(norm(e.path), e.text); return value() })
  on('fs.rename', (_: any, e: any) => { files.set(norm(e.to), files.get(norm(e.from))!); files.delete(norm(e.from)); return value() })
  on('command.run', { command: 'handoff' }, (_: any, e: any) => { x.args = e.args; return { text: '' } })
  on('command.run', { command: 'clear' }, async () => {
    const r = await $.session.load({ messages: [] })
    if (r.skip !== 'bottom') return { text: r.skip }
    x.handoff = files.get('/p/memory/handoff-live.md')!
    x.clears++
    id = 's2'
    return { text: '' }
  })
  saved()
  await $.session.start({ isInteractive: true, source: 'startup', cwd: '/p' })
  await $.classic.Stop({ stop_hook_active: false, session_crons: [], background_tasks: [] })
  await $.turn.complete({ turnId: 't1', reason: 'answer', answer: 'x' })
  for (const end = Date.now() + 5100; Date.now() < end;); // the mod reads Date.now() itself
  await clock.advance(1000)
  const ask = sent[0].text
  await $.turn.start({ turnId: 't2', text: ask })
  await o.during?.(x)
  files.set('/p/memory/handoff-live.md', `${/auto-clear s1 \w+/.exec(ask)![0]}\n\n## Loops\nnone\n\n## Agents\nnone\n\n## Open questions\n${o.questions ?? 'none'}\n\n## Half-done\nnone\n\n## Next\nwait\n`)
  await $.classic.Stop({ stop_hook_active: false, session_crons: [], background_tasks: [] })
  saved()
  await $.turn.complete({ turnId: 't2', reason: 'answer', answer: 'READY' })
  await o.after?.(x)
  await clock.advance(3000)
  if (x.clears) {
    await $.turn.start({ turnId: 't3', text: x.args })
    await $.turn.complete({ turnId: 't3', reason: 'answer', answer: 'ok' })
    await clock.advance(1000)
  }
  return x
}
const slow = { timeoutMs: 20_000 }
const words = 'Use  plan B,\nnot "A" $1'
const report = '<task-notification>agent77 done: 42</task-notification>'
test('over the hard limit: clears at once, the messages and reports reach the new conversation word for word', slow, async ($: any, on: any) => {
  const x = await play($, on, { during: x => x.say(words), after: x => x.say(report, 'task-notification') })
  expect(x.clears).toBe(1)
  expect(x.entered).toEqual([])
  expect(x.handoff.includes(words) && x.handoff.includes(report)).toBe(true)
  expect(x.sent.slice(1).map((e: any) => e.text)).toEqual([words, report])
})
test('below the hard limit: a report still postpones, and the countdown stays', slow, async ($: any, on: any) => {
  const x = await play($, on, { tokens: 150_000, after: x => x.say(report, 'task-notification') })
  expect([x.clears, x.entered.length]).toEqual([0, 1])
})
test('a message that cannot be kept on disk enters the old conversation, no clear', slow, async ($: any, on: any) => {
  const x = await play($, on, { noDisk: true, after: x => x.say(words) })
  expect([x.clears, x.entered]).toEqual([0, [words]])
  expect(x.files.get('/p/auto-clear/attempts.json')!.includes('"postponed"')).toBe(true)
})
test('a picture cannot be sent again: no clear', slow, async ($: any, on: any) => {
  const x = await play($, on, { after: x => x.say(words, 'composer', { attachments: [{ type: 'image' }] }) })
  expect([x.clears, x.entered]).toEqual([0, [words]])
})
test('never while a turn runs', slow, async ($: any, on: any) => {
  expect((await play($, on, { after: x => x.$.turn.start({ turnId: 't9', text: 'other' }) })).clears).toBe(0)
})
test('a half-typed prompt holds the clear', slow, async ($: any, on: any) => {
  expect((await play($, on, { after: async x => { x.draft = 'half' } })).clears).toBe(0)
})
test('an open question is asked again; the status command does not postpone', slow, async ($: any, on: any) => {
  const x = await play($, on, { questions: 'Tea or coffee?', after: x => x.$.command.run({ command: 'auto-clear', args: 'status', origin: { kind: 'composer' } }) })
  expect([x.clears, x.args.includes('Tea or coffee?')]).toEqual([1, true])
})

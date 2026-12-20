import { expect, mock, test } from 'claude-code/testing'

// Seen live 2026-12-20: after a postponed attempt the user typed /clear, and the next request landed in the new, empty conversation.
const at = '2026-12-20T09:10:33.000Z'
const files = new Map([
  ['/p/memory/auto-handoff.md', `- session s1 pid 1 savedAt ${at}: auto-handoff/1-1.md (0 loops)\n`],
  ['/p/memory/auto-handoff/1-1.json', JSON.stringify({ session: 's1', savedAt: at, liveAt: Date.parse(at), loops: [] })],
  ['/p/memory/auto-handoff/1-1.md', `x\nsavedAt: ${at}\n`],
])
const norm = (p: string) => p.replace(/\\/g, '/').replace(/^[A-Za-z]:/, '')

async function play($: any, on: any, isTyped: boolean) {
  const clock = mock.clock(on)
  mock.store(on)
  mock.env(on, {})
  const asked: string[] = []
  const value = (v?: unknown) => ({ value: v })
  on('session.start', (_: any, e: any) => ({ cwd: e.cwd }))
  on('session.info', () => value({ transcriptPath: '/p/s1.jsonl' }))
  on('session.id', () => value('s1'))
  on('session.usage', () => value({ context: { tokens: 155_042 } }))
  on('prompt.read', () => value({ text: '' }))
  on('prompt.submit', (_: any, e: any) => { asked.push(e.text); return { text: e.text } })
  for (const n of ['command.register', 'ui.toast', 'ui.log', 'ui.status']) on(n, () => value())
  on('fs.exists', (_: any, e: any) => value(files.has(norm(e.path))))
  on('fs.read', (_: any, e: any) => value(files.get(norm(e.path))))
  on('fs.write', (_: any, e: any) => { files.set(norm(e.path), e.text); return value() })
  on('fs.rename', (_: any, e: any) => { files.set(norm(e.to), files.get(norm(e.from))!); files.delete(norm(e.from)); return value() })
  on('turn.complete', () => ({ text: '' }))
  // The old conversation is still there while the SessionEnd hooks run.
  on('command.run', { command: 'clear' }, async () => { await clock.advance(3000); return { text: '' } })
  await $.session.start({ isInteractive: true, source: 'startup', cwd: '/p' })
  await $.turn.complete({ turnId: 't1', reason: 'answer', answer: 'x' })
  const end = Date.now() + 5100 // the mod reads Date.now() itself, which no mock moves: wait out its quiet time
  while (Date.now() < end);
  if (isTyped) await $.command.run({ command: 'clear', args: '', origin: { kind: 'user' } })
  else await clock.advance(3000)
  return asked
}
test('over the limit and quiet: the handoff is requested', { timeoutMs: 20_000 }, async ($, on) => {
  expect((await play($, on, false)).length).toBe(1)
})
test('no request while the /clear of the user runs', { timeoutMs: 20_000 }, async ($, on) => {
  expect(await play($, on, true)).toEqual([])
})

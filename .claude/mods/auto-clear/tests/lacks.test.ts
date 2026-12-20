import { expect, test } from 'claude-code/testing'
import { lacks } from '../hooks/auto-clear'

const full = (over: Record<string, string> = {}) => `auto-clear s1 abc\n` + ['Loops', 'Agents', 'Open questions', 'Half-done', 'Next']
  .map(h => `## ${h}\n${over[h] ?? 'none'}\n`).join('')
const jobs = [{ id: 'c1', what: 'loop' }]

test('a handoff is complete only with marker, sections and live ids', () => {
  expect(lacks(full({ Loops: 'c1 every hour' }), 'auto-clear s1 abc', jobs)).toEqual([])
  expect(lacks(full(), 'auto-clear s1 abc', jobs)).toEqual(['loop c1'])
  expect(lacks(full(), 'auto-clear s1 xyz', [])).toEqual(['the marker line of this session'])
  expect(lacks(full({ Next: ' ' }), 'auto-clear s1 abc', [])).toEqual(['section "Next"'])
  expect(lacks('', 'm', []).length).toBe(6)
})

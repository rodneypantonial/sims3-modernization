// Logs Claude plan usage to docs/ai-usage.md and prints budget status.
// Source: ~/.claude/usage-latest.json, written by the user's Claude Code status line from its `rate_limits` input.
// Usage: node tools/ai-usage.ts [lane] [item...]   (no args: print only, nothing logged)
import { readFileSync, appendFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { join } from 'node:path';

const BUDGET: Record<string, number> = { G: 30, M: 30, H: 50 }; // % per window; G and M share 30; 20% kept outside the project
const STOP_AT = 80;

let u: any;
try {
  u = JSON.parse(readFileSync(join(homedir(), '.claude', 'usage-latest.json'), 'utf8'));
} catch {
  console.error('No ~/.claude/usage-latest.json yet: the status line writes it after the first reply of a session.');
  process.exit(1);
}

const pht = (d: Date) => new Date(d.getTime() + 8 * 3600e3).toISOString().slice(0, 16).replace('T', ' ');
const win = (k: string) => {
  const w = u.rate_limits?.[k];
  if (w?.used_percentage == null) return '-';
  return `${Math.round(w.used_percentage)}%` + (w.resets_at ? ` (reset ${pht(new Date(w.resets_at * 1000)).slice(11)} PHT)` : '');
};
const worst = Math.max(...['five_hour', 'seven_day'].map(k => u.rate_limits?.[k]?.used_percentage ?? 0)); // the weekly window usually binds
const ageMin = Math.round((Date.now() - Date.parse(u.at)) / 60000);

console.log(`5h ${win('five_hour')} | 7d ${win('seven_day')} | read ${ageMin} min ago`);
if (worst >= STOP_AT) console.log(`STOP: ${Math.round(worst)}% >= ${STOP_AT}% (project share used)`);

const [lane, ...item] = process.argv.slice(2);
if (lane) {
  const L = lane.toUpperCase();
  if (!(L in BUDGET)) { console.error(`lane must be G, M or H`); process.exit(1); }
  const [date, time] = pht(new Date(u.at)).split(' ');
  appendFileSync('docs/ai-usage.md', `| ${date} | ${time} | 5h ${win('five_hour').split(' ')[0]}, 7d ${win('seven_day').split(' ')[0]} | ${L} | ${item.join(' ')} | |\n`);
  console.log(`logged: lane ${L} (budget ${BUDGET[L]}%), ${item.join(' ')}`);
}

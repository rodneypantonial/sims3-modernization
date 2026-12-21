// Which changed core files need a mutant run, and which of them go to Duet (rules-to-code L6, decision 9).
//   node tools/harness/mutation-plan.ts --branch <b> [--base master] [--json] [--post]   after a lane gate PASS
//   node tools/harness/mutation-plan.ts --self-check
// Candidate = changed core file (gate-check isCore) of the branch with `// mutant:` lines and no valid record (local or the dev `records/mutation` store).
// NEAR (likely to change again, a record would be thrown away; run later by the merger) when its latest commit is younger than 2 h, or the branch has
// no gate stamp for its head. Everything else is FAR: its record stays valid at fold, so Duet runs it now.
// shortcut: a pending fix-ledger row on the branch (`propagate.ts status`) and the live chain's feature map (L5a) are not read; branch age + gate stamp only. Upgrade with L5a.
// --post puts ONE marker comment on dev PR #3: <!-- ts3-mutation-request sha=<sha12> files=a,b -->  (skipped when that sha already has one).
// Duet takes it, checks the sha out in its own worktree and runs: TS3_SELFTEST_FULL=1 node tools/harness/gate-check.ts --run-mutants-missing --branch <b>
// (records are published to the store; the merger's gate reads them there). Poller wiring of the take step: docs/1043 (open).
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';
import { listComments, postComment } from '../ci/ci-common.ts';
import { isCore, mainRoot } from './gate-check.ts';
import { fetchStore, inputsHash, readStored, recordStale } from './mutation-store.ts';
import { parseMutants } from './run-mutants.ts';

export const NEAR_MIN = 120;
export const PR = { repo: 'rodneypantonial/sims3-modernization-dev', pr: 3 };
export type Cand = { file: string; blob: string; zone: 'near' | 'far'; why: string };
// mutant: ["young commit is far", "ageMin < NEAR_MIN", "false"]
// mutant: ["ungated branch is far", "if (!gated)", "if (false)"]
export function zoneOf(ageMin: number, gated: boolean): { zone: 'near' | 'far'; why: string } {
  if (!gated) return { zone: 'near', why: 'no gate stamp for the branch head yet (still being written)' };
  if (ageMin < NEAR_MIN) return { zone: 'near', why: `commit ${Math.round(ageMin)} min old (< ${NEAR_MIN})` };
  return { zone: 'far', why: `stable ${Math.round(ageMin)} min, gated` };
}
// mutant: ["marker without sha", "sha=${sha.slice(0, 12)}", "sha="]
export const marker = (sha: string, files: string[]) => `<!-- ts3-mutation-request sha=${sha.slice(0, 12)} files=${files.join(',')} -->`;
export const parseMarkers = (body: string) => [...body.matchAll(/<!-- ts3-mutation-request sha=([0-9a-f]{12}) files=([^ >]+) -->/g)].map(m => ({ sha: m[1], files: m[2].split(',') }));

const git = (root: string, ...a: string[]) => execFileSync('git', ['-C', root, ...a], { encoding: 'utf8', windowsHide: true, maxBuffer: 1 << 26 }).trim();
export function plan(root: string, branch: string, base = 'master', now = Date.now()): { sha: string; cands: Cand[] } {
  const main = mainRoot(root), sha = git(root, 'rev-parse', branch);
  let gated = false; try { gated = JSON.parse(readFileSync(join(main, 'probe-out', 'gate', `${branch.replace(/[\\/]/g, '__')}.json`), 'utf8')).sha === sha; } catch { /* no stamp */ }
  const files = git(root, 'diff', '--name-status', '-M', `${base}...${branch}`).split('\n').filter(Boolean).map(l => l.split('\t')).filter(p => !p[0].startsWith('D')).map(p => p[p.length - 1]).filter(isCore);
  const wt = (() => { for (const b of git(root, 'worktree', 'list', '--porcelain').split(/\n\n/)) if (b.includes(`branch refs/heads/${branch}`)) return /^worktree (.+)$/m.exec(b)?.[1]; })();
  fetchStore(root);
  const cands: Cand[] = [];
  for (const file of files) {
    const src = git(root, 'show', `${branch}:${file}`);
    if (!parseMutants(src).mutants.length) continue;
    const blob = git(root, 'rev-parse', `${branch}:${file}`), p = join(main, 'probe-out', 'mutation', `${blob}.json`);
    let rec = readStored(root, blob); try { rec = JSON.parse(readFileSync(p, 'utf8')); } catch { /* store only */ }
    if (rec && !recordStale(rec, src, wt ? inputsHash(wt, file) : undefined)) continue;
    cands.push({ file, blob, ...zoneOf((now - Number(git(root, 'log', '-1', '--format=%ct', branch, '--', file)) * 1000) / 60000, gated) });
  }
  return { sha, cands };
}

async function main() {
  const { values: v } = parseArgs({ options: { branch: { type: 'string' }, base: { type: 'string' }, json: { type: 'boolean' }, post: { type: 'boolean' }, 'self-check': { type: 'boolean' } } });
  if (v['self-check']) return selfCheck();
  if (!v.branch) { console.error('usage: mutation-plan.ts --branch <b> [--base master] [--json] [--post] | --self-check'); process.exit(2); }
  const root = process.cwd(), { sha, cands } = plan(root, v.branch, v.base ?? 'master'), far = cands.filter(c => c.zone === 'far').map(c => c.file);
  if (v.json) console.log(JSON.stringify({ branch: v.branch, sha, cands, far }, null, 1));
  else { for (const c of cands) console.log(`${c.zone.toUpperCase().padEnd(4)} ${c.file}  ${c.why}`); console.log(`${cands.length} candidate(s), ${far.length} far; ${far.length ? marker(sha, far) : 'nothing for Duet'}`); }
  if (v.post && far.length) {
    const tok = process.env.PERSONAL_GITHUB_TOKEN ?? '', have = await listComments(PR.repo, PR.pr, tok);
    if (!have.ok) { console.error('mutation-plan: PR #3 not readable; nothing posted'); process.exit(1); }
    if (have.comments.some(c => parseMarkers(c.body).some(m => m.sha === sha.slice(0, 12)))) console.log('already requested for this sha');
    else console.log((await postComment(PR.repo, PR.pr, `${marker(sha, far)}\nMutant runs wanted for ${v.branch}: ${far.join(', ')}`, tok)).ok ? 'request posted on PR #3' : 'post failed');
  }
}

function selfCheck() {
  const ok = (c: boolean, w: string) => { if (!c) { console.error(`self-check FAILED: ${w}`); process.exit(1); } };
  ok(zoneOf(30, true).zone === 'near' && zoneOf(500, true).zone === 'far' && zoneOf(500, false).zone === 'near' && zoneOf(120, true).zone === 'far', 'zones: young = near, old gated = far, ungated = near, boundary far');
  const m = marker('0123456789abcdef0123', ['tools/a.ts', 'tools/b.ts']);
  ok(m === '<!-- ts3-mutation-request sha=0123456789ab files=tools/a.ts,tools/b.ts -->', 'marker text');
  const p = parseMarkers(`text\n${m}\nmore`); ok(p.length === 1 && p[0].sha === '0123456789ab' && p[0].files.join() === 'tools/a.ts,tools/b.ts', 'marker round trip');
  ok(!parseMarkers('<!-- ts3-mutation-request sha=xyz files=a -->').length, 'bad sha not a request');
  ok(isCore('tools/harness/x.ts'), 'isCore reused from gate-check');
  console.log('mutation-plan self-check ok');
}
if (process.argv[1] && resolve(process.argv[1]) === resolve(fileURLToPath(import.meta.url))) main();

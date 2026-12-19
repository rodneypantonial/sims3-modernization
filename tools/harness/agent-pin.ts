// The ts3agent package a queue job is pinned to (queue.ts agentPackage / --agent-package, docs/handoff/agent-package-pin-1219.md).
//   node tools/harness/agent-pin.ts --self-check
import assert from 'node:assert/strict';

// --agent-package (night-plan.ts passes the chain's agent): an explicit pin on every job that names none
export function pinJobs(jobs: { agentPackage?: string }[], agent: string, exists: (p: string) => boolean): void {
  if (!/^ts3agent\.package(\.[\w.-]+)?$/.test(agent.replace(/\\/g, '/').split('/').pop()!)) throw new Error(`--agent-package ${agent}: not a ts3agent.package file name`);
  if (!exists(agent)) throw new Error(`--agent-package ${agent}: missing`);
  for (const j of jobs) j.agentPackage ??= agent;
}

async function selfCheck() {
  const jobs: { agentPackage?: string }[] = [{ agentPackage: 'game-copy/ts3agent.package.own' }, {}];
  pinJobs(jobs, 'C:\\wt\\game-copy\\ts3agent.package.x1', () => true);
  assert.deepEqual(jobs.map(j => j.agentPackage), ['game-copy/ts3agent.package.own', 'C:\\wt\\game-copy\\ts3agent.package.x1'], 'own pin kept, the rest get the option');
  assert.throws(() => pinJobs([{}], 'game-copy/ts3agent.package.x1', () => false), /missing/);
  assert.throws(() => pinJobs([{}], 'game-copy/ts3fixes.package.x1', () => true), /not a ts3agent\.package/);
}

if (import.meta.main) {
  if (!process.argv.includes('--self-check')) { console.log('node tools/harness/agent-pin.ts --self-check'); process.exit(2); }
  await selfCheck();
  console.log('agent-pin self-check OK');
}

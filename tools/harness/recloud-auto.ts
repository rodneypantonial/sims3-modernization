// docs/416: the in-play re-cloud trigger re-clouds lots on its own; a job that does not test it runs with it off (job key
// recloudAuto: true or a "recloud-auto:" harness step anywhere in the job's run turns it on). null = no ts3fixes in the job
// Own module: queue.ts is an entry script, the audit (audit/dead-switch.ts) imports this from here.
export function recloudAutoFor(j: { recloudAuto?: true; run?: unknown }, noOurs: boolean): boolean | null {
  if (noOurs) return null;
  return j.recloudAuto === true || JSON.stringify(j.run ?? {}).includes('recloud-auto:');
}

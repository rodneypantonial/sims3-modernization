// docs/416: the in-play re-cloud trigger re-clouds lots on its own; a job that does not test it runs with it off. On: job key
// recloudAuto: true, or a "recloud-auto:" string in the job's run or in its repros' steps. offOnPurpose.cloudedrecloudauto with a
// reason (job or queue key) keeps it off although the steps use recloud-auto: verbs. null = no ts3fixes in the job
// Own module: queue.ts is an entry script, the audit (audit/dead-switch.ts) imports this from here.
// mutant: ["repro steps ignored","[j.run ?? {}, steps]","[j.run ?? {}]"]
// mutant: ["offOnPurpose ignored","return false;","{}"]
// mutant: ["queue reason ignored","...queueWhy, ",""]
// mutant: ["job key ignored","if (j.recloudAuto === true) return true;",""]
type Why = Record<string, string> | undefined;
export function recloudAutoFor(j: { recloudAuto?: true; run?: unknown; offOnPurpose?: Why }, noOurs: boolean, steps: unknown[] = [], queueWhy?: Why): boolean | null {
  if (noOurs) return null;
  if (j.recloudAuto === true) return true;
  if ({ ...queueWhy, ...j.offOnPurpose }.cloudedrecloudauto) return false;
  return JSON.stringify([j.run ?? {}, steps]).includes('recloud-auto:');
}

if (process.argv.includes('--self-check') && /recloud-auto\.ts$/.test(process.argv[1] ?? '')) {
  const { default: assert } = await import('node:assert/strict');
  assert.equal(recloudAutoFor({}, false), false); assert.equal(recloudAutoFor({ recloudAuto: true }, false), true);
  assert.equal(recloudAutoFor({ run: { x: 'recloud-auto:now' } }, false), true); assert.equal(recloudAutoFor({ recloudAuto: true }, true), null);
  const st = [{ cmd: 'x', args: ['recloud-auto:status'] }], why = { cloudedrecloudauto: 'forced ops only' };
  assert.equal(recloudAutoFor({}, false, st), true, 'a repro step'); assert.equal(recloudAutoFor({}, false, [{ cmd: 'x' }]), false);
  assert.equal(recloudAutoFor({ offOnPurpose: why }, false, st), false); assert.equal(recloudAutoFor({}, false, st, why), false, 'queue key');
  assert.equal(recloudAutoFor({ offOnPurpose: { cloudedrecloudauto: '' } }, false, st), true, 'empty reason');
  assert.equal(recloudAutoFor({ recloudAuto: true, offOnPurpose: why }, false, st), true);
  console.log('recloud-auto self-check ok');
}

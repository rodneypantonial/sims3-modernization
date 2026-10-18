// Report of a [RouteSnap] Enabled=1 Mode=0 run (docs/94 §5 phase P3, ts3native 0.26.0, counters v47): images audited and
// mismatches per input, cut and audit cost, image memory, door channel, and the gate G3 verdict for this world.
//   node tools/harness/snap-audit-report.ts probe-out/queue/<queue>-<date>-<job>-native.json [--log <ts3native.log>] [--minutes 10]
//   node tools/harness/snap-audit-report.ts --self-check
// Counts are after - before (the profile window); memory and the ready bits are taken from `after`. With --log the first
// "snap audit MISMATCH" lines (input, key, offset, live object) are listed per input.
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import assert from 'node:assert/strict';

type Counters = Record<string, number>;
export const INPUTS = ['R', 'Gcore', 'Gtiles', 'bnm', 'grid', 'blend', 'tune', 'lots'];
const SKIPS = ['async job busy', 'no world / planner', 'lock failed'];
const DOOR = ['messages', 'lots filled', 'doors', 'invalidations', 'protocol errors'];
export type Gate = { name: string; value: string; verdict: 'PASS' | 'FAIL' | 'OPEN' };

export function mismatchLines(log: string) {
  const by: Record<string, string[]> = {};
  for (const l of log.split(/\r?\n/)) {
    const m = l.match(/snap audit MISMATCH (\S+) (.*)$/);
    if (m) (by[m[1]] ??= []).push(m[2]);
  }
  return by;
}

export function report(before: Counters, after: Counters, minutes: number, log = '') {
  const d = (k: string) => (after[k] ?? 0) - (before[k] ?? 0);
  const a = (k: string) => after[k] ?? 0;
  const lines: string[] = [];
  const out = (s: string) => lines.push(s);
  const ready = a('spReady');
  out(`spReady ${ready} (images ${ready & 1 ? 'on' : 'off'}, shared P1 sites ${ready & 2 ? 'y' : 'n'}, door channel ${ready & 4 ? 'y' : 'n'}); ` +
    `mode ${a('spMode')}; cap switch-off ${a('spCapOff')}; P1 sites ${a('snHooks')} own, ${a('snShared')} shared, ${a('snSkipped')} skipped`);
  const cuts = d('spCuts'), secs = minutes * 60;
  out(`Cuts ${cuts} (${(cuts / secs).toFixed(2)}/s); skipped: ${SKIPS.map((s, i) => `${s} ${d(`spCutSkip_${i}`)}`).join(', ')}; ` +
    `epochs ${d('spEpochs')}, full builds ${d('spFullBuilds')}; pending updates at the cut ${d('spPendingAtCut')}, deferred flushes ${d('spDeferredAtCut')}`);
  const cutMsPerS = d('spCutUs') / 1000 / secs, auditMsPerS = d('spAuditUs') / 1000 / secs;
  out(`Cut cost ${cutMsPerS.toFixed(3)} ms/s (max ${(a('spCutMaxUs') / 1000).toFixed(1)} ms); audit cost ${auditMsPerS.toFixed(3)} ms/s ` +
    `(max ${(a('spAuditMaxUs') / 1000).toFixed(1)} ms)`);
  out(`Images: ${a('spImgLive')} live in ${a('spVersionsLive')} version(s), ${(a('spKB') / 1024).toFixed(1)} MB now, max ${(a('spKBMax') / 1024).toFixed(1)} MB; ` +
    `${a('spLots')} lots, ${a('spTiles')} tiles; faults ${d('spFaults')}, dirty-set overflows ${d('spDirtyOver')}, key map full ${d('spKeyMapFull')}`);
  out(`\nPer input: rebuilt / audited / mismatches`);
  let audits = 0, mis = 0;
  const misBy = mismatchLines(log);
  INPUTS.forEach((n, i) => {
    const c = d(`spCopies_${i}`), au = d(`spAudits_${i}`), m = d(`spMis_${i}`);
    audits += au, mis += m;
    out(`  ${n.padEnd(7)} ${String(c).padStart(8)} / ${String(au).padStart(8)} / ${m}`);
    for (const l of (misBy[n] ?? []).slice(0, 5)) out(`      ${l}`);
  });
  out(`Door channel: ${DOOR.map((s, i) => `${s} ${d(`spDoor_${i}`)}`).join(', ')}`);

  // G3 (docs/94 §5) for this world: 0 mismatches in every input, cut cost <= 2 ms/s, memory <= 64 MB, enough audits
  const gates: Gate[] = [];
  gates.push({ name: 'build on', value: ready & 1 ? 'images on' : a('spCapOff') ? 'switched off at CapMB' : 'not running', verdict: ready & 1 ? 'PASS' : 'FAIL' });
  gates.push({ name: 'mismatches', value: `${mis} in ${audits} image audits`, verdict: mis ? 'FAIL' : 'PASS' });
  // lots are audited only when a per-lot strategy carries images (docs/94 §11; live default none)
  const missing = INPUTS.filter((n, i) => n !== 'lots' && !d(`spAudits_${i}`));
  gates.push({ name: 'audits', value: missing.length ? `none for ${missing.join(', ')}` : `${audits} (>= 5000 needed)`,
    verdict: missing.length ? 'FAIL' : audits >= 5000 ? 'PASS' : 'OPEN' });
  gates.push({ name: 'cut cost', value: `${cutMsPerS.toFixed(3)} ms/s (<= 2)`, verdict: cutMsPerS <= 2 ? 'PASS' : 'FAIL' });
  gates.push({ name: 'memory', value: `${(a('spKBMax') / 1024).toFixed(1)} MB (<= 64)`, verdict: a('spKBMax') <= 64 * 1024 ? 'PASS' : 'FAIL' });
  gates.push({ name: 'faults', value: `${d('spFaults')} image builds stopped`, verdict: d('spFaults') ? 'OPEN' : 'PASS' });
  const g3 = gates.some(g => g.verdict === 'FAIL') ? 'FAIL' : gates.some(g => g.verdict === 'OPEN') ? 'OPEN' : 'PASS';
  out(`\nG3 (this world): ${g3}`);
  for (const g of gates) out(`  ${g.verdict.padEnd(4)} ${g.name}: ${g.value}`);
  return { lines, gates, g3 };
}

function selfCheck() {
  const ok: Counters = { version: 47, spReady: 7, spCuts: 2400, spCutUs: 600000, spAuditUs: 3000000, spKBMax: 20000, spKB: 19000,
    snShared: 9, snHooks: 23 };
  INPUTS.forEach((_, i) => { ok[`spAudits_${i}`] = 1000; ok[`spCopies_${i}`] = 10; });
  let r = report({}, ok, 10);
  assert.equal(r.g3, 'PASS');
  assert.match(r.lines.join('\n'), /Cut cost 1\.000 ms\/s/);
  // a mismatch with its log line; an input never audited; too few audits; cost and memory over
  const log = 'x\r\nsnap audit MISMATCH lots key 0x0000000000000123: image 400 bytes, live 400, first difference at +0x2C\r\n';
  r = report({}, { ...ok, spMis_7: 1 }, 10, log);
  assert.equal(r.g3, 'FAIL');
  assert.match(r.lines.join('\n'), /lots\s+10 \/\s+1000 \/ 1\n\s+key 0x0000000000000123: image 400 bytes/);
  r = report({}, { ...ok, spAudits_5: 0 }, 10);
  assert.equal(r.gates.find(g => g.name === 'audits')!.verdict, 'FAIL');
  assert.equal(report({}, { ...ok, spAudits_7: 0 }, 10).g3, 'PASS');  // no lot strategy: no lot audits needed
  const few: Counters = { ...ok };
  INPUTS.forEach((_, i) => { few[`spAudits_${i}`] = 10; });
  assert.equal(report({}, few, 10).g3, 'OPEN');
  r = report({}, { ...ok, spCutUs: 2000000, spKBMax: 70000 }, 10);
  assert.equal(r.gates.find(g => g.name === 'cut cost')!.verdict, 'FAIL');
  assert.equal(r.gates.find(g => g.name === 'memory')!.verdict, 'FAIL');
  assert.equal(report({}, { ...ok, spReady: 0, spCapOff: 1 }, 10).gates[0].value, 'switched off at CapMB');
  // the window: before is subtracted
  assert.equal(report({ spMis_0: 3 }, { ...ok, spMis_0: 3 }, 10).g3, 'PASS');
  console.log('snap-audit-report self-check ok');
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  const args = process.argv.slice(2);
  if (args.includes('--self-check')) selfCheck();
  else if (!args.length || args[0].startsWith('--')) {
    console.log('usage: node tools/harness/snap-audit-report.ts <...-native.json> [--log <ts3native.log>] [--minutes 10] | --self-check');
    process.exitCode = 2;
  } else {
    const { before, after } = JSON.parse(readFileSync(args[0], 'utf8')) as { before: Counters; after: Counters };
    if ((after?.version ?? 0) < 47) throw new Error(`counters v${after?.version} < 47: not a [RouteSnap] P3 build`);
    const opt = (k: string) => { const i = args.indexOf(k); return i >= 0 ? args[i + 1] : undefined; };
    const logPath = opt('--log');
    console.log(report(before ?? {}, after, Number(opt('--minutes') ?? 10), logPath ? readFileSync(logPath, 'utf8') : '').lines.join('\n'));
  }
}

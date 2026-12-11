// Preloaded (node --import) into every `pure` self-check by tools/selftest-all.ts: prints a SELFTEST-CLOCK line on stderr at the
// first clock use, so the runner marks the test RED ("pure test used the clock"). Checked by tools/selftest-lock.ts --self-check.
const hit = (api) => { const at = (new Error().stack ?? '').split('\n')[3]?.trim() ?? '?'; process.stderr.write(`SELFTEST-CLOCK: pure test used the clock: ${api} at ${at}\n`); };
const wrap = (o, k, name, guard = () => true) => { const f = o[k]; o[k] = function (...a) { if (guard(a)) hit(name); return f.apply(this, a); }; Object.assign(o[k], f); };
wrap(Date, 'now', 'Date.now');
wrap(performance, 'now', 'performance.now');
wrap(process, 'hrtime', 'process.hrtime');
wrap(process.hrtime, 'bigint', 'process.hrtime.bigint');
for (const k of ['setTimeout', 'setInterval']) wrap(globalThis, k, k, a => Number(a[1]) > 0);

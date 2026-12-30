# Handoff: audit-logmatch-1231

Done: test-audit rule 101 `log-match-none` (commit 7ce4600932). Scan reported to the coordinator.
Not pushed, no gate, no selftest-all (gate and game run active).

Not started: coordinator's `tools/harness/verdict.ts` change. Auditor proposal, untested, before line 181:

    const real = failLines.filter(l => !HOLLOW_LINE.test(l) && !EXPLAINED.test(l));
    if (hollowLine && /^SOFT FAIL /.test(hollowLine) && real.length) return mk('FAIL', real.join('; '));

Self-checks: soft HOLLOW + hard FAIL, soft HOLLOW + soft FAIL, soft HOLLOW alone. Hard HOLLOW rows must not change.

# pw-review-managed-0101 (branch bugfix/pw-review-managed-0101, from caa561a5cf)

All three review findings match the code; fixed, one commit each.
- B1 CloudedRecloudNpcCancel.cs: RtNcRoom reads no Sim at all (gone Sim's entry ends with its cooldown), a purge that leaves the table full is not repeated for 1 s; the send loops look each Sim up once.
- B2 CloudedRecloud.cs RcStaticsSteps only: RcStaticFields(kSliceBudgetUs) until non-null. RcBuildStatics (one-call) drains it as before.
- B4 RecloudCore.TrThrew: throws count only within 10 minutes of the last; 256 Sims; cleared on world reset as before.

Changed pins (rule still checked): recloud/run.ts trigger capture + trigger cancel threw (c.S to s); recloudtrigger/run.ts "every entry checked" and "send that throws" (c.S to s); householdexempt/sites.json UdPlayer row (c.S to s).

DONE 0101: ts3fixes compiles for EA 1.69 and Steam 1.67 (exit 0 at 007dbb8c09). B4 now also restarts the throw count on another lot. CloudedRecloud.cs keeps its own line endings again (one commit had rewritten it to CRLF). Suites with mutants, all exit 0: recloud 352/352 + wiring 56, 134 + gap 39 + lotids 5; recloudtrigger 327/327; recloudwriteslice 193/193; pagewriter 148/148, adapter 103 (+53 wiring, 16 stuck); householdexempt 135/135; namedwarphold 30/30; othersims-off 8/8, -opportunity 57 tried, -pregnant 82/82; desimrefs 34/34.

NOT DONE: game run, gate, full selftest, merge, doc/PLAN update, builds.json.

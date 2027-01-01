# pw-review-managed-0101 (branch bugfix/pw-review-managed-0101, from caa561a5cf)

All three review findings match the code; fixed, one commit each.
- B1 CloudedRecloudNpcCancel.cs: RtNcRoom reads no Sim at all (gone Sim's entry ends with its cooldown), a purge that leaves the table full is not repeated for 1 s; the send loops look each Sim up once.
- B2 CloudedRecloud.cs RcStaticsSteps only: RcStaticFields(kSliceBudgetUs) until non-null. RcBuildStatics (one-call) drains it as before.
- B4 RecloudCore.TrThrew: throws count only within 10 minutes of the last; 256 Sims; cleared on world reset as before.

Changed pins (rule still checked): recloud/run.ts trigger capture + trigger cancel threw (c.S to s); recloudtrigger/run.ts "every entry checked" and "send that throws" (c.S to s); householdexempt/sites.json UdPlayer row (c.S to s).

NOT DONE (context cap): run with mutants, one at a time: recloudtrigger, recloudwriteslice, recloud (about 9 min), pagewriter, householdexempt; also namedwarphold, othersims-off/-opportunity/-pregnant, desimrefs (read this file). Compile on both: TS3_REF_DIR=<main>/game-copy/assemblies-ea169 and .../assemblies, TS3_BUILD_DIR=<wt>/build/<v>, tools/setup/build-fixes.ts. No game run, gate, merge or doc/PLAN update.

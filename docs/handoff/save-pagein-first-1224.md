# Handoff: review findings on save-pagein-first (from 3c48cfb9a1)

Done in source (WIP, ts3fixes):
- Items 1, 2: a "copied" mark (sSgOutKept, sSgNoScriptKept, sBuKept, SgEntry.Kept) is set only on res == 1, per "|save name|"
  (trip: SgTripSave()). Filtering moved from the add sites into SgKeepWrite.
- Item 3: OutWritten(lots, how) with copied / earlier / no old file / none; the notice now comes after EA's write.
- Item 4: SgTried = this save's SgRetry attempted the lot (sSgTried), or SgHold (half loaded without the native skip: no
  retry possible by design, a second load doubles objects), and not in flight / half dropped. Gates both "asked" and let-go.

Left:
- Tests: update SaveGuardTest.cs (asked now needs SgRetry to have run, e.g. sSgT0 = TickCount - kSaveRetryMs + 100 before it;
  order is carry12,..,write,carry13,notice; keep lists are no longer filtered at add time) and saveaudit/run.ts (~line 315,
  ~340-366: Marked() cases now mark only on res 1; stub class lacks kOut* constants and OutWritten args).
- New tests item 5 (a)-(e) with `// mutant:` lines.
- Fix stale `// mutant:` lines in CloudedSaveGuard.cs (grep "Kept", "SgOutWarn", "SgOutLetGo", "return id != 0",
  "e.Kept", "sSgKeepNoScript"), then verify by script that each matches exactly once in all changed files.
- Run one at a time (timeout 300): saveguard, travelhold, savebarrier, saveaudit, householdexempt.
- Unchecked: KeepNotice(copy: armed == 1) still promises a copy before the write even when the result is "no old file" (res 2).

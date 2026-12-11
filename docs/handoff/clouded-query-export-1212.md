# Handoff: clouded lot query exports (feature/clouded-query-export-1212), WIP 2026-12-12

Context cap reached; a fresh agent finishes the gate. Doc number reserved: docs/1008 (doc-1008), ledger docs/51 §841 (ledger-841).

## Done (ours, this commit)
- `native/ts3native/clouded-lotquery.inl` (included by clouded.cpp): exports `ts3native_lot_query_version()` = 1,
  `ts3native_lot_clouded(uint64)` 1/0/-1, `ts3native_lot_pagein_request(uint64)` 1 queued / 2 already / 0 not clouded /
  -1 off or unknown / -2 full. Seqlock snapshot of the clouded set ids, published by ClLqPub at every g_clSet change
  (thunk add, ClDoneImpl, recloud page row, manifest read, quit). EA 1.69 branch: stub exports (-1).
- `[Clouded] PageInRequests=0` (ts3native.ini, default off). Managed: `CloudedNative.TakeRequest` icall, CloudedBorn.cs
  CbDrainRequests in CbScan: a requested lot counts as CameraNear (normal Decide gates).
- Native build `native/ts3native/build.cmd out-lq` green (selftest incl. clouded PASS). Mutants 9 killed, 0 survived
  (manual runner; record with gate-check --record-mutation native/ts3native/clouded-lotquery.inl --killed 9).
## Left
- Rebuild after the last test edit, ts3fixes managed build, register `native.clouded-query-1212` + `fixes.clouded-query-1212`
  in builds.json, docs/1008 (design, static review, pre-mortem), docs/51 §841 ([inferred] the metric runs on the main
  thread; the seqlock makes thread irrelevant), docs/index.md line, PLAN.md, selftest-all, gate-check, push dev.
- Queue: the other lane's `clouding-apex-ls-1212` does not cover PageInRequests or Apex's skip layer: write a `.hold`
  with/alone queue (Apex branch build with LotDetailRange 300 vs alone; read-back `clouded: lot query exports version 1`
  and `[LotCloudedSkip] On`).
- Apex side: worktree game-copy/apex-lotskip-1212, branch feat/lot-streaming-skip-clouded (WIP commit, NOT built, no PR):
  features/lot_clouded_skip.{h,cpp}, CallChain Site LotMetric (CALL 0x00C6C5D7 -> 0x00C62D80, single caller, sig unique
  in Steam + retail [verified]), Layer CloudedLotSkip, group LotCloudedSkip, Sync from both lot patches' Update/Uninstall,
  offline checks in tools/lot_streaming_test (pass incl. --exe). To do: MSBuild (vcpkg_installed missing in this clone:
  see docs/workflow.md), lot-streaming.md Compatibility/Technical rows, python tools/public_text_check.py, push to fork,
  PR to loinyx main (template, not draft).

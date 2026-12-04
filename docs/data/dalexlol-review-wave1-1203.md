# Dalexlol public PR wave 1 (imported 2026-12-03): static review and design-gap pass

2026-12-03, static only (no game run, no native build). Scope: the 11 wave-1 imports on `integration/prs-1203`
(`44158dace..4c699d85b`): #817, #801, #804, #802, #833, #815, #820, #821, #822, #823, #824. Wave 2 (#826 #829 #828 #806
#805 #832 #819 #799 #793 #798 #818) is reviewed elsewhere. Marks: **[verified]** = read in code, decompile (local, not
committed) or tool output; **[inferred]** = reasoning. Line numbers are master 51723b1a7.

Checks per feature: (1) correctness vs vanilla (exact fast paths, every bypass writer, null/destroyed, cleanup on
quit / world switch), (2) household / selected / unknown-scope exemptions, (3) save safety, (4) EA 1.69 parity,
(5) overlap with our designs, (6) sim-thread cost, (7) forced repro with a counter.

## Summary

| PR | feature | switch | default | verdict | blocker | major | minor |
|---|---|---|---|---|---|---|---|
| #833 | EA directory-watch record walk bound (docs/890) | `[DirWatchGuard] Enabled` | ON (Steam 1.67 only) | OK code; parity gap | 0 | 1 | 2 |
| #815 | freeze report for players (docs/885) | `[HangStack] Enabled` | OFF | OK | 0 | 0 | 3 |
| #820 | reactoverlay RovPass walks a copy | `reactoverlay` | ON | OK | 0 | 0 | 0 |
| #821 | nextplan stands down under EA autonomy queue / other search | `nextplan` / `nextplanhh` | ON / OFF | OK | 0 | 0 | 0 |
| #822 | cleandefer skips destroyed Sims, counts each Sim once | `cleandefer` | ON | OK (+ fix) | 0 | 0 | 1 (fixed) |
| #823 | angleentry stairs plan inlined (2 frames shallower) | `angleentry` | OFF | OK, exact | 0 | 0 | 1 |
| #824 | four `Sim.LoopIdle` swaps merged into `LoopIdleHook` | loopidlebridge / nextplan / queuewake / readwalk | as before | OK | 0 | 0 | 1 |
| #804 | harness: world-quit known errors, more autopilot dialogs | harness only | - | OK with a question | 0 | 1 | 0 |
| #802 | farobj visit repros (repros.json) | harness only | - | OK | 0 | 0 | 0 |
| #801 | docs/872 world-loop scaling table + tool | docs/tool | - | OK | 0 | 0 | 0 |
| #817 | docs/67 §48.2 0xF6B?804F Wine teardown #GP | docs | - | OK | 0 | 0 | 0 |

Totals: **0 blockers, 2 majors** (neither is a code bug that is ours to fix tonight), 9 minors (1 fixed on
`review/dalexlol-wave1-1203`, 1 comment fixed).

## Findings

| # | PR | severity | finding | evidence | proposed fix / status |
|---|---|---|---|---|---|
| 1 | #833 | **major** | ON on Steam with EA 1.69 and retail rows 0: the feature SKIPs on EA. Rule ea-feature-parity: a Steam-ON feature with no EA mapping blocks the next release. No decrypted EA image on this machine (game-copy/ea/TS3.exe is `.ooa`-encrypted; `exe-addr-map.ts` finds no match for any of the 6 sites) **[verified]** | `native/ts3native/ts3addr-ea169.h:33-36`, `:1719-1722`; `ts3native.ini:3087` | Map 0x4DAE40 / 0x4DAED1 / 0x4DAF06 / 0x4DAF22 (+ the `je` target 0x4DB1EA) on the EA laptop dump (docs/230 §port, `exe-addr-map.ts --other <dump>`), then add the EA rows. Until then list it as a known Steam-only gap in the release checklist. Not code-fixable here. |
| 2 | #833 | minor | Header comment said "Default OFF"; the ini ships `Enabled=1` | `native/ts3native/dirwatch.cpp:1` | **fixed** (comment only) |
| 3 | #833 | minor | No forced repro and no Windows evidence: the off/on proof is the Wine rig (472 logs). On Windows an overflow completes with 0 bytes and the buffer keeps the previous batch **[inferred]**, so the guard is likely a no-op there; harmless, but the ON claim rests on Wine only | docs/890 §6 | One Windows run that reads the `dir watch guard: batches ...` counter line; a forced repro would write >8 KB of change records into `Game\Bin` in one burst (many short-lived files) to force the overflow completion. |
| 4 | #833 | ok | Walk bound checked: header at `o > limit-12`, name `> 0x1FF` (the game's 0-terminator at `len & ~1` stays inside 0x200), `next >= limit-o`, forward progress >= 1 byte; stub keeps every register but `al`, flags set by the game's own `test al,al`; 3 byte-pattern checks before the write; watch thread only (no sim-thread cost); `g_dwgObj` bounded (32) **[verified]** | `dirwatch-core.h:37-52`, `dirwatch.cpp:42-92` | - |
| 5 | #815 | minor | `SsCheck` episode change (`s.ep`) also changes `[StallWatch]`: a first sample without a Simulate frame now waits `EveryMs` before the next capture (was: recapture every poll). Good for load screens, but a stall that starts in a no-Simulate frame is now seen up to `EveryMs` later (60 s with the HangStack preset) | `native/ts3native/stallwatch.cpp:376` | Accept (StallWatch is default off); note it in docs/885 §back-off. |
| 6 | #815 | minor | `XcptNote` runs in the vectored handler for every first-chance exception, also with `[HangStack]` off; slot claim is unlocked (two new threads can take one slot) | `native/ts3native/ts3native.cpp:590`, `XcptNote` | Accept: ~8 compares per exception, garbles at most one log field (comment says so). |
| 7 | #815 | minor | Preset, back-off and exception lines never ran in game (docs/index line for docs/885); `hang_spin` / `hang_native` agent commands exist but no repros.json job uses them | docs/index.md:7, `HangStackHandlers.cs` | Add a `hangstack-forced` repro (HangStack on, `hang_spin 45`, require `hang stack` + `recovered` lines); OFF feature, so no release gate. EA: SKIPs with StallWatch (docs/232 §8), fine for an OFF diag. |
| 8 | #820 | ok | Copy-walk + `live != e` reference check (RovEntry is a sealed class) keeps an entry re-queued by a callback; destroyed Sims dropped; `sRovQueue.Clear()` on world load already existed **[verified]** | `ReactOverlay.cs:42`, `:83`, `:229` | - |
| 9 | #821 | ok | `CurrentSearchType > Autonomy` = Generic / PostureTransition / PieMenuChoices / BuffAutoSolve / FindBestSocial / TryReplacementInteraction; EA's `ClearSearchType` resets these to None/Autonomy, so the stand-down cannot stick **[verified: decompile Autonomy.SetSearchType / ClearSearchType]**. Only removes work (counts as skipped), so household scope is unchanged | `NextPlan.cs:165` | - |
| 10 | #822 | minor | `sCdFirst` (per-toilet first-deferral tick) was never cleared on world load: toilet ids and `SimClock` ticks of the old world could age a new world's deferral (cap 64 bounds size only). Pre-existing, not from the PR | `CleanDefer.cs:34`, `:108` | **fixed**: `CleanDeferWorldLoad()` rides `UfTpCleanupWorldLoad` like queuewake / nextplan. The PR's own change is right: `HhSim` already drops destroyed holders, line + holder + lot Sims counted once. |
| 11 | #823 | minor | Inlined body equals `PortalComponent.GetPathToLane` line for line (non-virtual; `ComponentCreateRoute` stays a virtual call, so Pool/Platform overrides still apply) **[verified: decompile]**. It also bypasses any other mod's patch of `GetPathToLane` for stairs; ours (`PathToLaneHook`) only acts on ladders | `ShareLanes.cs:614-622`, `:275` | Accept; `angleentry` is OFF. Note in docs/686 §8 that a third-party GetPathToLane hook is skipped on stairs. |
| 12 | #824 | minor | Order checked against the old stack (ApplyEaFixes before NextPlan / QueueWake / ReadWalk, Fixes.cs:552 vs 617-625): readwalk before, nextplan before (may skip the idle), bridge around the idle, queuewake after, rethrow skips queuewake, as before **[verified]**. The #804 known-error fold test only covers the old 4-hook frames | `LoopIdleHook.cs`, `tools/harness/known-script-errors.ts` (selftest `idle` frames) | Add one selftest case with the merged frames (`Sim:IdleOrig`, `LoopIdleHook:<name>`) once a real ScriptError from the merged hook shows the frame names. |
| 13 | #804 | **major** (question) | `ea-worldquit-loopidle-no-task` marks a `LoopIdle ... (no sync target)` error as EA and ignores it in verdicts, but both evidence files are **far on** and the stack runs through our idle hooks. Rule crash-cause-before-fix: ours until proven. (`ea-worldquit-exitslot-yield` has a far-off file too, so that one is fine.) | `tools/harness/known-script-errors.json:97` | Question 1 below; keep the rule but treat any hit with far on as data until a far-off (or ts3fixes-off) occurrence is logged. |
| 14 | #804 | ok | New autopilot answers pick the least-change button (no relationship, no money, nobody fired); speech-only dialogs take the lowest score | `HarnessHandlers.cs` | - |

Not touched by any wave-1 PR: saves (no new persisted data; all new state is static and NeverPersisted), household scope
(no new Sim-touching path; #821 / #822 only skip work), sim-thread cost (#824 removes 3 frames per LoopIdle; #833 runs
on EA's watch thread; #815 runs on its own thread and suspends the sim thread well under 1 ms per sample).

## Overlap with our designs

- #815 is a preset of our `[StallWatch]` (docs/67 §25, docs/666), not a second watchdog: no duplicate mechanism. It
  does not cover a frozen **main** thread (only the sim thread's Simulate stamp); the unpause-watchdog lane and hang
  captures (docs/67) stay the tools for that.
- #824 changes the swap stack that our offload / Mono lanes see (`swap-stack-audit.csv`): any of our branches that still
  patch `Sim.LoopIdle` on their own (stacked) must move their step into `LoopIdleHook` or they add frames back.
- #833 touches no routing / far-sim / unseen code.

## Questions for Dalexlol

1. `ea-worldquit-loopidle-no-task` (#804): do you have one occurrence with far-sim off (or ts3fixes off)? Both files
   are far-on runs. Until then we would rather count it than ignore it.
2. `[DirWatchGuard]` (#833): did you ever see the `msvcr80+0xC776` AV on Windows (not Wine)? If not, would you agree the
   ON default is a Wine-rig fix that is a no-op on Windows, and can you add a forced repro (burst of files in `Bin`)?
3. `[DirWatchGuard]` EA 1.69: can you map the four sites (+ 0x4DB1EA) on your EA dump, or should we do it on the EA
   laptop? Steam-ON without EA rows blocks the next release under our parity rule.
4. `[HangStack]` (#815): the episode back-off also applies to `[StallWatch]`; was that intended? A stall that starts
   without a Simulate frame is now first logged one `EveryMs` later.

## What needs a game run

- #833: one Windows run reading the `dir watch guard:` counter line (any merged-master job; no extra queue).
- #815: a forced `hang_spin` job with `[HangStack] Enabled=1` (preset, back-off, exception line, `recovered`).
- #822 world-load reset: covered by any merged-master job with a world switch; no dedicated run.
- #820 / #821 / #823 / #824: normal merged-master runs (already planned before the next release).

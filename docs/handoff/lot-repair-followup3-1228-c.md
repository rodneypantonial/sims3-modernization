# Lot repair follow-up 3, lane 6c (WIP, stopped on context limit)

On top of 69408c40d:
- CloudedSaveGuard.cs `SgKeepWrite`: strict only where `RefuseAllowed(kind)`; else the copy is tried at once
  (`!allowed && ...`). Before this a town move that EA can stop was refused when no copy could be armed, with no
  redo (SaveHook writes no new name during a move). No new test yet: add one (move, Separate, `Armed = 0`, short lot:
  write goes, warned), and replace the mutant line wording if needed.
- SaveGuardTest.cs: `Reset` sets `Separate = true`; lines 406, 677, 739, 783 and `RuleReset` set it false.
  Compiles. saveguard: 75 FAIL at 69408c40d, 45 with true only, 36 now.

Left:
- The 36 (and the 45 set) need per-assert `Separate`: refusal asserts want true; "written after the retry /
  no copy possible" asserts want false (their old flow lets an out lot go, which the hook path never does).
  Re-check each: false means never refused, so assert write + copy + warning there, not a refusal.
  "travel hold: refused once" style asserts via SgRefuse/SgOutRefuse(kHold): the checks no longer refuse.
- NoOlder once-per-lot test; no-hook tests through CslSaveRefuse; both must fail with the fix removed.
- Comments still saying "refused once per lot" (see -b handoff). OutNotice unreachable.
- sepsave part did not run yet (run.ts stops at the first failing exe).
- saveaudit, cloudinggates: no result (250 s timeout, machine loaded); give 600 s+, in background.
  householdexempt, travelhold, savekept passed on b548d3b03.
- Build ts3fixes 1.67 and EA 1.69.

Review notes (grep, not run):
- `SgWriteJudge` sets `sSgWrite`, so the checks refuse nothing in a real write; the `RefuseAllowed` gates of
  dc2b10b22 only matter outside it (`SgKeepsOld`, which needs the hook anyway).
- `SgManifestWrite` (CloudedSaveManifest.cs, outside this diff): strict for any non-travel/move save; res -1
  refuses and never sets `sSgKeepOld`, so no redo follows. Rule gap, not fixed.
- `BuSaveRefuse` (CloudedBornUrn.cs ~340): written saves never refuse (urns go to `sSgKeepUrn`, copy + warning).
  Only the travel hold refuses (`BuTripRefuse`). The one-time refusal left for urns is `UnarmedRefuses` in
  `SgKeepWrite` with the hook armed, and SaveHook redoes that save. To check in the trip lane: `BuTripRefuse`.

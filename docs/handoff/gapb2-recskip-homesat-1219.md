# Handoff gapb2-recskip-homesat-1219 (triage of clouding-gap-b2-1219, EA 1.69, test/clouding-gaps-lenovo-1219 @75a37317a)

Branch `bugfix/gapb2-recskip-homesat-1219` off dev `bugfix/gapb2-homeskeep-decay-1219` @30c86ec59. Static only; no build, no mod code change.

## gapb2-recordskip: HARNESS BUG (hollow repro)
- Evidence (job ts3native.log): `clouded: born list Sunset_Valley.world.txt lots=26` and `clouded: born open ... skipped 26` at the FIRST load,
  so it was not a measuring mark: 26 community lots born, no record rows for them (`recskip open rows=3209 measured=7579`), then
  `recskip: pick lots=0 skips=0 rabbithole=False written=0`, second load `skipped 0` -> hollow.
- Cause: job `clearUserDirs: ["ts3native/lw/clouded"]`, but `clearUserDirs` (tools/harness/queue.ts:1087) deletes files of that folder only,
  not subfolders; the born list lives in `lw\clouded\skip\` (native/ts3native/clouded.cpp:2756). Pick gate: mods/ts3fixes/src/CloudedRecSkip.cs:81-110.
- Fix: rerun job clears `lw/clouded`, `lw/clouded/skip`, `lw/clouded/recskip`. FpIdle (dropped far parking, e271d3961) is unrelated: no far Sim in this path.

## gapb2-homesatload: OUR BUG, NOT FIXED
- Evidence: `homes-at-load arrival why=arrival world-start candidates=6 born=6 left=6` (the fix ran), then
  `clouded: born before-objects lot=0xADE5002963814510 before=4 kept=0 hint=0 foreign=0: -7`, `born foreign-objects ... objects=4: stays born`,
  `homes-at-load unfinished lot=0xADE5002963814510 why=move-in scope=household`, then `pagein-retry-refused ... rc=-7 tries=5..35` every ~300 s;
  CloudedBornLeft stayed 1 for 669 s (FAIL). Lot = "Shang Simla Base Camp" (the household's vacation home, born empty at the mark).
- Code: -7 from native/ts3native/clouded.cpp:2096-2099 (objects on the lot before the page-in, not kept), sticky CL_FOREIGN at clouded.cpp:2190-2194;
  retry log mods/ts3fixes/src/CloudedBorn.cs:1791.
- Open: which 4 objects EA (or our code) placed on the born base camp before world-start page-in (likely arrival objects: household
  car/inventory/vacation items). Next: log class/id of the before-objects at the -7 site (ClB7First), then either count them as kept
  (hint) for household-scope homes-at-load or page in before EA places them. FpIdle not implicated (no far-park lines on this lot).
- The rerun2 queue reruns homesatload unchanged: it will FAIL again until this is fixed.

## Remaining steps
1. Root-cause and fix homesatload (above); if mod code changes: new EA 1.69 build + builds.json row naming the lane, repin queue.
2. docs/405 pre-mortem + static review section, regexCases (none changed here).
3. `node tools/selftest-all.ts --base 75a37317a`, gate same base, `chain --after gapb2-rerun-1219` with clouding-gap-b2-rerun2-1219.json, autoshare, PR #3 note.
Queue dry run: `node tools/harness/queue.ts tools/harness/queues/clouding-gap-b2-rerun2-1219.json --dry-run --no-preflight` exit 0.

## Update 12-19 night: homesatload FIXED (household-rule bug)
- Base camp was marked born at China visit 1 (household unknown, switch ON path let empty travel homes be born). Fix `CloudedHomesCore.MarkGate`: travel homes stay loaded. docs/405 §14, fix-ledger row.
- Build `ts3fixes.package.gapb2-rerun2-1219-ea169`; queue clouding-gap-b2-rerun2-1219 repinned, homesatload proof now candidates=0 born=0 left=0 + no base camp mark. Dry run exit 0.
- Left: selftest-all --base 75a37317a, gate, chain --after gapb2-rerun-1219.


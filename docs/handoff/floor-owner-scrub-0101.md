# floor-owner-scrub-0101: Build mode floor draw crash (release blocker)

Branch `bugfix/floor-owner-delay-0101` (from buildmode-decl-crash-1231). Status: default 1 on Steam 1.67, 0 on EA 1.69, inactive on retail.

Steam game run: PASS. Jobs `bmcrash-recloud-fix-0101` and `bmcrash-norecloud-fix-0101`, 30/30 build mode rounds each, 0 new script errors. The result
file `docs/data/results/2026-12-31-queue-floor-owner-scrub-0101.md` and the counters are in commit e12102561e (branch `dev/feature/clouding-mem-0101`),
not in this branch. The fix acted: 656 and 1800 stale draws skipped, about 18000 entries removed at map clears in each job. "0 hits" is the detector:
no freed owner was drawn. Without the fix the control crashed in round 6 and round 1. The run used build 42e9c01f0d, not the merged build.
Not proven: unchanged floors (one camera and level) and the memory growth seen in the run.
EA 1.69: no game proof. The control job is reported HOLLOW (status log, no result file found); no rerun without Apex.

## Cause [verified disasm, Steam 1.67]
The floor geometry's draw lists +0x2E0 (draw 0xA851F0, by index) and +0x268 (draw 0xA85E40) hold the owners of maps
+0x278 / +0x298 without a reference. Owners are freed at 0xA886C3 (0xA88650, called 0xA89592, 0xA88A6F, 0xA88A7B), in the
reload 0xA89CB0 (call 0xA9EE66) and in the single delete 0xA890F0 (calls 0xA89452, 0xA89E7E). No path touches the lists;
only BuildDrawList 0xA8A490 and its filler refill them.

## Questions settled
- a: +0x2E0 count 0 is skipped before any other read (`cmp [edi+0x78],0; je` 0xA85204), no divide, no null read. +0x268 has
  no count test in 0xA85E40: it binds and calls the draw callback 0xA84D00 for every entry, count 0 included, so a zeroed
  owner is not a skip there. It is filled only with count != 0 owners (0xA8A42D).
- b: other readers of the two lists: reset 0xA88A80 (clears +0x268), dtor 0xA88F80 (frees the arrays), the two fillers
  (clear first). [inferred] none of them reads an owner, so nothing reads a list between a free and the refill except the two
  draws. [inferred] one thread does the frees and the draws. The fix depends on that: a draw on another thread could use a
  freed owner before the scrub, or race the +0x268 compaction (docs/51 I-1061-2, I-1061-3).
- c: remove the stale entries (not delay): a delay only moves the crash to a list left stale over 2 s, and an owner zeroed
  for the ring would still be drawn through +0x268. With no list entry left nothing holds the pointer, so no delay layer.

## Fix: `[EaCrashFixes] FloorOwnerScrub` (default 1 on Steam 1.67, 0 on EA 1.69; total and maximum scrub time in the counter line), `native/ts3native/floorowner.h`
Both control crashes have 0xA852ED on the raw stack scan, which per the call-site table of the RE means the +0x2E0 list
[inferred: raw stack scan, not an unwound stack].

- Map clears and single delete: after the call, entries in neither map leave the lists (+0x2E0 gets a static count-0 owner,
  +0x268 is compacted).
- Reload 0xA89CB0: BEFORE the call, every entry of both lists goes. It frees every +0x278 owner and allocates new ones of
  the same size in the same call, so a scrub after it keeps stale entries [verified disasm]. No visible floor is lost that
  EA would have drawn: a new owner has count 0 until the rebuild, which refills both lists (0xA88020, 0xA8A42D).
- Single delete 0xA89E7E: its insert (0xA89E63) runs before the delete and 0xA890F0 allocates nothing after the free, so no
  new owner can take the freed address before the scrub [verified for the order; no-allocation inferred].
- Aliases (+0x298) borrow the base owner's +0x70 without a reference. One whose +0x70 no +0x278 owner holds gets
  +0x70 = +0x78 = 0 and leaves the lists. 0xA89580 (only caller 0xA8A86C, in lot update 0xA8A820) clears +0x298 and
  re-creates every alias from +0x278, so none is lost for good [verified disasm].
- Draw with an index at or past the count (`end +0x2E4 - begin +0x2E0`, 4-byte entries, `mov edi,[eax+ecx*4]` 0xA85201): skipped
  with the fix on, because the scrub covers begin..end only and 0xA8A490 leaves the tail [verified disasm]. Whether EA ever
  queues such an index is not decided (docs/51 I-1061-6): the collectors read the count live, but with threaded cull a queued
  item may outlive a refill. FloorFreedDrawCheck logs `floor draw past count` (fix on or off); the fix log counts `past count`.
- Threads (I-1061-3): each thread seen at a hooked free or a draw is logged once, `floor owner threads: thread N at ...`, a
  second one as `SECOND THREAD`; the fix queue fails on it. +0x268 draws are seen only with the detector on. The row stays
  open until a run.
- Install needs the geometry vtable mapped and slot = vtable + 0x18, else SKIP, nothing hooked.

## Alias detector (done, offline only)
- Released base buffers (+0x70) are recorded before the map clear and the reload; the single delete's buffer is in the owner ring. Each drawn owner that passes the freed-owner check has +0x70 compared by pointer. A live base owning the address = no hit (counted "buffer reused"), unreadable maps = "buffer reused?", else `floor alias draw, buffer released` (site, age, path), log flushed before the draw.
- The six call hooks now also install for the detector alone (fix-OFF control). Same sites and byte checks, no new ones.
- Alias match rule kept (any base with the same +0x70). It differs from the node-key rule only if another base got the address between release and scrub: 0xA890F0 calls nothing after the delete at 0xA891CA, the reload zeroes every alias, the only alias maker is 0xA89696 [verified disasm; no allocation inside the dtor inferred].
- Empty base map: 0xA89F99 returns before +0x268 is emptied [verified disasm]; the scrub compacts it, selftest added.
- Mutants, all KILLED (hit without ring on "not freed, no hit"): unmapped vtable, reload scrubbed like a clear, alias not zeroed, live entry dropped, hit without ring, empty base not compacted, no record before owner clear, no live-base check.

## r4 control result (bmcrash-norecloud, 01:40 PHT, 2027-01-01)
Crashed in round 1 of 30 with no lot clouded at all: owner freed 260.8 ms before it was drawn through +0x2E0. Re-cloud is not needed for the crash [verified in one run]; EA's bug alone is enough [inferred: our other hooks were loaded].

## Start commands (from the worktree root)
Fix: `node tools/harness/queue.ts tools/harness/queues/floor-owner-scrub-0101.json`
Control, one job per start (two crashes in a row stop a queue):
`node tools/harness/queue.ts tools/harness/queues/floor-owner-scrub-control-0101.json --only bmcrash-recloud-control-0101`
`node tools/harness/queue.ts tools/harness/queues/floor-owner-scrub-control-0101.json --only bmcrash-norecloud-control-0101`

## Not done
pr-preflight (not run, context cap; the earlier empty output is not diagnosed). Both queues dry-run exit 0.

Export `ts3native_floorowner`. No ring, no save data, no household exemption (crash fix, all lots).
Hook order: none of the six sites or the slot is one FloorDrawCheck, VbGuard or VbOwnerDelay patches, so order does not matter.

## Detector: `[CrashForensics] FloorFreedDrawCheck` (default 0, log only, Steam 1.67)
Needs `FloorDrawCheck=1` and `VbGuard=1`: it reads their freed-owner ring (2048 entries; frees at 0xA886C3, 0xA89D4F,
0xA891CA, so no new free hook). +0x2E0 is checked in the vtable slot 0x1062698 (chained on the fix's hook, before the owner
is read), +0x268 at the draw callback 0xA84D16 that both paths already pass. A ring address found in an owner map of the
geometry is a reuse: dropped, counted, no hit. Unreadable maps = "reused?", counted apart. Limits: an entry pushed out of the
ring is missed (status line prints total frees); the log names the free instruction and the next two code words.

## Tests
`TestFloorOwner` (eafix-test.h), 13 mutants: the 8 above and past-count off by one / not gated on the fix / still checked,
second thread not flagged, known thread logged again. Covered: both lists, order kept, stale draw counted, other vtable, unchanged map, wrong slot and
wrong bytes write nothing. Reuse of a freed block / stale over 2 s / ring full do not apply: no entry keeps a freed pointer.

Build: `ts3native.asi.floor-owner-delay-0101e-steam167`, lineage buildmode-decl.

## Queue `tools/harness/queues/floor-owner-scrub-0101.json` (correctness, no quiet machine)
Smoke + re-cloud steps, fix ON. Needs map clear > 0 and stale draws > 0, no MISMATCH. Stale draws 0 = the path was not hit
(hollow), not a failure of the fix. The smoke job proves the install only and can PASS with 0 scrubs; the full job is the proof (map clear > 0 and
stale draws > 0). A PASS of the full jobs does not prove the reload, single delete and alias zeroing paths in game. Detector ON, any freed-owner or alias hit fails, as do `freed draw reused?`, `buffer reused?` (unreadable maps) and a second
thread. Each queue has a re-cloud and a no-re-cloud job. In the control either hit kind is proof (the failing logForbid row names it). Control: `floor-owner-scrub-control-0101.json` (same full job, scrub OFF): a crash is
the expected result (row CRASH, read the FREED DRAW lines); no crash and no hit reads HOLLOW.

## EA 1.69 (branch `bugfix/floor-owner-ea169-0101`: mapped, switch still 0, not run in game)
| Site | Steam 1.67 | EA 1.69 |
|---|---|---|
| map free / its calls (rebuild, reset a, reset b) | 0xA88650 / 0xA89592, 0xA88A6F, 0xA88A7B | 0xA86FD0 / 0xA880D2, 0xA8754F, 0xA8755B |
| reload / its call | 0xA89CB0 / 0xA9EE66 | 0xA887F0 / 0xA9D8D6 |
| single delete / its calls | 0xA890F0 / 0xA89452, 0xA89E7E | 0xA87BD0 / 0xA87F92, 0xA889BE |
| draw / geometry vtable / slot 6 | 0xA851F0 / 0x1062680 / 0x1062698 | 0xA83C20 / 0x10ACF80 / 0x10ACF98 |
| owner delete / BuildDrawList / filler | 0xA85DF0 / 0xA8A490 / 0xA89F80 | 0xA84820 / 0xA88FD0 / 0xA88AC0 |

- [verified] Reload and draw patterns match once. The map free pattern's first 8 bytes match 20 times; with the count test one is left.
  All functions above, the constructor, destructor, insert and +0x268 draw have equal instructions in both builds
  (branch targets and absolute addresses masked), so offsets, 4-byte entries, begin/end pairs and stack cleanup are the same.
- [verified] No rel32, nearby rel8 or stored pointer goes into a call's bytes; no caller reads the returned registers or flags.
- [verified] Owners are freed only in 0xA84820 (one caller, 0xA87CAA), 0xA86FD0 and 0xA887F0; no other code in the class range
  clears owner+0x70 and frees. [inferred] No free through an unknown alias of the pointer elsewhere.
- [verified] The read at Steam 0x60F049 (`wrapper+0x14`) is 0x6100D9 in 0x6100B0; the wrapper is owner+0x70, read at 0xA8370E.
- 0x1062680 is not in the `need` list of `ApplyFloorOwnerScrub`: unmapped, every geometry counts as "other" and nothing is scrubbed.
- Review: the reload frees owners and inserts new ones (0xA88230) before the scrub, so a new owner at a freed address keeps the old
  list entry. The pointer is live, but until the refill that index can draw another owner or nothing.
- Not checked: whether 0xA9D620 / 0xA9FD70 / 0x79B300 ever keep the draw item past the draw. It is on the draw's stack, so an
  immediate call is [inferred]; a copy kept there would not be scrubbed.

## EA 1.69: alias owners in the map at +0x298 (static, not run in game)
- [verified] Steam 0xA89030 = 0xA87B10 (whole-function pattern, one match, one caller 0xA881D6). One straight path: +0x68, +0x6C, +0x70,
  +0x74, +0x78 are copied raw, with no reference taken; the caller 0xA880C0 takes none either and sets the alias byte +0 to 1.
- [verified] The map is at +0x298 (+0x29C buckets, +0x2A0 bucket count, +0x2A4 size), with the node layout of +0x278: 64-bit key +0, value +8,
  next +0x10. The alias gets the key of its base node (0xA881DF, insert 0xC7C820).
- [verified] In the class code (0xA83000 to 0xA8A400) only 0xA880C0 inserts. Aliases are freed only by the map free 0xA86FD0, called for this map at 0xA880D2 and
  0xA8755B; the destructor 0xA879C0 frees only nodes. Nothing removes a single alias. [inferred] No other code reaches the map.
- [verified] Reload 0xA887F0 and single delete 0xA87BD0 (free 0xA84820) release the base's reference to +0x70 and never touch +0x298: the alias stays with
  the old pointer. The reset 0xA87460 frees the base map and then the alias map, so no alias survives it.
  [inferred] The release is the last reference: the owner constructor takes one, no other holder was found.
- [verified] The refill does not replace a wrapper: 0xA86B10 resets the buffer inside the same wrapper, so aliases made before it keep a valid pointer.
- [verified] The draw takes the alias from +0x2E0. With item flag 0x80 it goes through 0xA9D620, before the alias test; else through 0x79B300 with the shared
  material at 0x1245358. Both get the callback 0xA836F0, which reads the alias's own +0x68, +0x6C, +0x70 and +0x78. The count test sees the alias's copy.
- Telling whose alias it is: an alias is good only if its node key is in +0x278 and that base has the same +0x70. Compare pointers only, never read through
  the alias's +0x70. The key alone is not enough: the reload inserts new owners under recomputed keys. [verified] Do not use +0x10/+0x14: the single
  delete rewrites them on a base that stays (0xA87CD4, 0xA87CDA).
  [inferred] If a new wrapper gets the old address the test passes, but the pointer is then live.
- Other shared fields: [verified] +0x6C (vertex declaration) is raw in the base too, taken from geometry +0x304..+0x310; those are released only in the
  destructor 0xA879C0 in the code read. The vector +0x18 is a deep copy (0x6C9510). The owner has no texture, index buffer or material field;
  the bytes at +0x24..+0x64 are a comparator, bounds, floats and flags.

Refill after each path:
- [verified] Reload (0xA888F3) and single delete that frees (0xA87CAF) set +0x260. The next per-floor update 0xA9F0C0 (from 0xAA1E90, only while its byte
  +0x70 is set) calls 0xA89360: filler 0xA88AC0, alias rebuild 0xA880C0, then 0x6FB8D0 links the geometry into a list of its parent.
- [verified] That update does not refill +0x2E0. Only 0xA88FD0 does, from vtable slot 18 (0xA89630). [inferred] The parent walks its list and calls slot 18.
  So after the free call at 0xA880D2, +0x2E0 holds freed aliases until slot 18 runs.
- [verified] The reset 0xA87460 sets neither +0x260 nor the link; it empties +0x268 but not +0x2E0.
- [verified] The filler returns at once when the base map is empty (+0x284 = 0, 0xA88AD9), before it empties +0x268. After the last owner is
  deleted, +0x268 keeps the freed pointer even though the refill ran. The scrub must therefore cover +0x268 by itself.
- No order between the update and the draw was proven, so "drop only what is freed" is right on EA 1.69 too.
- No new address is needed in the EA table: the test uses offsets only.

## Risks
- Known limit [inferred]: a new owner allocated at a freed address before the scrub keeps the stale list entry, which then
  points at a live owner (possibly a wrong tile, no use-after-free).
- Run in game on Steam 1.67 only. Walks EA's map layout (+4 buckets, +8 count, +0xC size, node +8 / +0x10).
- A free path not found by the rel32 scan of the two free calls would not be covered.
- Existing, not fixed: aliases freed by the map clear stay in VbOwnerDelay's alias table until their wrapper is released.

## EA 1.69 after merging c0647990ea (2027-01-01, offline only)
- [verified in the EA 1.69 exe] All six call sites are `E8` calls to the mapped map free / reload / single delete; the slot 0x10ACF98
  holds 0xA83C20 and is vtable 0x10ACF80 + 0x18. Retail 1.67 has 0 rows for all of them: the fix is skipped there with a log line.
- A site that differs: `FoPatch` writes nothing and logs SKIP (all or nothing).
- OPEN: no EA queue for this fix and no registered EA build set (both queues are `-steam167` sets). See "EA queues to make" below.
- EA compile: `/DTS3A_TABLE /wd4505` on the command line (two unused functions in clouded code, fixed elsewhere).

## EA 1.69 detector port (2027-01-01, offline only, not run in game)
| Steam 1.67 | EA 1.69 | What |
|---|---|---|
| 0x619E10 | 0x61AFE0 | declaration wrapper release (detour, `56 8B F1 8D 4E 08`) |
| 0x619F10 | 0x61B0D0 | vertex buffer wrapper release (detour, `56 8B F1 83 7E 14 00`) |
| 0x60F020 | 0x6100B0 | Device_SetStreamSource (detour, `53 8B 5C 24 14 57`) |
| 0xFF39F8 | 0x10035B4 | base vtable both wrapper destructors leave (0x61B524, 0x61B5B9) |
| 0xA84D2E | 0xA8371E | return address of the stream call in the draw callback 0xA836F0 |
| 0xA84D16 | 0xA83706 | declaration call, `E8` to 0x610040 |
| 0x60EFB0 | 0x610040 | Device_SetVertexDeclaration |
| 0xA886C3 | 0xA87043 | owner free in the map free 0xA86FD0 (+0x73), `E8` to 0x4E41C0 |
| 0xA89D4F | 0xA8888F | owner free in the reload 0xA887F0 (+0x9F), `E8` to 0x4E41C0 |

- [verified, read in both exe files] All nine. Each whole function has the same instructions at the same offsets in both builds (addresses
  masked), its pattern matches once per build, and the caller counts agree for the two releases. So registers and stack at the
  mid-function sites are the same: item at sp[5] / sp[8], owner in the pushed ebp / edi, owner +0x68, +0x6C, +0x70, +0x78, wrapper +0x14.
- [verified] The ring's code filter ends at 0xFDF000 on EA (.text ends 0xFDE6BA); it was the Steam value 0xF95000.
- `VbGuard` and `FloorDrawCheck` now compile on Steam and EA; retail 1.67 keeps the stub that logs SKIP. `tools/ea-ini.ts` no longer
  forces `VbGuard` to 0 on EA.
- Checked: the 4 call sites and 3 prologues against the EA exe file; Steam, EA and retail compile; `--floorowner` passes in the Steam
  and the EA selftest; 3 detector mutants killed in the EA selftest (no live-base check, no ring address match, no buffer record).
- [inferred] The detector installs alone with FloorOwnerScrub=0 on EA: every address and byte check it needs holds in the exe
  file. The install itself was not executed on EA.
- Not updated: "Steam 1.67 only" in the ts3native.ini comments and in the SKIP text / header of floorowner.h (left alone because of the
  parallel follow-up commit).

### EA queues to make (not started)
- Copy both queues to `-ea169` names: EA asi, ini, fixes and agent packages of one registered EA build set (none exists for this branch);
  the version logRequire must follow that build. Keep the log texts: they print Steam addresses on EA too.
- Drop the `VbFreeDelay` logRequire: that fix is Steam only (`VbFreeDelayMs` is forced to 0 on EA). Check the other required lines
  (VbOwnerDelay, ImposterVeto, DestroyRecord) against the EA asi first.
- Control: the detector hit must be the proof, no hit = HOLLOW. Then queue self-checks and `test-audit.ts --at write`.

## EA 1.69 queues and build set (2027-01-01, not run in game)
This replaces "EA queues to make (not started)" and the OPEN line about queues and build set.
- Set `floor-owner-0101-ea169` (commit 9af2ebe3f6, lineage buildmode-decl-ea169): asi, ini (`ea-ini.ts` rc), ts3fixes, ts3agent.
  It does not hold a3ee7c983c (past-count skip, thread logging): merge it and build again before the repeated fix run.
  The control run stays valid if the detector does not change. a3ee7c983c passed its rule review with no blocker.
- Start (control first, one job per queue start), from the worktree root:
  `node tools/harness/chain.ts start floor-owner-ea169 "tools/harness/queues/floor-owner-scrub-control-0101-ea169.json?--only=bmcrash-recloud-control-0101-ea169" "tools/harness/queues/floor-owner-scrub-control-0101-ea169.json?--only=bmcrash-norecloud-control-0101-ea169" tools/harness/queues/floor-owner-scrub-0101-ea169.json`
- A `floor draw past count` line does not fail the EA fix queue (the fix skips that draw on purpose). After each run grep the
  ts3native log for it; a hit goes to docs/51 I-1061-6 and needs a look at the floor for missing tiles. No automatic check for an undrawn floor exists.
- `bm-loop` enters and leaves Build mode on the home lot with the camera left there. It does no explicit floor change or camera
  move inside Build mode (the Steam reproduction used the same steps).
- Control limit: `expectFail` also flips a SKIP-line FAIL once a hit is seen. Read the control row's "(failed as expected)" lines.

## EA 1.69 after merging a3ee7c983c (2027-01-01, offline only, not run in game)
- Past-count skip and thread logging are merged. New game reads are only geometry +0x2E0 / +0x2E4; no new global or address.
  [verified in the EA 1.69 exe] draw 0xA83C20 reads [g+0x2E0], 4-byte entry, `cmp [edi+0x78],0` and has no bounds test;
  BuildDrawList 0xA88FD0 clears (+0x2E4 = +0x2E0) and pushes against +0x2E4, so +0x2E4 is the end. Retail stays skipped.
- The detector reads a list entry only inside the count (own commit). A past-count draw is logged without the owner and its
  owner is not looked up in the free ring, also in the control.
- "Steam 1.67 only" texts corrected (ini, floorowner.h, retail SKIP lines in crashfx.cpp).
- Compiled: EA (/wd4505 on the command line), Steam, retail. `--floorowner` passes on Steam and EA; the 2 new mutants are killed on
  both. The older mutants were not rerun (run-mutants.ts is refused in lanes).
- EA fix queue forbids SECOND THREAD, "freed draw reused?" and "buffer reused?"; past count does not fail it (grep after each run).
  The 30-round control loop is a stress loop.
- OPEN: build and register a new EA set before the fix run (set floor-owner-0101-ea169 predates a3ee7c983c), then repin the queues.

## Past-count slots and set floor-owner-0101b-ea169 (2027-01-01, offline only, not run in game)
This replaces the "own commit" bullet and the OPEN line of "after merging a3ee7c983c".
- [verified disasm, EA 1.69 0xA8915F / 0xC217E0 and Steam 1.67 0xA8A61F / 0x8621C0] +0x2E0 is a vector: begin, end +0x2E4, end of the
  allocated block +0x2E8. BuildDrawList stores at end while end != +0x2E8, else calls the grow function, which allocates a new block.
- d342ea4626: the detector reads a past-count slot only with the fix off and only inside the block, and looks it up as any other.
  A hit ends in ", past count" (the queue regexes still match it) and the status adds "past count hits N". Past the block: logged
  "(not read)". A slot inside the block that was never written holds leftover bytes; it is only compared by address with the ring.
- With the fix on a past-count draw stays skipped and unread.
- `--floorowner` passes on Steam and EA; 4 mutants killed on both (by hand). EA, Steam and retail asi compile.
- Set `floor-owner-0101b-ea169` (lineage buildmode-decl-ea169) replaces `floor-owner-0101-ea169`, whose rows are removed: asi and ini
  from d342ea4626, ts3fixes and ts3agent are the same bytes (no C# change). Both EA queues pin it. The start command above is unchanged.
- Dry-run of both EA queues passes. Both list P pending-ledger: the ledger row of bugfix/floor-owner-delay-0101 has commit "undefined".
- OPEN: the game runs (starting one deletes a save backup, owner's OK needed).

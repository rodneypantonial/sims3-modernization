# epvenue-second-newgame: new steps (design only, NOT RUN, repros.json not edited)

Repro `clouded-epvenue-second-newgame-sv`, step numbers 1-based as of 28700f2d47 (54 steps).
Ring and keep-occupied refusals are in a8f33b3d3c (merge/clouding-final-1231), not in this branch.

## Harness addition needed (step language cannot carry a venue picked at run time)
`keep` stores a value found by path; a log_match answer is one line. Add to `keepVars` (used by repro.ts and
profile-world.ts): `"keep": {"venue": {"match": "lot=(0x[0-9A-F]{16}) out"}}` keeps capture group 1 of the answer,
and `"as": "dec"` stores `BigInt(group).toString()`. No match = same error path as a missing path. Add one self-check.

## Allowed refusals (lines `cloudedborn: ep-venue recloud lot=0x… stays in: <answer>`)
`near a household Sim`, `near the camera`, `a Sim is on the lot`, `heads there`, `a removed resident waits to return`,
`festival`. `heads there` is NOT verified as the feed op's answer text: read it in RtFeedOp's refusal path before pasting.

## Steps
Drop 15-19. Keep 20-22.
23 (replaces 23 and 24):
```json
{"cmd":"game_state","args":{},"until":{"cmd":"log_match","args":{"match":"cloudedborn: ep-venue recloud lot=0x[0-9A-F]{16} out"},"all":[{"path":"","matches":"^log_match: (?!none)"}],"everyS":2,"maxS":600,"sameMaxS":300,"hollow":"no EP venue went out (all refused or none tried)"},"note":"at least one venue must go out"}
{"cmd":"log_match","args":{"match":"cloudedborn: ep-venue recloud lot=0x[0-9A-F]{16} out"},"keep":{"venue":{"match":"lot=(0x[0-9A-F]{16}) out"},"venueDec":{"match":"lot=(0x[0-9A-F]{16}) out","as":"dec"}},"mustMatch":"^log_match: (?!none$)"}
{"cmd":"log_match","args":{"match":"(?<![\\s\\S])(?![\\s\\S]*ep-venue recloud lot=0x[0-9A-F]{16} stays in: (?![^\\n]*(near a household Sim|near the camera|a Sim is on the lot|heads there|a removed resident waits to return|festival)))[^\\n]*"},"mustMatch":"^log_match: (?!none$)","note":"a venue refused for a reason not on the list: FAIL"}
```
Add regexCases for the three regexes and the two keep matches.
25-29, 31, 33-35: unchanged.
30: args `["{{venueDec}}"]`.
32, 50: `"lot":"{{venue}}"`; drop `"show":"HarvestPlant"` in 32.
36: match `{{venue}} out[\s\S]*?cloudedborn: ep-venue recloud lot=0x[0-9A-F]{16} (out|stays in: )`.
39: `"lot":"{{venue}}"`.
45: `"recloud-in:{{venue}}"`, then add:
```json
{"cmd":"log_match","args":{"match":"recloud in lot={{venue}} [^\\n]*census=equal"},"until":{"cmd":"log_match","args":{"match":"recloud in lot={{venue}} [^\\n]*census=equal"},"all":[{"path":"","matches":"^log_match: (?!none)"}],"everyS":2,"maxS":120},"note":"the venue came back complete (hard)"}
```
46, 51: drop (live name census needs a "before" of a venue not known yet). Weaker than before: completeness now rests on
the census=equal line and on 50 against 32.
47: args `["{{venueDec}}"]`.
Queue `epvenue-second-newgame-1231-ea`: rewrite `note` and `offOnPurpose` text that names Central Park; logForbid
`recloud in lot=0x[0-9A-F]{16} census=differs` must be 0.
Steps 12, 36 keep sameMaxS = maxS: test-audit's 90% rule will flag them.

## release-route-sample-1231-ea: open repro change (route-sample-npc-sv)
Insert before step 35 (else a destroyed NPC reads HOLLOW "trip over", not FAIL):
```json
{"cmd":"reflect_call","args":{"path":"@obj:{{simId}}.HasBeenDestroyed.ToString","args":[]},"mustMatch":"^False$","note":"the Sim is not lost"}
```
Still open: an NPC reset (not destroyed) by the lot-out also reads HOLLOW at 35, never PASS.

## Dry-run of release-route-sample-1231-ea: refused
`Clouded.StaleRestore`, `Clouded.OlderPage`, `Clouded.UnboundHoldSteps` missing in the pinned ini
release-queues-1230-ea169 (release-5-misc-ea is refused the same way). Repin the ini with the packages.

## test-audit --at write on the two queues: exit 2, not fixed
V dialog-window (all three route-sample repros: dialog_expect 1800 s, agent cap 900), V log-match-none (npc and walk record steps #29, #49, #50 ... without mustMatch), V wait-progress (proof-j3-recloud-sv), P repro-sim-wait, P time-limit (route-sample jobs). All sit in repros.json or were there before this change.

## Corrections (2026-12-31, checked read-only; repros.json still not edited)
- No harness addition needed. `keep` already takes a regex (tools/harness/walk-target.ts keepVars):
  `"keep":{"venue":"/lot=(0x[0-9A-F]{16}) out/","venueDec":"/lot=(0x[0-9A-F]{16}) out/#dec"}`. No match or an empty
  capture = FAIL (fef897ef76). `{{hex:name}}` also exists. Ignore the `{"match":..,"as":..}` form above.
- Refusal text, clouding-final-1231 31f78f2938, mods/ts3fixes/src: the log line is
  `cloudedborn: ep-venue recloud lot=0x… stays in: recloud: recloud refused lot=0x…: <why>` (CloudedBorn.cs:2891).
  NPC on the lot or heading there: `a Sim is on the lot or heads there: <name> <r> (stays)`
  (CloudedRecloudTrigger.cs:556; `(retry)` becomes `(stays)` through RtStay, CloudedRecloud.cs:1868). Same family:
  `a planned route crosses the lot: <name> held=…` (Trigger.cs:555), `a Sim routes to the lot:` (CloudedRecloud.cs:1058),
  `a Sim a running situation names routes to the lot:` (:1057), `a tied Sim routes to the lot:` (:1056).
  Allow list for the third regex: `near a household Sim|near the camera|a Sim is on the lot|a planned route crosses the lot|routes to the lot:|a removed resident waits to return|festival`
  (`heads there` alone is covered by `a Sim is on the lot`). `the Sim check ran out of time` and `Sim check threw` stay unlisted (FAIL).
- Second venue 0x6C11001ADE9027C0 (7787005346103437248) is added later, so the kept venue must not be it: use
  `lot=(?!0x6C11001ADE9027C0)(0x[0-9A-F]{16}) out` in the step 23 until match and in both keeps.
- After load_save the line is `recloud reload-in lot=…` (CloudedRecloud.cs:3855, reloaded row, CloudedBorn.cs:2698),
  same session `recloud in lot=…` (:2649). Step after 45 must match `recloud (reload-)?in lot={{venue}} [^\n]*census=equal`,
  with `"mustMatch":"^log_match: (?!none$)"` and a `oneFlip` reason. logForbid: `(reload-)?in lot=… census=differs` 0.
- Without the 17-19 queue clear, other venue jobs may still run when step 27 clears the queue; step 36 is unaffected in
  text but this is untested.
- Steps 12, 23, 36: replace `sameMaxS` = `maxS` with `oneFlip` (each waits for one log line to appear).
- Object check kept: census=equal line plus save_lot 50 `same: venue-file` (step 32). Dropped: live census 16/46/51.
- route-sample-npc AND route-sample-walk: put
  `{"cmd":"reflect_call","args":{"path":"@obj:{{simId}}.HasBeenDestroyed.ToString","args":[]},"mustMatch":"^False$","note":"the Sim is not lost"}`
  before npc step 35 and walk step 33 (walk: the later check at 39 sits behind the HOLLOW "trip over" at 33, and
  `@sim` follows the active Sim, so use `@obj:{{simId}}`).
  Then both: HOLLOW = sampled before, trip never started, never released, NPC cancelled (npc only), no lot went out,
  trip over at lot-out. FAIL = Sim destroyed or missing at lot-out, trip interaction changed, wrong arrival lot,
  far lot left out, census missing/dupes. Walk step 37 "never arrived" is HOLLOW (hard, has `hollow`); npc 37 is soft
  and 39 FAILs. Walk 37 as HOLLOW may hide a real non-arrival: open.

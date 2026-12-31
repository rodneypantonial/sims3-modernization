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

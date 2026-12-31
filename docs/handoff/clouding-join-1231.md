# Clouding join 12-31: merged, not compiled, not tested

Worktree `C:\ts3wt\clouding-join-1231`, branch `merge/clouding-join-1231` (base c82f279ec4).
Merged: merge/othersims-port-1231 @ fd7f8bae7b (d4cd393e40), bugfix/fev-join-1228 @ 373f888028. Not pushed, not gated.

## Left
- Compile ts3fixes and ts3agent for EA 1.69 and Steam 1.67, and native (TS3_BUILD_DIR absolute, inside this worktree).
- Run selftests: farevents, waitinglocals, hookbodies, oldframes, ssremap, cloudedsliced, savebarrier, householdexempt,
  othersims, othersims-off, belongings, visitorclear, recloudtrigger, unloaddesim. Do not loosen a test.
- Junction to unlink before any removal: `C:\ts3wt\clouding-join-1231\game-copy` (points at the main checkout's game-copy).

## Checked
- Registry rows of the far-event lane overlap no other row; no far-event source counter slot collides (rough regex scan).
- Only new far-event doc is docs/1064; the duplicate doc numbers (04, 110, 113, 125, 1006) do not involve it.

## NPC party guests: farevnpcparty and cloudedothers both on (read, not run; no code change)
- cloudedothers takes a guest off the party only once `SomeGuestsHaveArrived` (CloudedOtherSimsSituationScope.cs:95,
  CloudedOtherSimsSituations.cs:64). farevnpcparty brings guests only while it is false (FarEventNpcParty.cs:140) and
  never re-invites a guest EA dropped (`!all.Contains(d)` in the bring).
- A claimed guest is refused before the acting ask: FarTake.cs:175 (LgTakeExcl, EventCrowd.cs:383), UnloadDesim.cs:50,
  FarSimRebuild.cs UdTied.
- Inferred, not traced: the gates ahead of OsSitActHolds in FarSimT4.cs:365, FarGroup.cs:225, CloudedHousehold.cs:171
  (NPC car drop, via UdOdd).
- A claim guard inside OsSit* is not a safe one-liner without checking FarEvent's own take (FarEvent.cs:1020).

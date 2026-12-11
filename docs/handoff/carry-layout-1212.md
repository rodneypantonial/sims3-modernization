# Handoff: carry-save reads the real lot record (2026-12-12)

Branch `bugfix/carry-layout-1212` from `feature/clouded-carry-save-1211` 0d1ca2d96.

## Step 1: is the old carry-save wrong? Yes, and it refused every lot (safe)
- Both wrong beliefs are in the code [verified]: every object has exactly one script part (`clouded-carry.inl` `ClCarryObjAt` `s == 1`,
  `ClCarryBuild` `chains != 1`); the stack number must be -1 (`ClCarryPatch` -4, `ClCarryStacks`). `carry-diff.ts` copies them.
- It reads the same record: `0x4D1A5589` of the held .nhd copy.
- Its parser on the 467 real lots of 4 saves (SV 134, IP 139, BP 97, CloudedFar-bp 97) [measured]: 69 parsed, **0 carried** (no lot
  has all stack numbers -1).
- On a mismatch it refuses before the pick and the lot is paged in as without carry-save. No wrong bytes can be written: the patch
  checks every field before it changes one. So: no damaged save, but the feature did nothing.

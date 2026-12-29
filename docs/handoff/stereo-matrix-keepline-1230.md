# stereo matrix: the keep line can never appear (2026-12-30)

- Cause: RecloudCore.Unchanged returns false (docs/370 §75.10), so every re-clouded lot is a CL_PAGED row and RcSaveLoad (CloudedRecloud.cs) pages it in before a save. "recloud save keep" is not reachable; the product works as designed.
- Second FAIL in the same job: reload case "Sims reset at load" unarmed (job had no agentArm; fix 406d1a0608 is not on this base).
- Same two faults: recloud-commit-savematrix-1230-ea.json (chain142), othersims-savematrix-ea169-1229.json (chain141). feature/clouding-savematrix-steam-1228 (b9c4107903) also asks for the keep line.
- Here: rerun3 queue; the save-matrix reload case re-clouds before the ON save. Other cases still save with the lot already in.
- Open: rerun3 live run; the clouded lot's objects are not compared after reload.

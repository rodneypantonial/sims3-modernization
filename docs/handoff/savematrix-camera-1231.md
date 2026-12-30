# savematrix-camera port (from ca91ced91c, base e7985807cd), 2026-12-31

Done in tools/harness/save-matrix.ts: putOut moves the camera 700 m off the picked lot and re-clouds the same lot (HOLLOW if the
camera is not proven 600 m off); lotsInCheck reads HOLLOW when the lot of a save was in again before the save.
Held save: a lot back early is already HOLLOW only when no lot is held at the start. Double save: no extra check.

Not checked: no game run; queue agentPackage not verified to answer camera {lot} with lot_centre or camera {pos,target};
no queue pins or notes changed; gate-check, selftest-all and mutants not run (task scope).

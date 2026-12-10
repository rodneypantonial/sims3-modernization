# Handoff: v0.3.4 contributor RC Steam checks (2026-12-11)
- Set rc-v034-1211 (release/v034-rc 3e9737bd9, 0.36.338-rc1210): asi 3e893218c76e, ini d52761c338b4, ts3fixes d0b085f5fb03 (tuning = rc-v034-1210 row, 1285/1285 equal), agent aa304400c1bf; builds.ts check OK x4; native selftest ok (build.cmd).
- Clouding OFF read back: [Clouded] Born=0 Verbose=0 RecordSkip=0 KeepScriptState=0; 37 kClouded* False, no other cloud tunable.
- Queues (dry-run exit 0): rc-v034-smoke-1211 (1), release-verify-v034-rc1211 (13), rc-v034-onswitch-1211 (22), ageupdupinst-rerun-rc1211 (1).
- Chain: probe-out/queue/chain-rc-v034.sh pauses clouded-1208x at its queue boundary (chain-run.lock), writes chain-clouded-1208x-left.txt, starts chain-clouded-1208x-resume.sh (chain clouded-1208x-r); chain-clouded-1208x2.sh waits for clouded-1208x-r END.
- OPEN: full selftest-all was still running at commit time (log in the agent scratchpad); rerun `node tools/selftest-all.ts` here if no result stamp in probe-out/selftest/.

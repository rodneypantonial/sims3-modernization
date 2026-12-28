# Handoff: recloud-marker-last-1228 (WIP)

Branch `bugfix/recloud-marker-last-1228` from 5b99ca8cb. Not pushed, nothing run in game, no gate, no selftest-all.

Switch `cloudedrecloudmarkerlast` (kCloudedRecloudMarkerLast, default ON): season/event markers go last in the drop (`RecloudCore.MoveLast`), and the dropped ids leave the marker's lists just before its Destroy (`RcMarkerPurge`). The purge is needed because `Dispose` (which calls `marker.Remove`) runs at the next ScriptTick [inferred, docs/370:8453], so a flush or the last slice would still AddToWorld destroyed objects.

Log per marker: `recloud: marker destroy lot= i= of= ms= purged=`.

Own mid-drop skips: FlKickTask, EaSpread.SeasonKick, SeasonImposter. FestivalHidden (read-only query) left. EA callers (Lot.ChangeSeason, build/buy, Edit Town move, marker alarms) NOT skipped: no new hook allowed; the page is already written and the page-in replays the season [inferred].

Checked: build-fixes package compiles (build/ts3fixes.package, tag rml1228). Unit tests + 3 mutants added in tools/selftest/recloud (result: see agent report).

Left: register EA + Steam builds (builds.ts), EA queue + dry-run (same festival venue lot out twice; marker destroy <= 50 ms, left=0, census equal after page-in, vis= equal before/after; iniBase game-copy/ts3native.ini.copyfirst1227-ea169-eacrash), docs/12387 section with pre-mortem and static review, index line, PLAN.md, fix-ledger row.

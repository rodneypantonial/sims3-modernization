# claude-autoclear export (2026-12-21)

Branch feature/claude-autoclear-export-1221 off master 6f20c79b66. Rodney approved build and publish of
rodneypantonial/claude-autoclear (public, free name). Stop at ~110k tokens with this file current.

## Plan
- Source stays this repo. `tools/export-plugins.ts` (Node >= 22.18, no deps) builds the plugin repo from a src->dst map,
  reuses guard/scrub from tools/publish-public.ts, refuses on any hit, runs every --self-check, commits as PUBLIC_AUTHOR,
  pushes with the publish-public.ts token flow. Plugin repo never edited by hand.
- Layout: `.claude-plugin/marketplace.json` (name claude-autoclear) with plugins:
  1. session-handoff: hooks/hooks.json (SessionStart/Stop/PostToolUse -> auto-handoff.ts; PreToolUse Write|Edit|Bash|PowerShell
     -> handoff-size-guard.ts; Stop -> cache-cold-log.ts; `node "${CLAUDE_PLUGIN_ROOT}/hooks/<f>.ts"`), hooks/config.ts,
     skills/handoff/SKILL.md, auto-clear mod (check first whether a plugin can ship a mod; else README copy-in to ~/.claude/mods/).
  2. context-trim: skills/trim-context/SKILL.md + README "Keeping context small" (nothing Sims-specific).
  3. lean-agent: agents/lean.md from ts3-lean.md, generic.
- Optional `.claude/claude-autoclear.json`, defaults {tz: Intl, statusFile STATUS.md, statusCap 12288, liveCap 4096,
  statusSections [], mainWarn 120000, autoClearAt 140000, hardLimit 180000}. Applies to auto-handoff.ts pht(), handoff-size-guard.ts
  sections+caps (exported plugin: enforce only when config file exists), auto-clear.ts STATUS path and prompt.
  Source change here behind config, defaults = today's behaviour.
- README: requirements, marketplace add / install commands, config, cache-cold rule (read ratio < 0.75, 8776-turn backtest,
  1 h TTL, warm up to ~60 min idle), idle handoff at 52 min. LICENSE = public Sims repo's.
- Publish: `GH_TOKEN="$PERSONAL_GITHUB_TOKEN" gh repo create rodneypantonial/claude-autoclear --public` only after clean export
  and file list read. Push via export script.
- Sims side (same branch, no public sync): `^\.claude/mods/` in removeMatch of tools/public-strip.json, night-window in guard
  allowlist, chain-attention + ledger-row-stop listed, docs/CONTRIBUTING-AGENTS.md.
- Merge: ts3-rule-reviewer + gate; ff master if no TIMING chain (`chain.ts status v036-plant-vanilla-1221`).

## Done
(nothing yet)

## Next
1. Check plugin-ships-mod question. 2. config.ts + hook edits. 3. export-plugins.ts. 4. content files. 5. tests. 6. publish.

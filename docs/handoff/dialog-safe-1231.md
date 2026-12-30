# dialog-safe-1231: accept_all no longer accepts unknown dialogs

Done: `dialog_expect accept_all` accepts only dialogs the step names (`title`, `names: [...]`); others go to the normal autopilot
(rule, naming dialog, only button, safe default = WARN with title/buttons/type, no safe word = BLOCKED, job fails).
Time portal confirm: rule declines unless travel_future/travel_home/travel_vacation ran within 15 min.
vanilla-steps (H-move) names the move flow dialogs. Selftest: tools/selftest/acceptall/run.ts (fails on 23a40db702).

Open: not run in game; no gate, no selftest-all, not pushed. tools/harness/live-tour.ts untouched (other agent).
Not checked: buttons of the dialogs old runs accepted (opportunity and phone chat popups). They now get the safe default
(declined) or BLOCKED; watch the first run for "safe default" WARNs and "no safe button".

# Family switch onto a clouded home (2026-12-27)

Rodney: when the picked family's house does not load, wait up to 20 s, then ask "Switch anyway?". Base: `bugfix/clouded-home-movein-1227`.
State: code, offline test and EA 1.69 package (not registered). No game run, gate, full selftest, mutant run record or push.

## Behaviour (behind `cloudedborn`, no new switch)
| Case | Result |
|---|---|
| Home not clouded | unchanged |
| Loads within 20 s | switch goes on, no dialog |
| Still out, Yes | family is played, lot still out |
| Still out, No, Edit Town | ExitEditTown returns false: EA shows the panel again, current family stays |
| Still out, No, picker | Play not run, arrows back on |
| World quitting | no dialog, no switch |
| Save started during the wait (Edit Town) | stay |
| Caller that cannot sleep | EA's switch, unasked |

Paths: Edit Town `SwitchToClick` + `EditTownModel.ExitEditTown` (CloudedFamilySwitch.cs); picker `PlayExisting` (CloudedPlayPick.cs,
ceiling was 60 s then play, now 20 s then ask). Decisions: CloudedPlayPickCore.cs, test `tools/selftest/playpick/run.ts`.
The Edit Town wait reuses `CmiLotIn`: it also ends early after two counted page-in refusals.
Log line: `cloudedborn: family switch lot=0x<16 hex> picker=0|1 result=switch|stay|drop`.

## After Yes (all [inferred] from source, none run)
- Sims stand on an empty plot; no new code deletes anything.
- Retry: the once-a-second must-load scan keeps paging the household's home, with its backoff. With objects on the lot native
  answers -7 for an active household's home until a reload.
- Save: with `kCloudedSaveComplete` every clouded row still out counts in `SgOut`, so the existing guard refuses the first normal
  save and names the lot; a later one is written after a full copy of the old save (Rodney 2026-12-24), possibly without the house.
  The dialog says so. Travel saves follow the guard's trip rules, not checked here.

## Pre-mortem
- The active home is not counted out, so a normal save is written without it (repro step 3 is the check).
- The picker dialog does not show from the LoopTask, or the picker stays in a half-pressed state after No.
- A patch is refused (`ts3fixes.applied`): the switch then behaves as before.

## Repro plan
Needs `saveguard-keepout:<lot>` (refuses every page-in of one lot) on a test save copy, `backup-docs.ts` first.
1. Keep out family B's home, Edit Town, switch to B: dialog after at most 20 s; No: still family A, panel back.
2. Same, Yes: B is active, `result=switch`; lot empty, page-in retries logged.
3. Save: refused once, lot named. Save again: full copy made, old file intact. Reload the old copy: house there.
4. `saveguard-on`: the lot loads with B on it (empty plot, no objects placed).
5. Picker: same with Play; No leaves the arrows usable and Play works again.
6. Control: lot not kept out: no dialog on either path.
The test agent has no step that presses a dialog button or SwitchToClick as far as checked: add test-only ones or run by hand.

## Repro: picker path written, not run (2026-12-27)
- Agent: `auto_dialog {expect|key}` presses only that dialog; kDialogRules answers ours with No; self-check
  `tools/selftest/switchdialog/run.ts`. `list_households {name}` answers `home_id` (decimal) and `home_id_hex`.
- Repros `family-switch-picker-{loads,no,yes,yes-save}-sv` (household Goth); queue
  `tools/harness/queues/family-switch-1227-ea169.json`, dry run preflight ok. Packages `*.family-switch-1227-ea169` registered.
- The picker path logs `picker=1` (`picker=0` is Edit Town). Case loads logs no `family switch` line: proof is RcIsOut true
  then `play pick ... paged=1`.
- No EA confirm dialog is accepted on the picker path: none expected from the existing picker repros [inferred]. If one shows,
  the wait for our dialog fails and nothing is pressed.
- Not done: `et_switch` (Edit Town, cases No and Yes), its gameplay-preconditions.csv row. Design: command takes
  `{action: switch, name}` in Edit Town (`et_move_lot {action:"enter"}`), sets `EditTownInfoPanel.sInstance.mInfo` =
  `BinModel.GetLotInfo(lot)`, calls `SwitchToClick` via RunAsync; accept EA's two dialogs with `auto_dialog {key, accept:true,
  rules:false}`: `Ui/Caption/GameEntry/EditTown:ChangeActiveHousehold`, then `...:LoseDescendantWarning` or `...:LoseWPWarning`.
- Before a gate row: et_switch cases, a game run, mutation record, PLAN.md and fix ledger, push.
- Unknown until run: recloud on an occupied NPC home; Play pressed again after No (picker flow state); object count stable.

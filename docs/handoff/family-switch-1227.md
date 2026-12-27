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

## Repro: design worked out, not written (context limit, 2026-12-27)
No repro, agent step, queue or index line yet. game-copy junction not made, reference-resolve check not run.
Paths below: agent = mods/ts3agent/src/plugin/Handlers.

Reuse:
- `auto_dialog` (HarnessHandlers.cs) presses; `dialog_expect {seconds}` without title holds the autopilot off every dialog (ApExpected).
- Without a hold, the autopilot's kSafeWords would answer "No" to our dialog by itself [inferred].
- kDialogRules row: fragment "could not be loaded, so the family would arrive on an empty lot" (lowercase), button "no".
  No = `auto_dialog {}`; Yes = `auto_dialog {accept:true, rules:false}`.
- Add to AutoDialog: arg `expect` (substring) and `key` (LocalizeString of it); throw unless the dialog text contains it, so no
  other dialog is ever pressed. Assert game_state modal_title first.
- Picker path: `enter_play_flow`, `picker_play {name}`, `picker_state`.
- `lot_objects {lot}` for the object count (Sims counted apart); `save_game {name:"TS3FSW1227"}`, `save_result`.
- `reflect_call Ts3Fixes.Fixes.CloudedBornCheck`: `recloud:0x<lot>` + `recloud-poll`, `saveguard-keepout:0x<lot>`, `saveguard-on`;
  `RcIsOut(<decimal>)` proves the lot is out.

One new command, `et_switch {action: find|switch, name?}` (StartPathHandlers.cs, row in docs/data/gameplay-preconditions.csv):
- find: non-active, non-service household with a home lot; return name, lot id hex and decimal (repro keeps them).
- switch (in Edit Town, `et_move_lot {action:"enter"}`): set `EditTownInfoPanel.sInstance.mInfo` = `BinModel.GetLotInfo(lot)`,
  call `SwitchToClick` through RunAsync (yielding task). Refuse if sInstance is null.
- EA 1.69 SwitchToClick [verified in IL] first shows two AcceptCancelDialogs when an active household exists:
  `Ui/Caption/GameEntry/EditTown:ChangeActiveHousehold`, then `...:LoseDescendantWarning` or `...:LoseWPWarning`. Accept each by `key`.
  ExitEditTown false restores the panel (set_Visible true).
- [inferred] reflection Invoke of the MonoPatcher-patched SwitchToClick runs ClickHook; the `family switch ... picker=0` line proves it.

Flow (new game 2 as in repro `clouded-movein-refused-sv`, steps 0-10, then): find B; lot_objects (keep total); recloud B's home;
keepout (cases 2-4); RcIsOut true; switch; answer. Case 1: recloud without keepout; expect `result=switch`, no dialog.
logRequire (missing = HOLLOW proof of "really out"): `page-in refused by keepout lot=0x<B>`,
`cloudedborn: family switch lot=0x<B> picker=[01] result=(stay|switch)`.
Case 3: after Yes `saveguard-on`, wait RcIsOut false, lot_objects total equals the kept one.
Case 4: log lines `save-guard: lot=0x<B> ... (save refused: EA keeps the old file)` then `(refused before: written as it is)`,
`save-guard: notice:` and `save-guard: full copy before the write`.
B needs a fixed home for the regexes: take it from a first `find` run or name a Sunset Valley household.
Open: does recloud accept an occupied NPC home by id (`recloud-npc` exists, so likely [inferred]).

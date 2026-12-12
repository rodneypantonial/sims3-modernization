# Handoff: event crowds with clouding and far-Sim on (2026-12-12, reading only; nothing built or run)

Base 1a7c83480. Paths: decompiled Sims3GameplaySystems unless said. V = verified in EA or our code, I = inferred.
Far = T4 record or far take (no Sim object, adult / young adult NPCs). Removed = stub, no Sim object, no record (children,
teens, elders, exceptions). EA sees both as `CreatedSim == null`.

## 1. Events

| Event | How EA picks, how many, when | Far / removed Sims | Covered |
|---|---|---|---|
| Season festival | Own autonomy of live Sims; target `MetaAutonomyTuning.DesiredNumSims` (:287, cap by processor class 4/9/13/20, :299), scaled by live Sims / `GetTotalSimsRequired` (`Autonomy.cs:2400`) V. The numbers are in the venue XML, not on disk | **Thin or empty**: none come, and the target shrinks V | G1 in part: at most 8 live Sims within 250 m, woken at home only once a viewer is near = empty start V |
| Gig audience (`Gig.cs:176`), SimFest (`ShowStage.cs:6131`, :6220), DJ show (:909), film promotion, vaccination | `Lot.RouteRandomNPCSimsHere` (`Lot.cs:7395`): random from `LotManager.Actors`, at most 50 tries, asked number minus Sims on the lot V | **Thin**: a far Sim is never in the list V | nothing |
| NPC party (house, pool, costume, feast, bonfire, keg, LAN, masquerade, tailgating, victory) | Host live only: `RemoveInvalidHosts` (`NpcParty.cs:1178`, :1261) drops `CreatedSim == null`. 3-6 guests (:814) from descriptions, made in one loop (:2538) V | **Fewer or no parties**; guests fine, but a burst | **G3 does not work**, see below |
| Household party (birthday, wedding, bachelor, teen, slumber, feast, gift, pool, costume, University kinds) | Guest list; descriptions, `Instantiate(Parent.Lot)` in one loop at invite time (`HouseParty.cs:308-313`) V | Guests come; burst of builds V | EA itself |
| Wedding party with a fiance who lives elsewhere | `WeddingParty.cs:56` refuses when `Partner.CreatedSim == null` V | **Cannot be planned** if the fiance was removed I | nothing |
| Prom | Every teen, made by `InstantiateOffScreen(LotHome)`, in batches (`PromSituation.cs:1032-1060`) V | Teens come; each may page its clouded home in I | EA itself |
| NPC show | Live performers only, else a random townie **loses its job and gets a performer career** (`NPCShowManager.GetRandomNPC`) V | Wrong career changes when the real performers are far V | nothing |
| Bar / club night, beach, park | Same as the festival (venue target) V | Thin V | G1, 8 at most |
| Protest (University) | Starter from live Sims (`ImprovedProtestSituation.cs:2735`) V; joiners live I | Fewer, thin | nothing |
| Lecture, lab | Classmates only if live (`AcademicSituationBase.cs:44`), professor made (:89) V | Thin class | nothing |
| Graduation | Only partly read (`CollegeGraduation.cs:255` acts on live Sims) | not known | nothing |
| Field trip, trick-or-treat | Field trip from live Sims (`FieldTripSituation.cs:491`) V; choice of trick-or-treat children not read | Removed children missing I | nothing |
| Shows inside a rabbit hole | Inside, not visible | - | not needed |
| Into the Future | No crowd event class seen in a file-name search | - | not checked further |

**G3 defect V:** our hook sits on `ChooseHostAndGuests` (`Liveness.cs`, `ApplyLiveness`), but EA has already removed every far
host in `RemoveInvalidHosts` (`NpcParty.cs:1178`, before :1183). A far host never reaches the hook. The test op
`npcparty-t4` uses the same path, so it will answer REFUSED. docs/1002 §6.1 is wrong on this point.

G6 only keeps the festival lot loaded from 1 h before opening. It brings nobody.

## 2. Smallest addition

One demand list in `LivenessCore`: lot, target, source. The existing G1 loop serves it before the normal floor.

| Part | What | For the 19th | Effort |
|---|---|---|---|
| E1 festival | For each loaded festival lot: target = max of EA's `DesiredNumSims` now and in 1 sim h, x min(1, residents / `GetTotalSimsRequired`), residents = live + far + removed, minus Sims on or going to the lot. Not bound by the 8 or by 250 m. EA's function already switches to the "household is here" number once a household Sim is there or on its way | **must** | 40-60 min |
| E2 spawn and spread | One Sim per real second, at an unseen point near the event lot, not at home; then the existing `FsvPush`. Fills in the hour before opening, so no empty start. No unseen point: at home, as G1 now | **must** | 30-40 min |
| E3 removed Sims | Also use `clouddesimreturn` claims (teens, elders; the far pool has adults only); the claim ends when the Sim is made | **must** if the smoke shows too few far Sims | 30 min |
| E4 G3 repair | Hook `RemoveInvalidHosts`: remember far hosts that pass EA's other tests, put them back; the present hook then wakes the chosen one. Pool party: skip if the home lot is out | **must** | 20-30 min |
| E5 shows | Hook `RouteRandomNPCSimsHere`: the missing number becomes demand for that lot | can wait, first after E4 | 30 min |
| E6 party burst | Wake household and NPC party guests one per second in the 30 min before the invite | can wait (hitch only) | 30 min |
| E7 exclusions | Never remove the fiance of a household Sim (must) or an NPC performer (can wait) | fiance **must** | 15 min each |

Must total: about 2.5-3 h with selftests, plus the game runs.

- Limit: at most 20 extra live Sims (EA's highest venue cap) over all events; nearest event first. No page-in for a crowd.
- Never taken: household, selected, unknown scope, role, service, Sims at work, at school or asleep (`LgT4`, `LgIdle`).
- After the event: target is 0 after closing [I], EA sends them home; far-Sim takes them again when unseen.
- Season, festival and hours are read live at each check, never kept (players change them during play).
- A woken Sim must not go far while the event runs: pending until it arrives, then a Sim on an event lot counts as busy.

Open: EA's festival numbers (read once in the smoke); whether `NumSimsGoingToOrAtThisLot` counts a pushed Sim at once; the
spot of `InstantiateOffScreen(lot)` (`Service.GetPositionInRandomLot`, not read), so whether guests can appear in view.

## 3. Test

A festival is tied to the season and its opening hours; no weekday test was seen in EA's code. Existing op, used in repro
`clouded-festival-vanilla-sv` (queue clouded-festival-1209): `test_env {season, hour}`; read-back `CloudedBornCheck festival-state:any`.
The season set changes at the 3:00 kick, day 0 may show the construction set. Take **fall**, Sunset Valley, fixed seed and hour.

Draft, text only; the queue JSON is NOT written. Pins placeholder: `PIN-event-crowds-1212`.

| Job | Arm | Steps | Minutes (estimate) |
|---|---|---|---|
| ev-smoke | on | load, festival open, one `live_census` at the lot, target line read back, season change read live | 8 |
| ev-van | clouding and far off | fall, past day 0 and 3:00; clock 1 h before opening; send one household Sim; `live_tour` camera on the lot; `live_census` every 10 sim min for 4 sim h; then a house party, 8 named guests, census for 3 sim h | 20 |
| ev-on | clouding, far-Sim, E1-E4, E7 on | identical | 20 |

Total about 48 min. Same guest list in both arms, at least 4 of the 8 far or removed in `ev-on` (else HOLLOW). The party needs a
harness step (EA `HouseParty` ctor); I did not check whether one exists.

Pass: festival, best mean of three samples in a row on >= 0.75 x vanilla; first sample after the household arrives >= 0.5 x
vanilla and >= 1; party guests arrived >= 0.75 x vanilla; `player` 0; no Sim made in view; no new hitch over 100 ms from the fill.
HOLLOW if vanilla's peak is under 4.

`liveness-ratio.ts` ("noticeable" mode) needs its own event limit: count per **lot** (not within 60 m), peak ratio 0.75 and start
ratio 0.5, judged apart from the mean of normal places, so a good street cannot hide an empty festival. One run per arm is
thin evidence: repeat once when the result is between 0.65 and 0.85.

## 4. Next

1. Build E4, E1 and E2 on this branch (switch `eventcrowd`, default off until ev-on passes), selftest with `tools/selftest/liveness`.
2. Correct docs/1002 §6.1 for G3. 3. Write the queue JSON and the party step. Ledger and docs/index.md lines are not added yet.

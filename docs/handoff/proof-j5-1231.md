# proof-j5-1231: faulty-mod guards on clouded lots (J5)

Branch `feature/proof-j5-1231`. Queue `tools/harness/queues/proof-j5-1231-ea.json` (EA, pinned to clfinal1231d-ea169, about 30 min, three jobs). NOT RUN. All lines below come from a code read.

## Local prerequisite (not in git)
`game-copy/mod-sets/proof-j5-1231-errortrap/`: `NRaas_ErrorTrap.package` copied from `game-copy/nraas-packages-1213/`, plus `set.json` (file, mod, bytes, sha256). The harness installs it for job 1 only and removes it afterwards.

## Switch, trigger, line
| Switch | Trigger | Line |
|---|---|---|
| kCloudedModGuardG1 | `recloud-guard:move:F` / `:D` (repro clouded-modguard-ops) | `recloud: guard act=cancel entry=E2 phase=F`, `act=flush entry=E2 phase=D` |
| kCloudedModGuardG2 | `recloud-guard:destroy:F` / `:D` | `guard act=cancel entry=E5 phase=F`, `act=tombstone entry=E5 phase=D`, `guard tombstone ... destroyed=1` |
| kCloudedErrorTrap | NRaas ErrorTrap load scan in the same loads | `errortrapcloud: ErrorTrap found ... guard=on`, `load scan done, kept=[1-9]` |
| kCloudedMasterPush | repro clouded-masterpush-sv | `clouded-masterpush: ... list-fx=1`, `check ... dependents=N equal` |
| kCloudedRecordSkip | repro clouded-recskip-sv-fixed | `recskip: pick ... skips=N`, `census ... differs=0` |

## Not proven by this queue
- kCloudedModGuardLog: its only distinct line, `recloud: frozen dirty-why`, needs a freeze that ends dirty, and with G1 on the freeze is cancelled instead. Nothing forces it.
- A script mod that throws in a handler: no fixture exists. The faults are the harness ops standing in for a mod's outside write. Own mod package not built.
- ErrorTrap: whether a healthy Bridgeport load queues anything is unknown. `kept=0` fails the job (never PASS), but the verdict says FAIL, not HOLLOW: read it as HOLLOW.
- A refused guard-test op also reads FAIL (missing guard line).

## Next step
Run the queue. If job 1 misses only the ErrorTrap line with `kept=0`, the fault did not happen.

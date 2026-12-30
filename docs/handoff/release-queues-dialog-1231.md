# Release queues dialog window (12-31)

Branch `bugfix/release-queues-dialog-1231`, from 86f7a59df5. Test files only, not pushed.

Done: dialog window 900 s and armed again (12f3b0eeba), family switch save names (fded24d68b), shipped CallSites value and `iniDiffOk` reasons (ba31208da5).

Open: release queues 2, 3, 4, 4b, 5 and resortstaff still refuse on `Clouded.StaleRestore` and `Clouded.OlderPage` until the final ini is pinned. `release-1-matrix-ea.json` not touched.

Possible silent PASS to look at: `save-own-a` (`save-own-make-q-1230`) does not check the lot is still out at its save step.

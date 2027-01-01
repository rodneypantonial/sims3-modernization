#!/bin/bash
# Group 1, 8 jobs, about 156 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-09 \
  'tools/harness/queues/resort-guests-1231-ea.json?--only=resortguest' \
  'tools/harness/queues/visit-home-rerun1-1231-ea.json' \
  'tools/harness/queues/clouding-off-l1-rerun1-1231-ea.json' \
  'tools/harness/queues/release-1-matrix-ea.json?--only=release-matrix-alarmcarry-ea' \
  'tools/harness/queues/proof-stone-1231-ea.json'

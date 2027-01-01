#!/bin/bash
# Group 1, 13 jobs, about 222 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-08 \
  'tools/harness/queues/proof-j2-1231-ea.json?--only=j2-packs,j2-cars' \
  'tools/harness/queues/farwake-1231-ea.json' \
  'tools/harness/queues/release-route-sample-1231-ea.json' \
  'tools/harness/queues/release-resortstaff-ea.json' \
  'tools/harness/queues/release-proof-three-1231-ea.json' \
  'tools/harness/queues/slcancel-leftover-1230-ea.json'

#!/bin/bash
# Group 2, 6 jobs, about 232 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-13 \
  'tools/harness/queues/homewake-matrix-1231-ea.json' \
  'tools/harness/queues/recloud-gap-detach-1231-ea.json' \
  'tools/harness/queues/proof-routetied-cancel-0101-ea.json?--only=sv-proof-routecancel'

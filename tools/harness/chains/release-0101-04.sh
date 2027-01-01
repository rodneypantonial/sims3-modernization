#!/bin/bash
# Group 1, 10 jobs, about 129 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-04 \
  'tools/harness/queues/recloud-walk-stale-forced-1231-ea.json' \
  'tools/harness/queues/epvenue-second-newgame-1231-ea.json' \
  'tools/harness/queues/proof-errortrap-1231-ea.json' \
  'tools/harness/queues/proof-firedamp-1231-ea.json' \
  'tools/harness/queues/proof-fireparty-1231-ea.json' \
  'tools/harness/queues/proof-npccancel-1231-ea.json' \
  'tools/harness/queues/proof-shopstock-1231-ea.json' \
  'tools/harness/queues/clouded-frozen-requeue-contract-r7-0101.json'

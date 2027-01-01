#!/bin/bash
# Group 1, 3 jobs, about 201 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-05 \
  'tools/harness/queues/clouding-savematrix-frozen-requeue-quiet-town-1231.json' \
  'tools/harness/queues/npc-trip-0101-ea.json?--only=npctrip-visit'

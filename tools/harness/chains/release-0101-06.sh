#!/bin/bash
# Group 1, 2 jobs, about 153 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-06 \
  'tools/harness/queues/npc-trip-0101-ea.json?--only=npctrip-save' \
  'tools/harness/queues/proof-j3-1231-ea.json'

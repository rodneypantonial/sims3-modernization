#!/bin/bash
# Group 2, 2 jobs, about 202 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-10 \
  'tools/harness/queues/npc-visitor-service-0101-ea.json'

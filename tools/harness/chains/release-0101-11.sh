#!/bin/bash
# Group 2, 4 jobs, about 210 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-11 \
  'tools/harness/queues/npc-trip-0101-ea.json?--only=npctrip-guest' \
  'tools/harness/queues/rabbithole-cloud-1231-ea.json?--only=rhcloud-cityhall-on,rhcloud-cityhall-off,rhcloud-inside-day'

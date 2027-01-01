#!/bin/bash
# Group 1, 2 jobs, about 55 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-16 \
  'tools/harness/queues/clouding-several-switch-0101-ea.json' \
  'tools/harness/queues/clouding-edit-town-0101-ea.json'

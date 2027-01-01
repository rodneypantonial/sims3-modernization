#!/bin/bash
# Stop by hand when the first job is HOLLOW: --stop-on-fail does it, any non-zero queue exit counts.
# Group 1, 2 jobs, about 65 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-16 --stop-on-fail \
  'tools/harness/queues/clouding-several-switch-0101-ea.json' \
  'tools/harness/queues/clouding-edit-town-0101-ea.json'

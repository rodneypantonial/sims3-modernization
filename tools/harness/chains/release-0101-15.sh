#!/bin/bash
# Group 2, 1 job, about 108 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-15 \
  'tools/harness/queues/clouding-recskip-gates-rerun1-1224.json'

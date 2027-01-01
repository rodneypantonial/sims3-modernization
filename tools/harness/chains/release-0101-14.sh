#!/bin/bash
# Group 2, 1 jobs, about 110 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-14 \
  'tools/harness/queues/proof-routetied-cancel-0101-ea.json?--only=sv-proof-tiedcancel'

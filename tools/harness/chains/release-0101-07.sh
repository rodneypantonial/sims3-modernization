#!/bin/bash
# Group 1, 12 jobs, about 231 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-07 \
  'tools/harness/queues/proof-j4-clouding-1231-ea.json?--only=j4-sv-gates,j4-ip-water,j4-tombs-egypt,j4-timestatue-ol,j4-horsejump-ap' \
  'tools/harness/queues/proof-j5-1231-ea.json' \
  'tools/harness/queues/proof-j6-1231-ea.json' \
  'tools/harness/queues/homewake-force-1231-ea169.json?--only=homewake-refuse-1231-ea169' \
  'tools/harness/queues/proof-j2-1231-ea.json?--only=j2-all,j2-lease'

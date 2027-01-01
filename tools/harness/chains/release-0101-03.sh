#!/bin/bash
# Group 1, 4 jobs, about 32 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-03 --stop-on-fail \
  'tools/harness/queues/clouding-on-proof-1230-ea.json?--stop-on-fail' \
  'tools/harness/queues/grave-save-1231-ea.json?--stop-on-fail' \
  'tools/harness/queues/lot-page-copy-1228-ea169.json?--only=page-copy-hdr-ea169&--stop-on-fail' \
  'tools/harness/queues/lot-repair-page-1228-ea169.json?--only=lot-repair-trip-ea169&--stop-on-fail'

#!/bin/bash
# Group 2, 9 jobs, about 194 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-12 \
  'tools/harness/queues/rabbithole-cloud-1231-ea.json?--only=rhcloud-inside-eject' \
  'tools/harness/queues/rabbithole-resort-1231-ea.json' \
  'tools/harness/queues/homes-at-load-1231-ea.json' \
  'tools/harness/queues/homewake-force-1231-ea169.json?--only=homewake-on-1231-ea169,homewake-off-1231-ea169'

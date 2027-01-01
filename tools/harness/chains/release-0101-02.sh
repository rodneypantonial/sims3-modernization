#!/bin/bash
# Group 1, 19 jobs, about 229 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-02 --stop-on-fail \
  'tools/harness/queues/release-1-matrix-ea.json?--only=release-matrix-bp-trip-ea&--stop-on-fail' \
  'tools/harness/queues/spawnclear-proof-merged1-1230-ea.json?--stop-on-fail' \
  'tools/harness/queues/reload-world-1229-ea.json?--stop-on-fail' \
  'tools/harness/queues/release-4-saveown-ea.json?--stop-on-fail' \
  'tools/harness/queues/release-1-matrix-ea.json?--only=release-matrix-damaged-ea&--stop-on-fail' \
  'tools/harness/queues/release-3-lotrepair-ea.json?--stop-on-fail' \
  'tools/harness/queues/release-1-matrix-ea.json?--only=release-matrix-pageinfirst-ea&--stop-on-fail' \
  'tools/harness/queues/release-2-famswitch-ea.json?--stop-on-fail' \
  'tools/harness/queues/release-5-misc-ea.json?--only=recloud-marker-last-sv,hhcleanup-keep-recorded-ea,hhcleanup-keep-unrecorded-ea&--stop-on-fail'

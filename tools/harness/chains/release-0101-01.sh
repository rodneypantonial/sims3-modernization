#!/bin/bash
# Group 1, 5 jobs, about 52 min. Plan and stop rules: docs/handoff/release-chains-0101.md. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-01 --stop-on-fail \
  'tools/harness/queues/pair-mismatch-1230-ea.json?--stop-on-fail' \
  'tools/harness/queues/cloud-step-stall-smoke-1231-ea.json?--stop-on-fail' \
  'tools/harness/queues/release-1-matrix-ea.json?--only=release-matrix-bp-smoke-ea&--stop-on-fail' \
  'tools/harness/queues/release-5-misc-ea.json?--only=trip-wait-stuck&--stop-on-fail'

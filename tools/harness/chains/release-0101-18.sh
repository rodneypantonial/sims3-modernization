#!/bin/bash
# Rabbit hole gaps, 4 jobs, about 155 min (40 + 40 + 40 + 35): C, A, A, B. Stops on a FAIL or HOLLOW. Repin first; run from this folder (bash <this file>), one chain at a time.
exec node "$(dirname "$0")/../chain.ts" start release-0101-18 --stop-on-fail \
  'tools/harness/queues/rabbithole-gaps-0101-ea.json?--stop-on-fail'

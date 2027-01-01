#!/bin/bash
# Group 2, 6 jobs, about 197 min: the rabbit hole queue, smoke job first. Stops on a FAIL or HOLLOW. Repin first; run from this folder (bash <this file>), one chain at a time.
# rhcloud-cityhall-off is not here (chain.ts cannot run a job on condition). If rhcloud-cityhall-on FAILs, start a chain with 'tools/harness/queues/rabbithole-cloud-1231-ea.json?--only=rhcloud-cityhall-off'.
exec node "$(dirname "$0")/../chain.ts" start release-0101-17 --stop-on-fail \
  'tools/harness/queues/rabbithole-cloud-1231-ea.json?--only=rhcloud-smoke,rhcloud-cityhall-on,rhcloud-inside-day,rhcloud-inside-eject,rhcloud-inside-household,rhcloud-auto&--stop-on-fail'

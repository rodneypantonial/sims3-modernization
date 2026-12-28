# route-frames-d2-1228 handoff (2026-12-28)

Branch bugfix/route-frames-d2-1228 from 73326d37b, not pushed.

Fixed in source (one commit per file; they build only together): RaResolveRest, RaNear, RaNearRing, RaPlacesPlan,
RuNearPlan (both), RuPlace, RuFirePlan, RuBegin, SrNearPlan, SrBegin, VlPlace, VlBegin. Frames hold SaveHold numbers.

Checked: tools/setup/build-fixes.ts (1.67 refs) compiles. waitinglocals: was still running at handoff.

Left:
- EA 1.69 build; hookbodies (allow.txt lines, reason "one transient restart at load, accepted by Rodney for all older releases");
  saveaudit; householdexempt; selftests reachassist, reachuse, socialreach, viewlenient.
- Extend the strict waitinglocals list (tools/selftest/waitinglocals) with these methods; prove it fails on 73326d37b bodies.
- Read the diff once: static review not done. ViewLenient's probe (RuNearPlan with a VlCase local) only passes keys now,
  its own local stays (diagnostic, not checked whether it runs on a Sim task).
- ReachAssist.TryResolve: only live caller found is BlockedUse.cs:924 (frozen RouteReach2_v035, allowlisted). Frozen
  RouteReach_v035 / RouteView_v035 call RuBegin / VlBegin and still hold their own case (not ours to change).
- BlockedUse.cs RuStart / RouteReach2 area not checked for own holds (another lane's file).

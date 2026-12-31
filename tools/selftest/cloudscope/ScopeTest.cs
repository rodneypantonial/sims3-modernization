using System; using Ts3Fixes; using C = Ts3Fixes.CloudScopeCore;
static class T {
  static int bad;
  static void Is(string n, object got, object want) { if (!got.Equals(want)) { bad++; Console.WriteLine("FAIL " + n + ": " + got + " want " + want); } }
  // all false but live = readable Sim without a household and without a link
  static int D(string on) { Func<string, bool> h = k => (" " + on + " ").Contains(" " + k + " ");
    return C.Decide(h("gone"), !h("dead-state"), h("noact"), h("sel"), h("nodesc"), h("nohh"), h("same"), h("was"), h("kin"), h("link"), h("rec")); }
  static int Main() {
    Is("gone", D("gone sel"), C.kGone); Is("not live", D("dead-state noact"), C.kNotLive); Is("no active wins over other", D("noact"), C.kNoActive);
    Is("selected guest wins over other", D("sel"), C.kSelected); Is("no desc", D("nodesc nohh"), C.kNoDesc); Is("active", D("same"), C.kActiveHh);
    Is("other wins over kin", D("kin was link rec"), C.kOtherHh); Is("was", D("nohh was kin"), C.kWasHh); Is("kin", D("nohh kin link"), C.kKin);
    Is("linked", D("nohh link rec"), C.kLinked); Is("record", D("nohh rec"), C.kRecord); Is("no hh", D("nohh"), C.kNoHh);
    for (int i = 0; i <= 12; i++) Is("household " + i, C.Household(i), i <= 10);
    Is("names", C.Name(0) + C.Name(1) + C.Name(10) + C.Name(11) + C.Name(12) + C.Name(99), "gonethrewrecordother-hhno-hhthrew");
    Is("npc grave", C.Record(true, true, false, false, false), false); Is("no grave", C.Record(true, false, false, false, false), true);
    Is("moveable", C.Record(true, true, true, false, false), true); Is("own id", C.Record(true, true, false, true, false), true);
    Is("genie", C.Record(false, false, false, false, true), true); Is("alive", C.Record(false, false, false, false, false), false);
    return bad == 0 ? 0 : 1; } }

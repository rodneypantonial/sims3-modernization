using System; using Ts3Fixes; using C = Ts3Fixes.OtherSimsCore;
static class T {
  static int bad;
  static void Is(string n, object got, object want) { if (!got.Equals(want)) { bad++; Console.WriteLine("FAIL " + n + ": " + got + " want " + want); } }
  static int Main() {
    int[] order = { 13, 7, C.kGhost, 6, 4, 5, 8, 3, 2, 1, 10, 11, 9, 12, 0 };
    for (int i = 0; i <= 14; i++) { bool[] b = new bool[14]; for (int k = i; k < 14; k++) b[k] = true;   // i and everything after it
      Is("order " + i, C.Type(b[0], b[1], b[2], b[3], b[4], b[5], b[6], b[7], b[8], b[9], b[10], b[11], b[12], b[13]), order[i]); }
    Is("names", C.TypeName(0) + C.TypeName(13) + C.TypeName(99) + C.TypeName(-1), "nonetiednonenone");
    Is("acts", C.ActName(0) + C.ActName(1) + C.ActName(2), "holdleavepass");
    Is("clear", C.LotMayClear(2, 0, 0), true); Is("one holds", C.LotMayClear(2, 1, 0), false); Is("household", C.LotMayClear(2, 0, 1), false); Is("empty", C.LotMayClear(0, 0, 0), false);
    Is("held", C.HeldBack(6, "service, Genie"), true); Is("not held", C.HeldBack(4, "service,genie"), false); Is("whole name", C.HeldBack(10, "riders"), false); Is("no list", C.HeldBack(6, null), false);
    string d = "genie, service.Butler,vehicle";
    Is("kind held", C.HeldBy(7, "Butler", d), "service.Butler"); Is("other kind goes", C.HeldBy(7, "Maid", d) == null, true); Is("kind of another type", C.HeldBy(1, "Butler", d) == null, true);
    Is("whole type holds every kind", C.HeldBy(7, "Maid", "service"), "service"); Is("kind unknown", C.HeldBy(7, null, d) == null, true); Is("no kind, no dot match", C.HeldBy(7, "", "service.") == null, true); Is("kind needs the kind", C.HeldBack(7, d), false);
    Is("this round", C.LeavingHolds(5, 5), true); Is("next", C.LeavingHolds(5, 6), true); Is("after", C.LeavingHolds(5, 7), false);
    Is("wait", C.Exit(false, true, 29, 30), 0); Is("gone", C.Exit(true, true, 99, 30), 1); Is("off", C.Exit(false, false, 99, 30), 1); Is("timeout", C.Exit(false, true, 30, 30), 2);
    Is("urn destroyed", C.UrnEnd(true, false, false), 0); Is("urn settled", C.UrnEnd(false, true, false), 0);
    Is("urn orphan", C.UrnEnd(false, false, false), C.kUrnRule); Is("urn orphan at home", C.UrnEnd(false, false, true), C.kUrnPlace);
    Is("one line", C.OneLine("a\r\nb"), "a  b");
    return bad == 0 ? 0 : 1; } }

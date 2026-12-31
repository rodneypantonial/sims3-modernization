using System;
using System.Collections.Generic;
using Ts3Fixes;

static class RowsTest
{
    static int sBad;
    static void Eq(object got, object want, string name)
    {
        if (!object.Equals(got, want)) { sBad++; Console.WriteLine("FAIL " + name + ": got " + (got ?? "null") + ", want " + (want ?? "null")); }
    }

    // the native side: one chosen row, read bit by bit
    sealed class Channel
    {
        public readonly List<string> Lines = new List<string>();
        public bool SendOk = true, Answer = true;
        public ulong[] Row;              // { key, n, v0.. } of the chosen row
        public ulong[] Keys;             // answers to "rowat"
        public int DieAfter = -1;        // asks left before the channel stops
        public bool Send(string line)
        {
            Lines.Add(line);
            if (Keys != null && line.StartsWith("rowat "))
            {
                int i = int.Parse(line.Substring(line.LastIndexOf(' ') + 1));
                Answer = i < Keys.Length;
                if (Answer) Row = new[] { Keys[i] };
            }
            return SendOk;
        }
        public bool Ask(uint v)
        {
            if (DieAfter == 0) return false;
            if (DieAfter > 0) DieAfter--;
            if (v == 0) return Answer;
            int field = (int)(v - 1) / 64, bit = (int)(v - 1) % 64;
            return Row != null && field < Row.Length && (Row[field] >> bit & 1) != 0;
        }
    }

    static SimRowsCore Open(Channel c)
    {
        var s = new SimRowsCore(c.Send, c.Ask); s.Opened(true, "w.nhd"); s.Noted(false, false); c.Lines.Clear(); return s;
    }

    static RowState Get(SimRowsCore s, ulong key, out string values)
    {
        ulong[] v; RowState st = s.Get("mummy", key, out v);
        values = v == null ? "null" : string.Join(",", Array.ConvertAll(v, x => x.ToString()));
        return st;
    }

    static void Load()
    {
        var c = new Channel(); var s = new SimRowsCore(c.Send, c.Ask);
        s.Opened(true, "w.nhd"); Eq(s.Ready, false, "no load before the travel note"); Eq(c.Lines.Count, 0, "nothing sent early");
        s.Noted(true, false); Eq(s.Ready, true, "ready"); Eq(c.Lines[0], "rowload 1 w.nhd", "travel keeps rows");
        s.Noted(false, false); s.Opened(true, "w.nhd"); Eq(c.Lines.Count, 1, "one rowload per world load");
        s.Quit(); Eq(s.Ready, false, "quit"); s.Noted(false, false); Eq(c.Lines.Count, 1, "quit forgets the world");

        c = new Channel(); s = new SimRowsCore(c.Send, c.Ask); s.Noted(true, true); s.Opened(true, "w.nhd");
        Eq(c.Lines[0], "rowload 0 w.nhd", "moving does not keep rows");
        c = new Channel(); s = new SimRowsCore(c.Send, c.Ask); s.Opened(false, "w.nhd"); s.Opened(true, ""); s.Noted(false, false);
        Eq(c.Lines.Count, 0, "no store, no rowload");
        c = new Channel(); c.Answer = false; s = new SimRowsCore(c.Send, c.Ask); s.Opened(true, "w.nhd"); s.Noted(false, false);
        Eq(s.Ready, false, "refused load");
        c = new Channel(); c.SendOk = false; s = new SimRowsCore(c.Send, c.Ask); s.Opened(true, "w.nhd"); s.Noted(false, false);
        Eq(s.Ready, false, "load not sent");
    }

    static void NotReady()
    {
        var c = new Channel(); var s = new SimRowsCore(c.Send, c.Ask); string v;
        Eq(s.Save(), false, "save not ready"); Eq(s.Put("mummy", 1, null), false, "put not ready");
        Eq(s.Remove("mummy", 1), false, "remove not ready"); Eq(Get(s, 1, out v), RowState.NotReady, "get not ready");
        Eq(s.Keys("mummy") == null, true, "keys not known"); Eq(c.Lines.Count, 0, "nothing sent when not ready");
    }

    static void Write()
    {
        var c = new Channel(); var s = Open(c);
        Eq(s.Put("mummy", 7, new ulong[] { 1, 2 }), true, "put"); Eq(c.Lines[0], "rowput mummy 7 1 2", "put line");
        Eq(s.Remove("mummy", 7), true, "remove"); Eq(c.Lines[1], "rowdel mummy 7", "remove line");
        Eq(s.Save(), true, "save"); Eq(c.Lines[2], "rowsave", "save line");
        c.Lines.Clear();
        Eq(s.Put("mummy", 7, new ulong[9]), false, "too many values"); Eq(s.Put("a b", 7, null), false, "bad owner put");
        Eq(s.Remove("a b", 7), false, "bad owner remove"); Eq(c.Lines.Count, 0, "refused lines not sent");
        c.Answer = false; Eq(s.Put("mummy", 7, null), false, "put refused"); Eq(s.Save(), false, "save refused");

        foreach (string ok in new[] { "a", "z9-", "0", "abcdefghijklmno" }) Eq(SimRowsCore.OwnerOk(ok), true, "owner " + ok);
        foreach (string no in new[] { null, "", "abcdefghijklmnop", "A", "a b", "a_b", "a\n" }) Eq(SimRowsCore.OwnerOk(no), false, "bad owner " + no);
    }

    static void Read()
    {
        var c = new Channel(); var s = Open(c); string v;
        c.Row = new ulong[] { 7, 2, ulong.MaxValue, 5 };
        Eq(Get(s, 7, out v), RowState.Ok, "get"); Eq(v, "18446744073709551615,5", "values"); Eq(c.Lines[0], "rowget mummy 7", "get line");
        Eq(Get(s, 8, out v), RowState.Damaged, "other key"); Eq(v, "null", "no values when damaged");
        c.Row = new ulong[] { 7, 9 }; Eq(Get(s, 7, out v), RowState.Damaged, "too long");
        c.Answer = false; Eq(Get(s, 7, out v), RowState.Missing, "missing");
        c.Answer = true; c.Row = new ulong[] { 7, 1, 3 }; c.DieAfter = 1 + 3 * 64;
        Eq(Get(s, 7, out v), RowState.Damaged, "channel stopped while reading"); Eq(v, "null", "no half values");
        c.DieAfter = -1; c.SendOk = false; Eq(Get(s, 7, out v), RowState.NotReady, "get not sent");

        c = new Channel(); s = Open(c); c.Keys = new ulong[] { 5, 9 };
        var keys = s.Keys("mummy"); Eq(string.Join(",", keys), "5,9", "keys");
        c.SendOk = false; Eq(s.Keys("mummy") == null, true, "keys not sent");
        c.SendOk = true; Eq(s.Keys("A") == null, true, "keys bad owner");
        c.Keys = new ulong[0]; Eq(s.Keys("mummy").Count, 0, "no keys");
    }

    static string Verdict(int items, int kept, int fresh, int control, bool reloaded) { return ItemIdCore.Verdict(items, kept, fresh, control, reloaded); }

    static void Items()
    {
        int kept, fresh;
        ItemIdCore.Compare(new List<ulong> { 1, 2, 3 }, new List<string> { "a", "b", "c" },
            new List<ulong> { 1, 2, 10, 11 }, new List<string> { "a", "x", "c", "y" }, out kept, out fresh);
        Eq(kept, 1, "same id and class"); Eq(fresh, 1, "new id of a known class");
        Eq(Verdict(3, 3, 0, 3, true), "ids stable", "stable");
        Eq(Verdict(3, 1, 2, 3, true), "ids changed", "changed");
        Eq(Verdict(3, 1, 1, 3, true), "no answer (items gone)", "gone");
        Eq(Verdict(2, 2, 0, 3, true), "no answer (no list)", "short list");
        Eq(Verdict(3, 3, 0, 3, false), "no answer (world was not loaded again)", "no reload");
        Eq(Verdict(3, 3, 0, 2, true), "no answer (control ids changed)", "control");
    }

    static int Main()
    {
        Load(); NotReady(); Write(); Read(); Items();
        Console.WriteLine(sBad == 0 ? "simrows ok" : "simrows: " + sBad + " FAIL");
        return sBad == 0 ? 0 : 1;
    }
}

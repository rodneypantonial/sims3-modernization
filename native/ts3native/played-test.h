// TestPlayed (played.cpp, docs/14 section 8.6). Included by selftest.cpp. Pure helpers only: key check, id parse, file
// text parse (comments, blanks, CRLF, duplicates, corrupt lines, overflow, cap).
static void TestPlayed() {
    assert(PlKeyOk("MultiGen-Test-BP.sims3"));
    assert(PlKeyOk("unsaved_SunsetValley"));
    assert(!PlKeyOk(""));
    assert(!PlKeyOk(".hidden"));
    assert(!PlKeyOk("a b"));
    assert(!PlKeyOk("..\\x"));
    assert(!PlKeyOk("a/b"));
    char longKey[120];
    memset(longKey, 'a', 101);
    longKey[101] = 0;
    assert(!PlKeyOk(longKey));

    u64 id = 0;
    const char* s = "  1234567890123 \r";
    assert(PlParseId(s, s + strlen(s), &id) && id == 1234567890123ULL);
    s = "18446744073709551615";
    assert(PlParseId(s, s + strlen(s), &id) && id == ~0ULL);
    s = "18446744073709551616";  // overflow
    assert(!PlParseId(s, s + strlen(s), &id));
    s = "0";
    assert(!PlParseId(s, s + strlen(s), &id));
    s = "12x";
    assert(!PlParseId(s, s + strlen(s), &id));

    u64 ids[4];
    int bad = -1;
    const char* txt = "# header\r\n# save X\r\n\r\n42\r\n 7 \n42\nnot an id\n99999999999999999999999\n8";
    int n = PlParse(txt, strlen(txt), ids, 4, &bad);
    assert(n == 3 && ids[0] == 42 && ids[1] == 7 && ids[2] == 8 && bad == 2);
    n = PlParse("", 0, ids, 4, &bad);
    assert(n == 0 && bad == 0);
    txt = "1\n2\n3\n4\n5\n";
    n = PlParse(txt, strlen(txt), ids, 4, &bad);  // cap: the rest dropped, not counted as bad
    assert(n == 4 && bad == 1);
    static const char junk[] = "\xFF\xFE\0x\n5";  // binary garbage: skipped, never a crash
    n = PlParse(junk, sizeof(junk) - 1, ids, 4, &bad);
    assert(n == 1 && ids[0] == 5 && bad == 1);

    // docs/924 §4 stone line: a comment to the household parser, read by PlStoneOf (last one wins, bad id = none)
    txt = "# header\r\n# stone 77\r\n42\n";
    n = PlParse(txt, strlen(txt), ids, 4, &bad);
    assert(n == 1 && ids[0] == 42 && bad == 0);
    assert(PlStoneOf(txt, strlen(txt)) == 77);
    txt = "# stone 5\n# stone 6\n";
    assert(PlStoneOf(txt, strlen(txt)) == 6);
    txt = "# stone x\n#stone 7\n7\n";
    assert(PlStoneOf(txt, strlen(txt)) == 0);
    assert(PlStoneOf("", 0) == 0);

    // save stamp: last line of the file, cut off = none; a full set loses the "since new" mark. Unsaved key: no file is written
    txt = "1\n# seal 90\n";
    assert(PlStoneOf(txt, strlen(txt), "# seal ") == 90 && PlStoneOf("1\n# sea", 8, "# seal ") == 0);
    txt = "1\n# sealnhd 44\n# seal 90\n";
    assert(PlStoneOf(txt, strlen(txt), "# seal ") == 90 && PlStoneOf(txt, strlen(txt), "# sealnhd ") == 44);
    auto ans = [](const char* l) { PlLine(l); return g_plAnswer == 1; };
    PlLine("open unsaved_seal w");
    assert(!ans("sealis 50"));
    PlLine("add 1"), PlLine("seal 50");
    assert(g_plSeal == 50 && !ans("sealis 50") && ans("ask 1"));  // no save file known at the save: matches nothing
    // a line that is not known or has no valid number never keeps the "yes" of the line before (docs/handoff/lostsim-repair-1222.md A1)
    for (const char* l : {"sealis 0", "sealis", "sealis x", "sealwhat 50", "seal 0", "saveas ../x w", ""}) assert(ans("ask 1") && !ans(l));
    char add[32];
    for (int i = 2; i <= kPlMax; i++) sprintf_s(add, "add %d", i), PlLine(add);
    assert(g_plN == kPlMax && ans("ask 1"));
    PlLine("add 999999");
    assert(!ans("ask 1") && ans("ask 2"));
    PlLine("open unsaved_seal w");
    assert(!ans("sealis 50"));
    g_plOpen = false;

    // docs/2016: household things of foreign lots; other comment lines are not taken, a list without its end line has no clock
    u64 own[2], nhd = 9;
    s = "# stone 5\r\n# own 7\r\n# own x\r\n# own 8\r\n# own 9\r\n# ownnhd 44\r\n12\r\n";
    assert(PlOwnOf(s, strlen(s), own, 2, &nhd) == 2 && own[0] == 7 && own[1] == 8 && nhd == 44);
    s = "# own 7\r\n";
    assert(PlOwnOf(s, strlen(s), own, 2, &nhd) == 1 && nhd == 0);

    // docs/12387: beds of Sims without a body. Missing, damaged and cut lines; answers come one bit at a time
    u64 bed[2][3], bnhd = 9;
    s = "# bed 11 22 1\r\n# bed 11 22\r\n# bed x 2 3\r\n# bed 1 0 3\r\n# bed 5 6 7\r\n# bed 8 9 10\r\n# bednhd 44\r\n";
    assert(PlBedOf(s, strlen(s), bed, 2, &bnhd) == 2 && bed[0][0] == 11 && bed[0][1] == 22 && bed[1][2] == 7 && bnhd == 44);
    s = "1\n# bed 5 6 7\n# bedn";
    assert(PlBedOf(s, strlen(s), bed, 2, &bnhd) == 1 && bnhd == 0);
    assert(PlBedOf("", 0, bed, 2, &bnhd) == 0 && bnhd == 0);

#if !defined(TS3A_RETAIL)
    // the list belongs to the save whose .nhd has the same bytes. An unsaved key: nothing is written to the sidecar folder
    wchar_t a[MAX_PATH], b[MAX_PATH];
    GetTempPathW(MAX_PATH, b);
    GetTempFileNameW(b, L"plo", 0, a), GetTempFileNameW(b, L"plo", 0, b);
    auto put = [](const wchar_t* f, const char* body) {
        HANDLE h = CreateFileW(f, GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, 0, NULL);
        DWORD w = 0;
        assert(h != INVALID_HANDLE_VALUE && WriteFile(h, body, (DWORD)strlen(body), &w, NULL)), CloseHandle(h);
    };
    auto same = [](const wchar_t* f) { wcscpy_s(g_clLoadNhd, f), PlLine("ownsame"); assert(!g_clLoadNhd[0]); return g_plAnswer == 1; };
    auto has = [](const char* q) { PlLine(q); return g_plAnswer == 1; };
    put(a, "world one"), put(b, "world one");
    const bool open0 = g_plOpen;
    PlLine("open unsaved_1 1");
    assert(g_plOpen && !same(b));  // no list yet
    PlLine("ownput 7"), wcscpy_s(g_swDone, a), PlLine("ownend");
    assert(!g_swDone[0] && has("ownhas 7") && same(b) && !same(L""));  // EA's copy matches; no file noted = no match
    PlLine("ownput 8"), PlLine("ownend");  // a travel save or a failed one
    assert(has("ownhas 7") && !has("ownhas 8") && same(b));
    put(b, "world two");
    assert(!same(b));  // another save
    for (int i = 1; i <= kPlOwnMax + 1; i++) { char l[32]; SFmt(l, "ownput %d", i), PlLine(l); }
    wcscpy_s(g_swDone, a), PlLine("ownend");
    assert(has("ownhas 4096") && !has("ownhas 4097") && !same(a));  // a cut list is never whole
    PlLine("ownput 9"), wcscpy_s(g_swDone, a), PlLine("ownend");
    assert(same(a));  // the cut does not stick

    // the save stamp: the clock and the bytes of the save. "ownend" / "ownsame" need the same mark and still get it, in either order
    auto note = [](const wchar_t* f) { wcscpy_s(g_clLoadNhd, f); };
    PlLine("open unsaved_1 1"), PlLine("add 1");
    put(a, "town one"), put(b, "town one");
    PlLine("ownput 7"), wcscpy_s(g_swDone, a), PlLine("seal 50");
    assert(!wcscmp(g_swDone, a)), PlLine("ownend"), assert(!g_swDone[0]);
    assert(g_plSealNhd && g_plSealNhd == g_plOwnNhd);
    note(b), assert(!has("sealis 51") && !wcscmp(g_clLoadNhd, b));                  // a wrong clock leaves the mark
    assert(has("sealis 50") && !has("sealis 51") && has("ownsame"));                // sealis first
    assert(!has("sealis 50") && !has("ownsame"));                                   // each once per load
    note(b), assert(has("ownsame") && has("sealis 50") && !has("ownsame"));         // ownsame first
    assert(!has("sealis 50"));                                                      // no file noted
    note(L"C:\\no\\such.nhd"), assert(!has("sealis 50") && !has("ownsame"));         // not readable
    put(b, "town two");                                                             // same sidecar name, same clock, another town
    note(b), assert(!has("sealis 50") && !has("ownsame") && has("ask 1"));
    note(a), assert(has("ownsame")), PlLine("open unsaved_1 1");                    // a new game drops the mark kept for sealis
    assert(!g_plLoadMark[0] && !g_plLoadMark[1]);
    PlLine("seal 50"), note(a), assert(g_plSeal == 50 && !g_plSealNhd && !has("sealis 50"));  // the save's file was not known: no match
    assert(has("ownsame") == false && !g_clLoadNhd[0]);
    PlLine("open unsaved_1 1");

    // beds: the save's mark, "bedend" leaves the mark for "ownend", bits of a row, a cut list
    put(a, "beds"), put(b, "beds");
    PlLine("bedput 5 9 2"), PlLine("bedput 0 9 2"), wcscpy_s(g_swDone, a), PlLine("bedend");
    assert(g_swDone[0] && g_plBedN == 1 && g_plBedNhd);
    PlLine("ownend");
    assert(!g_swDone[0]);
    PlLine("bedput 6 9 2"), PlLine("bedend");  // travel or failed save: the list stays
    assert(g_plBedN == 1 && g_plBed[0][0] == 5);
    assert(has("bedbit 0") && !has("bedbit 1") && !has("bedbit x"));
    assert(has("bedbit 0 0 0") && !has("bedbit 0 0 1") && has("bedbit 0 0 2") && has("bedbit 0 1 3") && has("bedbit 0 2 1") && !has("bedbit 0 3 0") && !has("bedbit 0 0 64"));
    note(b), assert(has("bedsame") && !has("bedsame"));
    put(b, "other"), note(b), assert(!has("bedsame"));
    for (int i = 0; i <= kPlBedMax; i++) PlLine("bedput 5 9 2");
    wcscpy_s(g_swDone, a), PlLine("bedend"), note(a), assert(!has("bedsame"));  // a cut list is never whole
    // a half-sent list (the save threw before "bedend") is dropped by the next "bedbegin"
    PlLine("bedput 8 9 2"), PlLine("bedbegin"), PlLine("bedput 9 9 2");
    wcscpy_s(g_swDone, a), PlLine("bedend"), assert(g_plBedN == 1 && g_plBed[0][0] == 9);
    g_swDone[0] = 0;
    PlLine("open unsaved_1 1"), assert(!has("bedbit 0"));
    DeleteFileW(a), DeleteFileW(b);
    g_plOwnN = 0, g_plOwnNhd = 0, g_plOpen = open0, g_plKey[0] = 0;
#endif
    // lost-Sim list (lostsim.cpp): channel answers without an open file, save twice, another save's mark, cut and changed files
    g_plOpen = false;
    auto lost = [](const char* l) { PlLine(l); return PlAnswer() == 1; };
    g_lsN = 0;
    assert(!lost("lostany") && lost("lostadd 11") && lost("lostadd 11") && lost("lostadd 12") && g_lsN == 2);
    assert(lost("lostany") && lost("lostis 11") && !lost("lostis 13") && !lost("ask 11"));
    assert(lost("lostdel 11") && !lost("lostis 11") && !lost("lostadd x") && !lost("lostload 0 ../x"));
    assert(lost("lostload 1 AnyKey") && g_lsN == 1);  // travel: memory stays
    wchar_t base[MAX_PATH], path[MAX_PATH];
    GetTempPathW(MAX_PATH, path);
    swprintf_s(base, L"%sts3lost-%lu", path, GetCurrentProcessId());
    CreateDirectoryW(base, NULL);
    assert(LsProbe(base, "K") && !LsProbe(L"", "K") && !LsWrite(L"", "K", 5));
    assert(LsWrite(base, "K", 5) && LsWrite(base, "K", 5));  // save twice
    g_lsN = 0;
    assert(LsRead(base, "K", 5) && g_lsN == 1 && g_ls[0] == 12);
    assert(LsRead(base, "K", 6) && g_lsN == 0);  // another save's mark
    assert(LsRead(base, "K", 5) && LsRead(base, "Other", 5) && g_lsN == 0);
    assert(LsRead(base, "K", 0) && g_lsN == 0);
    assert(LsWrite(base, "K", 7) && LsRead(base, "K", 7) && g_lsN == 0);  // an empty list is a whole list
    u64 got[4];
    char good[96];
    const u64 two[2] = {11, 12};
    int len = sprintf_s(good, "# lost 1\n11\n12\n# end 2 %llu\n", LsCheck(two, 2));
    assert(LsParse(good, len, got, 4) == 2 && got[1] == 12);
    for (int cut = 0; cut < len; cut++) assert(LsParse(good, cut, got, 4) == -1);  // truncated anywhere
    assert(LsParse(good, len, got, 1) == -1);
    good[10] = '3';  // damaged id: 11 -> 31
    assert(LsParse(good, len, got, 4) == -1);
    assert(LsPathIn(base, "K", 5, path));
    HANDLE h = CreateFileW(path, GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, 0, NULL);
    DWORD w;
    WriteFile(h, good, (DWORD)len, &w, NULL);
    CloseHandle(h);
    g_lsN = 1;
    assert(!LsRead(base, "K", 5) && g_lsN == 0);
    for (int i = 0; i < kLsMax; i++) assert(LsAdd(1000 + i));
    assert(!LsAdd(5) && LsAdd(1000));
    for (u64 m = 20; m < 40; m++) assert(LsWrite(base, "P", m));  // pruned to the newest kLsKeep
    int files = 0;
    WIN32_FIND_DATAW f;
    wchar_t pat[MAX_PATH];
    swprintf_s(pat, L"%s\\ts3native\\lost\\*", base);
    HANDLE fh = FindFirstFileW(pat, &f);
    do {
        if (f.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) continue;
        files += f.cFileName[0] == L'P';
        swprintf_s(path, L"%s\\ts3native\\lost\\%s", base, f.cFileName);
        DeleteFileW(path);
    } while (FindNextFileW(fh, &f));
    FindClose(fh);
    assert(files == kLsKeep);
    swprintf_s(path, L"%s\\ts3native\\lost", base);
    RemoveDirectoryW(path);
    swprintf_s(path, L"%s\\ts3native", base);
    RemoveDirectoryW(path);
    RemoveDirectoryW(base);
    g_lsN = 0;
}

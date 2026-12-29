// Played-household store for ts3fixes (docs/14 section 8.6). Our data never goes into a save: the set of households that were ever
// the active one lives in a sidecar text file per save,
//   <Documents>\Electronic Arts\The Sims 3\ts3native\played\<key>.txt
// one decimal household id per line, '#' lines are comments (a header names the save key, world and write time). Script code
// cannot write files, so ts3fixes talks to this store over the [UserDiag] text channel (top byte 0x87, userdiag.cpp):
//   text line "played: open <key> <world>"    load <key>.txt (missing = empty set, bad lines skipped, both logged)
//   text line "played: saveas <key> <world>"  Save As / first save: the current set written under the new key, now current
//   text line "played: add <id>"              add one id and rewrite the file (temp file + rename)
//   text line "played: ask <id>"              answer = id in the set
//   text line "played: seal <clock>"          the save stamp, written after each save: "# sealnhd <mark>" (the bytes of the saved .nhd)
//                                             and, as the file's LAST line, "# seal <clock>"
//   text line "played: sealis <clock>"        answer = <clock> is the stamp and the loaded save has its mark (0 never matches). A bad, cut or full set also loses id 1 (PlDrop):
//                                             ts3fixes then never treats the set as complete
//   text line "played: stone <lot>"           docs/924 §4 stone pin: the lot holding the world's WeatherStone, kept as a
//                                             "# stone <lot>" comment line of the same file (the household parser skips it)
//   text line "played: stoneis <lot>"         answer = <lot> is the stored stone lot
//   text lines "played: ownput <object>" ... "played: ownend"   docs/2016: after a save, the household things standing on
//                                             foreign lots, kept as "# own <object>" + "# ownnhd <mark>" (the bytes of the saved .nhd)
//   text line "played: ownhas <object>"       answer = <object> is in the stored set
//   text line "played: ownsame"               answer = the stored set was written by the save that was loaded (its mark; 0 never matches)
//   op 6                                      the answer: after open/saveas 1 = store ready, after ask 1 = played, after stoneis 1 = stone lot
// Old builds and [UserDiag] off answer op 6 with 0: ts3fixes then treats the store as unavailable and the aggressive save
// cleanup stands down. Sim thread only (the text channel is called from script), so no lock.

static const int kPlMax = 4096;   // ids per save (a world has a few hundred households at most)
static u64 g_plIds[kPlMax];
static int g_plN;
static bool g_plOpen;
static u8 g_plAnswer;
static char g_plKey[104], g_plWorld[64];
static u64 g_plStone;  // docs/924 §4: the stone lot of this save, 0 = none recorded
static u64 g_plSeal;   // the sim clock of the last save the set was written for, 0 = none
static u64 g_plSealNhd;  // the mark of the file that save wrote, 0 = unknown: the stamp then matches nothing
static const u64 kPlSinceNew = 1;  // ts3fixes' mark "recorded since the town was new" (kPlayedSinceNew)

// Save key: 1-100 characters of [A-Za-z0-9._-], not starting with '.' (ts3fixes sanitizes the save name to this).
static bool PlKeyOk(const char* k) {
    size_t n = strlen(k);
    if (n == 0 || n > 100 || k[0] == '.') return false;
    for (size_t i = 0; i < n; i++) {
        const char c = k[i];
        if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-')) return false;
    }
    return true;
}

// Decimal id (1..2^64-1, nothing else on the line but spaces/CR); false for anything else.
static bool PlParseId(const char* s, const char* e, u64* out) {
    while (s < e && (*s == ' ' || *s == '\t')) s++;
    while (e > s && (e[-1] == ' ' || e[-1] == '\t' || e[-1] == '\r')) e--;
    if (s == e || e - s > 20) return false;
    u64 v = 0;
    for (const char* p = s; p < e; p++) {
        if (*p < '0' || *p > '9') return false;
        const u64 d = (u64)(*p - '0');
        if (v > (~0ULL - d) / 10) return false;  // overflow
        v = v * 10 + d;
    }
    if (!v) return false;
    *out = v;
    return true;
}

static bool PlHas(const u64* ids, int n, u64 id) {
    for (int i = 0; i < n; i++)
        if (ids[i] == id) return true;
    return false;
}

// File text -> ids (duplicates dropped, at most cap); *bad = lines that are neither blank, comment nor an id.
static int PlParse(const char* txt, size_t len, u64* ids, int cap, int* bad) {
    int n = 0;
    *bad = 0;
    const char* end = txt + len;
    for (const char* s = txt; s < end;) {
        const char* e = (const char*)memchr(s, '\n', (size_t)(end - s));
        if (!e) e = end;
        const char* t = s;
        while (t < e && (*t == ' ' || *t == '\t' || *t == '\r')) t++;
        u64 id;
        if (t < e && *t != '#') {
            if (!PlParseId(t, e, &id)) (*bad)++;
            else if (!PlHas(ids, n, id)) {
                if (n < cap) ids[n++] = id;
                else (*bad)++;  // a household that does not fit makes the set partial
            }
        }
        s = e < end ? e + 1 : end;
    }
    return n;
}

// docs/2016: the household things of this save's foreign lots. New = the list being sent; it replaces the stored one at "ownend".
static const int kPlOwnMax = 4096;
static u64 g_plOwn[kPlOwnMax], g_plOwnNew[kPlOwnMax];
static int g_plOwnN, g_plOwnNewN;
static u64 g_plOwnNhd;  // 0 = not a whole list
static bool g_plOwnOver;

// The "# own <object>" and "# ownnhd <mark>" lines of a file text. Returns the ids stored; *nhd = 0 when the list has no end line.
static int PlOwnOf(const char* txt, size_t len, u64* ids, int max, u64* nhd) {
    int n = 0;
    u64 id;
    *nhd = 0;
    const char* end = txt + len;
    for (const char* s = txt; s < end;) {
        const char* e = (const char*)memchr(s, '\n', (size_t)(end - s));
        if (!e) e = end;
        if (e - s > 6 && !memcmp(s, "# own ", 6) && PlParseId(s + 6, e, &id) && n < max) ids[n++] = id;
        else if (e - s > 9 && !memcmp(s, "# ownnhd ", 9) && PlParseId(s + 9, e, &id)) *nhd = id;
        s = e < end ? e + 1 : end;
    }
    return n;
}

// docs/12387: beds of Sims without their body whose home lot was out at save time (the save file then holds no owner). New = the
// list being sent; it replaces the stored one at "bedend". row = sim, bed object, part area + 1.
static const int kPlBedMax = 512;
static u64 g_plBed[kPlBedMax][3], g_plBedNew[kPlBedMax][3];
static int g_plBedN, g_plBedNewN;
static u64 g_plBedNhd;  // 0 = not a whole list
static bool g_plBedOver;

// mutant: ["a row with a missing number is taken", "!PlParseId(s, sp, &row[i])) return false;", "false) return false;"]
// "<a> <b> <c>"; false when a number is missing, 0 or bad.
static bool PlBedRow(const char* s, const char* end, u64* row) {
    for (int i = 0; i < 3; i++) {
        const char* sp = i < 2 ? (const char*)memchr(s, ' ', (size_t)(end - s)) : end;
        if (!sp || !PlParseId(s, sp, &row[i])) return false;
        s = sp + 1;
    }
    return true;
}

// mutant: ["more rows than room are stored", "if (n < max && PlBedRow(", "if (PlBedRow("]
// The "# bed <row>" and "# bednhd <mark>" lines of a file text. Returns the rows stored; *nhd = 0 when the list has no end line.
static int PlBedOf(const char* txt, size_t len, u64 (*rows)[3], int max, u64* nhd) {
    int n = 0;
    u64 id;
    *nhd = 0;
    const char* end = txt + len;
    for (const char* s = txt; s < end;) {
        const char* e = (const char*)memchr(s, '\n', (size_t)(end - s));
        if (!e) e = end;
        if (e - s > 6 && !memcmp(s, "# bed ", 6)) { if (n < max && PlBedRow(s + 6, e, rows[n])) n++; }
        else if (e - s > 9 && !memcmp(s, "# bednhd ", 9) && PlParseId(s + 9, e, &id)) *nhd = id;
        s = e < end ? e + 1 : end;
    }
    return n;
}

// The mark of the loaded save. Reading it uses up the noted path, and "ownsame" and "sealis" both need it, in either order: the first
// one to ask keeps it for the other. Each gets it once per load, else 0.
// mutant: ["the first question uses the mark up for the other", "g_plLoadMark[0] = g_plLoadMark[1] = g_plLoadMark[2] = g_plLoadMark[3] = m;", "g_plLoadMark[who] = m;"]
// mutant: ["a question gets the mark twice", "g_plLoadMark[who] = 0;", ""]
enum { kPlForOwn, kPlForSeal, kPlForLost, kPlForBed };
static u64 g_plLoadMark[4];
static u64 PlLoadedMark(int who) {
    if (const u64 m = ClLoadedMark()) g_plLoadMark[0] = g_plLoadMark[1] = g_plLoadMark[2] = g_plLoadMark[3] = m;
    const u64 mark = g_plLoadMark[who];
    g_plLoadMark[who] = 0;
    return mark;
}

static void PlDrop(u64 id) {
    for (int i = 0; i < g_plN; i++)
        if (g_plIds[i] == id) { g_plIds[i] = g_plIds[--g_plN]; return; }
}

// docs/924 §4: the "# stone <lot>" comment line of a file text (the last one wins); 0 = none or not an id. Also "# seal ".
static u64 PlStoneOf(const char* txt, size_t len, const char* tag = "# stone ") {
    u64 stone = 0, id;
    const ptrdiff_t tn = (ptrdiff_t)strlen(tag);
    const char* end = txt + len;
    for (const char* s = txt; s < end;) {
        const char* e = (const char*)memchr(s, '\n', (size_t)(end - s));
        if (!e) e = end;
        if (e - s > tn && !memcmp(s, tag, tn) && PlParseId(s + tn, e, &id)) stone = id;
        s = e < end ? e + 1 : end;
    }
    return stone;
}

static bool PlPathIn(const wchar_t* base, const char* key, wchar_t* out) {  // base: <Documents>\Electronic Arts\The Sims 3
    wchar_t dir[MAX_PATH];
    out[0] = 0;
    if (!base[0]) return false;  // docs/323: "" would put ts3native\played in the drive root
    if (!PathFmt(dir, L"%s\\ts3native", base)) return false;
    CreateDirectoryW(dir, NULL);
    if (!PathFmt(dir, L"%s\\ts3native\\played", base)) return false;
    CreateDirectoryW(dir, NULL);
    return PathFmt(out, MAX_PATH, L"%s\\%S.txt", dir, key);
}
static bool PlPath(const char* key, wchar_t* out) {
    wchar_t base[MAX_PATH];
    UserSims3Dir(base);  // apex.cpp
    return PlPathIn(base, key, out);
}

static void PlLoad(const char* key) {
    g_plN = 0;
    g_plStone = 0;
    g_plSeal = g_plSealNhd = 0;
    g_plOwnN = 0;
    g_plOwnNhd = 0;
    g_plBedN = 0;
    g_plBedNhd = 0;
    wchar_t path[MAX_PATH];
    if (!PlPath(key, path)) { Log("played: %s: no path, empty set", key); return; }
    HANDLE h = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
    if (h == INVALID_HANDLE_VALUE) { Log("played: %s: no file yet, empty set", key); return; }
    static char buf[256 * 1024];
    DWORD got = 0;
    const BOOL ok = ReadFile(h, buf, sizeof(buf), &got, NULL);
    const DWORD size = GetFileSize(h, NULL);
    CloseHandle(h);
    if (!ok || size > sizeof(buf) || got != size) { Log("played: %s: unreadable or over 256 KB, empty set", key); return; }
    int bad = 0;
    g_plN = PlParse(buf, got, g_plIds, kPlMax, &bad);
    g_plStone = PlStoneOf(buf, got);
    g_plSeal = PlStoneOf(buf, got, "# seal ");
    g_plSealNhd = PlStoneOf(buf, got, "# sealnhd ");
    if (bad) PlDrop(kPlSinceNew);
    g_plOwnN = PlOwnOf(buf, got, g_plOwn, kPlOwnMax, &g_plOwnNhd);
    Log("played: %s: %d household things on foreign lots, save mark %016llX", key, g_plOwnN, g_plOwnNhd);
    g_plBedN = PlBedOf(buf, got, g_plBed, kPlBedMax, &g_plBedNhd);
    if (g_plBedN) Log("played: %s: %d beds of Sims without a body", key, g_plBedN);
    if (g_plStone) Log("played: %s: stone lot 0x%016llX", key, g_plStone);
    Log("played: %s: %d households read%s", key, g_plN, bad ? " (bad lines skipped)" : "");
    if (bad) Log("played: %s: %d lines were not household ids", key, bad);
}

static void PlSave() {
    wchar_t path[MAX_PATH], tmp[MAX_PATH];
    if (!PlPath(g_plKey, path) || !PathFmt(tmp, L"%s.tmp", path)) { Log("played: %s: no path, not written", g_plKey); return; }
    HANDLE h = CreateFileW(tmp, GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, 0, NULL);
    if (h == INVALID_HANDLE_VALUE) { Log("played: %s: cannot write (%lu)", g_plKey, GetLastError()); return; }
    SYSTEMTIME st;
    GetSystemTime(&st);
    char line[256];
    DWORD w;
    int n = SFmt(line, "# ts3native played households (ts3fixes save cleanup, docs/14 section 8.6). One household id per line.\r\n"
                            "# Not part of the save: deleting this file only forgets which households were played.\r\n");
    BOOL ok = n > 0 && WriteFile(h, line, (DWORD)n, &w, NULL);
    n = SFmt(line, "# save %s\r\n# world %s\r\n# written %04u-%02u-%02u %02u:%02u UTC\r\n", g_plKey, g_plWorld, st.wYear, st.wMonth, st.wDay,
                  st.wHour, st.wMinute);
    ok = ok && n > 0 && WriteFile(h, line, (DWORD)n, &w, NULL);
    if (ok && g_plStone) {
        n = SFmt(line, "# stone %llu\r\n", g_plStone);
        ok = n > 0 && WriteFile(h, line, (DWORD)n, &w, NULL);
    }
    for (int i = 0; ok && i < g_plOwnN; i++) {
        n = SFmt(line, "# own %llu\r\n", g_plOwn[i]);
        ok = n > 0 && WriteFile(h, line, (DWORD)n, &w, NULL);
    }
    if (ok && g_plOwnNhd) {
        n = SFmt(line, "# ownnhd %llu\r\n", g_plOwnNhd);
        ok = n > 0 && WriteFile(h, line, (DWORD)n, &w, NULL);
    }
    for (int i = 0; ok && i < g_plBedN; i++) {
        n = SFmt(line, "# bed %llu %llu %llu\r\n", g_plBed[i][0], g_plBed[i][1], g_plBed[i][2]);
        ok = n > 0 && WriteFile(h, line, (DWORD)n, &w, NULL);
    }
    if (ok && g_plBedNhd) {
        n = SFmt(line, "# bednhd %llu\r\n", g_plBedNhd);
        ok = n > 0 && WriteFile(h, line, (DWORD)n, &w, NULL);
    }
    for (int i = 0; ok && i < g_plN; i++) {
        n = SFmt(line, "%llu\r\n", g_plIds[i]);
        ok = n > 0 && WriteFile(h, line, (DWORD)n, &w, NULL);
    }
    if (ok && g_plSealNhd) {
        n = SFmt(line, "# sealnhd %llu\r\n", g_plSealNhd);
        ok = n > 0 && WriteFile(h, line, (DWORD)n, &w, NULL);
    }
    if (ok && g_plSeal) {  // last: a file cut short loses it
        n = SFmt(line, "# seal %llu\r\n", g_plSeal);
        ok = n > 0 && WriteFile(h, line, (DWORD)n, &w, NULL);
    }
    CloseHandle(h);
    if (!ok || !MoveFileExW(tmp, path, MOVEFILE_REPLACE_EXISTING)) { Log("played: %s: write failed (%lu)", g_plKey, GetLastError()); DeleteFileW(tmp); }
}

// "<key> <world>" -> g_plKey / g_plWorld; false for a bad key.
static bool PlKeyWorld(const char* arg) {
    char key[104] = {0};
    const char* sp = strchr(arg, ' ');
    const size_t kn = sp ? (size_t)(sp - arg) : strlen(arg);
    if (kn >= sizeof(key)) return false;
    memcpy(key, arg, kn);
    if (!PlKeyOk(key)) return false;
    SCpy(g_plKey, key);
    strncpy_s(g_plWorld, sp ? sp + 1 : "?", _TRUNCATE);
    return true;
}

// ts3fixes sends "unsaved_<world>" for a game that has no save yet: kept in memory only, written at the first save (saveas).
static bool PlUnsaved(const char* key) { return !strncmp(key, "unsaved_", 8); }

#include "lostsim.cpp"  // "played: lost..." lines: the lost-Sim list

static bool g_plLostLine;  // the last line was a lost-list one: its answer needs no open played file

static u8 PlLostLine(const char* s) {
    u64 id;
    wchar_t base[MAX_PATH];
    UserSims3Dir(base);
    if (!strncmp(s, "lostadd ", 8) && PlParseId(s + 8, s + strlen(s), &id)) return LsAdd(id);
    if (!strncmp(s, "lostdel ", 8) && PlParseId(s + 8, s + strlen(s), &id)) { LsDel(id); return 1; }
    if (!strncmp(s, "lostis ", 7) && PlParseId(s + 7, s + strlen(s), &id)) return PlHas(g_ls, g_lsN, id);
    if (!strcmp(s, "lostany")) return g_lsN > 0;
    if (!strncmp(s, "lostprobe ", 10) && PlKeyOk(s + 10)) return LsProbe(base, s + 10);
    if (!strncmp(s, "lostload 1 ", 11)) return 1;  // travel or town move: the list in memory is the right one
    if (!strncmp(s, "lostload 0 ", 11) && PlKeyOk(s + 11)) {
        const bool ok = LsRead(base, s + 11, PlLoadedMark(kPlForLost));
        Log("lost: %s: %d Sims on the list%s", s + 11, g_lsN, ok ? "" : ", FILE DAMAGED (kept on disk, nothing read)");
        return ok;
    }
    if (!strncmp(s, "lostsave ", 9) && PlKeyOk(s + 9)) {
        const u64 mark = ClSavedMarkPeek();  // the stamp lines of this save need the same mark
        const bool ok = mark ? LsWrite(base, s + 9, mark) : g_lsN == 0;
        if (g_lsN || !ok) Log("lost: %s: %d Sims, save mark %016llX, %s", s + 9, g_lsN, mark, ok ? "written" : "NOT written");
        return ok;
    }
    Log("lost: unknown line '%s'", s);
    return 0;
}

// One "played: ..." line (prefix already cut).
// mutant: ["a rejected line keeps the last answer", "g_plAnswer = 0;  // unknown", "(void)0;"]
// mutant: ["the stamp is the clock alone", "g_plSealNhd && PlLoadedMark(kPlForSeal) == g_plSealNhd", "true"]
// mutant: ["a missing mark matches a missing mark", "g_plSeal == id && g_plSealNhd &&", "g_plSeal == id &&"]
// mutant: ["bed rows are not written", "for (int i = 0; ok && i < g_plBedN; i++) {", "for (int i = 0; false; i++) {"]
// mutant: ["a cut bed list counts as whole", "g_plBedNhd = g_plBedOver ? 0 : mark;", "g_plBedNhd = mark;"]
// mutant: ["a travel save replaces the bed list", "if (mark) {\n            memcpy(g_plBed,", "if (true) {\n            memcpy(g_plBed,"]
// mutant: ["bedend uses the save mark up", "const u64 mark = ClSavedMarkPeek();  // \"ownend\" comes after this", "const u64 mark = ClSavedMark();  // \"ownend\" comes after this"]
// mutant: ["bed rows outlive an unsaved game", "g_plBedN = 0; g_plBedNhd = 0; Log(", "Log("]
// mutant: ["a stale bed list is answered", "g_plBedNhd == mark ? 1 : 0;", "g_plBedNhd != 0 ? 1 : 0;"]
// mutant: ["a row past the list is answered", "r >= (unsigned long)g_plBedN) return;", "r >= (unsigned long)kPlBedMax) return;"]
// mutant: ["a word past the row is read", "if (word < 3 && bit < 64)", "if (bit < 64)"]
static void PlLine(const char* s) {
    u64 id;
    g_plAnswer = 0;  // unknown or rejected: never the answer to the line before
    g_plLostLine = !strncmp(s, "lost", 4);
    if (g_plLostLine) { g_plAnswer = PlLostLine(s); return; }
    if (!strncmp(s, "open ", 5)) {
        char old[104];
        SCpy(old, g_plKey);
        if (!PlKeyWorld(s + 5)) { g_plOpen = false; g_plAnswer = 0; Log("played: bad key in '%s'", s); return; }
        if (PlUnsaved(g_plKey) || strcmp(old, g_plKey)) g_plLoadMark[0] = g_plLoadMark[1] = g_plLoadMark[2] = g_plLoadMark[3] = 0;  // left from another load
        if (PlUnsaved(g_plKey)) { g_plN = 0; g_plStone = 0; g_plSeal = g_plSealNhd = 0; g_plOwnN = 0; g_plOwnNhd = 0; g_plBedN = 0; g_plBedNhd = 0; Log("played: %s: game not saved yet, set kept in memory until the first save", g_plKey); }
        else PlLoad(g_plKey);
        g_plOpen = true;
        g_plAnswer = 1;
    } else if (!strncmp(s, "saveas ", 7)) {
        char old[104];
        SCpy(old, g_plKey);
        if (!PlKeyWorld(s + 7)) { Log("played: bad key in '%s'", s); return; }
        if (!g_plOpen) { PlLoad(g_plKey); g_plOpen = true; }  // nothing open yet: read what the new key already holds
        else { PlSave(); Log("played: %d households copied from %s to %s", g_plN, old, g_plKey); }
        g_plAnswer = 1;
    } else if (!strncmp(s, "add ", 4) && PlParseId(s + 4, s + strlen(s), &id)) {
        if (!g_plOpen || PlHas(g_plIds, g_plN, id)) return;
        if (g_plN >= kPlMax) {
            Log("played: %s full (%d), %llu not added", g_plKey, kPlMax, id);
            PlDrop(kPlSinceNew);
            if (!PlUnsaved(g_plKey)) PlSave();
            return;
        }
        g_plIds[g_plN++] = id;
        if (!PlUnsaved(g_plKey)) PlSave();
        Log("played: added hh=%llu to %s (%d played)", id, g_plKey, g_plN);
    } else if (!strncmp(s, "seal ", 5) && PlParseId(s + 5, s + strlen(s), &id)) {
        if (!g_plOpen) return;
        g_plSeal = id;
        g_plSealNhd = ClSavedMarkPeek();  // "ownend" comes after this and needs the same mark
        if (!PlUnsaved(g_plKey)) PlSave();
    } else if (!strncmp(s, "sealis ", 7) && PlParseId(s + 7, s + strlen(s), &id)) {
        // the mark is asked only at the right clock: a wrong one leaves it for the next question
        g_plAnswer = g_plOpen && g_plSeal == id && g_plSealNhd && PlLoadedMark(kPlForSeal) == g_plSealNhd ? 1 : 0;
    } else if (!strncmp(s, "stone ", 6) && PlParseId(s + 6, s + strlen(s), &id)) {
        if (!g_plOpen || g_plStone == id) return;
        g_plStone = id;
        if (!PlUnsaved(g_plKey)) PlSave();
        Log("played: stone lot 0x%016llX recorded for %s", id, g_plKey);
    } else if (!strncmp(s, "stoneis ", 8) && PlParseId(s + 8, s + strlen(s), &id)) {
        g_plAnswer = g_plOpen && g_plStone == id ? 1 : 0;
    } else if (!strncmp(s, "ownput ", 7) && PlParseId(s + 7, s + strlen(s), &id)) {
        if (g_plOwnNewN < kPlOwnMax) g_plOwnNew[g_plOwnNewN++] = id;
        else g_plOwnOver = true;
    } else if (!strcmp(s, "ownend")) {
        const u64 mark = ClSavedMark();
        if (mark) {
            memcpy(g_plOwn, g_plOwnNew, sizeof(u64) * g_plOwnNewN);
            g_plOwnN = g_plOwnNewN;
            g_plOwnNhd = g_plOwnOver ? 0 : mark;  // a cut list must not pass for a whole one: the next load treats it as missing
            if (g_plOwnOver) Log("played: over %d household things on foreign lots, the list does not count as whole", kPlOwnMax);
            if (g_plOpen && !PlUnsaved(g_plKey)) PlSave();
        } else Log("played: no save file written (travel save, or the file cannot be read): the stored list of household things stays");
        g_plOwnNewN = 0;
        g_plOwnOver = false;
    } else if (!strncmp(s, "ownhas ", 7) && PlParseId(s + 7, s + strlen(s), &id)) {
        g_plAnswer = g_plOpen && PlHas(g_plOwn, g_plOwnN, id) ? 1 : 0;
    } else if (!strcmp(s, "ownany")) {
        g_plAnswer = g_plOpen && g_plOwnN > 0 ? 1 : 0;
    } else if (!strcmp(s, "ownsame")) {
        const u64 mark = PlLoadedMark(kPlForOwn);  // asked in every case: it uses up the noted path
        g_plAnswer = g_plOpen && mark != 0 && g_plOwnNhd == mark ? 1 : 0;
    } else if (!strncmp(s, "bedput ", 7)) {
        if (g_plBedNewN >= kPlBedMax) g_plBedOver = true;
        else if (PlBedRow(s + 7, s + strlen(s), g_plBedNew[g_plBedNewN])) g_plBedNewN++;
    } else if (!strcmp(s, "bedbegin")) {  // a half-sent list from an earlier save is dropped
        g_plBedNewN = 0;
        g_plBedOver = false;
    } else if (!strcmp(s, "bedend")) {
        const u64 mark = ClSavedMarkPeek();  // "ownend" comes after this and uses the mark up
        if (mark) {
            memcpy(g_plBed, g_plBedNew, sizeof(g_plBed[0]) * g_plBedNewN);
            g_plBedN = g_plBedNewN;
            g_plBedNhd = g_plBedOver ? 0 : mark;
            if (g_plBedOver) Log("played: over %d beds of Sims without a body, the list does not count as whole", kPlBedMax);
            if (g_plOpen && !PlUnsaved(g_plKey)) PlSave();
        }
        g_plBedNewN = 0;
        g_plBedOver = false;
    } else if (!strcmp(s, "bedsame")) {
        const u64 mark = PlLoadedMark(kPlForBed);
        g_plAnswer = g_plOpen && mark != 0 && g_plBedNhd == mark ? 1 : 0;
    } else if (!strncmp(s, "bedbit ", 7)) {
        // one bit of a row: "bedbit <row> <word 0..2> <bit>"; "bedbit <row>" = the row is there
        char* e = NULL;
        const unsigned long r = strtoul(s + 7, &e, 10);
        if (!g_plOpen || e == s + 7 || r >= (unsigned long)g_plBedN) return;
        if (!*e) { g_plAnswer = 1; return; }
        const unsigned long word = strtoul(e, &e, 10), bit = strtoul(e, &e, 10);
        if (word < 3 && bit < 64) g_plAnswer = (u8)((g_plBed[r][word] >> bit) & 1);
    } else if (!strncmp(s, "ask ", 4) && PlParseId(s + 4, s + strlen(s), &id)) {
        g_plAnswer = g_plOpen && PlHas(g_plIds, g_plN, id) ? 1 : 0;
    } else
        Log("played: unknown line '%s'", s);
}

static u8 PlAnswer() { return g_plOpen || g_plLostLine ? g_plAnswer : 0; }

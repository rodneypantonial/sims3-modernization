// Test-only diagnostics for the flaky file operations (docs/handoff/save-selftest-flake-1229.md). Include before ts3native.cpp.
#pragma once
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <RestartManager.h>
#pragma comment(lib, "rstrtmgr.lib")

static const int kFdWait[] = {50, 200, 1000};
static bool g_fdArm;  // a product rename that fails only for a moment ends the run (set around the tests that hold nothing)

static void FdCollect(const wchar_t* path, wchar_t (*files)[MAX_PATH], const wchar_t** ptr, UINT* n) {
    const DWORD a = GetFileAttributesW(path);
    if (a == INVALID_FILE_ATTRIBUTES || *n >= 32) return;
    if (!(a & FILE_ATTRIBUTE_DIRECTORY)) { wcscpy_s(files[*n], path), ptr[*n] = files[*n], ++*n; return; }
    wchar_t p[MAX_PATH];
    WIN32_FIND_DATAW fd;
    _snwprintf_s(p, MAX_PATH, _TRUNCATE, L"%s\\*", path);
    const HANDLE h = FindFirstFileW(p, &fd);
    if (h == INVALID_HANDLE_VALUE) return;
    do
        if (wcscmp(fd.cFileName, L".") && wcscmp(fd.cFileName, L"..")) {
            _snwprintf_s(p, MAX_PATH, _TRUNCATE, L"%s\\%s", path, fd.cFileName);
            FdCollect(p, files, ptr, n);
        }
    while (FindNextFileW(h, &fd));
    FindClose(h);
}

// the error, the path and its holders by Restart Manager (this process included); a folder means every file in it
static void FdHolders(const char* what, const wchar_t* path, DWORD err) {
    static wchar_t files[32][MAX_PATH];
    const wchar_t* ptr[32];
    UINT n = 0;
    FdCollect(path, files, ptr, &n);
    DWORD session = 0;
    wchar_t key[CCH_RM_SESSION_KEY + 1] = {};
    static RM_PROCESS_INFO info[16];
    UINT need = 0, got = 16;
    DWORD reasons = 0, rc = RmStartSession(&session, 0, key);
    if (!rc) {
        rc = RmRegisterResources(session, n, ptr, 0, NULL, 0, NULL);
        if (!rc) rc = RmGetList(session, &need, &got, info, &reasons);
        RmEndSession(session);
    }
    printf("DIAG %s %ls: error %lu, self %lu, files %u, rm %lu, holders %u:", what, path, err, GetCurrentProcessId(), n, rc, rc ? 0 : got);
    for (UINT i = 0; !rc && i < got; i++) printf(" %lu(%ls)", info[i].Process.dwProcessId, info[i].strAppName);
    puts("");
    fflush(stdout);
}

// whether the same open works 50 / 200 / 1000 ms later (opens and closes only)
static void FdRetryOpen(const wchar_t* path, DWORD access, DWORD share) {
    for (const int ms : kFdWait) {
        Sleep(ms);
        const HANDLE h = CreateFileW(path, access, share, NULL, OPEN_EXISTING, 0, NULL);
        printf("DIAG   retry after %d ms: %s, error %lu\n", ms, h != INVALID_HANDLE_VALUE ? "works" : "fails", h != INVALID_HANDLE_VALUE ? 0 : GetLastError());
        fflush(stdout);
        if (h != INVALID_HANDLE_VALUE) { CloseHandle(h); return; }
    }
}

static FILE* FdOpenW(const wchar_t* path) {  // _wfopen_s(L"w"): no sharing
    FILE* f = NULL;
    const errno_t e = _wfopen_s(&f, path, L"w");
    if (!e && f) return f;
    const DWORD err = GetLastError();
    printf("DIAG fopen w: errno %d, doserrno %lu\n", e, _doserrno);
    FdHolders("fopen w", path, err);
    FdRetryOpen(path, GENERIC_WRITE, 0);
    return NULL;
}

static BOOL FdMoveFileExW(const wchar_t* from, const wchar_t* to, DWORD flags) {
    if (MoveFileExW(from, to, flags)) return TRUE;
    const DWORD err = GetLastError();
    if (g_fdArm && (err == ERROR_ACCESS_DENIED || err == ERROR_SHARING_VIOLATION || err == ERROR_LOCK_VIOLATION)) {
        FdHolders("rename from", from, err);
        FdHolders("rename to", to, err);
        for (const int ms : kFdWait) {
            Sleep(ms);
            const BOOL ok = MoveFileExW(from, to, flags);
            printf("DIAG   retry after %d ms: %s, error %lu\n", ms, ok ? "works" : "fails", ok ? 0 : GetLastError());
            fflush(stdout);
            if (ok) exit(3);  // never hides the failure
        }
    }
    SetLastError(err);
    return FALSE;
}
#define MoveFileExW FdMoveFileExW

// A test hold released by the product's own wait, not by a timed helper thread: on a saturated machine eight 25 ms waits took
// 1125 ms and a 60 ms helper had still not run (2026-01-01). Set n holds and the number of waits before they close.
static HANDLE g_fdHold[2];
static int g_fdHoldN, g_fdHoldWaits;
static DWORD g_fdHoldThread;
static ULONGLONG g_fdSlept;  // ms the product asked to sleep on any thread: the bound checks read it, not the wall clock
static void WINAPI FdSleep(DWORD ms) {  // WINAPI: test machine code calls &Sleep as stdcall
    g_fdSlept += ms;
    if (g_fdHoldWaits && GetCurrentThreadId() == g_fdHoldThread && !--g_fdHoldWaits)
        for (int i = 0; i < g_fdHoldN; i++) CloseHandle(g_fdHold[i]);
    Sleep(ms);
}
static void FdHoldRelease(int waits, HANDLE a, HANDLE b = NULL) {
    g_fdHold[0] = a, g_fdHold[1] = b, g_fdHoldN = b ? 2 : 1, g_fdHoldThread = GetCurrentThreadId(), g_fdHoldWaits = waits;
}
#define Sleep FdSleep
// The same for a job held by an event gate (selftest.cpp g_icGate): it opens when this thread starts the product's wait for it.
static volatile LONG* g_fdGate;
static DWORD g_fdGateThread;
static DWORD WINAPI FdWaitMany(DWORD n, const HANDLE* h, BOOL all, DWORD ms) {
    if (g_fdGate && GetCurrentThreadId() == g_fdGateThread) InterlockedExchange(g_fdGate, 0), g_fdGate = NULL;
    return WaitForMultipleObjects(n, h, all, ms);
}
static void FdGateOnWait(volatile LONG* gate) { g_fdGateThread = GetCurrentThreadId(), g_fdGate = gate; }
#define WaitForMultipleObjects FdWaitMany

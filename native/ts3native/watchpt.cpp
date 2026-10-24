// [Watchpoint] (docs/157 §8): hardware data watchpoints for P5 correctness jobs (who writes a field the replay never saw).
// Build-only helper, default off: with Enabled=0 nothing is installed and WpArm returns -1. Included by ts3native.cpp after
// crashreport.cpp (CrStack).
//   WpArm(addr, len 1/2/4, writeOnly): one of DR0-DR3 is set on every thread of the process (a helper thread suspends each
//   other thread, sets the debug registers through Get/SetThreadContext(CONTEXT_DEBUG_REGISTERS), resumes it; the caller
//   waits, so it is set too). The vectored handler takes EXCEPTION_SINGLE_STEP with a watched DR6 bit, logs the writer
//   (eip = the instruction after the write), the address, the value now, the thread and a stack scan, clears DR6 and
//   continues; the slot stays armed. Call it from the hook where the object is created; WpDisarm(slot) frees the slot.
// shortcut: threads created after WpArm are not watched (Windows starts them with DR7 = 0); arm again after a thread
// start if a new thread is the suspect.
#include <tlhelp32.h>

struct WpSlot { DWORD addr; DWORD len; bool write; };
static WpSlot g_wp[4];
static volatile LONG g_wpHits[4];
static volatile DWORD g_wpLastEip[4];  // selftest
static LONG g_wpLogMax = 16;           // [Watchpoint] LogHits: logged hits per slot
static PVOID g_wpVeh;
static volatile LONG g_wpLock;
static LONG g_wpSetFail;  // threads whose registers could not be set (logged)

static DWORD WpDr7() {
    DWORD d7 = 0;
    for (int i = 0; i < 4; i++) {
        if (!g_wp[i].addr) continue;
        const DWORD rw = g_wp[i].write ? 1 : 3, ln = g_wp[i].len == 1 ? 0 : g_wp[i].len == 2 ? 1 : 3;
        d7 |= 1u << (2 * i);                     // local enable
        d7 |= (rw | ln << 2) << (16 + 4 * i);   // R/W and LEN
    }
    return d7;
}

static DWORD WINAPI WpApplyAll(LPVOID) {
    const DWORD self = GetCurrentThreadId(), pid = GetCurrentProcessId();
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
    if (snap == INVALID_HANDLE_VALUE) return 0;
    const DWORD d7 = WpDr7();
    LONG done = 0;
    THREADENTRY32 te = {sizeof(te)};
    for (BOOL ok = Thread32First(snap, &te); ok; te.dwSize = sizeof(te), ok = Thread32Next(snap, &te)) {
        if (te.th32OwnerProcessID != pid || te.th32ThreadID == self) continue;
        HANDLE h = OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_SET_CONTEXT, FALSE, te.th32ThreadID);
        if (!h) { InterlockedIncrement(&g_wpSetFail); continue; }
        bool set = false;
        if (SuspendThread(h) != (DWORD)-1) {  // nothing between suspend and resume takes a lock (no heap, no log)
            CONTEXT c = {};
            c.ContextFlags = CONTEXT_DEBUG_REGISTERS;
            if (GetThreadContext(h, &c)) {
                c.Dr0 = g_wp[0].addr, c.Dr1 = g_wp[1].addr, c.Dr2 = g_wp[2].addr, c.Dr3 = g_wp[3].addr;
                c.Dr7 = (c.Dr7 & 0x0000FF00) | d7;  // keep the other bits (GE/LE, GD)
                set = SetThreadContext(h, &c) != 0;
            }
            ResumeThread(h);
        }
        CloseHandle(h);
        if (set) done++;
        else InterlockedIncrement(&g_wpSetFail);
    }
    CloseHandle(snap);
    return (DWORD)done;
}

static LONG WpApply() {  // threads set
    HANDLE t = CreateThread(NULL, 64 << 10, WpApplyAll, NULL, STACK_SIZE_PARAM_IS_A_RESERVATION, NULL);
    if (!t) return 0;
    DWORD n = 0;
    if (WaitForSingleObject(t, 5000) == WAIT_OBJECT_0) GetExitCodeThread(t, &n);
    CloseHandle(t);
    return (LONG)n;
}

static LONG CALLBACK WpVeh(EXCEPTION_POINTERS* e) {
    if (e->ExceptionRecord->ExceptionCode != EXCEPTION_SINGLE_STEP) return EXCEPTION_CONTINUE_SEARCH;
    CONTEXT* c = e->ContextRecord;
    DWORD hit = c->Dr6 & 0xF;
    for (int i = 0; i < 4; i++) if (!g_wp[i].addr) hit &= ~(1u << i);
    if (!hit) return EXCEPTION_CONTINUE_SEARCH;  // a trace flag or someone else's register
    for (int i = 0; i < 4; i++) {
        if (!(hit & (1u << i))) continue;
        const LONG n = InterlockedIncrement(&g_wpHits[i]);
        g_wpLastEip[i] = c->Eip;
        if (n > g_wpLogMax) continue;
        const WpSlot s = g_wp[i];
        DWORD v = 0;
        if (Readable((const void*)(uintptr_t)s.addr, s.len)) memcpy(&v, (const void*)(uintptr_t)s.addr, s.len);
        DWORD f[6] = {};
        const int nf = CrStack(c->Esp, f, 6);
        Log("watchpoint DR%d hit %ld: 0x%08lX len %lu %s by eip 0x%08lX (value now 0x%08lX), thread %lu, stack (%d) %08lX %08lX %08lX %08lX %08lX %08lX",
            i, n, s.addr, s.len, s.write ? "written" : "accessed", c->Eip, v, GetCurrentThreadId(), nf, f[0], f[1], f[2], f[3], f[4], f[5]);
    }
    c->Dr6 = 0;  // the registers stay armed (data breakpoints are traps, no RF needed)
    return EXCEPTION_CONTINUE_EXECUTION;
}

static void WpInstall() {
    if (!g_wpVeh) g_wpVeh = AddVectoredExceptionHandler(1, WpVeh);
}
void WpUninstall() {  // selftest; external linkage: unreferenced in the asi (no C4505)
    if (g_wpVeh) RemoveVectoredExceptionHandler(g_wpVeh), g_wpVeh = NULL;
}

// -1 = off, no free slot, bad length or unaligned address. External linkage: no game caller yet (no C4505)
int WpArm(const void* addr, DWORD len, bool writeOnly) {
    const DWORD a = (DWORD)(uintptr_t)addr;
    if (!g_wpVeh || !a || (len != 1 && len != 2 && len != 4) || a % len) return -1;
    while (InterlockedExchange(&g_wpLock, 1)) Sleep(0);
    int slot = -1;
    for (int i = 0; i < 4 && slot < 0; i++) if (!g_wp[i].addr) slot = i;
    if (slot >= 0) {
        g_wp[slot].addr = a, g_wp[slot].len = len, g_wp[slot].write = writeOnly;
        const LONG n = WpApply();
        Log("watchpoint DR%d armed: 0x%08lX len %lu %s, %ld thread(s) set (%ld failed so far)", slot, a, len, writeOnly ? "write" : "read/write", n,
            g_wpSetFail);
    }
    InterlockedExchange(&g_wpLock, 0);
    return slot;
}
void WpDisarm(int slot) {
    if (slot < 0 || slot > 3) return;
    while (InterlockedExchange(&g_wpLock, 1)) Sleep(0);
    g_wp[slot].addr = 0;
    WpApply();
    InterlockedExchange(&g_wpLock, 0);
}

static bool ApplyWatchpoint(const wchar_t* ini) {
    if (!GetPrivateProfileIntW(L"Watchpoint", L"Enabled", 0, ini)) return false;
    g_wpLogMax = Clamp(GetPrivateProfileIntW(L"Watchpoint", L"LogHits", 16, ini), 0, 4096);
    WpInstall();
    Log("watchpoint: handler %s (docs/157 §8; armed only by code through WpArm), LogHits=%ld", g_wpVeh ? "installed" : "NOT installed", g_wpLogMax);
    return g_wpVeh != NULL;
}

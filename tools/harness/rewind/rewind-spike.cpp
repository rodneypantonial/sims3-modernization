// rewind-spike.exe (x64, test-only, docs/270 §3; design: Dalexlol's 2026-11-14 rewind notes): snapshot a running 32-bit
// test process (its writable memory, region map and thread registers) and put it back to that state in place, so many
// test games can start from one world load. Never for players. Only targets rewind-toy.exe, or TS3W.exe with --allow-game.
//   rewind-spike selftest <rewind-toy.exe>          launches the toy, snapshots, rewinds 3 times, checks state + invariants
//   rewind-spike cycle <pid> <runMs> <n> [--allow-game]   snapshot now, then n times: run runMs, rewind
// Not handled (refused or reported, docs/270 §3 risks): threads created/exited after the snapshot (rewind refused),
// mapped views unmapped after it (reported, not re-mapped), threads inside kernel waits (restored as is).
#include <windows.h>
#include <tlhelp32.h>
#include <stdio.h>
#include <string.h>
#include <vector>
#include <map>
#include <set>
#include <string>

struct Region { MEMORY_BASIC_INFORMATION mbi; std::vector<unsigned char> data; };
struct Thread { DWORD tid; HANDLE h; WOW64_CONTEXT ctx; };
struct Snapshot { std::vector<Region> regions; std::vector<Thread> threads; size_t bytes = 0; };
struct Stats { int freed = 0, rereserved = 0, recommitted = 0, decommitted = 0, written = 0, unmappedViews = 0; size_t bytes = 0; };

static bool writable(DWORD p) {
  p &= 0xFF;
  return p == PAGE_READWRITE || p == PAGE_WRITECOPY || p == PAGE_EXECUTE_READWRITE || p == PAGE_EXECUTE_WRITECOPY;
}

static std::vector<MEMORY_BASIC_INFORMATION> regionMap(HANDLE p) {
  std::vector<MEMORY_BASIC_INFORMATION> out;
  MEMORY_BASIC_INFORMATION m;
  for (ULONG_PTR a = 0; a < 0x100000000ull && VirtualQueryEx(p, (void*)a, &m, sizeof m) == sizeof m; a = (ULONG_PTR)m.BaseAddress + m.RegionSize)
    if (m.State != MEM_FREE) out.push_back(m);
  return out;
}

static std::vector<DWORD> threadIds(DWORD pid) {
  std::vector<DWORD> ids;
  HANDLE sn = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
  THREADENTRY32 te{sizeof te};
  for (BOOL ok = Thread32First(sn, &te); ok; ok = Thread32Next(sn, &te))
    if (te.th32OwnerProcessID == pid) ids.push_back(te.th32ThreadID);
  CloseHandle(sn);
  return ids;
}

// Guard: test processes only. Returns the image base name or "" when refused.
static std::string checkTarget(HANDLE p, bool allowGame) {
  char path[MAX_PATH]; DWORD n = MAX_PATH;
  if (!QueryFullProcessImageNameA(p, 0, path, &n)) return "";
  const char* base = strrchr(path, '\\'); base = base ? base + 1 : path;
  BOOL wow = FALSE; IsWow64Process(p, &wow);
  if (!wow) { fprintf(stderr, "refused: %s is not a 32-bit process\n", base); return ""; }
  if (_stricmp(base, "rewind-toy.exe") == 0) return base;
  if (_stricmp(base, "TS3W.exe") == 0 && allowGame) return base;
  fprintf(stderr, "refused: %s is not a rewind test target (rewind-toy.exe, or TS3W.exe with --allow-game)\n", base);
  return "";
}

static bool suspendAll(DWORD pid, std::vector<Thread>& ts) {
  for (DWORD tid : threadIds(pid)) {
    HANDLE h = OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_SET_CONTEXT | THREAD_QUERY_INFORMATION, FALSE, tid);
    if (!h) continue;  // exited between the list and the open
    if (Wow64SuspendThread(h) == (DWORD)-1) { CloseHandle(h); continue; }
    Thread t{tid, h, {}};
    t.ctx.ContextFlags = WOW64_CONTEXT_ALL;
    if (!Wow64GetThreadContext(h, &t.ctx)) { fprintf(stderr, "context of thread %lu: error %lu\n", tid, GetLastError()); return false; }
    ts.push_back(t);
  }
  return !ts.empty();
}

static void resumeAll(std::vector<Thread>& ts) {
  for (auto& t : ts) { ResumeThread(t.h); CloseHandle(t.h); }
  ts.clear();
}

static bool takeSnapshot(HANDLE p, DWORD pid, Snapshot& s) {
  if (!suspendAll(pid, s.threads)) return false;
  for (auto& m : regionMap(p)) {
    Region r{m, {}};
    if (m.State == MEM_COMMIT && writable(m.Protect) && !(m.Protect & PAGE_GUARD)) {
      r.data.resize(m.RegionSize);
      SIZE_T got = 0;
      if (!ReadProcessMemory(p, m.BaseAddress, r.data.data(), m.RegionSize, &got) || got != m.RegionSize) r.data.clear();
      s.bytes += r.data.size();
    }
    s.regions.push_back(std::move(r));
  }
  // keep only ids + contexts; each rewind reopens the threads
  for (auto& t : s.threads) { ResumeThread(t.h); CloseHandle(t.h); t.h = nullptr; }
  return true;
}

// Puts the process back to the snapshot. Threads are left suspended in `held` so the caller can verify before resuming.
static bool rewindTo(HANDLE p, DWORD pid, const Snapshot& s, std::vector<Thread>& held, Stats& st) {
  if (!suspendAll(pid, held)) return false;
  std::set<DWORD> now, then;
  for (auto& t : held) now.insert(t.tid);
  for (auto& t : s.threads) then.insert(t.tid);
  if (now != then) { fprintf(stderr, "refused: thread set changed (%zu now, %zu at snapshot)\n", now.size(), then.size()); return false; }

  // private allocations: by allocation base, with their full extent at the snapshot
  std::map<ULONG_PTR, ULONG_PTR> snapAlloc;  // base -> end
  for (auto& r : s.regions)
    if (r.mbi.Type == MEM_PRIVATE) {
      ULONG_PTR b = (ULONG_PTR)r.mbi.AllocationBase, e = (ULONG_PTR)r.mbi.BaseAddress + r.mbi.RegionSize;
      if (snapAlloc[b] < e) snapAlloc[b] = e;
    }
  std::set<ULONG_PTR> nowPrivate, nowMapped, snapMapped;
  for (auto& m : regionMap(p)) {
    if (m.Type == MEM_PRIVATE) nowPrivate.insert((ULONG_PTR)m.AllocationBase);
    if (m.Type == MEM_MAPPED) nowMapped.insert((ULONG_PTR)m.AllocationBase);
  }
  for (auto& r : s.regions) if (r.mbi.Type == MEM_MAPPED) snapMapped.insert((ULONG_PTR)r.mbi.AllocationBase);
  for (ULONG_PTR b : snapMapped) if (!nowMapped.count(b)) ++st.unmappedViews;
  for (ULONG_PTR b : nowPrivate)
    if (!snapAlloc.count(b) && VirtualFreeEx(p, (void*)b, 0, MEM_RELEASE)) ++st.freed;
  for (auto& [b, e] : snapAlloc)
    if (!nowPrivate.count(b)) {
      if (VirtualAllocEx(p, (void*)b, e - b, MEM_RESERVE, PAGE_NOACCESS) != (void*)b) {
        fprintf(stderr, "cannot re-reserve %p (+%zx): error %lu\n", (void*)b, (size_t)(e - b), GetLastError());
        return false;
      }
      ++st.rereserved;
    }
  for (auto& r : s.regions) {
    const auto& m = r.mbi;
    if (m.Type == MEM_PRIVATE) {
      MEMORY_BASIC_INFORMATION cur{};
      VirtualQueryEx(p, m.BaseAddress, &cur, sizeof cur);
      if (m.State == MEM_COMMIT && cur.State != MEM_COMMIT) {
        if (!VirtualAllocEx(p, m.BaseAddress, m.RegionSize, MEM_COMMIT, PAGE_READWRITE)) { fprintf(stderr, "commit %p: %lu\n", m.BaseAddress, GetLastError()); return false; }
        ++st.recommitted;
      } else if (m.State == MEM_RESERVE && cur.State == MEM_COMMIT) {
        VirtualFreeEx(p, m.BaseAddress, m.RegionSize, MEM_DECOMMIT);
        ++st.decommitted;
        continue;
      }
    }
    if (m.State != MEM_COMMIT) continue;
    DWORD old = 0;
    if (!r.data.empty()) {
      DWORD rw = (m.Protect & 0xF0) ? PAGE_EXECUTE_READWRITE : PAGE_READWRITE;
      VirtualProtectEx(p, m.BaseAddress, m.RegionSize, rw, &old);
      SIZE_T put = 0;
      if (!WriteProcessMemory(p, m.BaseAddress, r.data.data(), r.data.size(), &put) || put != r.data.size()) {
        fprintf(stderr, "write %p (+%zx): error %lu\n", m.BaseAddress, r.data.size(), GetLastError());
        return false;
      }
      ++st.written; st.bytes += put;
    }
    VirtualProtectEx(p, m.BaseAddress, m.RegionSize, m.Protect, &old);
  }
  for (auto& t : held)
    for (auto& o : s.threads)
      if (o.tid == t.tid) {
        WOW64_CONTEXT c = o.ctx;
        if (!Wow64SetThreadContext(t.h, &c)) { fprintf(stderr, "set context %lu: error %lu\n", t.tid, GetLastError()); return false; }
      }
  FlushInstructionCache(p, nullptr, 0);
  return true;
}

static unsigned readU32(HANDLE p, ULONG_PTR a) { unsigned v = 0; ReadProcessMemory(p, (void*)a, &v, 4, nullptr); return v; }

static int selftest(const char* toy) {
  SECURITY_ATTRIBUTES sa{sizeof sa, nullptr, TRUE};
  HANDLE rd, wr;
  CreatePipe(&rd, &wr, &sa, 0);
  SetHandleInformation(rd, HANDLE_FLAG_INHERIT, 0);
  STARTUPINFOA si{sizeof si}; si.dwFlags = STARTF_USESTDHANDLES; si.hStdOutput = wr; si.hStdError = wr;
  PROCESS_INFORMATION pi{};
  std::string cmd = std::string("\"") + toy + "\"";
  if (!CreateProcessA(nullptr, cmd.data(), nullptr, nullptr, TRUE, CREATE_NO_WINDOW, nullptr, nullptr, &si, &pi)) { printf("FAIL: cannot start %s\n", toy); return 1; }
  CloseHandle(wr);
  char line[128]{}; DWORD got = 0;
  ReadFile(rd, line, sizeof line - 1, &got, nullptr);
  unsigned long long st = 0;
  if (sscanf_s(line, "state %llx", &st) != 1) { printf("FAIL: no state line: %s\n", line); TerminateProcess(pi.hProcess, 1); return 1; }
  if (checkTarget(pi.hProcess, false).empty()) return 1;
  Sleep(300);
  Snapshot s;
  if (!takeSnapshot(pi.hProcess, pi.dwProcessId, s)) { printf("FAIL: snapshot\n"); TerminateProcess(pi.hProcess, 1); return 1; }
  // s.a at the snapshot: read from the copied data (the region holding it)
  unsigned snapA = 0, snapAllocs = 0;
  for (auto& r : s.regions)
    if (!r.data.empty() && st >= (ULONG_PTR)r.mbi.BaseAddress && st + 16 <= (ULONG_PTR)r.mbi.BaseAddress + r.data.size()) {
      memcpy(&snapA, &r.data[st - (ULONG_PTR)r.mbi.BaseAddress], 4);
      memcpy(&snapAllocs, &r.data[st + 12 - (ULONG_PTR)r.mbi.BaseAddress], 4);
    }
  printf("snapshot: %zu regions, %zu bytes, %zu threads, a=%u allocs=%u\n", s.regions.size(), s.bytes, s.threads.size(), snapA, snapAllocs);
  int fails = 0;
  for (int i = 0; i < 3; ++i) {
    Sleep(400);
    unsigned before = readU32(pi.hProcess, (ULONG_PTR)st), beforeAllocs = readU32(pi.hProcess, (ULONG_PTR)st + 12);
    std::vector<Thread> held; Stats x;
    bool ok = rewindTo(pi.hProcess, pi.dwProcessId, s, held, x);
    unsigned after = readU32(pi.hProcess, (ULONG_PTR)st), afterAllocs = readU32(pi.hProcess, (ULONG_PTR)st + 12);
    resumeAll(held);
    bool pass = ok && after == snapA && afterAllocs == snapAllocs && before > snapA;
    printf("rewind %d: %s a %u -> %u (snapshot %u), allocs %u -> %u; freed %d, re-reserved %d, recommitted %d, decommitted %d, regions written %d, %zu bytes, views unmapped %d\n",
           i + 1, pass ? "ok" : "FAIL", before, after, snapA, beforeAllocs, afterAllocs, x.freed, x.rereserved, x.recommitted, x.decommitted, x.written, x.bytes, x.unmappedViews);
    fails += !pass;
  }
  Sleep(600);
  DWORD code = STILL_ACTIVE; GetExitCodeProcess(pi.hProcess, &code);
  unsigned bad = readU32(pi.hProcess, (ULONG_PTR)st + 8), a = readU32(pi.hProcess, (ULONG_PTR)st);
  bool alive = code == STILL_ACTIVE;
  printf("after: alive %s, a=%u, bad=%u\n", alive ? "yes" : "no", a, bad);
  TerminateProcess(pi.hProcess, 0);
  bool pass = fails == 0 && alive && bad == 0 && a > snapA;
  printf("%s\n", pass ? "PASS" : "FAIL");
  return pass ? 0 : 1;
}

static int cycle(DWORD pid, DWORD runMs, int n, bool allowGame) {
  HANDLE p = OpenProcess(PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION, FALSE, pid);
  if (!p) { printf("FAIL: open %lu: %lu\n", pid, GetLastError()); return 1; }
  std::string name = checkTarget(p, allowGame);
  if (name.empty()) return 1;
  Snapshot s;
  DWORD t0 = GetTickCount();
  if (!takeSnapshot(p, pid, s)) { printf("FAIL: snapshot\n"); return 1; }
  printf("snapshot %s: %zu regions, %zu MB, %zu threads, %lu ms\n", name.c_str(), s.regions.size(), s.bytes >> 20, s.threads.size(), GetTickCount() - t0);
  for (int i = 0; i < n; ++i) {
    Sleep(runMs);
    std::vector<Thread> held; Stats x;
    t0 = GetTickCount();
    bool ok = rewindTo(p, pid, s, held, x);
    resumeAll(held);
    printf("rewind %d: %s, %lu ms; freed %d, re-reserved %d, recommitted %d, decommitted %d, %zu MB written, views unmapped %d\n",
           i + 1, ok ? "ok" : "FAIL", GetTickCount() - t0, x.freed, x.rereserved, x.recommitted, x.decommitted, x.bytes >> 20, x.unmappedViews);
    if (!ok) return 1;
  }
  return 0;
}

int main(int argc, char** argv) {
  if (argc >= 3 && !strcmp(argv[1], "selftest")) return selftest(argv[2]);
  if (argc >= 5 && !strcmp(argv[1], "cycle")) return cycle(strtoul(argv[2], nullptr, 10), strtoul(argv[3], nullptr, 10), atoi(argv[4]), argc > 5 && !strcmp(argv[5], "--allow-game"));
  fprintf(stderr, "usage: rewind-spike selftest <rewind-toy.exe> | cycle <pid> <runMs> <n> [--allow-game]\n");
  return 2;
}

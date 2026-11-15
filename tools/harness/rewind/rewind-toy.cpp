// Toy 32-bit target for rewind-spike.exe (docs/270): a busy counter with a checkable invariant plus private-region churn
// (one 64 KB VirtualAlloc block allocated and one freed every few thousand steps), so a rewind must restore memory,
// thread registers and the region map together. Prints the address of its state block on stdout, then runs ~30 s.
#include <windows.h>
#include <stdio.h>

static const unsigned K = 2654435761u;
static const int NBLK = 8;
struct State { volatile unsigned a, b, bad, allocs; unsigned* blk[NBLK]; unsigned sig[NBLK]; };
static State s;

int main() {
  printf("state %p\n", (void*)&s);
  fflush(stdout);
  DWORD end = GetTickCount() + 30000;
  for (unsigned step = 0; GetTickCount() < end; ++step) {
    s.a = s.a + 1;
    s.b = s.a * K;
    if (s.b != s.a * K) s.bad = 1;
    if (step % 4096 == 0) {
      int i = (int)(s.allocs % NBLK);
      if (s.blk[i]) {
        if (s.blk[i][0] != s.sig[i] || s.blk[i][16383] != ~s.sig[i]) s.bad = 2;  // block content survived
        VirtualFree(s.blk[i], 0, MEM_RELEASE);
      }
      s.blk[i] = (unsigned*)VirtualAlloc(nullptr, 65536, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
      if (!s.blk[i]) { s.bad = 3; continue; }
      s.sig[i] = s.a;
      s.blk[i][0] = s.a;
      s.blk[i][16383] = ~s.a;
      s.allocs = s.allocs + 1;
    }
  }
  return s.bad ? 10 + (int)s.bad : 0;
}

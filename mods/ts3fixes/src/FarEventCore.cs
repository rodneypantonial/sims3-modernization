using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events (docs/1064): the shared record and the pure state(t). No game types, so it is tested offline
    // (tools/selftest/farevents). IDs are ulong, times are sim ticks.
    enum FevKind { Festival, NpcParty, PlayerParty, Wedding, NpcShow, SimFest, Dj, Gig, Prom, Graduation, Sports, Misc,
                   Brawl, Invasion, Orientation, Science, Jam, Visit, Alien }   // append only: the number is part of the seed
    enum FevPhase { Planned, Held, Staging, Live, Ended }
    [Flags] enum FevFlags { None = 0, Hh = 1, Viewed = 2, PublicCrowd = 4, NotHeld = 8, Withdrawn = 16, Own = 32 }  // Hh = live only (a household, selected or unknown-scope Sim); Own = EA runs it, we staged its guests
    struct FevGuest { public ulong Id; public bool Here; public int Activity; public int Spot; }  // Activity -1 = not here
    struct FevState { public FevPhase Phase; public int Present; public FevGuest[] Guests; }      // Guests: one per FevRec.Guests, same order

    class FevRec
    {
        public ulong Key, Lot, Host, Seed;
        public ulong[] Guests;  // without the host; null = none yet
        public long Start, End;
        public FevKind Kind;
        public FevPhase Phase;
        public FevFlags Flags;
        public int Sub;         // lane-owned variant within Kind (which EA class); picks the adapter
        public object Ea;       // EA's object; null when EA has only tuning, or none yet. Never saved
        public int Built;       // places our staging reserved (D6 counts them, built or not)
        public bool Tried;      // the one call into EA for this record was made. Never saved
        public bool Far;        // withdrawn: not shown, never handed to EA live, ends far (a new view tries again). Never saved
    }

    // One per kind. ArriveMin / LeaveMin: sim-minute windows after Start / before End. Activity[i] drawn with Weight[i].
    class FevTable
    {
        public long Minute;     // ticks in one sim minute (the game side sets it)
        public int ArriveMin, LeaveMin;
        public int[] Activity, Weight;
    }

    // The records and the two kinds of hold. Pure: the game side passes the time and the world in.
    class FevBook
    {
        readonly Dictionary<ulong, FevRec> mRecs = new Dictionary<ulong, FevRec>();
        struct Till { public long Until, From; public ulong Ev; }  // Ev = key of the event that set it, 0 = none; From = when it starts, 0 = now
        // one entry per event key, oldest first (who owns a Sim: ClaimedByOther)
        readonly Dictionary<ulong, List<Till>> mClaims = new Dictionary<ulong, List<Till>>(), mLots = new Dictionary<ulong, List<Till>>();

        public int Count { get { return mRecs.Count; } }
        public int Claims { get { return mClaims.Count; } }
        public int LotHolds { get { return mLots.Count; } }
        public List<FevRec> All() { return new List<FevRec>(mRecs.Values); }

        // Idempotent on Key: a second scan must not reset a phase (an Ended record would get its outcome twice).
        public bool Add(FevRec r, ulong world)
        {
            if (r == null) return false;
            if (r.Seed == 0) r.Seed = FevCore.Seed(world, r.Kind, r.Lot, r.Host, r.Start);
            if (r.Key == 0) r.Key = FevCore.Key(r);
            if (mRecs.ContainsKey(r.Key)) return false;
            mRecs[r.Key] = r;
            return true;
        }

        // A record that goes releases its own claims (dead, cancelled, refused): no Sim stays taken until its End.
        // mutant: ["a dropped event keeps its claims", "Claim(r.Host, 0, key);", ";"]
        public void Drop(ulong key)
        {
            FevRec r;
            if (!mRecs.TryGetValue(key, out r)) return;
            Release(r, key);
            mRecs.Remove(key);
        }

        void Release(FevRec r, ulong key)
        {
            if (r.Host != 0) Claim(r.Host, 0, key);
            if (r.Guests != null) foreach (ulong id in r.Guests) Claim(id, 0, key);
        }

        // EA's own event, staged by us, that nobody shows any more: its Sims and places are free, a new view builds again.
        // mutant: ["an unstaged event keeps its claims", "Release(r, r.Key);", ";"]
        // mutant: ["an unstaged event keeps its places", "r.Built = 0; r.Phase", "r.Phase"]
        public void Unstage(FevRec r)
        {
            Release(r, r.Key);
            r.Built = 0; r.Phase = FevPhase.Planned;
        }

        public void Claim(ulong sim, long until, ulong ev = 0, long from = 0) { Set(mClaims, sim, until, ev, from); }
        public bool Claimed(ulong sim, long now) { return Live(mClaims, sim, now); }
        public void HoldLot(ulong lot, long until, ulong ev = 0) { Set(mLots, lot, until, ev, 0); }

        // Each key has its own end, so the later end of any key wins. A renewal keeps the later end (key 0 overwrites
        // its own). until 0 releases only that key's entry.
        static void Set(Dictionary<ulong, List<Till>> d, ulong id, long until, ulong ev, long from)
        {
            List<Till> l;
            if (!d.TryGetValue(id, out l)) l = new List<Till>();
            int i = l.Count - 1;
            while (i >= 0 && l[i].Ev != ev) i--;
            Till t; t.Until = until; t.Ev = ev; t.From = from;
            if (until <= 0) { if (i >= 0) l.RemoveAt(i); }
            else if (i < 0) l.Add(t);
            else { if (!(ev == 0 || until > l[i].Until)) t.Until = l[i].Until; l[i] = t; }
            if (l.Count == 0) d.Remove(id); else d[id] = l;
        }

        // Does another event own the Sim? The first live claim of a started or staging event owns it, else the first live
        // claim: a future event never blocks one that runs now, and gets the Sim back when that one releases.
        // mutant: ["a future event blocks a running one", "t.From <= now", "true"]
        public bool ClaimedByOther(ulong sim, long now, ulong ev)
        {
            if (!Live(mClaims, sim, now)) return false;
            List<Till> l = mClaims[sim];
            int i = l.FindIndex(delegate(Till t) { return t.From <= now; });
            return l[Math.Max(0, i)].Ev != ev;
        }

        // Which event of a clouded lot takes its one stage on a view: the earliest held one that has started and is not over.
        // mutant: ["staged before its start", "now >= r.Start && now < r.End && may(r)", "now < r.End && may(r)"]
        public FevRec Stageable(ulong lot, long now, Predicate<FevRec> may)
        {
            foreach (FevRec r in At(lot)) if (r.Phase <= FevPhase.Held && now >= r.Start && now < r.End && may(r)) return r;
            return null;
        }

        // Allocation-free pre-check of Stageable for the page hold: does the lot have a Planned record that is due?
        // mutant: ["an ended event costs a list", "r.Phase == FevPhase.Planned && now", "now"]
        public bool HasDue(ulong lot, long now)
        {
            foreach (FevRec r in mRecs.Values) if (r.Lot == lot && r.Phase == FevPhase.Planned && now >= r.Start && now < r.End) return true;
            return false;
        }

        static bool Live(Dictionary<ulong, List<Till>> d, ulong id, long now)
        {
            List<Till> l;
            if (!d.TryGetValue(id, out l)) return false;
            l.RemoveAll(delegate(Till t) { return now >= t.Until; });
            if (l.Count != 0) return true;
            d.Remove(id);
            return false;
        }

        // Must the lot stay loaded? An explicit hold, a lot being built for a viewer, or a viewed event still running
        // (it stays live to its end until lane F9).
        // A live-only (household) event also holds from leadTicks before its start to its end (rules 2, 3 and D2).
        public bool Holds(ulong lot, long now, long leadTicks = 0)
        {
            if (Live(mLots, lot, now)) return true;
            foreach (FevRec r in mRecs.Values)
                if (r.Lot == lot && (r.Phase == FevPhase.Staging
                    || (r.Phase != FevPhase.Ended && (r.Flags & FevFlags.Hh) != 0 && now >= r.Start - leadTicks && now < r.End)
                    || (r.Phase == FevPhase.Live && (r.Flags & FevFlags.Viewed) != 0 && now < r.End))) return true;
            return false;
        }

        // an event on this lot right now, held or not; a withdrawn (far) one is not there
        // mutant: ["a withdrawn event owns the lot", "!r.Far && r.Phase", "r.Phase"]
        public bool Running(ulong lot, long now)
        {
            foreach (FevRec r in mRecs.Values)
                if (r.Lot == lot && !r.Far && r.Phase != FevPhase.Ended && now >= r.Start && now < r.End) return true;
            return false;
        }

        public List<FevRec> At(ulong lot)
        {
            List<FevRec> l = new List<FevRec>();
            foreach (FevRec r in mRecs.Values) if (r.Lot == lot) l.Add(r);
            l.Sort(delegate(FevRec a, FevRec b) { return a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.Key.CompareTo(b.Key); });
            return l;
        }

        // Is the Sim host or guest of an event whose EA object is parked? Losing its body would end the event (docs/1064 1.5).
        public bool Participant(ulong sim)
        {
            foreach (FevRec r in mRecs.Values)
                if ((r.Phase == FevPhase.Held || r.Phase == FevPhase.Staging)
                    && (r.Host == sim || (r.Guests != null && Array.IndexOf(r.Guests, sim) >= 0))) return true;
            return false;
        }

        // D6: bodies still free for a new view, over all events. waiting = hidden bodies not yet taken by far-Sim.
        public int Room(long now, int waiting = 0)
        {
            int n = FevCore.kD6MaxViewGuests - waiting;
            foreach (FevRec r in mRecs.Values)
                if (r.Phase == FevPhase.Staging || (r.Phase == FevPhase.Live && now < r.End)) n -= r.Built;
            return Math.Max(0, n);
        }

        // Held events whose end has come. Only those: EA's own alarm ends every other one.
        public List<FevRec> Due(long now)
        {
            List<FevRec> l = new List<FevRec>();
            foreach (FevRec r in mRecs.Values) if (r.Phase == FevPhase.Held && now >= r.End) l.Add(r);
            l.Sort(delegate(FevRec a, FevRec b) { return a.End != b.End ? a.End.CompareTo(b.End) : a.Key.CompareTo(b.Key); });
            return l;
        }

        public long NextEnd()
        {
            long n = long.MaxValue;
            foreach (FevRec r in mRecs.Values) if (r.Phase == FevPhase.Held && r.End < n) n = r.End;
            return n;
        }

        public void Clear() { mRecs.Clear(); mClaims.Clear(); mLots.Clear(); }
    }

    static class FevCore
    {
        // Rodney's decisions (docs/1064 §4, 2026-12-27). Every event: bodies only when viewed, built in slices, and the lot
        // stays clouded until the event is complete and ready to show.
        internal const bool kD1NpcPartyGuestsForCamera = true;    // D1 yes: an NPC party viewed by the camera only shows guests
        internal const bool kD2HhVenuePartyMayCloud = false;      // D2 keep it live: household venue party, all household Sims left
        internal const bool kD3NpcWeddingHhRelativeUnseen = true; // D3 yes: compute an unseen NPC wedding with a household relative
        internal const bool kD4SimFestSeededWinner = true;        // D4 random seed: SimFest without a household contestant
        internal const bool kD5BodiesOnlyWhenViewed = true;       // D5: no body before the view (prom ties build nobody early)
        internal const int kD6MaxViewGuests = 20;                 // D6: at most this many guests on view, all events together

        const int kSlotMin = 30;  // activity changes every 30 sim minutes

        static ulong Mix(ulong h, ulong v)  // splitmix64
        {
            unchecked
            {
                h = (h ^ v) + 0x9E3779B97F4A7C15UL;
                h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9UL;
                h = (h ^ (h >> 27)) * 0x94D049BB133111EBUL;
                return h ^ (h >> 31);
            }
        }

        internal static ulong Seed(ulong world, FevKind k, ulong lot, ulong host, long start)
        {
            return Mix(Mix(Mix(Mix(Mix(0, world), (ulong)k), lot), host), unchecked((ulong)start));
        }

        // Record identity: the seed's parts plus Sub. Never 0 (0 = not set).
        internal static ulong Key(FevRec r)
        {
            ulong k = Mix(r.Seed, unchecked((ulong)r.Sub));
            return k == 0 ? 1 : k;
        }

        // The world's part of the seed (FNV-1a of its file name): the same after a load.
        internal static ulong World(string name)
        {
            ulong h = 14695981039346656037UL;
            unchecked { foreach (char c in name ?? "") h = (h ^ c) * 1099511628211UL; }
            return h;
        }

        // [0, 1) from the seed, for outcomes: the same record and salt give the same number.
        internal static double Roll(FevRec r, int salt)
        {
            return (Mix(Mix(r.Seed, 0x526F6C6CUL), unchecked((ulong)salt)) >> 11) * (1.0 / 9007199254740992.0);
        }

        // Two adapters of one kind clash on the same Sub, or when either takes every Sub (-1).
        internal static bool Clash(int a, int b) { return a == b || a < 0 || b < 0; }

        static readonly FevTable kNoTable = new FevTable();

        internal const long kStageCapUs = 30000000;   // crash guard, unpaused real time: the event is withdrawn then
        internal const long kLiveCapUs = 10000000;    // EA runs the event: the lot shows with what is built by then

        // mutant: ["no deadline for a live event", "live ? kLiveCapUs : kStageCapUs", "kStageCapUs"]
        internal static bool Over(long spentUs, bool live) { return spentUs >= (live ? kLiveCapUs : kStageCapUs); }

        // Which records may take a lot's stage: a held one, or a not-held one whose adapter wants its guests built now.
        // live = FevAdapter.StageLive.
        // mutant: ["a failed hold is staged", "live == true", "live != false"]
        internal static bool Stages(FevPhase p, bool? live) { return p == FevPhase.Held || (p == FevPhase.Planned && live == true); }

        // the preload ring and the fill leave the lot clouded: a StageLive build is owed and nobody is there to see or use it
        // mutant: ["a cancelled event holds the lot", "&& alive", ""]
        // mutant: ["a household Sim waits for the camera", "&& !hh", ""]
        // mutant: ["held with the camera there", "&& !seen", ""]
        internal static bool HoldsPageIn(FevPhase p, bool? live, bool alive, bool hh, bool seen, bool coming) { return p == FevPhase.Planned && live == true && alive && !hh && !seen && !coming; }

        internal const int kTries = 2, kRetry = 0, kFill = 1, kWithdraw = 2;

        // A place that failed for the tries-th time. A lead (host, couple) is never replaced.
        // mutant: ["a lead is replaced", "lead ? kWithdraw : kFill", "kFill"]
        // mutant: ["no retry", "if (tries < kTries) return kRetry;", ""]
        internal static int OnFail(int tries, bool lead)
        {
            if (tries < kTries) return kRetry;
            return lead ? kWithdraw : kFill;
        }

        internal const int kBackTries = 10, kBackDrop = 0, kBackWait = 1, kBackTake = 2;

        // A hidden body of a build that was not shown. Not ours any more (gone, household, selected): unhidden and dropped.
        // Wanted by a build still running: stays hidden until that build takes it over. Claimed by an event: dropped.
        // Else taken, camera or not (nobody sees it).
        // mutant: ["claimed body taken", "claimed ? kBackDrop : kBackTake", "kBackTake"]
        // mutant: ["wanted body shown early", "wanted ? kBackWait : ", ""]
        internal static int OnBack(bool mine, bool claimed, bool wanted = false) { return !mine ? kBackDrop : wanted ? kBackWait : claimed ? kBackDrop : kBackTake; }

        // May EA run a parked event on? A household event always; else only one not withdrawn and not over.
        // mutant: ["withdrawn event resumed", "!r.Far && now < r.End", "now < r.End"]
        internal static bool MayResume(FevRec r, long now, bool hh) { return hh || (!r.Far && now < r.End); }

        // Who to build, one a frame: the leads first (host, then partner, there or not), then the guests who are there at
        // now; at most room.
        internal static List<ulong> StageList(FevRec r, FevState s, int room, ulong partner = 0)
        {
            List<ulong> l = new List<ulong>();
            if (r.Host != 0 && s.Phase != FevPhase.Ended) l.Add(r.Host);
            if (partner != 0 && partner != r.Host && s.Phase != FevPhase.Ended) l.Add(partner);
            if (s.Guests != null) foreach (FevGuest g in s.Guests) if (g.Here && g.Id != r.Host && g.Id != partner) l.Add(g.Id);
            if (l.Count > room) l.RemoveRange(Math.Max(0, room), l.Count - Math.Max(0, room));
            return l;
        }

        // Pure: reads only the record, the table and now; nothing accumulates.
        internal static FevState StateAt(FevRec r, FevTable t, long now)
        {
            if (t == null) t = kNoTable;   // a bad table never throws: guests stay the whole time, no activity
            FevState s = new FevState();
            s.Phase = now >= r.End ? FevPhase.Ended : r.Phase;
            ulong[] ids = r.Guests;
            s.Guests = new FevGuest[ids == null ? 0 : ids.Length];
            long slot = now < r.Start || t.Minute <= 0 ? 0 : (now - r.Start) / (kSlotMin * t.Minute);
            for (int i = 0; i < s.Guests.Length; i++)
            {
                ulong h = Mix(r.Seed, ids[i]);
                long arrive = r.Start + (long)(h % (ulong)(Math.Max(0, t.ArriveMin * t.Minute) + 1));
                long leave = r.End - (long)(Mix(h, 1) % (ulong)(Math.Max(0, t.LeaveMin * t.Minute) + 1));
                FevGuest g = new FevGuest();
                g.Id = ids[i];
                g.Here = s.Phase != FevPhase.Ended && now >= arrive && now < leave;
                ulong d = Mix(h, unchecked((ulong)slot) + 2);
                g.Activity = g.Here ? Draw(t, d) : -1;
                g.Spot = (int)(Mix(d, 3) >> 33);
                if (g.Here) s.Present++;
                s.Guests[i] = g;
            }
            return s;
        }

        static int Draw(FevTable t, ulong d)
        {
            int n = t.Activity == null || t.Weight == null ? 0 : Math.Min(t.Activity.Length, t.Weight.Length);
            long total = 0;
            for (int i = 0; i < n; i++) total += Math.Max(0, t.Weight[i]);
            if (total <= 0) return -1;
            long x = (long)(d % (ulong)total);
            int k = 0;
            while (x >= Math.Max(0, t.Weight[k])) x -= Math.Max(0, t.Weight[k++]);
            return t.Activity[k];
        }

        // docs/1064 §4 rules 2 and 3: may the lot be clouded at now?
        internal static bool MayHold(FevRec r, long now, long leadTicks)
        {
            if (r.Phase == FevPhase.Ended) return false;
            if ((r.Flags & FevFlags.Hh) != 0) return now < r.Start - leadTicks;
            return true;
        }
    }
}

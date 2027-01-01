using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // docs/1003 RabbitHoleCloud ([Clouded] RabbitHoleCloud=1 in ts3native.ini, default 0): partial re-cloud of a rabbit-hole lot.
    // The rabbit holes and their door jigs (by type, closed over parent links: CloudedCore.KeepPlan) stay live; every other lot
    // object pages out. Careers and schools stay intact because the rabbit hole never dies (docs/370 sec. 201 G1-G5 never run).
    // NPCs inside stay inside the kept rabbit hole as EA keeps them: no cancel, no far step, so no shift is paid twice
    // [verified WorkInRabbitHole.cs:268-281: only a cancel ends DoLoop early; FinishWorking pays the hours worked once at the end].
    // Pure rules, no game types (selftest: tools/selftest/rhcloud).
    public static class CloudedRhCloudCore
    {
        public const int kOff = 0, kKeep = 1, kCloud = 2;

        // off: the docs/370 sec. 201 refusal stays. A household / selected / unknown-scope Sim inside any rabbit hole of the lot, a
        // carry blocker (map tag), an empty keep set, a Sim at the door (on the users list but not hidden: entering or leaving) or any
        // unknown fact keeps the whole lot. NPCs inside never block.
        public static int Decide(bool on, bool known, int playerInside, int carryBlockers, int kept, int atDoor)
        {
            if (!on) return kOff;
            if (!known || playerInside > 0 || carryBlockers > 0 || kept <= 0 || atDoor > 0) return kKeep;
            return kCloud;
        }

        // An NPC visible at the door keeps the lot only while it is seen. Unseen it is cleared like any NPC on the lot (ClearArea);
        // without unloaddesim nothing clears it, so it holds as before. Household / selected / unknown scope never get here.
        public static bool DoorHolds(bool desim, bool seen) { return seen || !desim; }

        // the take-out went on with NPCs at the door that held nothing (unseen): one line, so a job can tell the rule ran
        public static string DoorNote(int unseen, ulong lot) { return unseen > 0 ? "recloud rh door npc=" + unseen + " unseen, not held lot=0x" + lot.ToString("X16") : null; }

        // a booked award ceremony: unknown honoree counts as household. alarm = EA's ceremony alarm is set: a record without it
        // (CityHall.ImportContent makes one) can never happen, so it holds nothing
        public static bool AwardHolds(bool alarm, bool known, bool player) { return alarm && (!known || player); }

        // one line per session for a record a job or a player log must explain: no alarm (released) or no honoree (kept)
        public static string AwardNote(bool alarm, bool known, ulong lot)
        {
            if (alarm && known) return null;
            return "recloud rh award " + (alarm ? "honoree unknown, held" : "record without alarm, not held") + " lot=0x" + lot.ToString("X16");
        }

        // page-in, first try (docs/370 §22 exact count): a Sim standing on the lot is in the native vector but is no foreign object;
        // left in, every first try fails until the 60 settle waits run out. kept ids are already off the count.
        public static int WithoutSims(int beside, ulong[] ids, int n, Predicate<ulong> isSim, Predicate<ulong> kept)
        {
            for (int i = 0; i < n; i++) if (!kept(ids[i]) && isSim(ids[i])) beside--;
            return beside;
        }

        // page-in, first try: nothing but Sims beside the kept ids (an object without its script yet is no Sim: it counts against this).
        // Read off the ids alone, not the native counts: the exact-count rule cannot pass a lot with no placeholder, pond or spawn.
        public static bool OnlySims(ulong[] ids, int n, Predicate<ulong> isSim, Predicate<ulong> kept)
        {
            int sims = 0;
            for (int k = 0; k < n; k++) if (!kept(ids[k])) { if (!isSim(ids[k])) return false; sims++; }
            return sims > 0;
        }

        // Live scan and page-out: may this Sim be left out of "a Sim is on the lot / refers to the lot"? Only an NPC on a rabbit hole's
        // users list that stands at the hide position: EA lists it before the walk-in and unlists it after the walk-out, so a listed
        // Sim on a door slot is visible and counts [verified RabbitHole.cs AnimateEnterRabbitHole / AnimateExitRabbitHole].
        // player = household, selected or unknown scope: always counts.
        public const float kHideM = 0.5f;
        public static bool Hidden(bool on, bool player, bool listed, float distSq) { return on && !player && listed && distSq < kHideM * kHideM; }

        // EA counts a Sim on the lot: does one count for the rules? listed / kept = its hidden NPCs in the caller's Sim list / left inside
        // by the armed keep set (no longer in that list); other = any other Sim on the lot. None of the three: EA's count stands.
        public static bool SimsOn(int listed, int kept, bool other) { return other || listed + kept == 0; }

        // The in-play trigger (docs/416): may a Sim on the lot be passed over because it stays inside? hidden = Hidden, read now. Once the
        // page-out holds its keep set (armed), only the NPCs that set counted: one that went in later waits for the next round.
        // the page-out leaves a kept-inside NPC alone only while it is still hidden in there
        public static bool Stays(bool stillHidden) { return stillHidden; }
        public static bool StaysInside(bool hidden, bool armed, bool counted) { return hidden && (!armed || counted); }

        // A Sim about to walk out of a kept rabbit hole on a paged-out lot: the lot pages in before the walk-out when it is seen. Unseen,
        // the Sim counts as outside from the walk-out on (Hidden false) and the scan's rules answer. Player scope never waits for the scan.
        public static bool ExitPagesIn(bool rowOut, bool player, bool seen) { return rowOut && (player || seen); }

        // churn: was this page-in for a Sim on the lot or on its way? why names the rule that paged the lot in
        public static bool InForSim(string why, string simsOn, string simRefers) { return why != null && (why.Contains(simsOn) || why.Contains(simRefers)); }

        // the page-out vector without the kept ids (kept objects are never reset, judged, detached or destroyed); returns how many left it
        public static int Trim(List<ulong> vector, Dictionary<ulong, bool> keep)
        {
            if (vector == null || keep == null || keep.Count == 0) return 0;
            return vector.RemoveAll(delegate (ulong v) { return keep.ContainsKey(v); });
        }

        // a list of objects something is about to destroy (placeholders, twins), without the kept live ones; returns how many left it
        public static int Spare<T>(List<T> list, Converter<T, ulong> idOf, Predicate<ulong> kept)
        {
            return list.RemoveAll(delegate (T o) { return kept(idOf(o)); });
        }

        // objects made on a kept one after the keep set was read (an effect the live rabbit hole starts while the lot freezes): they join
        // it, else the drop destroys them on the live hole. parentOf: 0 = none. A child is counted like its parent (keep's value).
        public static int Grow(List<ulong> vector, Dictionary<ulong, bool> keep, Converter<ulong, ulong> parentOf)
        {
            if (vector == null || keep == null) return 0;
            int n = keep.Count;
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (ulong v in vector)
                {
                    bool own;
                    if (keep.ContainsKey(v) || !keep.TryGetValue(parentOf(v), out own)) continue;
                    keep[v] = own; grew = true;
                }
            }
            return keep.Count - n;
        }

        // a houseboat port with a rabbit hole has two keep sets (hull and gangway, rabbit holes). The merged set for a compare or the drop:
        // union by id; either may be null, neither is changed.
        public static Dictionary<ulong, bool> Join(Dictionary<ulong, bool> a, Dictionary<ulong, bool> b)
        {
            if (a == null || b == null) return a ?? b;
            Dictionary<ulong, bool> r = new Dictionary<ulong, bool>(a);
            foreach (KeyValuePair<ulong, bool> e in b) r[e.Key] = e.Value;
            return r;
        }

        // the kept ids of such a port that are on it now, each once: native gets their number right before the page-in, so an effect that
        // ended or an NPC that left is not counted (a count from the page-out would be too high: -7)
        public static List<ulong> KeptNow(List<ulong> onLot, Predicate<ulong> sail, Dictionary<ulong, bool> rh)
        {
            return onLot.FindAll(delegate (ulong o) { return sail(o) || (rh != null && rh.ContainsKey(o)); });
        }

        // keep's value for object i of the plan: false = a Sim or on / carried by one (it leaves by itself), true = lot content
        public static bool Content(int[] parent, bool[] sim, int i)
        {
            for (int hops = 0; i >= 0 && hops <= parent.Length; i = parent[i], hops++) if (sim[i]) return false;
            return true;
        }

        // census lines ("<id16>:class", "FX<owner16>...") to compare around a partial page-out: no effect on a kept object and no kept NPC
        // or carried thing (keep's value false), they come and go on the live lot. Kept content stays in: a rabbit hole that died shows.
        public static List<string> Compared(List<string> lines, Dictionary<ulong, bool> keep)
        {
            if (lines == null || keep == null) return lines;
            return lines.FindAll(delegate (string s)
            {
                bool fx = s.StartsWith("FX", StringComparison.Ordinal), content;
                int at = fx ? 2 : 0;
                ulong id;
                if (s.Length < at + 16 || !ulong.TryParse(s.Substring(at, 16), System.Globalization.NumberStyles.HexNumber, null, out id)) return true;
                return !keep.TryGetValue(id, out content) || (content && !fx);
            });
        }

        // objects left on the lot after the drop that the drop did not explain: kept objects still live are expected
        public static int Left(int onLot, int keptLive) { return keptLive > 0 && onLot >= keptLive ? onLot - keptLive : onLot; }
    }
}
// mutant: ["an unseen NPC at the door still holds","return seen || !desim;","return true;"]
// mutant: ["a Sim on the lot fails the first page-in try","isSim(ids[i])) beside--;","isSim(ids[i])) { }"]
// mutant: ["unlisted hidden","!player && listed && distSq","!player && distSq"]
// mutant: ["hide radius not squared","kHideM * kHideM","kHideM"]
// mutant: ["another Sim on the lot ignored","other || listed + kept == 0","listed + kept == 0"]
// mutant: ["exit of a live lot pages in","rowOut && (player || seen)","(player || seen)"]
// mutant: ["household exit waits","(player || seen)","(seen)"]
// mutant: ["left can go negative","keptLive > 0 && onLot >= keptLive ?","keptLive > 0 ?"]
// mutant: ["an NPC award holds","return alarm && (!known || player);","return alarm;"]
// mutant: ["an award record without its alarm holds","return alarm && (!known || player);","return !known || player;"]
// mutant: ["an unsure award record is not logged","if (alarm && known) return null;","return null;"]
// mutant: ["an unknown honoree lets go","return !known || player;","return player;"]

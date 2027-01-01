// Clouded lots, role Sims in role hours (package RH): pure rules, game side in CloudedOtherSimsRoleHours.cs.
using System.Collections.Generic;

namespace Ts3Fixes
{
    public static class OtherSimsRoleHoursCore
    {
        // shortcut: constants, not tunables; move them to Instantiator when a game run asks for another value
        public const double kTransitMin = 90, kRestMin = 240;
        public const string kHours = "rolehours", kTourist = "tourist", kBartender = "bartender", kTravel = "roletravel";

        // since when a role Sim is asked on a lot. The record goes once he is off it, or a later visit counts the old time
        public sealed class Stay { public ulong Lot; public double T0; public object Who; public bool Off; public long Due; }
        // one record per Sim and lot: a Sim on one lot and queued on another is asked about both, each keeps its clock
        public struct Key : System.IEquatable<Key>
        {
            public readonly ulong Id, Lot;
            public Key(ulong id, ulong lot) { Id = id; Lot = lot; }
            public bool Equals(Key o) { return Id == o.Id && Lot == o.Lot; }
            public override bool Equals(object o) { return o is Key && Equals((Key)o); }
            public override int GetHashCode() { return Id.GetHashCode() * 397 ^ Lot.GetHashCode(); }
        }
        public delegate bool Holds(object who, ulong lot);
        public delegate int Where(object who, ulong lot);
        public const int kGone = 0, kOnLot = 1, kOffLot = 2;
        public static double MinutesHere(Dictionary<Key, Stay> d, ulong id, object who, ulong lot, double now)
        {
            Stay h;
            Key k = new Key(id, lot);
            if (!d.TryGetValue(k, out h)) { d[k] = h = new Stay(); h.Lot = lot; h.T0 = now; }
            h.Who = who;
            return now - h.T0;
        }
        // where: cheap, asked of every record. holds: dear, asked of at most max off-lot records whose time has come, longest overdue first
        public static void DropLeft(Dictionary<Key, Stay> d, Where where, Holds holds, long now, long every, int max)
        {
            List<Key> gone = null;
            foreach (KeyValuePair<Key, Stay> e in d)
            {
                Stay h = e.Value;
                int at = where(h.Who, h.Lot);
                if (at == kGone) (gone ?? (gone = new List<Key>())).Add(e.Key);
                if (at != kOffLot) h.Off = false;
                else if (!h.Off) { h.Off = true; h.Due = 0; }   // first seen off the lot: due at once
            }
            for (int n = 0; n < max; n++)
            {
                Key id = new Key(); Stay next = null;
                foreach (KeyValuePair<Key, Stay> e in d)
                    if (e.Value.Off && e.Value.Due <= now && (next == null || e.Value.Due < next.Due)) { id = e.Key; next = e.Value; }
                if (next == null) break;
                next.Due = now + every;
                if (!holds(next.Who, next.Lot)) { next.Off = false; (gone ?? (gone = new List<Key>())).Add(id); }
            }
            if (gone != null) foreach (Key id in gone) d.Remove(id);
        }

        public static string Name(bool tourist, bool travel, bool bartender)
        {
            return tourist ? kTourist : travel ? kTravel : bartender ? kBartender : kHours;
        }

        // the shared hold list (OtherSimsCore.HeldBy): an entry holds. The shipped list holds "staff.rolehours" and "tourist";
        // roleType is EA's own name: "staff.Bartender" holds bartenders in and outside their hours
        public static bool Open(bool tourist, string roleType, string holdList)
        {
            if (tourist) return OtherSimsCore.HeldBy(OtherSimsCore.kTourist, null, holdList) == null;
            return OtherSimsCore.HeldBy(OtherSimsCore.kStaff, kHours, holdList) == null && OtherSimsCore.HeldBy(OtherSimsCore.kStaff, roleType, holdList) == null;
        }

        // null = the Sim may leave, else why it holds. sinceLeave below 0: it never left
        public static string Role(bool startSafe, bool specialMerchant, bool animal, bool travel, bool active, bool starting, bool good,
                                  bool hasGiver, bool giverInWorld, bool giverHere, double minutesHere, double sinceLeave, bool items, bool busy)
        {
            if (!startSafe) return "no safe start";
            if (specialMerchant) return "special merchant";
            if (animal) return "animal";
            if (travel) return "leaves with the trip";
            if (!active) return "role not active";
            if (starting) return "role starting";
            if (!good) return "not good";
            if (hasGiver && !giverInWorld) return "giver not in world";
            if (hasGiver && !giverHere && minutesHere < kTransitMin) return "role transit";
            if (sinceLeave >= 0 && sinceLeave < kRestMin) return "role rest";
            if (items) return "items";
            if (busy) return "busy";
            return null;
        }

        public static string Tourist(bool hasHome, bool items, bool busy)
        {
            return hasHome ? "has a home here" : items ? "items" : busy ? "busy" : null;
        }

        // the manager pass may treat a role without a body as starting; IsSimGood and the giver stay EA's own tests
        public static bool Keep(bool on, bool startSafe, bool open, bool hasBody, bool active, bool household, bool excluded)
        {
            return on && startSafe && open && !hasBody && !active && !household && !excluded;
        }

        // the post's lot is clouded: its giver stays live (every IRoleGiver of a community lot is a pin or a kept object), nobody can
        // see the post, so no body is made until the lot is back. saving or the switch off: EA's own start, lot out or not
        public static bool PostWaits(bool lotOut, bool backNow) { return lotOut && !backNow; }

        // a post is filled at once (one the Sim left on its own lot: rests, or until that lot was out and is back); a role without a post rests first. sinceLeave below 0: no note (after a load)
        public static bool RestartDue(bool inHours, bool good, bool giverOk, bool hasGiver, double sinceLeave)
        {
            return inHours && good && giverOk && (hasGiver || sinceLeave < 0 || sinceLeave >= kRestMin);
        }

        // before a save (package RS): a role without a body needs EA's pending start in the file, or a load without the mod removes it.
        // hasShot: the role's start field is set; shotLive: that task still exists. A dead one would block EA's start for good
        public const int kSaveAsk = 0, kSavePending = 1, kSaveRearm = 2;
        public static int SaveStart(bool hasShot, bool shotLive)
        {
            if (!hasShot) return kSaveAsk;
            return shotLive ? kSavePending : kSaveRearm;
        }

        // after EA's end of the role: fade, wait for the end, or give the role back
        public const int kWait = 0, kFade = 1, kBack = 2;
        public static int AfterEnd(bool active, bool good, bool household, bool unseen, bool slot)
        {
            if (active) return kWait;
            return good && !household && unseen && !slot ? kFade : kBack;
        }
    }
}

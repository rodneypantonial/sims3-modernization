// docs/12392 sections 5 and 6: the mover and tie decisions (pure; game side in CloudedOtherSimsMover.cs and CloudedOtherSimsTied.cs).
namespace Ts3Fixes
{
    public static class OtherSimsMoverCore
    {
        // a ride, whatever else the Sim is (role, unicorn, resident); null = none. OtherSimsCore type in type
        public static string Ride(bool inVehicle, bool gettingIn, bool rides, bool carried, out int type)
        {
            type = OtherSimsCore.kVehicle;
            if (inVehicle) return "in vehicle";
            if (gettingIn) return "getting into a vehicle";
            type = OtherSimsCore.kRider;
            if (rides) return "riding";
            type = OtherSimsCore.kCarrier;
            if (carried) return "carried";
            type = OtherSimsCore.kNotMine;
            return null;
        }

        // null = may leave. EA's despawn takes the first id of the pool only, and does nothing without a body
        public static string Unicorn(bool pool, bool first, bool body)
        {
            if (!pool) return "no unicorn pool";
            if (!first) return "not the pool's first unicorn";
            if (!body) return "not the body EA would send away";
            return null;
        }

        // the first tie that holds; null = none. A relationship alone is no input: it lives on the SimDescription, not on the body
        public static string Tie(bool unknown, bool linked, bool situation, bool guest, bool call, bool queued, bool opportunity, bool pregnant)
        {
            if (unknown) return "tie:unknown";
            if (linked) return "tie:situation with the household";
            if (situation) return "tie:running situation";
            if (guest) return "tie:guest";
            if (call) return "tie:call";
            if (queued) return "tie:queued";
            if (opportunity) return "tie:opportunity";
            if (pregnant) return "tie:pregnant";
            return null;
        }

        // a situation of the Sim that holds: its own service job is the service rule's, a chat group ends by itself (as DhKeeps)
        public static bool SituationHolds(bool ownService, bool chat)
        {
            if (ownService) return false;
            if (chat) return false;
            return true;
        }
    }
}

// docs/12387: pure rules of the test ops "visitorclear put | mark | check | census" (CloudedVisitorCheck.cs). Offline check:
// tools/selftest/visitorclear/run.ts, which also runs the mutant lines below.
namespace Ts3Fixes
{
    public static class CloudedVisitorCheckCore
    {
        // why a candidate is not put, null = it may go. Without a bed or a relationship the later check would compare nothing.
        // A pet (horse, stray) owns no bed: none is asked for, and one without a relationship is taken only if no other has one.
        public const string kIdentityOnly = "identity-only";
        // who holds a Sim with no body (diagnostic): "none" = nobody known, it may be a lost Sim
        public static string Holder(bool claim, bool t4, bool scene, bool fading, bool queued)
        {
            string h = (claim ? "+desim-claim" : "") + (t4 ? "+t4" : "") + (scene ? "+farscene" : "") + (fading ? "+fading" : "") + (queued ? "+return-queued" : "");
            return h.Length == 0 ? "none" : h.Substring(1);
        }
        public static string PutSkip(bool homeIsTarget, bool homeOut, int beds, int rels, bool pet)
        {
            if (homeIsTarget) return "home-is-target";
            if (pet) return rels <= 0 ? kIdentityOnly : null;
            if (homeOut) return "home-lot-out";
            if (beds <= 0) return "no-bed";
            return rels <= 0 ? "no-relationship" : null;
        }

        public const string kMatch = "match", kDiffers = "differs", kMissing = "missing", kExpired = "expired";
        public const float kLikingTol = 5f;     // EA's own decay while the Sim is away [inferred]
        public const float kMinutesTol = 60f;   // EA lowers a moodlet's count only in the Sim's own updates [inferred]
        public static string Same(bool there, bool same) { return !there ? kMissing : same ? kMatch : kDiffers; }
        public static bool Near(float a, float b, float tol) { float d = a - b; return d <= tol && d >= -tol; }

        // left / now: minutes at the mark and at the check (-1 = untimed), away: minutes between them
        public static string Moodlet(bool there, float left, float now, float away)
        {
            if (left < 0f) return Same(there, now < 0f);
            if (!there) return left - away <= kMinutesTol ? kExpired : kMissing;
            return Near(now, left - away, kMinutesTol) ? kMatch : kDiffers;
        }

        // one mark: a human without a compared bed, relationship or moodlet proves nothing (an expired moodlet is not compared);
        // a pet may have nothing but its identity
        public static bool Hollow(bool pet, int beds, int rels, int moods) { return !pet && (beds <= 0 || rels <= 0 || moods <= 0); }
        static string Count(bool pet, int n, string none) { return pet && n <= 0 ? "n/a (" + none + ")" : n.ToString(); }
        public static string Compared(bool pet, int beds, int rels, int moods)
        {
            return "identity=1 beds=" + Count(pet, beds, "pet") + " relationships=" + Count(pet, rels, "pet has none") + " moodlets=" + moods;
        }
        public static bool Ok(int marks, int ids, int hollow, int bad)
        {
            return marks > 0 && ids > 0 && hollow == 0 && bad == 0;
        }

        // one reason per kept lot. scan: what the last scan said (null = nothing yet, "" = ready), blocker: why a visitor may not leave,
        // answer: the last refusal of a round or job, shown only while the scan itself has nothing better than "wait"
        public static string Reason(string scan, string blocker, string answer)
        {
            if (scan == null) return "none";
            if (scan == "occupied" && blocker != null) return "occupied:" + blocker;
            if ((scan == "" || scan == "wait") && answer != null) return "refused:" + answer;
            return scan == "" ? "ready" : scan;
        }
        public const int kMaxLots = 1024;
        public static bool MayAdd(bool known, int count) { return known || count < kMaxLots; }
        public static bool CensusOk(int lots, int kept, int none) { return lots > 0 && kept < lots && none == 0; }

        // mutant: ["own home as target", "if (homeIsTarget) return \"home-is-target\";", ""]
        // mutant: ["home out", "if (homeOut) return \"home-lot-out\";", ""]
        // mutant: ["put without a bed", "if (beds <= 0) return \"no-bed\";", ""]
        // mutant: ["put without a relationship", "rels <= 0 ? \"no-relationship\" : null", "null"]
        // mutant: ["missing passes", "!there ? kMissing : same", "same"]
        // mutant: ["different passes", "same ? kMatch : kDiffers", "kMatch"]
        // mutant: ["lower side open", "d <= tol && d >= -tol", "d <= tol"]
        // mutant: ["upper side open", "d <= tol && d >= -tol", "d >= -tol"]
        // mutant: ["untimed read as timed", "if (left < 0f) return Same(there, now < 0f);", ""]
        // mutant: ["untimed came back timed", "Same(there, now < 0f)", "Same(there, true)"]
        // mutant: ["lost moodlet called expired", "left - away <= kMinutesTol ? kExpired : kMissing", "kExpired"]
        // mutant: ["expired called lost", "left - away <= kMinutesTol ? kExpired : kMissing", "kMissing"]
        // mutant: ["away time ignored", "Near(now, left - away, kMinutesTol)", "Near(now, left, kMinutesTol)"]
        // mutant: ["no marks pass", "marks > 0 && ", ""]
        // mutant: ["no identity passes", "ids > 0 && ", ""]
        // mutant: ["pet needs a bed", "if (pet) return rels <= 0 ? kIdentityOnly : null;", ""]
        // mutant: ["pet without a relationship not put off", "rels <= 0 ? kIdentityOnly : null", "null"]
        // mutant: ["every pet put off", "rels <= 0 ? kIdentityOnly : null", "kIdentityOnly"]
        // mutant: ["no bed compared passes", "beds <= 0 || ", ""]
        // mutant: ["no relationship compared passes", "rels <= 0 || moods", "moods"]
        // mutant: ["no moodlet compared passes", " || moods <= 0", ""]
        // mutant: ["pet held to the human rule", "!pet && (", "("]
        // mutant: ["hollow mark passes", "hollow == 0 && ", ""]
        // mutant: ["human called n/a", "pet && n <= 0", "n <= 0"]
        // mutant: ["pet count hidden", "pet && n <= 0", "pet"]
        // mutant: ["difference passes", " && bad == 0", ""]
        // mutant: ["no scan gets a reason", "if (scan == null) return \"none\";", ""]
        // mutant: ["blocker dropped", "if (scan == \"occupied\" && blocker != null) return \"occupied:\" + blocker;", ""]
        // mutant: ["answer hidden", "if ((scan == \"\" || scan == \"wait\") && answer != null) return \"refused:\" + answer;", ""]
        // mutant: ["old answer over the scan", "(scan == \"\" || scan == \"wait\") && answer", "answer"]
        // mutant: ["unbounded lots", "known || count < kMaxLots", "true"]
        // mutant: ["full map stops updating", "known || count < kMaxLots", "count < kMaxLots"]
        // mutant: ["empty census passes", "lots > 0 && ", ""]
        // mutant: ["nothing out passes", "kept < lots && ", ""]
        // mutant: ["lot without a reason passes", " && none == 0", ""]
    }
}

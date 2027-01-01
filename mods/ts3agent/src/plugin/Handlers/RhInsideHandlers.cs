using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;

namespace Ts3Agent
{
    // rh_inside {mode: "snap"|"check", lot?, skip?} (docs/1003, test only, reads the game only). snap: remembers, per Sim in a
    // rabbit hole's users, the running interaction, its target and EA's InteractionStartedAt. check: the same Sims now.
    // lot / skip take a whole earlier answer holding "lot=0x.." / "id=0x.."; lot picks one lot, skip leaves one Sim out.
    public static partial class Handlers
    {
        sealed class RhSeen { public ulong Lot, Target; public string Type; public long Start; public bool Works; }
        static readonly Dictionary<ulong, RhSeen> sRhSeenInside = new Dictionary<ulong, RhSeen>();

        static void RegisterRhInside() { Dispatcher.Register("rh_inside", RhInside); }

        static ulong RhHex(string text, string key)
        {
            Match m = Regex.Match(text, key + "=0x([0-9A-Fa-f]{1,16})");
            return m.Success ? ulong.Parse(m.Groups[1].Value, NumberStyles.HexNumber) : 0;
        }

        static RhSeen RhNow(Sim s, ulong lot)
        {
            RhSeen r = new RhSeen { Lot = lot, Type = "none" };
            InteractionInstance i = s.InteractionQueue == null ? null : s.InteractionQueue.GetCurrentInteraction();
            if (i == null) return r;
            r.Type = i.GetType().FullName;
            r.Target = i.Target == null ? 0 : i.Target.ObjectId.Value;
            r.Start = i.InteractionStartedAt.Ticks;
            r.Works = i is ICountsAsWorking;
            return r;
        }

        static string RhLine(string verdict, ulong id, RhSeen r)
        {
            return "\nrh_inside sim=0x" + id.ToString("X16") + " lot=0x" + r.Lot.ToString("X16") + " interaction=" + r.Type
                + " target=0x" + r.Target.ToString("X16") + " start=" + r.Start + " hh=" + (RhHousehold(id) ? 1 : 0) + " verdict=" + verdict;
        }

        static bool RhHousehold(ulong id)
        {
            Household active = Household.ActiveHousehold;
            if (active != null) foreach (SimDescription d in active.AllSimDescriptions) if (d != null && d.SimDescriptionId == id) return true;
            return false;
        }

        // EA's own end of a shift or school day: neither career says the Sim should be there. Unreadable = still due.
        static bool RhShiftOver(SimDescription d)
        {
            try
            {
                return (d.Occupation == null || !d.Occupation.ShouldBeAtWork())
                    && (d.CareerManager == null || d.CareerManager.School == null || !d.CareerManager.School.ShouldBeAtWork());
            }
            catch (Exception) { return false; }
        }

        static object RhInside(Args a)
        {
            RequireLive();
            bool check = a.Str("mode", "snap") == "check";
            string lotArg = a.Str("lot", "");
            ulong only = RhHex(lotArg, "lot"), skip = RhHex(a.Str("skip", ""), "id");
            if (lotArg != "" && only == 0) throw new McpException("rh_inside: no lot=0x.. in '" + lotArg + "'");

            // who is in a rabbit hole now
            Dictionary<ulong, Sim> inside = new Dictionary<ulong, Sim>();
            Dictionary<ulong, ulong> at = new Dictionary<ulong, ulong>();
            foreach (Lot lot in LotManager.AllLots)
                foreach (RabbitHole rh in lot.GetObjects<RabbitHole>())
                    foreach (RabbitHole h in new RabbitHole[] { rh, rh.RabbitHoleProxy })
                        if (h != null && h.ActorsUsingMe != null)
                            foreach (Sim s in h.ActorsUsingMe)
                                if (s != null && s.SimDescription != null) { ulong k = s.SimDescription.SimDescriptionId; inside[k] = s; at[k] = lot.LotId; }

            StringBuilder lines = new StringBuilder();
            if (!check)
            {
                sRhSeenInside.Clear();
                foreach (KeyValuePair<ulong, Sim> kv in inside)
                {
                    RhSeen r = RhNow(kv.Value, at[kv.Key]);
                    sRhSeenInside[kv.Key] = r;
                    if (only == 0 || r.Lot == only) lines.Append(RhLine("seen", kv.Key, r));
                }
                return "rh_inside snap sims=" + sRhSeenInside.Count + lines;
            }

            Dictionary<ulong, Sim> all = new Dictionary<ulong, Sim>();
            foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
                if (s != null && !s.HasBeenDestroyed && s.SimDescription != null) all[s.SimDescription.SimDescriptionId] = s;
            int sims = 0, same = 0, shiftend = 0, left = 0, lost = 0, changed = 0, restarted = 0;
            foreach (KeyValuePair<ulong, RhSeen> kv in sRhSeenInside)
            {
                RhSeen was = kv.Value;
                if ((only != 0 && was.Lot != only) || kv.Key == skip) continue;
                sims++;
                Sim s;
                string v;
                RhSeen now = was;
                if (!all.TryGetValue(kv.Key, out s)) { lost++; v = "lost"; }
                else
                {
                    now = RhNow(s, was.Lot);
                    if (now.Type == was.Type && now.Target == was.Target && now.Start == was.Start) { same++; v = "same"; }
                    // a work or school interaction may end or change only once EA's schedule says the day is over
                    else if (was.Works && RhShiftOver(s.SimDescription)) { shiftend++; v = "shiftend"; }
                    // EA stores no end time for a visit: a Sim that walked out of the hole cannot be judged
                    else if (!was.Works && !inside.ContainsKey(kv.Key)) { left++; v = "left"; }
                    else if (now.Type == "none") { lost++; v = "lost"; }
                    else if (now.Type == was.Type && now.Target == was.Target) { restarted++; v = "restarted"; }
                    else { changed++; v = "changed"; }
                }
                lines.Append(RhLine(v, kv.Key, now));
            }
            return "rh_inside check sims=" + sims + " same=" + same + " shiftend=" + shiftend + " left=" + left
                + " lost=" + lost + " changed=" + changed + " restarted=" + restarted + lines;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>
    /// Until when a PC gets updates. The dates are Microsoft's and NVIDIA's own, typed in by hand, so this never goes online.
    /// A version that isn't in here is "unknown", never "fine".
    /// </summary>
    class Support
    {
        /// <summary>The last time these dates were compared with the makers' pages.</summary>
        public const string Looked = "2026-12-24";
        const string FreeExtra = "2027-10-12";

        // https://learn.microsoft.com/windows/release-health/supported-versions-windows-client
        // Build, then the last day for Home and Pro, then for Enterprise and Education.
        static readonly Dictionary<int, string[]> Windows11 = new Dictionary<int, string[]>
        {
            { 22000, new[] { "2023-10-10", "2024-10-08" } }, { 22621, new[] { "2024-10-08", "2025-10-14" } }, { 22631, new[] { "2025-11-11", "2026-11-10" } },
            { 26100, new[] { "2026-10-13", "2027-10-12" } }, { 26200, new[] { "2027-10-12", "2028-10-10" } }, { 28000, new[] { "2028-03-14", "2029-03-13" } }, { 26300, new[] { "2028-10-10", "2029-10-09" } }
        };

        /// <summary>The last day with security updates, or empty if that isn't known.</summary>
        public string Ends = "";
        /// <summary>That day is over.</summary>
        public bool Over;
        /// <summary>Windows 10 at home can still get them, if the person signed up. This app can't see if they did.</summary>
        public bool Maybe;
        /// <summary>Company versions that are kept the same for years, with dates of their own.</summary>
        bool special;

        /// <summary>The edition is Windows' own short name for it, which is the same in every language.</summary>
        public static Support Of(string name, string edition, int build, DateTime today)
        {
            var found = new Support();
            var kind = string.IsNullOrEmpty(edition) ? name ?? "" : edition;
            Func<string, bool> has = p => Regex.IsMatch(kind, p, RegexOptions.IgnoreCase);
            if (has("LTS|^(IoT)?EnterpriseS") || has("Server")) { found.special = true; return found; }
            var home = has("^Core|^Professional|Home|Pro");
            var company = !home && has("Enterprise|Education");
            if (!home && !company) return found;
            string[] days;
            if (build >= 10240 && build < 22000) found.Ends = "2025-10-14";
            else if (Windows11.TryGetValue(build, out days)) found.Ends = days[home ? 0 : 1];
            if (found.Ends == "") return found;
            found.Over = today.Date > Day(found.Ends);
            found.Maybe = found.Over && home && build == 19045 && today.Date <= Day(FreeExtra);
            return found;
        }

        /// <summary>For the report and "What it read".</summary>
        public string Line
        {
            get
            {
                return "Security updates: " + (special ? "unknown. This is a special version with its own dates"
                    : Ends == "" ? "unknown. This version isn't in this app's list from " + Looked
                    : Maybe ? "the normal ones STOPPED on " + Ends + ". Microsoft's free extra ones go on until " + FreeExtra + ", but only if you signed up, and this app can't see that"
                    : Over ? "STOPPED on " + Ends : "yes, until " + Ends);
            }
        }

        /// <summary>For the top of the results. Empty when there's nothing to tell.</summary>
        public string Warning
        {
            get
            {
                return !Over ? ""
                    : Maybe ? "**Your Windows 10 may not get security updates anymore.** The normal ones stopped on " + Ends + ". There are free extra ones until " + FreeExtra + ", but only if you signed up. \"What to do\" says how to check."
                    : "**Your Windows doesn't get security updates anymore.** They stopped on " + Ends + ", so newly found holes in it stay open. Games still work and it's your call. \"What to do\" has the steps if you want them.";
            }
        }

        /// <summary>NVIDIA's GTX 900 and 10 series, and the few cards from the same years.</summary>
        public static bool OldCard(string name) { return Regex.IsMatch(name ?? "", @"NVIDIA.*(GTX (9[5-8]0|10[5-8]0|750|745)|GT 10[13]0|TITAN (X|V))", RegexOptions.IgnoreCase); }

        public const string OldCardLine = "Driver updates: no more new game drivers since October 2025. NVIDIA still fixes security holes until October 2028";

        static DateTime Day(string day) { return DateTime.ParseExact(day, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }
    }
}

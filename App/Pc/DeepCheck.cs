using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>How the deeper look went. Silent means it never answered, and Stranger means another program did.</summary>
    enum DeepState { Done, SaidNo, Missing, Changed, Silent, Closed, Stranger, Failed }

    /// <summary>
    /// The second half of "Look deeper". A separate small program reads these as admin and sends them back as short lines.
    /// Those lines get checked here like something from a stranger: anything that isn't exactly right is dropped.
    /// </summary>
    class DeepCheck
    {
        public const string Title = "Deeper look, as admin";
        public const string What = "How worn your drives are, which crash files are still on your drive, how long your PC takes to start, and whether Windows' own files are fine. The crash files are only counted, never opened. They can be a lot older than 30 days, so they aren't a count of recent crashes.";

        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "drive", "Drive wear" }, { "dump", "Saved crash files" }, { "boot", "Start-up time" }, { "files", "Windows' own files" }, { "score", "Windows' stability score" }
        };

        /// <summary>One line has a word and then values, with tabs in between.</summary>
        const string Whole = @"(\d{1,12})", Maybe = @"(\d{1,12}|-)", When = @"(\d{4}-\d\d-\d\d)";
        static readonly Regex Drive = new Regex("^drive\t([^\t]{1,80})\t" + string.Join("\t", Enumerable.Repeat(Maybe, 6)) + "$");
        static readonly Regex NoDrive = new Regex("^nodrive\t([^\t]{1,80})\t(none|denied|failed)$");
        static readonly Regex Dump = new Regex("^dump\t(mini|full|live|live:[A-Za-z0-9_-]{1,40})\t(?:" + Whole + "\t(" + When + "|-)|(denied|failed))$");
        static readonly Regex Boot = new Regex("^boot\t" + Whole + "\t" + When + "\t" + Whole + "$");
        const string NoBoot = "none\tboot";
        static readonly Regex Files = new Regex("^files\t(ok|repair|broken)$");
        static readonly Regex Stable = new Regex(@"^score\t(\d{1,2}(?:\.\d{1,2})?)\t(\d{4}-\d\d-\d\d)$");
        static readonly Regex Fail = new Regex("^fail\t(drive|dump|boot|files|score)\t(denied|failed)$");

        /// <summary>For the report, so the dev knows which of these it was.</summary>
        public static string Not(DeepState state, string said = "")
        {
            return state == DeepState.SaidNo ? "Skipped by the tester" : "Could not be read" + (state == DeepState.Missing ? ": its file is gone" : state == DeepState.Changed ? ": its file isn't the right one"
                : state == DeepState.Silent ? ": it never answered" : state == DeepState.Closed ? ": it closed too early" : state == DeepState.Stranger ? ": another program answered" : ": Windows didn't start it" + (said != "" ? " (" + Text.Clean(said, 40) + ")" : ""));
        }

        static string Why(string word) { return word == "denied" ? "could not be read (Windows didn't allow it)" : "could not be read"; }

        /// <summary>
        /// The error counters, in words. A drive that doesn't share a counter must never sound like a drive without errors.
        /// </summary>
        static string Errors(DriveWear disk)
        {
            if (disk.Errors > 0) return Text.Many(disk.Errors, "ERROR", "ERRORS") + " IT COULDN'T FIX";
            if (disk.BadReads < 0 && disk.BadWrites < 0) return "doesn't share its error count";
            if (disk.BadReads < 0) return "says 0 write errors, but doesn't share its read errors";
            if (disk.BadWrites < 0) return "says 0 read errors, but doesn't share its write errors";
            return "says it has 0 lasting errors";
        }

        public static Part Read(Pc pc, IEnumerable<string> lines, DateTime today)
        {
            var part = new Part { Title = Title, What = What };
            var found = part.Found;
            bool dumps = false, any = false, unread = false;
            var known = new HashSet<string>();
            foreach (var raw in lines.Take(200))
            {
                var line = raw ?? "";
                Match m;
                if ((m = Drive.Match(line)).Success)
                {
                    Func<int, long> number = i => m.Groups[i].Value == "-" ? -1 : long.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
                    var disk = new DriveWear { Name = Text.Clean(m.Groups[1].Value, 80).Trim(), Wear = (int)Math.Min(number(2), 255), Heat = (int)Math.Min(number(3), 255), HeatMax = (int)Math.Min(number(4), 255), Hours = (int)Math.Min(number(5), 9999999), BadReads = number(6), BadWrites = number(7) };
                    pc.Wear.Add(disk);
                    known.Add("drive");
                    var facts = new List<string>();
                    // Many drives answer 0 when they mean "I don't keep track", so a 0 says nothing.
                    if (disk.Wear > 0) facts.Add(disk.Wear + "% of its life used");
                    if (disk.Heat > 0) facts.Add(disk.Heat + " C now" + (disk.HeatMax > 0 ? ", its limit is " + disk.HeatMax + " C" : ""));
                    if (disk.Hours > 0) facts.Add("on for " + disk.Hours.ToString("N0", CultureInfo.InvariantCulture) + " hours");
                    facts.Add(Errors(disk));
                    found.Add(disk.Name + ": " + string.Join(", ", facts));
                }
                else if ((m = NoDrive.Match(line)).Success)
                {
                    known.Add("drive");
                    found.Add(Text.Clean(m.Groups[1].Value, 80).Trim() + ": " + (m.Groups[2].Value == "none" ? "doesn't keep these counters, or Windows can't ask it" : Why(m.Groups[2].Value)));
                }
                else if ((m = Dump.Match(line)).Success)
                {
                    var kind = m.Groups[1].Value;
                    var name = kind == "mini" ? "blue screens" : kind == "full" ? "blue screens, the big one" : "freezes" + (kind.Length > 5 ? " (" + kind.Substring(5) + ")" : "");
                    known.Add("dump");
                    if (m.Groups[5].Success) { unread = true; found.Add("Saved files from " + name + ": " + Why(m.Groups[5].Value)); continue; }
                    dumps = true;
                    var count = m.Groups[2].Value.TrimStart('0');
                    if (count == "") continue;
                    any = true;
                    DateTime last;
                    var dated = DateTime.TryParseExact(m.Groups[3].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out last);
                    found.Add("Saved files from " + name + ": " + count + ", " + (dated ? (count == "1" ? "from " : "newest from ") + m.Groups[3].Value + ((today - last).TotalDays > Settings.Days ? ", so older than the 30 days above" : "") : "date unknown"));
                }
                else if ((m = Boot.Match(line)).Success)
                {
                    pc.StartSeconds = (int)Math.Min(long.Parse(m.Groups[1].Value), 99999);
                    found.Add("Start-up time: " + pc.StartSeconds + " seconds on " + m.Groups[2].Value + ", usually about " + m.Groups[3].Value);
                    known.Add("boot");
                }
                else if (line == NoBoot) { found.Add("Start-up time: Windows didn't write one down"); known.Add("boot"); }
                else if ((m = Files.Match(line)).Success)
                {
                    pc.WindowsFiles = m.Groups[1].Value;
                    found.Add("Windows' own files: " + (pc.WindowsFiles == "ok" ? "fine" : pc.WindowsFiles == "repair" ? "SOME ARE DAMAGED, but can be repaired" : "DAMAGED"));
                    known.Add("files");
                }
                else if ((m = Stable.Match(line)).Success) { found.Add("Windows' stability score: " + m.Groups[1].Value + " out of 10, on " + m.Groups[2].Value); known.Add("score"); }
                else if ((m = Fail.Match(line)).Success) { found.Add(Names[m.Groups[1].Value] + ": " + Why(m.Groups[2].Value)); known.Add(m.Groups[1].Value); }
            }
            if (dumps && !any && !unread) found.Add("Saved crash files: none found" + (pc.DumpsOff ? ", but Windows is set not to save them" : ""));
            if (any) found.Add("Saved files stay until something cleans them up, so this isn't how often it crashed lately");
            foreach (var missing in Names.Where(n => !known.Contains(n.Key))) found.Add(missing.Value + ": could not be read");
            return part;
        }
    }
}

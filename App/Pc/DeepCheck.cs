using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>
    /// The second half of "Look deeper". A separate small program reads these as admin and sends them back as short lines.
    /// Those lines get checked here like something from a stranger: anything that isn't exactly right is dropped.
    /// </summary>
    class DeepCheck
    {
        public const string Title = "Deeper look, as admin";
        public const string What = "How worn your drives are, whether Windows saved crash files, how long your PC takes to start, and whether Windows' own files are fine. The crash files are only counted, never opened.";

        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "drive", "Drive wear" }, { "dump", "Crash files" }, { "boot", "Start-up time" }, { "files", "Windows' own files" }, { "score", "Windows' stability score" }
        };

        /// <summary>One line has a word and then values, with tabs in between.</summary>
        const string Whole = @"(\d{1,12})", Maybe = @"(\d{1,12}|-)", When = @"(\d{4}-\d\d-\d\d)";
        static readonly Regex Drive = new Regex("^drive\t([^\t]{1,80})\t" + string.Join("\t", Enumerable.Repeat(Maybe, 6)) + "$");
        static readonly Regex Dump = new Regex("^dump\t(mini|full|live:[A-Za-z0-9_-]{1,40})\t" + Whole + "\t(" + When + "|-)$");
        static readonly Regex Boot = new Regex("^boot\t" + Whole + "\t" + When + "\t" + Whole + "$");
        const string NoBoot = "none\tboot";
        static readonly Regex Files = new Regex("^files\t(ok|repair|broken)$");
        static readonly Regex Stable = new Regex(@"^score\t(\d{1,2}(?:\.\d{1,2})?)$");
        static readonly Regex Fail = new Regex("^fail\t(drive|dump|boot|files|score)$");

        public static Part Read(Pc pc, IEnumerable<string> lines)
        {
            var part = new Part { Title = Title, What = What };
            var found = part.Found;
            bool dumps = false, any = false;
            var known = new HashSet<string>();
            foreach (var raw in lines.Take(200))
            {
                var line = raw ?? "";
                Match m;
                if ((m = Drive.Match(line)).Success)
                {
                    Func<int, long> number = i => m.Groups[i].Value == "-" ? -1 : long.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
                    var disk = new DriveWear { Name = Text.Clean(m.Groups[1].Value, 80).Trim(), Wear = (int)Math.Min(number(2), 255), Heat = (int)Math.Min(number(3), 255), HeatMax = (int)Math.Min(number(4), 255), Hours = (int)Math.Min(number(5), 9999999), BadReads = Math.Max(0, number(6)), BadWrites = Math.Max(0, number(7)) };
                    pc.Wear.Add(disk);
                    known.Add("drive");
                    var facts = new List<string>();
                    // Many drives answer 0 when they mean "I don't keep track", so a 0 says nothing.
                    if (disk.Wear > 0) facts.Add(disk.Wear + "% of its life used");
                    if (disk.Heat > 0) facts.Add(disk.Heat + " C now" + (disk.HeatMax > disk.Heat ? ", hottest ever " + disk.HeatMax + " C" : ""));
                    if (disk.Hours > 0) facts.Add("on for " + disk.Hours.ToString("N0", CultureInfo.InvariantCulture) + " hours");
                    if (number(6) >= 0 || number(7) >= 0) facts.Add(disk.BadReads + disk.BadWrites == 0 ? "no lasting errors" : disk.BadReads + disk.BadWrites + " ERRORS IT COULDN'T FIX");
                    found.Add(disk.Name + ": " + (facts.Count > 0 ? string.Join(", ", facts) : "doesn't share anything"));
                }
                else if ((m = Dump.Match(line)).Success)
                {
                    dumps = true;
                    var kind = m.Groups[1].Value;
                    var count = m.Groups[2].Value.TrimStart('0');
                    var name = kind == "mini" ? "Blue screen files" : kind == "full" ? "Big blue screen file" : "Freeze files (" + kind.Substring(5) + ")";
                    if (count != "") any = true;
                    if (count != "") found.Add(name + ": " + count + (m.Groups[3].Value != "-" ? ", latest from " + m.Groups[3].Value : ""));
                    known.Add("dump");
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
                else if ((m = Stable.Match(line)).Success) { found.Add("Windows' stability score: " + m.Groups[1].Value + " out of 10"); known.Add("score"); }
                else if ((m = Fail.Match(line)).Success) { found.Add(Names[m.Groups[1].Value] + ": could not be read"); known.Add(m.Groups[1].Value); }
            }
            if (dumps && !any) found.Add("Crash files: none");
            foreach (var missing in Names.Where(n => !known.Contains(n.Key))) found.Add(missing.Value + ": could not be read");
            return part;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>
    /// The first half of "Look deeper": Windows' own lists of errors. It counts them and gives the latest date.
    /// The messages themselves are never kept, because those can have file names in them. This half needs no admin.
    /// </summary>
    class WindowsErrors
    {
        class Kind
        {
            public string Name, Key, Means, List = "System";
            public string[] Sources;
            public int[] Ids, Levels;
        }

        static readonly Kind[] Kinds =
        {
            new Kind { Name = "Drive errors", Key = "drive", Means = "a drive answered slowly or had a bad spot", Sources = new[] { "disk" }, Ids = new[] { 7, 11, 51, 52, 153, 154 } },
            new Kind { Name = "Drive connection resets", Key = "drive", Means = "a drive stopped answering for a moment", Sources = new[] { "stornvme", "storahci", "iaStorA", "iaStorAC", "iaStorAVC", "iaStorVD", "iaStorE" }, Ids = new[] { 11, 129 } },
            new Kind { Name = "Damaged file system", Key = "drive", Means = "Windows' map of the files had mistakes in it", Sources = new[] { "Ntfs", "Microsoft-Windows-Ntfs" }, Ids = new[] { 55, 140 } },
            new Kind { Name = "Hardware errors it fixed itself", Means = "a few are harmless, lots are not", Sources = new[] { "Microsoft-Windows-WHEA-Logger" }, Ids = new[] { 17, 19, 47 } },
            new Kind { Name = "Hardware errors it couldn't fix", Means = "often heat, overclocking or a failing part", Sources = new[] { "Microsoft-Windows-WHEA-Logger" }, Ids = new[] { 1, 18, 20, 46 } },
            new Kind { Name = "AMD driver errors", Key = "amd-driver", Means = "the graphics driver had a problem", Sources = new[] { "amdkmdag", "amdwddmg" }, Levels = new[] { 1, 2 } },
            new Kind { Name = "Ran out of memory", Key = "memory-full", Means = "games usually crash when this happens", Sources = new[] { "Microsoft-Windows-Resource-Exhaustion-Detector" }, Ids = new[] { 2004 } },
            new Kind { Name = "Memory test found mistakes", Key = "memory-bad", Means = "from Windows' own memory test", Sources = new[] { "Microsoft-Windows-MemoryDiagnostics-Results" }, Ids = new[] { 1102, 1202 } },
            new Kind { Name = "Processor slowed by the PC", Means = "from heat, power or a laptop on battery", Sources = new[] { "Microsoft-Windows-Kernel-Processor-Power" }, Ids = new[] { 37 } },
            new Kind { Name = "Failed Windows updates", Key = "updates", Means = "Windows normally tries again by itself", Sources = new[] { "Microsoft-Windows-WindowsUpdateClient" }, Ids = new[] { 20 } },
            new Kind { Name = "Background services that crashed", Means = "programs without a window", Sources = new[] { "Service Control Manager" }, Ids = new[] { 7031, 7034 } },
            new Kind { Name = "Crash files that couldn't be saved", Means = "so a blue screen left no clues", Sources = new[] { "volmgr" }, Ids = new[] { 46, 161 } }
        };

        /// <summary>Common blue screen codes, in plain words.</summary>
        static readonly Dictionary<uint, string> Codes = new Dictionary<uint, string>
        {
            { 0x0A, "driver or memory" }, { 0x1A, "memory" }, { 0x1E, "driver" }, { 0x24, "drive or its file system" }, { 0x3B, "driver or Windows itself" }, { 0x4E, "memory" }, { 0x50, "memory or driver" }, { 0x7A, "drive or its cable" }, { 0x7E, "driver" },
            { 0x9F, "driver, while sleeping or waking up" }, { 0xA0, "power" }, { 0xBE, "driver" }, { 0xC2, "driver or memory" }, { 0xD1, "driver" }, { 0xEF, "Windows itself, often a drive or memory" }, { 0xF7, "driver" }, { 0x101, "processor" }, { 0x109, "memory or driver" },
            { 0x113, "graphics card or its driver" }, { 0x116, "graphics card or its driver" }, { 0x117, "graphics card or its driver" }, { 0x119, "graphics card or its driver" }, { 0x124, "hardware, often heat, power or overclocking" }, { 0x133, "driver, sometimes a drive" }, { 0x139, "driver or memory" }, { 0x154, "drive or memory" }, { 0x1000007E, "driver" }
        };

        readonly IWindows win;
        readonly Pc pc;
        public readonly List<Part> Parts;

        public WindowsErrors(IWindows win, Pc pc)
        {
            this.win = win;
            this.pc = pc;
            Parts = new List<Part>
            {
                new Part { Title = "Windows errors, last 30 days", Why = "what Windows wrote down", Read = ReadErrors, What = "Windows keeps lists of everything that goes wrong, and every PC has some. This only counts the ones that matter for games, with the latest date. Records less than 5 minutes apart count as one problem. The messages themselves are not kept." },
                new Part { Title = "Programs that crashed or froze", Why = "names and counts, last 30 days", Read = ReadPrograms, CanHide = true, What = "Which programs crashed or stopped answering, and how often. Names only. They stay out of the report unless you add them." }
            };
        }

        IEnumerable<string> ReadErrors()
        {
            List<string> found = new List<string>(), none = new List<string>(), unread = new List<string>();
            foreach (var kind in Kinds)
            {
                List<Record> records;
                var full = false;
                try { records = kind.Sources.SelectMany(s => { var some = win.Records(kind.List, s, kind.Ids, kind.Levels); full |= some.Count >= Record.Most; return some; }).OrderByDescending(r => r.When).ToList(); }
                catch (Exception problem) { unread.Add(Text.Lower(kind.Name) + PcCheck.Why(problem)); continue; }
                var count = PcCheck.Problems(records);
                if (count == 0) { none.Add(kind.Name.StartsWith("AMD") ? kind.Name : Text.Lower(kind.Name)); continue; }
                if (kind.Key != null) pc.Errors[kind.Key] = pc.Error(kind.Key) + count;
                found.Add(kind.Name + ": " + PcCheck.HowMany(count, records.Count, full) + ", latest on " + Text.Day(records[0].When) + " (" + kind.Means + ")");
            }
            try { found.AddRange(BlueScreens()); } catch { unread.Add("blue screen codes"); }
            if (none.Count > 0) found.Add("None of these: " + string.Join(", ", none.Take(6)) + (none.Count > 6 ? "," : ""));
            if (none.Count > 6) found.Add("and none of these: " + string.Join(", ", none.Skip(6)));
            if (unread.Count > 0) found.Add("Could not be read: " + string.Join(", ", unread));
            try
            {
                // 0 means Windows doesn't save anything after a blue screen, so then "no crash files" says nothing.
                var saves = win.Registry(@"HKLM\SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled") as int?;
                pc.DumpsOff = saves == 0;
                found.Add("Saving a file after a blue screen: " + (saves == null ? "unknown" : pc.DumpsOff ? "turned off in Windows" : "turned on"));
            }
            catch (Exception problem) { found.Add("Saving a file after a blue screen: could not be read" + PcCheck.Why(problem)); }
            return found;
        }

        /// <summary>Windows writes a blue screen down in one of two places, sometimes both. The same day and code counts once.</summary>
        IEnumerable<string> BlueScreens()
        {
            var seen = new List<Tuple<DateTime, uint>>();
            foreach (var record in win.Records("System", "Microsoft-Windows-WER-SystemErrorReporting", new[] { 1001 }, null))
            {
                var code = Regex.Match(PcCheck.Value(record, 0), @"^0x([0-9a-fA-F]{1,8})\b");
                if (code.Success) seen.Add(Tuple.Create(record.When.Date, uint.Parse(code.Groups[1].Value, NumberStyles.HexNumber)));
            }
            foreach (var record in win.Records("System", "Microsoft-Windows-Kernel-Power", new[] { 41 }, null))
            {
                uint code;
                if (uint.TryParse(PcCheck.Value(record, 0), out code) && code > 0) seen.Add(Tuple.Create(record.When.Date, code));
            }
            return seen.Distinct().GroupBy(s => s.Item2).OrderByDescending(g => g.Max(s => s.Item1)).Take(6).Select(g =>
            {
                string means;
                return "Blue screen 0x" + g.Key.ToString("X") + ": on " + Text.Many(g.Count(), "day") + ", latest on " + Text.Day(g.Max(s => s.Item1)) + " (" + (Codes.TryGetValue(g.Key, out means) ? "usually " + means : "not a common one") + ")";
            }).ToList();
        }

        IEnumerable<string> ReadPrograms()
        {
            yield return Names("Crashed", "Application Error", 1000);
            yield return Names("Stopped answering", "Application Hang", 1002);
        }

        string Names(string what, string source, int id)
        {
            List<Record> records;
            try { records = win.Records("Application", source, new[] { id }, null); }
            catch (Exception problem) { return what + ": could not be read" + PcCheck.Why(problem); }
            return what + ": " + Join(records.Select(r => Regex.Replace(PcCheck.Value(r, 0), @"\.exe$", "", RegexOptions.IgnoreCase))
                // Only a plain program name. Never a folder.
                .Where(n => n != "" && n.IndexOfAny(new[] { '\\', '/', ':' }) < 0).GroupBy(n => n, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).ToList())
                + (records.Count >= Record.Most ? ". There can be more, because it stops at " + Text.Many(Record.Most, "record") : "");
        }

        static string Join(List<IGrouping<string, string>> names)
        {
            if (names.Count == 0) return "none";
            return string.Join(", ", names.Take(5).Select(g => Text.Clean(g.Key, 30) + " (" + g.Count() + ")")) + (names.Count > 5 ? ", and " + (names.Count - 5) + " more" : "");
        }
    }
}

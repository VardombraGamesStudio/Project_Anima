using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace AnimaTools
{
    /// <summary>The benchmark file someone picked by hand, so it's still there the next time the app opens. The place stays on this PC and is never in the report.</summary>
    class PickedFile
    {
        readonly string path;
        public PickedFile(string folder) { path = Path.Combine(folder, "picked-benchmark.txt"); }

        /// <summary>The file, or null if there's none.</summary>
        public string Read()
        {
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length > 2000) return null;
                var picked = File.ReadAllText(path).Trim();
                return picked != "" && Path.IsPathRooted(picked) ? picked : null;
            }
            catch { return null; }
        }

        public void Write(string picked) { try { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, picked); } catch { } }   // then they pick it again next time
    }

    /// <summary>
    /// When a benchmark was started from this app, by the world's clock, and with which kind of ray tracing. It's kept in a small file, so closing the
    /// app before the result is there doesn't lose what was picked.
    /// </summary>
    class BenchStarts
    {
        const int Most = 20;
        const string Shape = "yyyy-MM-dd HH:mm:ss";
        readonly string path;
        public BenchStarts(string folder) { path = Path.Combine(folder, "benchmark-starts.txt"); }

        public List<KeyValuePair<DateTime, string>> Read()
        {
            var starts = new List<KeyValuePair<DateTime, string>>();
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length > 4000) return starts;
                foreach (var line in File.ReadAllLines(path))
                {
                    var bits = line.Split('|');
                    DateTime when;
                    if (bits.Length == 2 && (bits[1] == "Hardware" || bits[1] == "Software") && DateTime.TryParseExact(bits[0], Shape, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out when))
                        starts.Add(new KeyValuePair<DateTime, string>(when, bits[1]));
                }
            }
            catch { }
            return starts;
        }

        public void Add(DateTime when, string mode)
        {
            if (mode == "") return;
            var starts = Read();
            starts.Add(new KeyValuePair<DateTime, string>(when, mode));
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(path, starts.Skip(Math.Max(0, starts.Count - Most)).Select(s => s.Key.ToString(Shape, CultureInfo.InvariantCulture) + "|" + s.Value));
            }
            catch { }   // then the report just doesn't know what was picked
        }
    }

    /// <summary>
    /// Remembers how each test went, in a small file on this PC, so the next time can be compared with it.
    /// Handy after cleaning out the dust: did it really get cooler?
    /// </summary>
    class LastResults
    {
        const string FileName = "last-results.txt";
        readonly string folder;

        public LastResults(string folder) { this.folder = folder; }

        class Line { public string Key, Day, Part, Text; public Outcome Result; public int Heat, Speed; }

        List<Line> Read()
        {
            var found = new List<Line>();
            try
            {
                var file = new FileInfo(Path.Combine(folder, FileName));
                if (!file.Exists || file.Length > 5000) return found;
                foreach (var text in File.ReadAllLines(file.FullName))
                {
                    var m = Regex.Match(text, @"^(gpu|ram|cpu)\|(\d{4}-\d\d-\d\d)\|([A-Z][A-Za-z]+)\|(\d{1,3})\|(\d{1,5})\|(.*)$");
                    Outcome result;
                    if (m.Success && Enum.TryParse(m.Groups[3].Value, out result))
                        found.Add(new Line { Key = m.Groups[1].Value, Day = m.Groups[2].Value, Result = result, Heat = int.Parse(m.Groups[4].Value), Speed = int.Parse(m.Groups[5].Value), Part = m.Groups[6].Value, Text = text });
                }
            }
            catch { }
            return found;
        }

        /// <summary>Puts one sentence about last time in the test, and then remembers this time.</summary>
        public void Compare(HardwareTest test, string part, DateTime now)
        {
            if (test.Key == "slot") return;   // it has no heat or speed to compare
            // One that was stopped or never started says nothing about the PC.
            if (!new[] { Outcome.Passed, Outcome.Mistakes, Outcome.Crashed, Outcome.Hot, Outcome.Slow }.Contains(test.Result)) return;
            part = Text.Clean(part, 150).Trim();
            var lines = Read();
            var last = lines.FirstOrDefault(l => l.Key == test.Key);
            // With another part in the PC there's nothing to compare.
            if (last != null && last.Part == part) test.Before = Words(last.Day, last.Result, last.Heat, last.Speed, test);
            lines.RemoveAll(l => l.Key == test.Key);
            var text = string.Join("|", test.Key, now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), test.Result, test.Live.Hottest, test.Live.UsualSpeed, part);
            try { Directory.CreateDirectory(folder); File.WriteAllLines(Path.Combine(folder, FileName), lines.Select(l => l.Text).Concat(new[] { text })); }
            catch { }   // then there's just nothing to compare next time
        }

        static string Words(string day, Outcome result, int heat, int speed, HardwareTest test)
        {
            var words = new List<string>();
            if (result != test.Result) words.Add("the result was \"" + HardwareTest.Word(result).ToLowerInvariant() + "\"");
            int hotter = test.Live.Hottest - heat, faster = test.Live.UsualSpeed - speed;
            // A few degrees or a few percent is only the weather in the room.
            if (heat > 0 && test.Live.Hottest > 0) words.Add("it got to " + heat + " C, so now it's " + (Math.Abs(hotter) < 3 ? "about the same" : Math.Abs(hotter) + " C " + (hotter < 0 ? "cooler" : "warmer")));
            if (speed > 0 && test.Live.UsualSpeed > 0)
            {
                var unit = test.Key == "cpu" ? "%" : " MHz";
                words.Add("it ran at " + speed + unit + " on average" + (Math.Abs(faster) < 0.03 * speed ? ", about the same as now" : ", and now at " + test.Live.UsualSpeed + unit));
            }
            return words.Count == 0 ? "" : "Last time, on " + day + ", " + string.Join(", and ", words) + ".";
        }
    }

    /// <summary>
    /// A test that never finished. The note of that test gets cleared, so this keeps it in its own small file for the report,
    /// and looks up if Windows wrote down that the whole PC restarted.
    /// </summary>
    class CutTest
    {
        const string FileName = "cut-off.txt";
        public string Key = "";
        /// <summary>Windows listed a sudden restart after that test began.</summary>
        public bool Restarted;
        /// <summary>One sentence for the report, or empty if nothing was cut off lately.</summary>
        public string Words = "";

        public static void Keep(string folder, string key, string when)
        {
            try { Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder, FileName), key + " " + when); } catch { }
        }

        /// <summary>The time from the note, as world time for the report. Empty if it isn't a time.</summary>
        public static string World(string when)
        {
            DateTime at;
            return DateTime.TryParseExact(when, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out at) ? Report.World(at) : "";
        }

        /// <summary>Once that test passes, it's old news.</summary>
        public static void Forget(string folder) { try { File.Delete(Path.Combine(folder, FileName)); } catch { } }

        public static CutTest Find(string folder, IWindows win, string cpu, DateTime now)
        {
            var cut = new CutTest();
            DateTime when;
            try
            {
                var file = new FileInfo(Path.Combine(folder, FileName));
                if (!file.Exists || file.Length > 100) return cut;
                var found = Regex.Match(File.ReadAllText(file.FullName), @"^(slot|gpu|ram|cpu) (\d{4}-\d\d-\d\d \d\d:\d\d)$");
                if (!found.Success || !DateTime.TryParseExact(found.Groups[2].Value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out when)) return cut;
                if (when > now || (now - when).TotalDays > Settings.Days) return cut;
                cut.Key = found.Groups[1].Value;
            }
            catch { return cut; }
            cut.Words = "the " + (cut.Key == "slot" ? "card slot" : cut.Key == "gpu" ? "graphics card" : cut.Key == "ram" ? "memory" : "processor") + " test that started on " + Report.World(when) + " never finished. ";
            try
            {
                // Windows writes this down when it starts up again, so it can be a while later.
                var restart = win.Records("System", "Microsoft-Windows-Kernel-Power", new[] { 41 }, null).Where(r => r.When >= when && (r.When - when).TotalHours <= 24).OrderBy(r => r.When).FirstOrDefault();
                cut.Restarted = restart != null;
                cut.Words += restart == null ? "Windows didn't list a sudden restart in the day after it" : "Windows listed a sudden restart after it, at " + Report.World(restart.When) + Screen(restart, cpu);
            }
            catch { cut.Words += "Windows' list of sudden restarts could not be read"; }
            return cut;
        }

        /// <summary>Like " (blue screen 0x124, the processor's own code 0x0400, internal timer)".</summary>
        static string Screen(Record record, string cpu)
        {
            uint code;
            if (!uint.TryParse(PcCheck.Value(record, 0), out code) || code == 0) return " (no blue screen code)";
            var words = " (blue screen 0x" + code.ToString("X");
            // 0x124 with a first number of 0 comes from the processor. The last number then holds its error code, in the low 16 bits.
            if (code == 0x124 && Hex(record, 1) == 0 && Hex(record, 4) is ulong last) words += ", the processor's own code 0x" + (last & 0xFFFF).ToString("X4") + Meaning((uint)last & 0xEFFF, cpu);
            return words + ")";
        }

        static ulong? Hex(Record record, int number)
        {
            var m = Regex.Match(PcCheck.Value(record, number), @"^0x([0-9a-fA-F]{1,16})$");
            return m.Success ? ulong.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture) : (ulong?)null;
        }

        /// <summary>From the machine check chapter of Intel's manual, so only for Intel.</summary>
        static string Meaning(uint code, string cpu)
        {
            if ((cpu ?? "").IndexOf("Intel", StringComparison.OrdinalIgnoreCase) < 0) return "";
            return code == 0x400 ? ", internal timer" : code == 5 ? ", internal parity" : (code & 0xFF00) == 0x100 ? ", cache" : (code & 0xF800) == 0x800 ? ", bus" : "";
        }
    }

    /// <summary>
    /// The tester's own notes. Every change goes to the drive right away, so they're still there after a crash or a power cut.
    /// They only leave this PC in a report, and that page shows them first.
    /// </summary>
    class Notes
    {
        /// <summary>How much fits in the box. Older versions took up to 2,000, and what someone wrote back then stays whole.</summary>
        public const int Most = 500, MostBefore = 2000;
        const string FileName = "notes.txt", NewName = "notes.new";
        readonly string folder;
        readonly object gate = new object();
        string kept;
        bool busy;
        Task work = Task.FromResult(0);

        public string Text { get; private set; }
        /// <summary>Says if the newest words are on the drive. It comes from the background.</summary>
        public Action<bool> Said = worked => { };

        public Notes(string folder)
        {
            this.folder = folder;
            // The second file only exists if the PC stopped between writing the new one and swapping them.
            kept = Text = Read(FileName) ?? Read(NewName) ?? "";
        }

        string Read(string name)
        {
            try
            {
                var file = new FileInfo(Path.Combine(folder, name));
                if (!file.Exists || file.Length > 20000) return null;
                var text = Regex.Replace(File.ReadAllText(file.FullName, Encoding.UTF8), @"[^\P{C}\r\n\t]", "");
                return text.Trim() == "" ? null : text.Length > MostBefore ? text.Substring(0, MostBefore) : text;
            }
            catch { return null; }
        }

        /// <summary>Saves in the background, so typing never waits for the drive. Fast typing is saved in one go.</summary>
        public void Change(string text)
        {
            lock (gate)
            {
                Text = text;
                if (busy) return;
                busy = true;
                work = Task.Run((Action)Save);
            }
        }

        /// <summary>Waits until the last words are saved, but never long.</summary>
        public void Finish() { try { work.Wait(2000); } catch { } }

        void Save()
        {
            while (true)
            {
                string now;
                lock (gate) { if (Text == kept) { busy = false; return; } now = Text; }
                var worked = Put(now);
                kept = now;
                Said(worked);
            }
        }

        bool Put(string text)
        {
            string path = Path.Combine(folder, FileName), fresh = Path.Combine(folder, NewName);
            try
            {
                if (text.Trim() == "") { File.Delete(path); File.Delete(fresh); return true; }
                Directory.CreateDirectory(folder);
                var bytes = Encoding.UTF8.GetBytes(text);
                // First a whole new file, all the way to the drive, and then the swap. So there's always one good copy.
                using (var file = File.Create(fresh)) { file.Write(bytes, 0, bytes.Length); file.Flush(true); }
                if (File.Exists(path)) File.Replace(fresh, path, null); else File.Move(fresh, path);
                return true;
            }
            catch { return false; }
        }
    }

    /// <summary>
    /// If this app breaks and closes, it first writes down where it broke. Next time it opens, it shows that note
    /// and asks if you want to tell the dev. Only names from the app's own code are in it.
    /// </summary>
    static class CrashNote
    {
        const string FileName = "crash-note.txt";

        /// <summary>What the app is busy with, for the note.</summary>
        public static volatile string Doing = "";

        public static void Write(string folder, Exception error)
        {
            try
            {
                var lines = new List<string> { "App made " + Built.Date + (Doing == "" ? "" : ", during: " + Doing) };
                // The error's own words can have a file path with your name in it, so those stay out.
                for (var i = 0; error != null && i < 4; i++, error = error.InnerException)
                {
                    lines.Add(error.GetType().Name + " 0x" + error.HResult.ToString("X8"));
                    lines.AddRange((error.StackTrace ?? "").Split('\n').Select(l => Regex.Match(l, @"^\s*\S+ ([\w.<>`+\[\]|,]+)\(")).Where(m => m.Success).Take(12).Select(m => "  " + Text.Clean(m.Groups[1].Value, 160)));
                }
                Directory.CreateDirectory(folder);
                File.WriteAllLines(Path.Combine(folder, FileName), lines);
            }
            catch { }
        }

        /// <summary>The note from last time, or null.</summary>
        public static string Read(string folder)
        {
            try
            {
                var file = new FileInfo(Path.Combine(folder, FileName));
                return file.Exists && file.Length <= 20000 ? string.Join("\r\n", File.ReadAllLines(file.FullName).Take(40).Select(l => Text.Clean(l))) : null;
            }
            catch { return null; }
        }

        public static void Forget(string folder) { try { File.Delete(Path.Combine(folder, FileName)); } catch { } }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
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

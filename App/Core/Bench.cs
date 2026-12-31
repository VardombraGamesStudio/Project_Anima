using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>
    /// One result of the game's own benchmark. The game writes a Summary.txt when it's done, in a folder with the time in its name.
    /// Only the lines named here are used. The rest of that file, and every other folder next to it, is left alone.
    /// </summary>
    class Bench
    {
        /// <summary>More folders than this in one place aren't opened. The newest go first.</summary>
        const int Most = 200;
        const string Parent = "Project Anima Performance", FileName = "Summary.txt";
        /// <summary>The benchmark this version of the app belongs with. A result of an older one can't be compared with it.</summary>
        public static int Current = 3;
        /// <summary>The size every benchmark should draw at since version 2. Since version 3 it's then made as big as the screen.</summary>
        const string Size = "1920x1080";
        const string Stutters = "Stutter spots (time, length, where in metres)";
        /// <summary>The names the game uses, in the order they go in the report.</summary>
        static readonly string[] Lines =
        {
            "Average FPS", "1% low FPS", "Base FPS (before frame generation)", "Frame generation", "Graphics preset", "Window size", "Render scale in percent", "Upscaler", "Limited by",
            "Hitches (frames over 50 ms)", "Slowest frame in ms", "Frames measured", "Frame rate limit (0 = none)", "V-Sync", "Hardware ray tracing", "Monitor resolution",
            "View distance", "Shadows", "Lighting", "Reflections", "Post processing", "Textures", "Effects", "Foliage", "Shading", Stutters,
            "Screen size", "Loading screen", "Game version", "Build type", "Unreal version"
        };

        /// <summary>Since version 2 there's a dark street after the main part, flown with its lights off and then on. These say what the lights cost.</summary>
        static readonly Regex LightLine = new Regex(@"^Lights (?:close together|spread out)[A-Za-z0-9 ,.:%()/-]{0,60}\z"), LightValue = new Regex(@"^[A-Za-z0-9 ,.:;%()/+-]{1,120}\z");
        readonly List<KeyValuePair<string, string>> lights = new List<KeyValuePair<string, string>>();
        /// <summary>The lines about the lights, in the game's own order. Empty for the first version.</summary>
        public IEnumerable<string> Lights { get { return lights.Select(l => l.Key + ": " + l.Value); } }

        readonly Dictionary<string, string> said = new Dictionary<string, string>();
        /// <summary>When it ended, by the clock of this PC.</summary>
        public DateTime When;
        /// <summary>When the file was written. Two runs in the same minute share a folder, and this tells them apart.</summary>
        public DateTime Written;

        /// <summary>What was picked, if the game or the app knows. The game writes down what it really ran with, and the two should match.</summary>
        public string Asked = "";
        public bool Mixed { get { return Asked != "" && Asked != Mode && !Switched; } }
        /// <summary>The card surely can't do ray tracing. Then the game does the light in software, whatever was picked, and that's how it should be.</summary>
        public bool NoRays;
        public bool Switched { get { return NoRays && Asked == "Hardware" && Mode == "Software"; } }

        public string Value(string name) { string value; return said.TryGetValue(name, out value) && value != "" ? value : "unknown"; }
        public string Mode { get { return Value("Hardware ray tracing") == "On" ? "Hardware" : Value("Hardware ray tracing") == "Off" ? "Software" : "Unknown"; } }
        /// <summary>Which benchmark made it. The first one didn't write that down yet.</summary>
        public int Version { get { return Regex.IsMatch(Value("Benchmark version"), @"^[1-9]\d{0,2}$") ? int.Parse(Value("Benchmark version"), CultureInfo.InvariantCulture) : 1; } }
        /// <summary>The loading screen waits until everything is ready, but not forever. After that limit the start can stutter.</summary>
        public bool Rushed { get { return Value("Loading screen").Contains("time limit"); } }
        /// <summary>How many pictures a second the main screen shows, set by whoever knows it. 0 if nobody does.</summary>
        public int ScreenHz;
        /// <summary>
        /// Something can hold the game at one speed, even with V-Sync off and no limit in the game: the screen, or a limit someone set for all
        /// games. An average right at the screen's speed, or the same speed in every part with the lights, doesn't prove that. But the PC may be
        /// faster than this says.
        /// </summary>
        public bool Capped { get { return AtScreen || LightsSame; } }
        bool AtScreen { get { double fps; return ScreenHz > 0 && double.TryParse(Value("Average FPS"), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out fps) && fps >= ScreenHz * 0.93 && fps <= ScreenHz * 1.02; } }
        /// <summary>Why it may be capped, for the report and the pages.</summary>
        public string CappedBy { get { return LightsSame ? "every part with the lights ran at " + LightsAt : "the average is right at the main screen's " + ScreenHz + " Hz"; } }

        /// <summary>The FPS of each part of the dark street, or nothing if a line doesn't have one.</summary>
        List<double> LightFps { get { var all = lights.Select(l => Regex.Match(l.Value, @"^(\d{1,4}(?:\.\d{1,3})?) fps\b")).ToList(); return all.All(m => m.Success) ? all.Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList() : new List<double>(); } }
        /// <summary>
        /// Two different spots, with the lights off and on, and all of it came out the same. Then something else set the speed, like a frame
        /// limit or the processor, and the lines don't say what the lights cost.
        /// </summary>
        public bool LightsSame { get { var fps = LightFps; return fps.Count >= 4 && fps.Max() - fps.Min() <= Math.Min(1, fps.Max() * 0.02); } }
        string LightsAt { get { Func<double, string> one = f => f.ToString("0.###", CultureInfo.InvariantCulture); return (LightFps.Min() == LightFps.Max() ? "" : one(LightFps.Min()) + " to ") + one(LightFps.Max()) + " fps"; } }
        public bool Older { get { return Version < Current; } }
        /// <summary>The size it really ran at, if that isn't the one everybody should have. Otherwise empty.</summary>
        public string OtherSize { get { return Regex.IsMatch(Value("Window size"), @"^\d{3,5}x\d{3,5}$") && Value("Window size") != Size ? Value("Window size").Replace("x", " x ") : ""; } }
        /// <summary>A screen with another shape, like an ultrawide or a 16:10 one, shows more or less of the map. That's other work for the PC. Otherwise empty.</summary>
        public string OtherShape
        {
            get
            {
                var size = Regex.Match(Value("Screen size"), @"^\D{0,3}(\d{3,5})\D{1,4}(\d{3,5})\D*$");
                return size.Success && Math.Abs(double.Parse(size.Groups[1].Value, CultureInfo.InvariantCulture) / double.Parse(size.Groups[2].Value, CultureInfo.InvariantCulture) - 16 / 9.0) > .02 ? size.Groups[1].Value + " x " + size.Groups[2].Value : "";
            }
        }
        /// <summary>The settings that change the speed most. Two PCs can only be compared with these next to the FPS.</summary>
        public string Settings { get { return Value("Graphics preset") + " settings, " + Value("Window size").Replace("x", " x ") + ", render scale " + Value("Render scale in percent") + "%"; } }

        /// <summary>The run before this one that it can be compared with, or null. Newest fills it in.</summary>
        public Bench Last;
        static double Number(Bench run, string name) { double fps; return double.TryParse(run.Value(name), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out fps) ? fps : 0; }

        /// <summary>Same benchmark, same kind of ray tracing, same settings, and nothing known that held one of them back.</summary>
        bool Like(Bench other)
        {
            return other.Version == Version && other.Mode == Mode && new[] { this, other }.All(r => !r.Mixed && !r.Rushed && !r.Capped && Number(r, "Average FPS") > 0)
                && new[] { "Graphics preset", "Window size", "Render scale in percent", "Upscaler", "Frame generation", "Frame rate limit (0 = none)", "V-Sync", "Screen size" }.All(name => other.Value(name) == Value(name));
        }

        /// <summary>How this run did against the last one like it, or empty. Two runs on the same PC are never exactly the same, so a small difference doesn't count.</summary>
        public string Compared(Func<DateTime, string> day)
        {
            if (Last == null) return "";
            Func<string, string> than = name =>
            {
                double was = Number(Last, name), more = Number(this, name) - was;
                return was <= 0 || Math.Abs(more) < Math.Max(1, was * .03) ? "" : Math.Abs(more).ToString("0.#", CultureInfo.InvariantCulture) + " FPS " + (more > 0 ? "better" : "worse");
            };
            string all = than("Average FPS"), slow = than("1% low FPS");
            return (all == "" ? "About the same as your last run" : all + " than your last run") + (slow == "" ? "" : ", and " + slow + " in the slowest moments") + ". That one had " + Last.Value("Average FPS") + " FPS, on " + day(Last.When) + ".";
        }

        /// <summary>Everything in the file the game wrote, or null if it isn't a benchmark.</summary>
        public static Bench Read(string path) { string why; return Read(path, out why); }

        const string Unreadable = "with a file it couldn't read", CutOff = "with a file that isn't finished", FromEditor = "made in the Unreal editor, which never counts";

        /// <summary>The same, and why not if it's null, in words that go after a number.</summary>
        static Bench Read(string path, out string why)
        {
            why = Unreadable;
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length < 20 || file.Length > 200000) return null;   // a run with lots of stutters has a long list of them
                var text = File.ReadAllText(file.FullName, Encoding.UTF8).Trim();
                // A file the game is still writing has no end yet.
                if (!text.StartsWith("{", StringComparison.Ordinal) || !text.EndsWith("}", StringComparison.Ordinal)) { why = CutOff; return null; }
                var all = new Dictionary<string, string>();
                foreach (Match m in Regex.Matches(text, @"""((?:[^""\\]|\\.)*)""\s*:\s*""((?:[^""\\]|\\.)*)""")) all[Plain(m.Groups[1].Value)] = Plain(m.Groups[2].Value);
                string player, map, date;
                // The game's other recordings look the same, but hold a name someone typed. Those are never used.
                if (!all.TryGetValue("Player", out player) || player != "Benchmark" || !all.TryGetValue("Map", out map) || map != "BENCH" || !all.TryGetValue("Date", out date)) return null;
                // Only the packaged game counts, and that one says Shipping. The rest is the dev trying things out in Unreal, which is much slower.
                string build;
                if (all.TryGetValue("Build type", out build) && build != "Shipping") { why = FromEditor; return null; }
                var bench = new Bench { Written = file.LastWriteTimeUtc };
                if (!DateTime.TryParseExact(date, "yyyy-MM-dd HH-mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out bench.When)) return null;
                string asked;
                if (all.TryGetValue("Started as", out asked) && (asked == "Hardware" || asked == "Software")) bench.Asked = asked;
                foreach (var name in Lines.Concat(new[] { "Benchmark version" }).Where(all.ContainsKey)) bench.said[name] = Text.Clean(all[name], 300).Trim();
                bench.lights.AddRange(all.Select(l => new KeyValuePair<string, string>(l.Key, l.Value.Trim())).Where(l => LightLine.IsMatch(l.Key) && LightValue.IsMatch(l.Value)).Take(12));
                return Regex.IsMatch(bench.Value("Average FPS"), @"^\d{1,5}(\.\d{1,3})?$") ? bench : null;
            }
            catch { return null; }
        }

        static string Plain(string text) { return Regex.Replace(text, @"\\(.)", m => m.Groups[1].Value == "n" || m.Groups[1].Value == "r" || m.Groups[1].Value == "t" ? " " : m.Groups[1].Value); }

        /// <summary>
        /// Where the game can put them: on the desktop, in the documents if there's no desktop next to those, or with its own saved files if it's
        /// started that way. If Windows or virus protection doesn't let it write there, there's no result at all. Homes are the folders of the benchmark and the game. Picked is a file
        /// someone picked by hand before, or null.
        /// </summary>
        public static List<string> Places(IEnumerable<string> homes, string picked = null)
        {
            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var places = new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), documents };
            if (documents != "") places.Add(Path.Combine(Path.GetDirectoryName(documents) ?? documents, "Desktop"));
            // OneDrive can move the desktop and the documents, and leaves the old ones behind.
            foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetEnvironmentVariable("OneDrive") }.Where(r => !string.IsNullOrEmpty(r)))
                places.AddRange(new[] { Path.Combine(root, "Desktop"), Path.Combine(root, "Documents") });
            places.AddRange(Saved(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));
            // A build for developers saves next to itself.
            foreach (var home in homes) places.AddRange(Saved(home));
            try { if (picked != null) places.Add(PlaceOf(picked)); } catch { }
            return places.Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>
        /// The game's saved files are in a folder with the game's inner name. That can be another name than its .exe has, and they stay when the
        /// game is gone or the tester is on its own. The benchmark has its own Saved_Bench there, so it never shares settings or saves with the game.
        /// So this only asks which folder has a benchmark folder in it, and opens no other.
        /// </summary>
        public static List<string> Saved(string parent)
        {
            try { return parent == "" ? new List<string>() : Directory.GetDirectories(parent).SelectMany(d => new[] { "Saved", "Saved_Bench" }.Select(s => Path.Combine(d, s, "Bench"))).Where(d => { try { return Directory.Exists(d); } catch { return false; } }).ToList(); }
            catch { return new List<string>(); }
        }

        /// <summary>The place that a result file belongs to, so the next one is found there without picking it.</summary>
        public static string PlaceOf(string file)
        {
            var around = new FileInfo(file).Directory.Parent;
            return around == null ? "" : around.Name == Parent && around.Parent != null ? around.Parent.FullName : around.FullName;
        }

        /// <summary>The benchmark's own folders in one place. They can also be there without the folder that's usually around them.</summary>
        static List<DirectoryInfo> Folders(string place)
        {
            var found = new List<DirectoryInfo>();
            foreach (var parent in new[] { Path.Combine(place, Parent), place }.Where(Directory.Exists))
                found.AddRange(new DirectoryInfo(parent).GetDirectories("Benchmark *").Where(d => Regex.IsMatch(d.Name, @"^Benchmark \d{4}-\d\d-\d\d \d\d-\d\d$")));
            return found;
        }

        /// <summary>The newest result of each way to run it, newest first, and nothing older than the crash history goes back. Starts are the times the app started one, and with what.</summary>
        public static List<Bench> Find(IEnumerable<string> places, DateTime now, IEnumerable<KeyValuePair<DateTime, string>> starts = null) { return Newest(All(places, now, starts)); }

        /// <summary>Every result, in no order.</summary>
        public static List<Bench> All(IEnumerable<string> places, DateTime now, IEnumerable<KeyValuePair<DateTime, string>> starts = null)
        {
            var found = new List<Bench>();
            foreach (var place in places)
                try
                {
                    foreach (var folder in Folders(place).OrderByDescending(d => d.Name, StringComparer.Ordinal).Take(Most))
                    {
                        var one = Read(Path.Combine(folder.FullName, FileName));
                        if (one != null && (now - one.When).TotalDays <= AnimaTools.Settings.Days) found.Add(one);
                    }
                }
                catch { }
            // A run takes minutes, so the start that belongs to a result is the last one shortly before it.
            // The game's own word goes first, because it also knows about a start from the Start menu.
            foreach (var one in found.Where(f => f.Asked == "")) one.Asked = (starts ?? new KeyValuePair<DateTime, string>[0]).Where(s => s.Key <= one.Written && one.Written - s.Key < TimeSpan.FromMinutes(30)).OrderBy(s => s.Key).Select(s => s.Value).LastOrDefault() ?? "";
            return found;
        }

        /// <summary>For the report when there's no result: what was there instead. Only counts, never a folder's name or place.</summary>
        public static string Missing(IEnumerable<string> places, DateTime now, IEnumerable<KeyValuePair<DateTime, string>> starts = null)
        {
            // Starts are in world time. Without this, a benchmark that was never played looks the same as a result that got lost.
            var began = (starts ?? new KeyValuePair<DateTime, string>[0]).Select(s => s.Key).Where(s => (now.ToUniversalTime() - s).TotalDays <= AnimaTools.Settings.Days).OrderBy(s => s).ToList();
            return "None found. " + (starts == null ? "" : began.Count == 0 ? "This app hasn't started it here. " : "This app started it " + Text.Many(began.Count, "time") + ", last at " + began.Last().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC. ") + "It looked on the desktop, in the documents, in OneDrive and in the game's saved files, and saw " + Folders(places, now);
        }

        /// <summary>For the report under the results: every other run it found, and a kind that's missing. Without this, a lost result looks like one that never ran.</summary>
        public static List<string> Others(List<Bench> shown, List<Bench> all, IEnumerable<string> places, DateTime now)
        {
            var lines = new List<string>();
            var rest = all.Where(a => !shown.Any(s => s.Written == a.Written && s.Mode == a.Mode)).GroupBy(a => a.Written + a.Mode).Select(g => g.First()).OrderByDescending(a => a.Written).ToList();
            if (rest.Count > 0) lines.Add("Other runs it found: " + string.Join(", ", rest.Take(10).Select(r => Report.World(r.When) + " " + r.Mode.ToLowerInvariant() + " " + r.Value("Average FPS") + " FPS" + (r.Version < all.Max(a => a.Version) ? " (benchmark version " + r.Version + ")" : "") + (r.Mixed ? " (started as " + r.Asked.ToLowerInvariant() + ")" : ""))) + (rest.Count > 10 ? ", and " + (rest.Count - 10) + " more" : ""));
            foreach (var mode in new[] { "Hardware", "Software" }.Where(m => !all.Any(a => a.Mode == m))) lines.Add("No " + mode.ToLowerInvariant() + " run" + (mode == "Hardware" && all.Any(a => a.NoRays) ? ", because the card can't do ray tracing" : " found"));
            lines.Add("It saw " + Folders(places, now));
            return lines;
        }

        /// <summary>How many benchmark folders there are, and why some of them don't count.</summary>
        static string Folders(IEnumerable<string> places, DateTime now)
        {
            int all = 0, noFile = 0, old = 0, closed = 0;
            var unread = new List<string>();
            foreach (var place in places)
                try
                {
                    foreach (var folder in Folders(place))
                    {
                        all++;
                        var file = Path.Combine(folder.FullName, FileName);
                        string not;
                        var one = Read(file, out not);
                        if (!File.Exists(file)) noFile++;
                        else if (one == null) unread.Add(not);
                        else if ((now - one.When).TotalDays > AnimaTools.Settings.Days) old++;
                    }
                }
                catch { closed++; }
            var why = new[] { noFile > 0 ? noFile + " without a result file" : "" }.Concat(new[] { FromEditor, CutOff, Unreadable }.Select(w => unread.Contains(w) ? unread.Count(u => u == w) + " " + w : "")).Concat(new[] { old > 0 ? old + " older than " + AnimaTools.Settings.Days + " days" : "", closed > 0 ? Text.Many(closed, "place") + " it couldn't look in" : "" }).Where(w => w != "").ToList();
            return Text.Many(all, "benchmark folder") + (why.Count > 0 ? ": " + string.Join(", ", why) : "");
        }

        /// <summary>The newest one of each kind. Only the newest version of the benchmark counts, so an old run never stands next to a new one as if they were the same.</summary>
        public static List<Bench> Newest(IEnumerable<Bench> all)
        {
            var list = all.ToList();
            return list.Where(b => b.Version == list.Max(o => o.Version)).GroupBy(b => b.Mode + (b.Mixed ? b.Asked : "")).Select(g => g.OrderByDescending(b => b.Written).First()).OrderByDescending(b => b.Written)
                .Select(b => { b.Last = list.Where(o => o.Written < b.Written && b.Like(o)).OrderByDescending(o => o.Written).FirstOrDefault(); return b; }).ToList();
        }

        public IEnumerable<string> ReportLines()
        {
            yield return "  " + Mode + " ray tracing run, ended " + Report.World(When);
            if (Mixed) yield return "    DOESN'T MATCH: started as " + Asked.ToLowerInvariant() + ", but the game wrote down " + Mode.ToLowerInvariant();
            if (Switched) yield return "    Started as hardware, but the card can't do ray tracing, so it ran in software";
            yield return "    Benchmark version: " + Version + (Older ? " (an older one, so don't compare it with version " + Current + ")" : "");
            if (OtherSize != "") yield return "    OTHER SIZE: it ran at " + OtherSize.Replace(" ", "") + " and not at " + Size + ", so don't compare it with the others";
            if (OtherShape != "") yield return "    OTHER SCREEN SHAPE: the screen is " + OtherShape.Replace(" ", "") + " and not 16:9, so don't compare it with the others";
            if (Capped) yield return "    MAY BE CAPPED: " + CappedBy + ", so the PC could be faster than this. Don't compare it as its real speed";
            foreach (var name in Lines.Where(said.ContainsKey)) yield return "    " + name + ": " + said[name];
            foreach (var line in Lights) yield return "    " + line;
            if (Last != null) yield return "    Compared: " + Compared(Report.World);
            if (LightsSame) yield return "    DON'T COMPARE THE LIGHTS: off and on came out the same, so something else set the speed, like an FPS limit or the processor. This doesn't say what the lights cost";
            if (lights.Count > 0 && said.ContainsKey(Stutters)) yield return "    The FPS lines are about the first 234 s. Stutter spots after that are from the street with the lights";
        }
    }
}

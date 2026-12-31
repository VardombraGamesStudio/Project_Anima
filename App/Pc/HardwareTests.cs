using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AnimaTools
{
    enum Outcome { None, Skipped, Passed, Mistakes, Crashed, Hot, Slow, Stopped, NoTemperature, OtherCard, Unclear, Changed, FewLanes }

    /// <summary>
    /// Shared between a test and the window. Whatever sets Result first ends the test. The test has its own
    /// safety checks, so it still stops on time, when it's too hot or at the first mistake if the window is stuck.
    /// </summary>
    class Live
    {
        public volatile bool Stop, Resting;
        public Outcome Result = Outcome.None;
        public double Part;                 // 0 to 1
        public int Heat, Hottest;           // degrees C
        public double Checked, Held;        // bytes
        public int Fast, Slow;              // processor speed in % of its base speed
        public bool Long;                   // "Run them longer" was ticked for this one
        public int Goal;                    // how long it was going to run, in seconds. For the processor that's the steady run
        public int Steady;                  // how long the processor's steady run has been going, in seconds
        public int Base;                    // that base speed in MHz, or 0 if Windows doesn't say
        public string States = "";          // the card slot: how awake the card was at each look
        public LinkLook Rest, Link;         // the card slot: before the test, and at work
        public int Clock, ClockLow, ClockHigh;   // graphics card speed in MHz
        public int Looks, HotLooks;         // how often it looked at the card's speed, and how often heat held it back
        public Slowed Slowed;
        long speeds; int speedCount;        // for the usual speed, in MHz for the card and in % for the processor
        public int Limit;                   // where the card slows itself down, in degrees C, or 0 if it doesn't say
        public int Now;                     // right now: the processor's speed, or how busy the card is, in %
        public void AddSpeed(int speed) { speeds += speed; speedCount++; }
        readonly List<int> line = new List<int>();   // for the graph: the card's temperature, or the processor's speed
        public void Draw(int value) { lock (line) if (line.Count < 2000) line.Add(value); }
        public List<int> Line() { lock (line) return line.ToList(); }
        public int UsualSpeed { get { return speedCount > 0 ? (int)Math.Round(speeds / (double)speedCount) : 0; } }
        public string Detail = "";
        public string Note = "";            // one extra sentence about how it went

        // What the test's panel shows, line by line.
        readonly List<string> log = new List<string>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        public void Say(string line)
        {
            line = Text.Clean(line).TrimEnd();
            if (line != "") lock (log) if (log.Count < 2000) log.Add(clock.Elapsed.ToString(@"mm\:ss") + "  " + line);
        }

        /// <summary>The temperature and speed every so often, so the report shows when it got warm or slow.</summary>
        public readonly List<string> Track = new List<string>();
        double nextMark;
        public void Mark(double every, string facts)
        {
            var now = clock.Elapsed.TotalSeconds;
            if (now < nextMark || Track.Count >= 60) return;
            nextMark = now + every;
            Track.Add((int)now / 60 + ":" + ((int)now % 60).ToString("00") + " " + facts);
        }
        /// <summary>The lines after the first so many.</summary>
        public List<string> Heard(int after) { lock (log) return log.Skip(after).ToList(); }
    }

    abstract class HardwareTest
    {
        public string Key = "", Name = "", Short = "", Hint = "", Does = "", Feel = "", SkipIf = "";
        /// <summary>What really runs, by the name Task Manager shows.</summary>
        public string Uses = "";
        /// <summary>For the list before the tests: what it does in a few words, and where to read about the program that does it. More is only for the ones made for this app.</summary>
        public string Line = "", Maker = "", Home = "", More = "";
        protected void Mine(string file) { Maker = "My code"; Home = Updates.Page + "/blob/main/App/Pc/" + file; }
        public bool Picked;
        /// <summary>Set when it can't run on this PC, or not right now.</summary>
        public string Reason = "";
        /// <summary>How it went last time on this PC, as one sentence. Empty if there was no last time.</summary>
        public string Before = "";
        public Outcome Result = Outcome.Skipped;
        public Live Live = new Live();

        protected readonly IWindows Win;
        protected readonly Pc Pc;
        protected readonly ToolFolder Tools;
        /// <summary>Where a test program may write its own notes.</summary>
        protected readonly string Notes;

        protected HardwareTest(IWindows win, Pc pc, ToolFolder tools, string notes) { Win = win; Pc = pc; Tools = tools; Notes = notes; }

        public abstract int Seconds { get; }
        public string Minutes { get { return Seconds < 45 ? Seconds + " sec" : Math.Round(Seconds / 60.0) + " min"; } }
        /// <summary>The card slot test only looks if the card is plugged in right, so it has no longer run.</summary>
        public bool CanBeLonger { get { return Key != "slot"; } }
        /// <summary>How many times as long as usual it runs. The heat limits and the Stop button are the same either way.</summary>
        protected int Times { get { return Settings.Longer && CanBeLonger ? Settings.LongerTimes : 1; } }
        /// <summary>What "Run them longer" adds to these tests, in seconds. The processor's warm-up stays short.</summary>
        public static int Extra(IEnumerable<HardwareTest> picked)
        {
            return (Settings.LongerTimes - 1) * picked.Sum(t => t.Key == "gpu" ? Settings.GpuSeconds : t.Key == "ram" ? Settings.RamSeconds : t.Key == "cpu" ? Settings.CpuSeconds : 0);
        }
        /// <summary>Why it can't run on this PC, or null if it can.</summary>
        protected abstract string Ready();
        protected abstract void Run();

        const string Gone = "Its program is missing. Virus protection may have removed it. Don't turn yours off, just tell the dev.";
        protected string Missing(string tool) { return Tools.Check(tool) == FileState.Missing ? Gone : null; }

        public void Start()
        {
            Live = new Live { Long = Times > 1, Goal = Seconds - (Key == "cpu" ? Settings.CpuWarmUp : 0) };
            Reason = Before = "";
            try { if (Pc.Laptop && Win.PowerPlug() == "Offline") Reason = "Your laptop is on battery. Plug it in, then run this again."; } catch { }
            if (Reason == "") try { Reason = Ready() ?? ""; } catch { Reason = "Windows didn't share what this test needs to know."; }
            if (Reason != "") { Result = Outcome.None; return; }
            try { Run(); }
            catch { if (Live.Result == Outcome.None) { Live.Result = Outcome.Unclear; Live.Detail = "could not be started"; } }
            Result = Live.Result == Outcome.None ? Outcome.Unclear : Live.Result;
        }

        public static List<HardwareTest> All(IWindows win, Pc pc, ToolFolder tools, string notes)
        {
            return new List<HardwareTest> { new SlotTest(win, pc, tools, notes), new GpuTest(win, pc, tools, notes), new RamTest(win, pc, tools, notes), new CpuTest(win, pc, tools, notes) };
        }

        // ---- WHAT EACH RESULT IS CALLED, ITS COLOR, AND WHAT IT MEANS ----
        public static string Word(Outcome result)
        {
            switch (result)
            {
                case Outcome.Passed: return "PASSED";
                case Outcome.Mistakes: return "MADE MISTAKES";
                case Outcome.Crashed: return "THE TEST CRASHED";
                case Outcome.Hot: return "STOPPED, TOO HOT";
                case Outcome.Slow: return "STOPPED, IT SLOWED WAY DOWN";
                case Outcome.Stopped: return "STOPPED BY YOU";
                case Outcome.Skipped: return "SKIPPED";
                case Outcome.None: return "CAN'T RUN HERE";
                case Outcome.NoTemperature: return "STOPPED, NO TEMPERATURE";
                case Outcome.OtherCard: return "STOPPED, FOUND ANOTHER CARD";
                case Outcome.Changed: return "NOT STARTED, FILES CHANGED";
                case Outcome.FewLanes: return "USES FEW LANES AT WORK";
                default: return "COULDN'T TELL";
            }
        }

        public static string Color(Outcome result)
        {
            switch (result)
            {
                case Outcome.Passed: return "green";
                case Outcome.Mistakes: case Outcome.Crashed: case Outcome.Changed: return "red";
                case Outcome.Stopped: case Outcome.Skipped: case Outcome.None: return "dim";
                default: return "gold";
            }
        }

        protected abstract string PassedMeaning();

        public string Meaning()
        {
            if (Key == "slot" && Result == Outcome.FewLanes) return ((SlotTest)this).FewMeaning();
            if (Key == "slot" && Result == Outcome.Unclear) return "This one can't say if anything is wrong, because " + Live.Detail + ". That's not a sign of a problem by itself. Try it again, or run it while a game is open.";
            var hottest = (Live.Hottest > 0 ? " Hottest it got: " + Live.Hottest + " C." : "") + (Live.ClockHigh > 0 ? " Its speed was " + Clocks() + "." : "")
                + (Live.Slowed == Slowed.Heat ? " Heat slowed it down, so check the dust, the fans, the pump if it has one, and the paste. Your tune-up path shows how."
                : Live.Slowed == Slowed.Maybe ? " It lost speed along the way. That's heat or a power limit, so take a look at its cooling. Your tune-up path shows how." : "") + (Live.Note != "" ? " " + Live.Note : "") + (Before != "" ? " " + Before : "");
            switch (Result)
            {
                case Outcome.Passed: return PassedMeaning() + hottest;
                case Outcome.Mistakes: return "That shouldn't happen, not even once. Your tune-up path says what to do." + hottest;
                case Outcome.Crashed: return "The test program was ended by Windows or your driver. That can mean the part isn't stable. Your tune-up path says what to do." + hottest;
                case Outcome.Hot: return "It got too warm, so it stopped. Nothing is broken. Your tune-up path says how to cool it down." + hottest;
                case Outcome.Slow: return "It dropped below 80% of its base speed, usually because of heat or a power limit. Your tune-up path says what to do." + (Before != "" ? " " + Before : "");
                case Outcome.Stopped: return "No mistakes up to that point." + hottest;
                case Outcome.Skipped: return "You skipped this one. That's fine.";
                case Outcome.None: return Reason;
                case Outcome.NoTemperature: return "Your card stopped sharing its temperature, so nothing could watch the heat.";
                case Outcome.OtherCard: return "The test picked a different card than the one whose temperature it can watch.";
                case Outcome.Changed: return "The test files aren't the ones that came with this. Install it again with a fresh copy from the dev.";
                default: return "It couldn't run properly here. That doesn't say anything bad about your PC." + hottest;
            }
        }

        /// <summary>The three big numbers of the test's panel. Each one is its name, the number, what it should be, and the name of a color or nothing.</summary>
        public string[][] Tiles()
        {
            Func<string, string[], string[]> named = (name, rest) => new[] { name }.Concat(rest).ToArray();
            var hot = named("Overheating?", Rated.Heat(Key, Live.Slowed, Live.Heat, Live.Limit));
            if (Key == "slot")
            {
                var link = Live.Link;
                return new[] {
                    new[] { "Lanes in use", link == null ? "..." : link.Lanes.ToString(), link == null ? "Should be 16 for most cards" : "Should be " + link.MostLanes, link != null && link.Lanes < link.MostLanes && link.Awake ? "gold" : "" },
                    new[] { "PCIe generation", link == null || link.Gen < 0 ? "..." : link.Gen.ToString(), link == null || link.MostGen <= 0 ? "Lower while it rests, and that's fine" : "Should be " + link.MostGen + " while it works", "" },
                    new[] { "Card busy", link == null || link.Busy < 0 ? "..." : link.Busy + "%", "Just enough to keep it awake", "" } };
            }
            if (Key == "gpu")
            {
                var good = Rated.CardSpeed(Pc.Nvidia == null ? Pc.CardNames : Pc.Nvidia.Name);
                return new[] {
                    new[] { "Temperature", Live.Heat > 0 ? Live.Heat + " C" : "...", "Should stay under " + (Rated.FineUntil(Live.Limit) + 1) + " C", Live.Heat > Rated.FineUntil(Live.Limit) ? "gold" : "" },
                    new[] { "Card speed", Live.Clock > 0 ? Live.Clock + " MHz" : Live.Resting ? "Resting" : "...", good > 0 ? "Should be " + good + " or more" : "Should stay about the same", good > 0 && Live.Clock > 0 && Live.Clock < good * .97 ? "gold" : "" },
                    hot };
            }
            if (Key == "ram")
                return new[] {
                    new[] { "Memory in the test", Live.Held > 0 ? Text.Size(Live.Held) : "...", Pc.Ram > 0 ? "Out of " + Text.Size(Pc.Ram * Text.GB) + ", the rest is in use" : "The rest is in use", "" },
                    named("Memory speed", Rated.Memory(Pc.RamSpeed, Pc.RamMade)),
                    new[] { "Mistakes", Live.Result == Outcome.Mistakes ? "Yes" : "0", "Should be 0", Live.Result == Outcome.Mistakes ? "red" : "green" } };
            return new[] {
                new[] { "Steady run", Live.Steady > 0 ? Text.Clock(Live.Steady) : Live.Fast > 0 ? "Warming up" : "...", "Goes to " + Text.Clock(Live.Goal) + " without a break", "" },
                named("Processor speed", Rated.Processor(Live.Now, Pc.BaseMhz)),
                hot };
        }

        string Clocks() { return Live.ClockLow + (Live.ClockHigh > Live.ClockLow ? " to " + Live.ClockHigh : "") + " MHz"; }

        /// <summary>Like "104% to 127% of its 3.6 GHz base speed, so about 3.7 to 4.6 GHz". Above 100% is boost.</summary>
        protected string Speeds()
        {
            var more = Live.Slow < Live.Fast;
            Func<int, string> ghz = part => (Live.Base * part / 100000.0).ToString("0.0", CultureInfo.InvariantCulture);
            return (more ? Live.Slow + "% to " : "") + Live.Fast + "% of its " + (Live.Base > 0 ? PcCheck.Ghz(Live.Base) + " base speed, so about " + (more && ghz(Live.Slow) != ghz(Live.Fast) ? ghz(Live.Slow) + " to " : "") + ghz(Live.Fast) + " GHz" : "base speed, which Windows doesn't say");
        }

        /// <summary>The result as one plain line for the report.</summary>
        public string ReportLine()
        {
            var facts = new List<string>();
            // A long run finds more than a short one, so the report says which one it was.
            if (CanBeLonger && Live.Goal > 0 && Result != Outcome.None) facts.Add((Live.Long ? "LONGER RUN, " : "usual run, ") + Text.Clock(Live.Goal));
            if (Live.Checked > 0) facts.Add(Text.Size(Live.Checked) + " checked");
            if (Live.Held > 0) facts.Add(Text.Size(Live.Held) + (Pc.Ram > 0 ? " of " + Text.Size(Pc.Ram * Text.GB) : "") + " of memory tested");
            if (Live.Hottest > 0) facts.Add("hottest " + Live.Hottest + " C");
            if (Live.Rest != null) facts.Add("before: " + Live.Rest.Words + " (" + Live.Rest.State + ")");
            if (Live.Link != null) facts.Add("at work: " + Live.Link.Words + " (" + Live.Link.State + ")");
            if (Key == "slot" && Live.Looks > 0) facts.Add(Text.Many(Live.Looks, "look") + " while it was drawing");
            if (Live.States != "") facts.Add("power states seen: " + Live.States);
            if (Live.Steady > 0) facts.Add(Text.Clock(Live.Steady) + " of " + Text.Clock(Live.Goal) + " in one steady run, medium load");
            if (Live.ClockHigh > 0) facts.Add("speed " + Clocks() + (Rated.CardSpeed(Pc.Nvidia == null ? Pc.CardNames : Pc.Nvidia.Name) > 0 ? " (NVIDIA promises " + Rated.CardSpeed(Pc.Nvidia == null ? Pc.CardNames : Pc.Nvidia.Name) + ")" : ""));
            if (Live.Fast > 0) facts.Add("speed " + Speeds());
            if (Key == "gpu" && Live.Looks > 0) facts.Add("too hot and slowing down in " + Live.HotLooks + " of " + Live.Looks + " looks");
            if (Key == "cpu" && Live.Fast > 0) facts.Add(Live.Slowed == Slowed.Heat ? "TOO HOT, SLOWED ITSELF DOWN" : Live.Slowed == Slowed.Maybe ? "lost speed, from heat or a power limit" : "kept its speed");
            if (Live.Detail != "") facts.Add("it said: " + Live.Detail);
            if (Live.Note != "") facts.Add(Live.Note);
            if (Result == Outcome.None) facts.Add(Reason);
            return Text.Clean(Name + ": " + Word(Result) + (facts.Count > 0 ? " - " + string.Join(", ", facts) : ""), 700);
        }

        /// <summary>The temperatures and speeds along the way, a few on each line.</summary>
        public List<string> ReportTrack()
        {
            return (Before != "" ? new[] { Before } : new string[0]).Concat(Live.Track.Select((t, i) => new { t, i }).GroupBy(p => p.i / 4).Select(g => "  " + Text.Clean(string.Join("   ", g.Select(p => p.t))))).ToList();
        }
    }

    /// <summary>
    /// Graphics card: memtest_vulkan writes patterns to the card's memory and reads them back. It would go on forever,
    /// so this stops it. It looks at the card's temperature about every 2 seconds.
    /// </summary>
    class GpuTest : HardwareTest
    {
        CardHeat heatNow;

        public GpuTest(IWindows win, Pc pc, ToolFolder tools, string notes) : base(win, pc, tools, notes)
        {
            Key = "gpu"; Name = "Graphics card memory"; Short = "Graphics card"; Hint = "Your screen may stutter"; Picked = true;
            Line = "Fills the card's memory and checks it"; Maker = "memtest_vulkan"; Home = "https://github.com/GpuZelenograd/memtest_vulkan";
            Uses = "This runs **" + ToolFolder.GpuTool + "**, an open source program. You can follow along below.";
            Does = "Fills your graphics card's memory with patterns and checks that they come back exactly the same. A card that gets one wrong can crash any game, with odd colors, black screens or freezes.";
            Feel = "Your card works at full power, so your screen may stutter. It stops if the card reaches " + Settings.GpuLimit + " C.";
            SkipIf = "your card already crashes, shows odd colors, or you know it's failing.";
        }

        public override int Seconds { get { return Settings.GpuSeconds * Times; } }
        protected override string PassedMeaning() { return "No mistakes in " + Text.Size(Live.Checked) + " of checks. That's good news for these " + (Live.Long ? Math.Round(Live.Goal / 60.0) + "" : "few") + " minutes, not a promise."; }

        protected override string Ready()
        {
            if (Missing(ToolFolder.GpuTool) != null) return Missing(ToolFolder.GpuTool);
            if (!Pc.HasNvidia) return "It needs an NVIDIA card, because that's the only kind whose temperature this can watch.";
            // Without NVIDIA's own tool it can still go by Windows' temperature, but only if there's no doubt which card that is.
            var cards = Pc.Cards.Where(c => c.Name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (Pc.Nvidia == null && cards.Count > 1) return "You have more than one NVIDIA card, and NVIDIA's own tool didn't say which is which. A fresh driver usually fixes that.";
            heatNow = new CardHeat(Win, Pc.Nvidia);
            var heat = heatNow.Read("NVIDIA");
            try { var left = Pc.Nvidia == null ? null : Nvidia.Ask(Win, Pc.Nvidia, "temperature.gpu.tlimit"); Live.Limit = Rated.Limit(heat, left == null ? -1 : Nvidia.Number(left[0])); } catch { }
            if (heat == 0) return "Your card didn't share its temperature, so nothing could watch the heat." + heatNow.Said;
            var free = -1;
            try { var said = Pc.Nvidia == null ? null : Nvidia.Ask(Win, Pc.Nvidia, "memory.free"); if (said != null) free = Nvidia.Number(said[0]); } catch { }
            // Without that number it goes by the size of the card, and leaves a lot more of it alone.
            Pc.GpuFree = free >= 0 ? free * Text.MB : 0.6 * (Pc.Nvidia != null && Pc.Nvidia.Bytes > 0 ? Pc.Nvidia.Bytes : cards.Select(c => c.Bytes).DefaultIfEmpty(0).Max());
            if (heat >= Settings.GpuLimit - 10) return "Your card is already at " + heat + " C. Let it cool down, then run this again.";
            return Pc.GpuFree < 2 * Text.GB ? "Your card's memory is almost full. Close your games and programs, then run this again." : null;
        }

        protected override void Run() { Live.Result = Tools.Use(ToolFolder.GpuTool, Work, Outcome.Changed); }

        Outcome Work(string path)
        {
            var bytes = (long)(Pc.GpuFree - 700 * Text.MB);   // leaves some of the card's memory for Windows
            var clock = Stopwatch.StartNew();
            int blind = 0, told = 0;
            var speed = new CardClock(Win, Pc.Nvidia);
            // The program numbers the cards itself, with the highest bus first. Every start checks that it really took the right one.
            var number = Pc.Nvidia == null ? 1 : 1 + Pc.NvidiaCards.Count(c => c.BusNumber > Pc.Nvidia.BusNumber);
            var others = Enumerable.Range(1, 6).Where(n => n != number).ToList();
            if (Pc.Nvidia != null) Live.Say("The card to test is " + Pc.Nvidia.Label + ".");
            var next10 = 0.0;
            Pc.CardSlowed = Slowed.No;
            // Ending by itself before the first round usually means not enough free memory, so it tries again with less.
            for (var tries = 1; tries <= 3; tries++, bytes = (long)(bytes * 0.7))
            {
                Live.Detail = "";
                Live.Say("Starting " + ToolFolder.GpuTool + " with " + Text.Size(bytes) + " of your card's memory.");
                using (var tool = new RunningTool(path, number + " " + bytes.ToString(CultureInfo.InvariantCulture), Notes))
                {
                    bool ended = false, wrong = false;
                    var rounds = 0;
                    var restUntil = 0.0;
                    var held = false;
                    var ignored = tool.Process.StandardError.ReadToEndAsync();
                    var next = tool.Process.StandardOutput.ReadLineAsync();
                    while (true)
                    {
                        // What the program has said since the last look.
                        while (!ended && next.IsCompleted)
                        {
                            var text = next.Result;
                            if (text == null) { ended = true; continue; }
                            Live.Say(text);
                            if (Regex.IsMatch(text, "Error found|ERRORS FOUND", RegexOptions.IgnoreCase)) { Live.Detail = text.Trim(); return Outcome.Mistakes; }
                            if (IsOther(text, Pc.Nvidia)) { wrong = true; break; }
                            var passed = Regex.Match(text, @"Passed .*checked:\s*([\d.]+)\s*GB");
                            if (passed.Success && ++rounds == RestAfter) restUntil = clock.Elapsed.TotalSeconds + Settings.GpuRest;
                            if (passed.Success) Live.Checked += double.Parse(passed.Groups[1].Value, CultureInfo.InvariantCulture) * Text.GB;
                            else if (text.Contains("Runtime error")) Live.Detail = text.Trim();
                            next = tool.Process.StandardOutput.ReadLineAsync();
                        }
                        if (Live.Stop) return Outcome.Stopped;
                        if (ended || wrong) break;
                        if (clock.Elapsed.TotalSeconds >= Seconds) return Live.Checked > 0 ? Outcome.Passed : Outcome.Unclear;
                        Live.Part = clock.Elapsed.TotalSeconds / Seconds;
                        var heat = heatNow.Read("NVIDIA");
                        if (heat > 0)
                        {
                            blind = 0;
                            Live.Heat = heat;
                            Live.Draw(heat);
                            Live.Hottest = Math.Max(Live.Hottest, heat);
                            if (heat >= Settings.GpuLimit) return Outcome.Hot;
                        }
                        // No temperature three times in a row means nobody is watching the heat, so it stops.
                        else if (++blind >= 3) return Outcome.NoTemperature;
                        // The first part only fills the memory. The speed counts from when it really works.
                        var resting = clock.Elapsed.TotalSeconds < restUntil;
                        if (resting && !Live.Resting) Live.Say("The program lets the card rest for a few seconds. That's part of the test.");
                        Live.Resting = resting;
                        // Each speed waits one look before it counts, in case the rest had already begun when it was read.
                        if (resting) { Live.Clock = 0; held = false; }
                        else if (held)
                        {
                            Live.Clock = speed.Mhz;
                            Live.ClockHigh = Math.Max(Live.ClockHigh, speed.Mhz);
                            Live.ClockLow = Live.ClockLow > 0 ? Math.Min(Live.ClockLow, speed.Mhz) : speed.Mhz;
                            Live.AddSpeed(speed.Mhz);
                            Live.Looks++;
                            if (speed.Hot && ++Live.HotLooks == 2)   // one can be a blip
                            {
                                Live.Slowed = Pc.CardSlowed = Slowed.Heat;
                                Live.Say("Your card is too hot, so it slows itself down. The test goes on, and your tune-up path will say what to check.");
                            }
                        }
                        held = !resting && rounds > 0 && speed.Read();
                        if (clock.Elapsed.TotalSeconds >= next10 || Math.Abs(heat - told) >= 5 && heat > 0)
                        {
                            next10 = clock.Elapsed.TotalSeconds + 10;
                            if (heat > 0) told = heat;
                            Live.Say((heat > 0 ? heat + " C" : "no temperature") + (Live.Clock > 0 ? ", " + Live.Clock + " MHz" + (speed.Hot ? ", TOO HOT, SLOWING DOWN" : "") : ""));
                        }
                        Live.Mark(20, (heat > 0 ? heat + " C" : "no temperature") + (resting ? " rest" : Live.Clock > 0 ? " " + Live.Clock + " MHz" + (speed.Hot ? " HOT" : "") : ""));
                        for (var i = 0; i < 15 && !Live.Stop; i++) Thread.Sleep(100);
                    }
                    if (wrong)
                    {
                        Live.Checked = 0;   // that was the other card
                        if (others.Count == 0) return Outcome.OtherCard;
                        number = others[0];
                        others.RemoveAt(0);
                        Live.Say("That's another card, so it tries the next one.");
                        tries--;
                        bytes = (long)(bytes / 0.7);
                        continue;
                    }
                }
                if (Live.Checked > 0) return Outcome.Crashed;
            }
            // It ran out of numbers to try, or it never got going.
            return others.Count < 5 ? Outcome.OtherCard : Outcome.Unclear;
        }

        /// <summary>
        /// After its 12th round the program sleeps for 15 seconds, on purpose, to see how the card takes a sudden rest while it's hot.
        /// It doesn't say so. The slow speed in that time isn't the card's fault, so it doesn't count.
        /// </summary>
        const int RestAfter = 12;

        /// <summary>The program says which card it took, like "test of 1: Bus=0x01:00 DevId=0x2786   12GB NVIDIA GeForce RTX 4070".</summary>
        public static bool IsOther(string line, NvidiaCard wanted)
        {
            var card = Regex.Match(line, @" test of \d+: Bus=0x([0-9A-Fa-f]{2}):[0-9A-Fa-f]{2} .*\d+GB (.+)$");
            if (!card.Success) return false;
            return card.Groups[2].Value.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0 || wanted != null && int.Parse(card.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture) != wanted.BusNumber;
        }
    }

    /// <summary>
    /// Processor: FIRESTARTER does math on every core, and each core's answers are compared with its neighbor's.
    /// Windows won't tell a normal program how hot the processor is. So this keeps the
    /// load medium and watches the speed instead. A processor that gets too hot slows itself down, and when Windows says so, the test ends.
    /// </summary>
    class CpuTest : HardwareTest
    {
        public CpuTest(IWindows win, Pc pc, ToolFolder tools, string notes) : base(win, pc, tools, notes)
        {
            Key = "cpu"; Name = Short = "Processor"; Hint = "Gets warm, a bit harder than a game"; Picked = false;
            Line = "Does math on every core"; Maker = "FIRESTARTER"; Home = "https://github.com/tud-zih-energy/FIRESTARTER";
            Uses = "This runs **" + ToolFolder.CpuTool + "**, an open source program. You can follow along below.";
            Does = "Math on every core at once, a bit harder than a game, where the cores check each other's answers. A short warm-up, then one steady run without a break, like a game that's busy with its world.";
            Feel = "Your processor gets warm. A PC with weak cooling or a shaky overclock can still freeze or restart.";
            SkipIf = "your PC runs hot, has been restarting by itself, or your overclock isn't stable.";
        }

        public override int Seconds { get { return Settings.CpuWarmUp + Settings.CpuSeconds * Times; } }

        protected override string PassedMeaning()
        {
            return "No mistakes in " + Text.Clock(Live.Steady) + " minutes without a break." + (Live.Fast > 0 ? " Its speed was " + Speeds() + "." + (Live.Fast > 100 ? " Above 100% is boost, and that's normal." : "") : "") + " This is a medium test, so it can miss a problem that only shows at full power.";
        }

        protected override string Ready() { return Missing(ToolFolder.CpuTool) ?? ((Pc.Threads > 0 ? Pc.Threads : Environment.ProcessorCount) < 2 ? "It needs a processor with at least 2 threads." : null); }

        protected override void Run() { Live.Result = Tools.Use(ToolFolder.CpuTool, Work, Outcome.Changed); Pc.CpuSlowed = Live.Slowed; }

        /// <summary>
        /// The program's SSE2 routine. It keeps every core busy, but leaves out the wide AVX math that makes stress tests draw so much power.
        /// Every 64-bit processor can do it. 14 is for one thread per core, 15 for two.
        /// </summary>
        public static string Routine(Pc pc) { return pc.Threads > pc.Cores ? " -i 15" : " -i 14"; }

        bool skipNext;
        /// <summary>
        /// The program asks "wmic", an old Windows tool, for the processor's name. Newer versions of Windows don't have it, and then
        /// Windows complains in two lines. The program only prints that name, so this says it in plain words once.
        /// </summary>
        public string NoWmic(string line)
        {
            if (line.IndexOf("wmic", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                skipNext = true;
                if (toldWmic) return "";
                toldWmic = true;
                return "It looked for the processor's name with wmic, an old tool that newer Windows doesn't have. That's fine, the test doesn't need it.";
            }
            var second = skipNext && !Regex.IsMatch(line, "error|mismatch|warn|fail", RegexOptions.IgnoreCase);
            skipNext = false;
            return second ? "" : line;
        }
        bool toldWmic;

        const string Zones = "Win32_PerfFormattedData_Counters_ThermalZoneInformation", ZoneFacts = "Temperature, PercentPassiveLimit, ThrottleReasons";

        Outcome Work(string path)
        {
            double done = 0;
            var began = Win.Now;
            Pc.CpuSlowed = Slowed.No;
            Live.Base = Pc.BaseMhz;
            if (Live.Base > 0) Live.Say("Its base speed is " + PcCheck.Ghz(Live.Base) + ". That's the 100% below, and boosting goes above it.");
            int low = 0, cool = 0, held = 0;
            // If Windows already says so while nothing runs, that says nothing about this test.
            var always = false;
            try { always = Win.Ask(Zones, ZoneFacts).Any(IsHeldBack); } catch { }
            if (always) Live.Say("Windows said this PC was held back by heat before the test even began, so that sign can't be used here. The speed still is.");
            foreach (var steady in new[] { false, true })
            {
                var seconds = steady ? Live.Goal : Settings.CpuWarmUp;
                using (var tool = new RunningTool(path, "-t " + seconds + " --error-detection -r" + Routine(Pc), Notes))
                {
                    Live.Say((steady ? "One steady run: " : "Warming up: ") + ToolFolder.CpuTool + " for " + seconds + " seconds.");
                    string said = "", alarm = "";
                    tool.Process.OutputDataReceived += (s, e) => { if (e.Data != null) said += e.Data + "\n"; };
                    tool.Process.ErrorDataReceived += (s, e) => { if (e.Data != null) { alarm += e.Data + "\n"; Live.Say(NoWmic(e.Data)); } };
                    tool.Process.BeginOutputReadLine();
                    tool.Process.BeginErrorReadLine();
                    var clock = Stopwatch.StartNew();
                    var speeds = new List<int>();
                    var next5 = 0.0;
                    while (!tool.Process.WaitForExit(500))
                    {
                        Live.Part = (done + Math.Min(seconds, clock.Elapsed.TotalSeconds)) / Seconds;
                        if (steady) Live.Steady = Math.Max(1, (int)Math.Min(seconds, clock.Elapsed.TotalSeconds));
                        if (Live.Stop) return Outcome.Stopped;
                        // The program ends by itself. If it doesn't, something is off.
                        if (clock.Elapsed.TotalSeconds > seconds + 30) return Outcome.Unclear;
                        int speed = 0, zone = 0;
                        try { speed = (int)Win.Ask("Win32_PerfFormattedData_Counters_ProcessorInformation", "PercentProcessorPerformance", "Name='_Total'")[0].Number("PercentProcessorPerformance"); } catch { }
                        try
                        {
                            var zones = Win.Ask(Zones, ZoneFacts);
                            // One look can be a hiccup. A few in a row aren't, and then it's done.
                            held = !always && zones.Any(IsHeldBack) ? held + 1 : 0;
                            if (held >= 3)
                            {
                                Live.Slowed = Slowed.Heat;
                                Live.Say("Windows says your PC is too hot and slows itself down, so the test ends here. Your tune-up path will say what to check.");
                                return Outcome.Hot;
                            }
                            zone = (int)zones.Max(z => z.Number("Temperature")) - 273;
                        }
                        catch { }
                        if (speed > 0 && clock.Elapsed.TotalSeconds >= next5)
                        {
                            next5 = clock.Elapsed.TotalSeconds + 5;
                            Live.Say("Speed " + speed + "%" + (Live.Base > 0 ? ", about " + PcCheck.Ghz(Live.Base * speed / 100.0) : ""));
                        }
                        if (speed > 0) speeds.Add(speed);
                        if (speed > 0)
                        {
                            // 100 is the base speed. Boosting goes above it.
                            Live.Fast = Math.Max(Live.Fast, speed);
                            Live.Slow = Live.Slow > 0 ? Math.Min(Live.Slow, speed) : speed;
                            Live.Now = speed;
                            Live.Draw(speed);
                            Live.AddSpeed(speed);
                            Live.Mark(10, speed + "%" + (zone > cool + 3 && cool > 0 ? " " + zone + " C" : ""));
                            low = speed < 80 ? low + 1 : 0;
                            if (low >= 5) return Outcome.Slow;
                        }
                        // Some PCs do share a temperature. Many always say the same number, so it only counts if it went up.
                        if (zone > 0)
                        {
                            if (cool == 0) cool = zone;
                            if (zone >= 95 && zone >= cool + 5) return Outcome.Hot;
                        }
                        for (var i = 0; i < 5 && !Live.Stop; i++) Thread.Sleep(100);
                    }
                    tool.Process.WaitForExit();   // until the last line is in
                    if (Live.Slowed == Slowed.No && LostSpeed(speeds))
                    {
                        Live.Slowed = Slowed.Maybe;
                        Live.Say("It lost speed along the way. That's heat or a power limit.");
                    }
                    if (alarm.Contains("Data mismatch")) return Outcome.Mistakes;
                    if (!Regex.IsMatch(said, "total iterations: [1-9]"))
                    {
                        // 0 and 1 are its own exit codes. Anything else means Windows had to end it.
                        var code = tool.Process.ExitCode;
                        Live.Detail = "exit code " + code;
                        return code == 0 || code == 1 ? Outcome.Unclear : Outcome.Crashed;
                    }
                    var math = Regex.Match(said, @"floating point performance: ([\d.]+) GFLOPS");
                    Live.Say((steady ? "No mistakes in the whole run." : "No mistakes in the warm-up.") + (math.Success ? " It did " + Math.Round(double.Parse(math.Groups[1].Value, CultureInfo.InvariantCulture)) + " billion sums a second." : ""));
                }
                done += seconds;
                Live.Part = done / Seconds;
                if (steady) Live.Steady = seconds;
                if (Live.Stop) return Outcome.Stopped;
            }
            // Windows writes it down when the PC itself holds the processor back.
            try { if (Live.Slowed == Slowed.No && Win.Records("System", "Microsoft-Windows-Kernel-Processor-Power", new[] { 37 }, null).Any(r => r.When >= began)) Live.Slowed = Slowed.Maybe; } catch { }
            return Outcome.Passed;
        }

        /// <summary>Windows' own words for it: 100% means not held back, and the first bit of the reasons is heat.</summary>
        public static bool IsHeldBack(Row zone) { return zone.Number("PercentPassiveLimit") < 100 && ((long)zone.Number("ThrottleReasons") & 1) != 0; }

        /// <summary>Compares the first seconds of a run with the last ones. A few percent is normal, so that doesn't count.</summary>
        public static bool LostSpeed(List<int> speeds)
        {
            if (speeds.Count < 12) return false;   // a short run says nothing
            return speeds.Skip(speeds.Count - 4).Average() < 0.88 * speeds.Skip(1).Take(4).Average();
        }
    }

    /// <summary>
    /// A small note that says which test is running. It's removed when the test ends. If the PC restarts halfway,
    /// the note is still there next time, and that is a clue too.
    /// </summary>
    class TestNote
    {
        public readonly string Folder;
        readonly string path;
        /// <summary>The test that got cut off last time, or null.</summary>
        public string CutKey, CutWhen;

        public TestNote(string folder)
        {
            Folder = folder;
            path = Path.Combine(folder, "running.txt");
            try
            {
                var found = Regex.Match(File.ReadAllText(path), @"^(slot|gpu|ram|cpu) (\d{4}-\d\d-\d\d \d\d:\d\d)$");
                if (found.Success) { CutKey = found.Groups[1].Value; CutWhen = found.Groups[2].Value; }
            }
            catch { }
        }

        public void Save(string key)
        {
            var bytes = Encoding.ASCII.GetBytes(key + " " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            try
            {
                Directory.CreateDirectory(Folder);
                // True means it really reaches the drive now, not a few seconds later.
                using (var file = File.Create(path)) { file.Write(bytes, 0, bytes.Length); file.Flush(true); }
            }
            catch { }   // the test works without it
        }

        /// <summary>Removes only the two files a test can leave, and then the folder if nothing else is in it.</summary>
        public void Remove()
        {
            try
            {
                foreach (var name in new[] { "running.txt", "memtest_vulkan.log" }) File.Delete(Path.Combine(Folder, name));
                Directory.Delete(Folder);
            }
            catch { }
        }
    }
}

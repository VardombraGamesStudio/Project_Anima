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
    enum Outcome { None, Skipped, Passed, Mistakes, Crashed, Hot, Slow, Stopped, NoTemperature, OtherCard, Unclear, Changed }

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
        public int Fast, Slow, Bursts;      // processor speed in % of what's on the box
        public string Detail = "";
        public string Slot = "";            // how many lanes the graphics card used while it worked
    }

    abstract class HardwareTest
    {
        public string Key = "", Name = "", Short = "", Hint = "", Does = "", Feel = "", SkipIf = "";
        public bool Picked;
        /// <summary>Set when it can't run on this PC, or not right now.</summary>
        public string Reason = "";
        public Outcome Result = Outcome.Skipped;
        public Live Live = new Live();

        protected readonly IWindows Win;
        protected readonly Pc Pc;
        protected readonly ToolFolder Tools;
        /// <summary>Where a test program may write its own notes.</summary>
        protected readonly string Notes;

        protected HardwareTest(IWindows win, Pc pc, ToolFolder tools, string notes) { Win = win; Pc = pc; Tools = tools; Notes = notes; }

        public abstract int Seconds { get; }
        public string Minutes { get { return Math.Round(Seconds / 60.0) + " min"; } }
        /// <summary>Why it can't run on this PC, or null if it can.</summary>
        protected abstract string Ready();
        protected abstract void Run();

        const string Gone = "Its program is missing. Virus protection may have removed it. Don't turn yours off, just tell the dev.";
        protected string Missing(string tool) { return Tools.Check(tool) == FileState.Missing ? Gone : null; }

        public void Start()
        {
            Live = new Live();
            Reason = "";
            if (Pc.Laptop && Win.PowerPlug() == "Offline") Reason = "Your laptop is on battery. Plug it in, then run this again.";
            if (Reason == "") try { Reason = Ready() ?? ""; } catch { Reason = "Windows didn't share what this test needs to know."; }
            if (Reason != "") { Result = Outcome.None; return; }
            try { Run(); }
            catch { if (Live.Result == Outcome.None) { Live.Result = Outcome.Unclear; Live.Detail = "could not be started"; } }
            Result = Live.Result == Outcome.None ? Outcome.Unclear : Live.Result;
        }

        public static List<HardwareTest> All(IWindows win, Pc pc, ToolFolder tools, string notes)
        {
            return new List<HardwareTest> { new GpuTest(win, pc, tools, notes), new RamTest(win, pc, tools, notes), new CpuTest(win, pc, tools, notes) };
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
                default: return "DIDN'T FINISH";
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
            var hottest = Live.Hottest > 0 ? " Hottest it got: " + Live.Hottest + " C." : "";
            switch (Result)
            {
                case Outcome.Passed: return PassedMeaning() + hottest;
                case Outcome.Mistakes: return "That shouldn't happen, not even once. Your tune-up path says what to do." + hottest;
                case Outcome.Crashed: return "The test program was ended by Windows or your driver. That can mean the part isn't stable. Your tune-up path says what to do." + hottest;
                case Outcome.Hot: return "It got too warm, so it stopped. Nothing is broken. Your tune-up path says how to cool it down." + hottest;
                case Outcome.Slow: return "It dropped below 80% of the speed on the box, usually because of heat or a power limit. Your tune-up path says what to do.";
                case Outcome.Stopped: return "No mistakes up to that point." + hottest;
                case Outcome.Skipped: return "You skipped this one. That's fine.";
                case Outcome.None: return Reason;
                case Outcome.NoTemperature: return "Your card stopped sharing its temperature, so nothing could watch the heat.";
                case Outcome.OtherCard: return "The test picked a different card than the one whose temperature it can watch.";
                case Outcome.Changed: return "The test files aren't the ones that came with this. Install it again with a fresh copy from the dev.";
                default: return "It couldn't run properly here. That doesn't say anything bad about your PC.";
            }
        }

        /// <summary>The result as one plain line for the report.</summary>
        public string ReportLine()
        {
            var facts = new List<string>();
            if (Live.Checked > 0) facts.Add(Text.Size(Live.Checked) + " checked");
            if (Live.Held > 0) facts.Add(Text.Size(Live.Held) + " of memory used");
            if (Live.Hottest > 0) facts.Add("hottest " + Live.Hottest + " C");
            if (Live.Slot != "") facts.Add("card slot: " + Live.Slot);
            if (Live.Bursts > 0) facts.Add(Live.Bursts + " of " + Settings.CpuRounds.Length + " bursts done");
            if (Live.Fast > 0) facts.Add("speed " + Live.Slow + "% to " + Live.Fast + "%");
            if (Live.Detail != "") facts.Add("it said: " + Live.Detail);
            if (Result == Outcome.None) facts.Add(Reason);
            return Text.Clean(Name + ": " + Word(Result) + (facts.Count > 0 ? " - " + string.Join(", ", facts) : ""), 300);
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
            Key = "gpu"; Name = "Graphics card memory"; Short = "Graphics card"; Hint = "Fans get loud"; Picked = true;
            Does = "Fills your graphics card's memory with patterns and checks that they come back exactly the same. A card that gets one wrong can crash any game, with odd colors, black screens or freezes.";
            Feel = "Your card works at full power, so its fans get loud and your screen may stutter. It stops if the card reaches " + Settings.GpuLimit + " C.";
            SkipIf = "your card already crashes, shows odd colors, or you know it's failing.";
        }

        public override int Seconds { get { return Settings.GpuSeconds; } }
        protected override string PassedMeaning() { return "No mistakes in " + Math.Round(Live.Checked / Text.GB) + " GB of checks."; }

        protected override string Ready()
        {
            if (Missing(ToolFolder.GpuTool) != null) return Missing(ToolFolder.GpuTool);
            if (!Regex.IsMatch(Pc.CardNames, "NVIDIA", RegexOptions.IgnoreCase)) return "It needs an NVIDIA card, because that's the only kind whose temperature this can watch.";
            heatNow = new CardHeat(Win);
            var heat = heatNow.Read("NVIDIA");
            if (heat == 0) return "Your card didn't share its temperature, so nothing could watch the heat." + heatNow.Said;
            var text = "";
            try { text = Win.Run("nvidia-smi.exe", "--id=0 --query-gpu=memory.free --format=csv,noheader,nounits"); } catch { }
            var found = Regex.Match(text, @"^\s*(\d{1,7})\s*$");
            // Without that number it goes by the size of the card, and leaves a lot more of it alone.
            Pc.GpuFree = found.Success ? long.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture) * Text.MB
                : 0.6 * Pc.Cards.Where(c => c.Name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0).Select(c => c.Bytes).DefaultIfEmpty(0).Max();
            if (heat >= Settings.GpuLimit - 10) return "Your card is already at " + heat + " C. Let it cool down, then run this again.";
            return Pc.GpuFree < 2 * Text.GB ? "Your card's memory is almost full. Close your games and programs, then run this again." : null;
        }

        protected override void Run() { Live.Result = Tools.Use(ToolFolder.GpuTool, Work, Outcome.Changed); }

        Outcome Work(string path)
        {
            var bytes = (long)(Pc.GpuFree - 700 * Text.MB);   // leaves some of the card's memory for Windows
            var clock = Stopwatch.StartNew();
            var blind = 0;
            // Ending by itself before the first round usually means not enough free memory, so it tries again with less.
            for (var tries = 1; tries <= 3; tries++, bytes = (long)(bytes * 0.7))
            {
                Live.Detail = "";
                using (var tool = new RunningTool(path, "1 " + bytes.ToString(CultureInfo.InvariantCulture), Notes))
                {
                    var ended = false;
                    var ignored = tool.Process.StandardError.ReadToEndAsync();
                    var next = tool.Process.StandardOutput.ReadLineAsync();
                    while (true)
                    {
                        // What the program has said since the last look.
                        while (!ended && next.IsCompleted)
                        {
                            var text = next.Result;
                            if (text == null) { ended = true; continue; }
                            if (Regex.IsMatch(text, "Error found|ERRORS FOUND", RegexOptions.IgnoreCase)) { Live.Detail = text.Trim(); return Outcome.Mistakes; }
                            var card = Regex.Match(text, @" test of \d+: .*\d+GB (.+)$");
                            if (card.Success && card.Groups[1].Value.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0) return Outcome.OtherCard;
                            var passed = Regex.Match(text, @"Passed .*checked:\s*([\d.]+)\s*GB");
                            if (passed.Success) Live.Checked += double.Parse(passed.Groups[1].Value, CultureInfo.InvariantCulture) * Text.GB;
                            else if (text.Contains("Runtime error")) Live.Detail = text.Trim();
                            next = tool.Process.StandardOutput.ReadLineAsync();
                        }
                        if (Live.Stop) return Outcome.Stopped;
                        if (ended) break;
                        if (clock.Elapsed.TotalSeconds >= Seconds) return Live.Checked > 0 ? Outcome.Passed : Outcome.Unclear;
                        Live.Part = clock.Elapsed.TotalSeconds / Seconds;
                        var heat = heatNow.Read("NVIDIA");
                        if (heat > 0)
                        {
                            blind = 0;
                            Live.Heat = heat;
                            Live.Hottest = Math.Max(Live.Hottest, heat);
                            if (heat >= Settings.GpuLimit) return Outcome.Hot;
                        }
                        // No temperature three times in a row means nobody is watching the heat, so it stops.
                        else if (++blind >= 3) return Outcome.NoTemperature;
                        // Once, when the card has had time to wake up.
                        if (Live.Slot == "" && Live.Checked > 0) try { Live.Slot = PcCheck.ReadSlot(Win, Pc); } catch { Live.Slot = "could not be read"; }
                        for (var i = 0; i < 15 && !Live.Stop; i++) Thread.Sleep(100);
                    }
                }
                if (Live.Checked > 0) return Outcome.Crashed;
            }
            return Outcome.Unclear;
        }
    }

    /// <summary>
    /// Memory: fills most of your free RAM with random data, reads it back and compares fingerprints.
    /// It's all right here, no other program is used.
    /// </summary>
    class RamTest : HardwareTest
    {
        const int Block = 32 * 1024 * 1024;

        public RamTest(IWindows win, Pc pc, ToolFolder tools, string notes) : base(win, pc, tools, notes)
        {
            Key = "ram"; Name = "Memory (RAM)"; Short = "Memory"; Hint = "PC may feel slow"; Picked = true;
            Does = "Fills most of your free memory with random data and checks that it comes back exactly the same. Bad memory causes random crashes and blue screens that look like the game's fault.";
            Feel = "Your PC may feel slow while it runs. This is the lightest test of the three.";
            SkipIf = "you have something open that you can't save.";
        }

        public override int Seconds { get { return Settings.RamSeconds; } }

        protected override string PassedMeaning()
        {
            return "No mistakes. It used " + Text.Size(Live.Held) + " of your memory and checked " + Text.Size(Live.Checked) + " in total. It's a quick look, so it can miss a small problem.";
        }

        protected override string Ready()
        {
            Pc.RamFree = Win.Ask("Win32_OperatingSystem", "FreePhysicalMemory")[0].Number("FreePhysicalMemory") * 1024;
            return Pc.RamFree < 3 * Text.GB ? "Not enough memory is free. Close some programs, then run this again." : null;
        }

        protected override void Run()
        {
            // Always leaves at least 2.5 GB for Windows and everything else.
            var use = Math.Min(Pc.RamFree * Settings.RamShare, Pc.RamFree - 2.5 * Text.GB);
            var threads = (int)Math.Max(1, Math.Min(16, Math.Min(Environment.ProcessorCount, Math.Floor(use / (128 * Text.MB)))));
            var blocks = (int)Math.Max(1, Math.Floor(use / threads / Block) - 1);
            var clock = Stopwatch.StartNew();
            var wrong = 0;
            var gate = new object();
            var workers = Enumerable.Range(0, threads).Select(i => new Thread(() =>
            {
                double held = 0, done = 0;
                try { if (!Check(blocks, clock, ref held, ref done)) { Interlocked.Increment(ref wrong); Live.Stop = true; } }
                catch (OutOfMemoryException) { }
                lock (gate) { Live.Held += held; Live.Checked += done; }
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }).ToList();
            workers.ForEach(w => w.Start());
            while (workers.Any(w => w.IsAlive))
            {
                Live.Part = clock.Elapsed.TotalSeconds / Seconds;
                Thread.Sleep(100);
            }
            var stopped = Live.Stop;
            GC.Collect();   // gives the memory back
            Live.Result = wrong > 0 ? Outcome.Mistakes : stopped ? Outcome.Stopped : Live.Checked > 0 ? Outcome.Passed : Outcome.Unclear;
        }

#if NETFRAMEWORK
        static SHA256 FastSha() { return new SHA256Cng(); }   // Windows' own, much faster than the one inside .NET
#else
        static SHA256 FastSha() { return SHA256.Create(); }
#endif

        /// <summary>One of these runs per processor thread. False means something came back different.</summary>
        bool Check(int count, Stopwatch clock, ref double held, ref double done)
        {
            var memory = new List<byte[]>();
            try { for (var i = 0; i < count && !Live.Stop; i++) memory.Add(new byte[Block]); }
            catch (OutOfMemoryException) { }   // then it checks what it did get
            held = (double)Block * memory.Count;
            var pattern = new byte[Block];
            using (var random = RandomNumberGenerator.Create())
            using (var sha = FastSha())
                while (memory.Count > 0 && !Live.Stop && clock.Elapsed.TotalSeconds < Seconds)
                {
                    random.GetBytes(pattern);
                    var want = sha.ComputeHash(pattern);
                    // Every block gets the same data, but starting at a different place, so mixed-up blocks are caught too.
                    for (var i = 0; i < memory.Count && !Live.Stop; i++)
                    {
                        var shift = 4096 * (i + 1) + 64;
                        Buffer.BlockCopy(pattern, shift, memory[i], 0, Block - shift);
                        Buffer.BlockCopy(pattern, 0, memory[i], Block - shift, shift);
                    }
                    for (var i = 0; i < memory.Count && !Live.Stop && (done == 0 || clock.Elapsed.TotalSeconds < Seconds); i++)
                    {
                        var shift = 4096 * (i + 1) + 64;
                        sha.Initialize();
                        sha.TransformBlock(memory[i], Block - shift, shift, null, 0);
                        sha.TransformFinalBlock(memory[i], 0, Block - shift);
                        done += Block;
                        if (!sha.Hash.SequenceEqual(want)) return false;
                    }
                }
            return true;
        }
    }

    /// <summary>
    /// Processor: FIRESTARTER does heavy math on every core, and each core's answers are compared with its neighbor's.
    /// Windows won't tell a normal program how hot the processor is. So this runs in short bursts with rests, and
    /// watches the speed instead. A processor that gets too hot slows itself down.
    /// </summary>
    class CpuTest : HardwareTest
    {
        public CpuTest(IWindows win, Pc pc, ToolFolder tools, string notes) : base(win, pc, tools, notes)
        {
            Key = "cpu"; Name = Short = "Processor"; Hint = "The hot one. Skip it if you overclock"; Picked = false;
            Does = "Hard math on every core, harder than any game, where the cores check each other's answers. It runs in four short bursts with a rest after each one.";
            Feel = "This is the heaviest test. Your processor gets hot and loud. A PC with weak cooling or a shaky overclock can freeze or restart.";
            SkipIf = "your PC is overclocked, runs hot, or has been restarting by itself.";
        }

        public override int Seconds { get { return Settings.CpuRounds.Sum() + Settings.CpuRest * (Settings.CpuRounds.Length - 1); } }

        protected override string PassedMeaning()
        {
            return "No mistakes in " + Live.Bursts + " bursts." + (Live.Fast > 0 ? " Its speed went from " + Live.Fast + "% down to " + Live.Slow + "% of what's on the box." : "");
        }

        protected override string Ready() { return Missing(ToolFolder.CpuTool) ?? (Pc.Threads < 2 ? "It needs a processor with at least 2 threads." : null); }

        protected override void Run() { Live.Result = Tools.Use(ToolFolder.CpuTool, Work, Outcome.Changed); }

        /// <summary>Picks a routine that suits this kind of processor and keeps memory use small, about 100 MB per thread.</summary>
        public static string Routine(Pc pc)
        {
            var both = pc.Threads > pc.Cores;
            Func<string, bool> cpu = p => Regex.IsMatch(pc.Cpu, p, RegexOptions.IgnoreCase);
            // Processors from before 2013 can't do either one, so the program picks for them.
            if (cpu(@"i[3579]-[23]?\d{3}\w?\b")) return "";
            if (cpu("AMD Ryzen")) return both ? " -i 22" : " -i 21";
            return cpu("Intel.*(i[3579]-|Ultra)") ? (both ? " -i 3" : " -i 2") : "";
        }

        Outcome Work(string path)
        {
            double done = 0, total = Settings.CpuRounds.Sum();
            int low = 0, cool = 0;
            foreach (var seconds in Settings.CpuRounds)
            {
                using (var tool = new RunningTool(path, "-t " + seconds + " --error-detection -r" + Routine(Pc), Notes))
                {
                    var said = tool.Process.StandardOutput.ReadToEndAsync();
                    var alarm = tool.Process.StandardError.ReadToEndAsync();
                    var clock = Stopwatch.StartNew();
                    while (!tool.Process.WaitForExit(500))
                    {
                        Live.Part = (done + Math.Min(seconds, clock.Elapsed.TotalSeconds)) / total;
                        if (Live.Stop) return Outcome.Stopped;
                        // The program ends by itself. If it doesn't, something is off.
                        if (clock.Elapsed.TotalSeconds > seconds + 30) return Outcome.Unclear;
                        int speed = 0, zone = 0;
                        try { speed = (int)Win.Ask("Win32_PerfFormattedData_Counters_ProcessorInformation", "PercentProcessorPerformance", "Name='_Total'")[0].Number("PercentProcessorPerformance"); } catch { }
                        try { zone = (int)Win.Ask("Win32_PerfFormattedData_Counters_ThermalZoneInformation", "Temperature").Max(z => z.Number("Temperature")) - 273; } catch { }
                        if (speed > 0)
                        {
                            // 100 is the speed on the box. Boosting goes above it.
                            Live.Fast = Math.Max(Live.Fast, speed);
                            Live.Slow = Live.Slow > 0 ? Math.Min(Live.Slow, speed) : speed;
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
                    if (alarm.Result.Contains("Data mismatch")) return Outcome.Mistakes;
                    if (!Regex.IsMatch(said.Result, "total iterations: [1-9]"))
                    {
                        // 0 and 1 are its own exit codes. Anything else means Windows had to end it.
                        var code = tool.Process.ExitCode;
                        Live.Detail = "exit code " + code;
                        return code == 0 || code == 1 ? Outcome.Unclear : Outcome.Crashed;
                    }
                }
                done += seconds;
                Live.Part = done / total;
                Live.Bursts++;
                if (done >= total) break;
                Live.Resting = true;
                for (var i = 0; i < Settings.CpuRest * 10 && !Live.Stop; i++) Thread.Sleep(100);
                Live.Resting = false;
                if (Live.Stop) return Outcome.Stopped;
            }
            return Outcome.Passed;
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
                var found = Regex.Match(File.ReadAllText(path), @"^(gpu|ram|cpu) (\d{4}-\d\d-\d\d \d\d:\d\d)$");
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

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AnimaTools
{
    /// <summary>Stands in for the file that the real build makes by itself.</summary>
    static class Built { public const string Date = "2026-12-24 04:00 UTC", Updates = "maker/tool", SitePrint = ""; }

    /// <summary>Every check here is one plain sentence and yes or no.</summary>
    static class Checks
    {
        static int good, bad;
        static void Is(string what, bool right) { if (right) good++; else { bad++; Console.WriteLine("WRONG: " + what); } }
        static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
        static readonly DateTime Today = new DateTime(2026, 12, 24);
        static readonly string Sha64 = new string('a', 64);

        /// <summary>All of them, or only the ones named after "--", like: dotnet run --project Tests -- Slot Memory.</summary>
        public static int Run(string[] only)
        {
            foreach (var group in new Action[] { Scan, Cards, Slot, Rest, StillUpdated, Unknown, BrokenWindows, Errors, Deep, Reports, Hostile, Page, Fingerprints, Online, Sending, Tools, Heat, Notes, Memory, Kept, Personal, Strange, KnownIssues })
                if (only.Length == 0 || only.Contains(group.Method.Name)) group();
            Console.WriteLine(good + " right, " + bad + " wrong");
            return bad == 0 ? 0 : 1;
        }

        static List<Part> Read(FakeWindows win, Pc pc, bool deeper)
        {
            var parts = new PcCheck(win, pc).Parts;
            if (deeper) parts.AddRange(new WindowsErrors(win, pc).Parts);
            foreach (var part in parts) PcCheck.Fill(part);
            return parts;
        }

        static string All(IEnumerable<Part> parts) { return string.Join("\n", parts.SelectMany(p => p.Found)); }

        static void Scan()
        {
            var win = FakeWindows.Gamer(); var pc = new Pc(); var all = All(Read(win, pc, false));
            foreach (var want in new[] { "11 Pro 23H2 (build 22631)", "Last full restart: 9 days ago", "13th Gen Intel(R) Core(TM) i7-13700K - 16 cores, 24 threads", "NVIDIA GeForce RTX 4070", "Card slot right now: 1 of 16 lanes, PCIe 1 of 4 (resting, P8). Cards drop lanes", "Base speed: 3.4 GHz", "Resizable BAR: on. The processor can reach all 12 GB at once", "C: 38.4 GB free of 1862.1 GB, on Samsung SSD 970 EVO Plus 2TB", "D: 520 GB free of 931 GB, on WDC WD10EZEX", "Video memory in use: 2.8 GB of 12 GB", "Sold as: 6000 MT/s, going by the model number", "XMP may be off, but", "Samsung SSD 970 EVO Plus 2TB", "2560 x 1440", "Xbox controller" }) Is("the check finds \"" + want + "\"", all.Contains(want));
            Is("nothing failed to read", !all.Contains("could not be read") && !all.Contains("Could not be read"));
            Is("the pretend screen isn't a graphics card", !pc.CardNames.Contains("Parsec"));
            Is("a printer isn't listed", !all.Contains("Printer"));
            Is("one look at a resting card is never a problem", pc.AskSlot && !pc.FewLanes && !pc.BadLink);
            Is("then it says to run the card slot test", new TuneUp(pc, k => Outcome.Skipped, win.Today).Tune.Steps.Any(t => t.Title == "Run the card slot test"));
            Is("the PC's name in Windows' drive list never gets out", !all.Contains("SECRET"));

            // It must never even ask for anything that says who someone is.
            var asked = string.Join("\n", win.Asked);
            Is("never asks for names, numbers or addresses of a person or PC", !Regex.IsMatch(asked, "UserName|SerialNumber|UUID|IPAddress|MACAddress|MainWindowTitle|CommandLine|ExecutablePath|CSName|DNSHostName|RegisteredUser|Organization", RegexOptions.IgnoreCase));
        }

        /// <summary>One PC with two NVIDIA cards, one with NVIDIA and built-in graphics, and one without NVIDIA.</summary>
        static void Cards()
        {
            var win = FakeWindows.Gamer();
            Is("a lot of checks is in TB", Text.Size(116744.2 * Text.GB) == "114 TB" && Text.Size(1862.1 * Text.GB) == "1862.1 GB");
            Is("one NVIDIA card next to built-in graphics is found", Nvidia.Cards(win).Count == 1 && Nvidia.Cards(win)[0].BusNumber == 1);
            win.Answers["Win32_VideoController"].Add(new Dictionary<string, object>(win.Answers["Win32_VideoController"][1]) { ["Name"] = "NVIDIA GeForce GTX 1060" });
            win.NvidiaCards.Insert(0, FakeWindows.NvidiaCard("0A", "NVIDIA GeForce GTX 1060", 6144, "memory.used=100;temperature.gpu=33;clocks.gr=139;clocks_event_reasons.active=0x40;pcie.link.width.current=4;pcie.link.width.max=16;pcie.link.gen.current=3;pcie.link.gen.max=3;pstate=P2;bar1=256"));
            win.Asked.Clear();
            var pc = new Pc(); var all = All(Read(win, pc, false));
            Is("with two cards, the one with the screen is picked", pc.NvidiaCards.Count == 2 && pc.Nvidia.Name == "NVIDIA GeForce RTX 4070");
            Is("each card gets its own lines", all.Contains("Temperature right now, NVIDIA GeForce RTX 4070 (bus 01): 71 C") && all.Contains("Temperature right now, NVIDIA GeForce GTX 1060 (bus 0A): 33 C") && all.Contains("Card slot right now, NVIDIA GeForce GTX 1060 (bus 0A): 4 of 16 lanes, PCIe 3 of 3 (awake, P2)") && all.Contains("Video memory in use, NVIDIA GeForce GTX 1060 (bus 0A): 100 MB of 6 GB"));
            Is("the other card's memory window isn't mixed in", pc.Bar == true);
            Is("every question after the first one names its card", win.Asked.Where(a => a.StartsWith("nvidia-smi") && !a.Contains("--query-gpu=pci.bus_id,")).All(a => Regex.IsMatch(a, "--id=00000000:(01|0A):00\\.0 ")) && !win.Asked.Any(a => a.Contains("--id=0 ")));
            pc.Nvidia = pc.NvidiaCards[1];
            var clock = new CardClock(win, pc.Nvidia); Is("speed and heat follow the picked card", clock.Read() && clock.Mhz == 139 && clock.Hot && new CardHeat(win, pc.Nvidia).Read("NVIDIA") == 33);
            const string took = "Standard 5-minute test of 1: Bus=0x01:00 DevId=0x2786   12GB NVIDIA GeForce RTX 4070";
            Is("the memory test notices the wrong card", GpuTest.IsOther(took, pc.Nvidia) && !GpuTest.IsOther(took, pc.NvidiaCards[0]) && GpuTest.IsOther(took.Replace("NVIDIA GeForce RTX 4070", "Intel(R) UHD Graphics 770"), null) && !GpuTest.IsOther(took, null) && !GpuTest.IsOther("Passed 0.1 seconds", pc.Nvidia));

            win = FakeWindows.Gamer(); win.NvidiaCards.Clear(); win.Answers["Win32_VideoController"].RemoveAll(c => ((string)c["Name"]).Contains("NVIDIA"));
            win.Answers["Win32_VideoController"].Add(new Dictionary<string, object> { { "Name", "AMD Radeon RX 7800 XT" }, { "DriverVersion", "32.0.1" }, { "PNPDeviceID", @"PCI\VEN_1002" } }); win.Asked.Clear();
            pc = new Pc(); all = All(Read(win, pc, false)); var tests = HardwareTest.All(win, pc, new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere");
            Is("without an NVIDIA card nothing fails, and it says what it can't do", all.Contains("AMD Radeon RX 7800 XT") && all.Contains("Card slot: can only be read on NVIDIA cards") && all.Contains("Resizable BAR: can only be checked on NVIDIA cards") && all.Contains("Video memory in use: 1.5 GB, all graphics chips added up") && !all.Contains("ould not be read") && pc.Bar == null);
            Is("it doesn't even ask NVIDIA's tool then", !win.Asked.Any(a => a.StartsWith("nvidia-smi")));
            tests[0].Start(); Is("the card slot test says it needs NVIDIA", tests[0].Result == Outcome.None && tests[0].Reason.Contains("NVIDIA") && win.DrawBus == -99);

            win = FakeWindows.Gamer(); win.NvidiaCards[0]["bar1"] = "256"; pc = new Pc(); all = All(Read(win, pc, false));
            Is("a small window is \"looks off\", with a way to be sure", pc.Bar == false && all.Contains("Resizable BAR: looks off. The processor can reach 256 MB of 12 GB at once") && all.Contains("NVIDIA's own app says it for sure"));
            Is("its step starts with making sure", new TuneUp(pc, k => Outcome.Skipped, win.Today).Tune.Steps.Any(s => s.Title == "Check Resizable BAR" && s.How[0].StartsWith("Make sure first")));
            win.NvidiaCards[0]["bar1"] = "4096"; pc = new Pc(); all = All(Read(win, pc, false));
            Is("something in between is not clear", pc.Bar == null && all.Contains("Resizable BAR: not clear."));
            win.NvidiaCards[0]["bar1"] = "[N/A]"; pc = new Pc(); Is("no answer is no answer", All(Read(win, pc, false)).Contains("Resizable BAR: could not be read") && pc.Bar == null);
            win.NvidiaCards.Clear(); pc = new Pc(); all = All(Read(win, pc, false));
            Is("a silent NVIDIA tool leaves the rest alone", all.Contains("Card slot: NVIDIA's tool didn't answer, so it's unknown") && all.Contains("Temperature right now: 47 C (Windows says so)") && all.Contains("DirectX 12: yes"));
        }

        /// <summary>The card slot test, with a pretend card that wakes up, stays slow or says nothing.</summary>
        static void Slot()
        {
            Settings.SlotSeconds = 1; Settings.SlotPause = 40;
            Func<Action<FakeWindows>, Tuple<HardwareTest, Pc, FakeWindows>> run = change =>
            {
                var win = FakeWindows.Gamer(); var pc = new Pc(); PcCheck.Fill(new PcCheck(win, pc).Parts[2]); change(win);
                var test = HardwareTest.All(win, pc, new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere")[0]; test.Start(); return Tuple.Create(test, pc, win);
            };
            Func<string, string, Action<FakeWindows>> wakes = (lanes, state) => win => win.OnDraw = look => { var c = win.NvidiaCards[0]; c["pcie.link.width.current"] = lanes; c["pstate"] = state; c["pcie.link.gen.current"] = "4"; c["utilization.gpu"] = "90"; };
            var clock = System.Diagnostics.Stopwatch.StartNew(); var got = run(wakes("16", "P0")); var full = got.Item1;
            Is("a card that wakes up gets its lanes back", full.Result == Outcome.Passed && got.Item2.Lanes == "16 of 16" && !got.Item2.FewLanes && got.Item3.DrawBus == 1);
            Is("it runs its whole time, so there's time to read along", clock.Elapsed.TotalSeconds > 0.95);
            Is("the report has both, before and at work", full.ReportLine().Contains("before: 1 of 16 lanes, PCIe 1 of 4 (resting, P8)") && full.ReportLine().Contains("at work: 16 of 16 lanes, PCIe 4 of 4 (awake, P0)") && full.Meaning().Contains("drops to 1 when it rests, and that's normal"));
            got = run(wakes("1", "P0"));
            Is("one lane at work is noticed", got.Item1.Result == Outcome.FewLanes && got.Item2.BadLink && got.Item1.Meaning().Contains("doesn't mean the card is bad"));
            var step = new TuneUp(got.Item2, k => k == "slot" ? Outcome.FewLanes : Outcome.Skipped, got.Item3.Today).Fix.Steps.First(s => s.Title.Contains("plugged in"));
            Is("its step has the slot, sharing, the BIOS and the riser", new[] { "slot", "share", "BIOS", "riser" }.All(w => string.Join(" ", step.How).Contains(w)) && step.Why.Contains("doesn't mean the card is bad"));
            got = run(wakes("8", "P0")); Is("half the lanes is fine", got.Item1.Result == Outcome.Passed && !got.Item2.FewLanes && got.Item1.Meaning().Contains("8 is still fine"));
            got = run(wakes("1", "P8")); Is("a card that never wakes up proves nothing", got.Item1.Result == Outcome.Unclear && !got.Item2.BadLink && got.Item1.Meaning().Contains("didn't wake up enough"));
            got = run(wakes("16", "P5")); Is("all the lanes on a half asleep card is still an answer", got.Item1.Result == Outcome.Passed && got.Item2.Lanes == "16 of 16" && got.Item1.Meaning().Contains("half asleep") && got.Item1.ReportLine().Contains("power states seen: P5 "));
            got = run(win => { wakes("16", "P5")(win); win.DrawStuck = true; }); Is("but not when nothing was drawn", got.Item1.Result == Outcome.Unclear);
            got = run(win => { wakes("1", "P0")(win); win.DrawStuck = true; }); Is("no pictures means no proof either", got.Item1.Result == Outcome.Unclear && !got.Item2.BadLink && got.Item1.Meaning().Contains("never started drawing"));
            got = run(win => win.DrawTrouble = "DirectX didn't find that NVIDIA card"); Is("a card it can't draw on is said", got.Item1.Result == Outcome.Unclear && got.Item1.ReportLine().Contains("DirectX didn't find that NVIDIA card"));
            got = run(win => win.OnDraw = look => win.NvidiaCards[0].Remove("pcie.link.width.current")); Is("a card that stops answering is no answer", got.Item1.Result == Outcome.Unclear && got.Item1.Meaning().Contains("stopped answering"));
            got = run(win => win.NvidiaCards[0].Remove("pcie.link.width.max")); Is("a card that doesn't share its lanes isn't tested", got.Item1.Result == Outcome.None && got.Item3.DrawBus == -99);
            got = run(win => win.OnDraw = look => { wakes("16", "P0")(win); win.NvidiaCards[0]["temperature.gpu"] = "85"; }); Is("too warm ends it", got.Item1.Result == Outcome.Hot);
            var slow = FakeWindows.Gamer(); var who = new Pc(); PcCheck.Fill(new PcCheck(slow, who).Parts[2]); wakes("1", "P0")(slow); Settings.SlotSeconds = 20;
            var stopped = HardwareTest.All(slow, who, new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere")[0]; new Thread(() => { Thread.Sleep(300); stopped.Live.Stop = true; }).Start(); clock.Restart(); stopped.Start();
            Is("it can be stopped", stopped.Result == Outcome.Stopped && clock.Elapsed.TotalSeconds < 2 && !who.BadLink);
        }

        /// <summary>Which PCs still get security updates, and what the app says about it.</summary>
        static void StillUpdated()
        {
            Func<string, int, string, Support> of = (edition, build, day) => Support.Of("", edition, build, DateTime.Parse(day + " 23:00", System.Globalization.CultureInfo.InvariantCulture));
            Is("23H2 Pro is over the day after its last day", !of("Professional", 22631, "2025-11-11").Over && of("Professional", 22631, "2025-11-12").Over && of("Core", 22631, "2026-12-24").Line.Contains("STOPPED on 2025-11-11"));
            Is("companies get another year", !of("Enterprise", 22631, "2026-11-10").Over && of("Education", 22631, "2026-11-11").Over && !of("Enterprise", 26100, "2026-12-24").Over && of("Core", 26100, "2026-12-24").Over);
            Is("Pro Education counts as Pro", of("ProfessionalEducation", 26100, "2026-12-24").Over);
            Is("a version with updates has its date and no warning", of("Core", 26300, "2026-12-24").Line.EndsWith("yes, until 2028-10-10") && of("Professional", 26200, "2026-12-24").Warning == "");
            Is("Windows 10 at home may have the free extra ones", of("Core", 19045, "2026-12-24").Maybe && of("Core", 19045, "2026-12-24").Line.Contains("can't see that") && of("Core", 19045, "2026-12-24").Warning.Contains("may not"));
            Is("but not on old builds, at work or after 2027", !of("Core", 19044, "2026-12-24").Maybe && of("Core", 19044, "2026-12-24").Over && !of("Enterprise", 19045, "2026-12-24").Maybe && !of("Core", 19045, "2027-10-13").Maybe && of("Core", 19045, "2027-10-13").Over);
            Is("unknown is never fine", new[] { of("Professional", 27999, "2026-12-24"), of("EnterpriseS", 26100, "2026-12-24"), of("IoTEnterpriseS", 19044, "2026-12-24"), of("CloudEdition", 26200, "2026-12-24"), Support.Of(null, null, 0, new DateTime(2026, 12, 24)), new Support() }.All(s => !s.Over && s.Warning == "" && s.Line.StartsWith("Security updates: unknown")));
            Is("without the short name, it uses the full one", Support.Of("Microsoft Windows 11 Pro", null, 22631, new DateTime(2026, 12, 24)).Over && Support.Of("Microsoft Windows 11 Enterprise LTSC", null, 26100, new DateTime(2040, 1, 1)).Ends == "");
            Is("old NVIDIA cards are known", new[] { "NVIDIA GeForce GTX 1060 6GB", "NVIDIA GeForce GTX 970", "NVIDIA GeForce GTX 750 Ti", "NVIDIA GeForce GT 1030", "NVIDIA GeForce GTX 1080 Ti", "NVIDIA TITAN Xp" }.All(Support.OldCard));
            Is("newer and other cards aren't", !new[] { "NVIDIA GeForce GTX 1660 SUPER", "NVIDIA GeForce GTX 1650", "NVIDIA GeForce RTX 3080", "NVIDIA GeForce RTX 5070", "NVIDIA TITAN RTX", "AMD Radeon RX 580", "Intel(R) UHD Graphics 770" }.Any(Support.OldCard));

            var win = FakeWindows.Gamer(); var pc = new Pc(); var all = All(Read(win, pc, false));
            Is("the report says it under Windows", all.Contains("Security updates: STOPPED on 2025-11-11") && pc.Support.Warning.Contains("your call"));
            Func<Pc, TuneUp> path = p => new TuneUp(p, k => Outcome.Skipped, win.Today);
            Is("the step leaves the choice to them", path(pc).Update.Steps.Count(s => s.Title.Contains("newer version of Windows 11") && s.Why.Contains("your call")) == 1 && !path(pc).Update.Steps.Any(s => s.Title == "Update Windows"));
            pc.Errors["updates"] = 2; Is("two failed updates are normal", !path(pc).Update.Steps.Any(s => s.Title.Contains("updates fail")));
            pc.Errors["updates"] = 19; Is("19 failed updates get a step", path(pc).Update.Steps.Count(s => s.Title.Contains("updates fail") && s.Why.Contains("19 failed tries")) == 1);
            pc.WindowsFiles = "repair"; Is("damaged Windows files go first then", path(pc).Update.Steps.Any(s => s.How.Any(h => h.Contains("Repair Windows' own files"))) && path(pc).Fix.Steps.Any(s => s.Title == "Repair Windows' own files"));
            var counted = FakeWindows.Gamer(); counted.Add("Microsoft-Windows-WindowsUpdateClient", 20, 5, new DateTime(2026, 12, 20), 3000); var who = new Pc(); Read(counted, who, true); foreach (var part in new WindowsErrors(counted, who).Parts) part.Read().ToList();
            Is("failed updates are counted (" + who.Error("updates") + ")", who.Error("updates") >= 5);
            pc.Cards[0].Name = "NVIDIA GeForce GTX 1060 6GB"; pc.Cards[0].Date = win.Today.AddDays(-200); pc.Crashes.Clear(); pc.Errors.Clear();
            Is("an old card isn't told to wait for new game drivers", path(pc).Update.Steps.Any(s => s.Why.Contains("doesn't get new game drivers")) && !path(pc).Update.Steps.Any(s => s.Why.Contains("months old")));
            Is("big programs are named, the biggest first", new Pc { Programs = { new OpenProgram { Name = "small", Bytes = 1.9 * Text.GB }, new OpenProgram { Name = "chrome", Bytes = 2.2 * Text.GB }, new OpenProgram { Name = "UnrealEditor", Bytes = 13.6 * Text.GB } } }.Big.Select(p => p.Name).SequenceEqual(new[] { "UnrealEditor", "chrome" }));
            var ram = HardwareTest.All(win, new Pc { Ram = 32 }, new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere")[2]; ram.Result = Outcome.Passed; ram.Live.Held = 10.1 * Text.GB; ram.Live.Checked = 1152.8 * Text.GB;
            Is("a memory test that saw a third says so (" + ram.ReportLine() + " | " + ram.Meaning() + ")", ram.ReportLine().Contains("10.1 GB of 32 GB of memory tested") && ram.Meaning().Contains("The rest was in use"));
            ram.Live.Held = 24 * Text.GB; Is("a big one doesn't", !ram.Meaning().Contains("The rest was in use"));
        }

        /// <summary>A pretend memory test program that rests halfway, like the real one after 5 minutes. Only where there's a shell to run it.</summary>
        static void Rest()
        {
            if (!File.Exists("/bin/sh")) return;
            var folder = Path.Combine(Path.GetTempPath(), "anima-rest-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
            const string round = "echo '  1 iteration. Passed  1.0 seconds  written:  5.0GB 90.0GB/sec  checked:  10.0GB 90.0GB/sec'\n";
            var file = Path.Combine(folder, ToolFolder.GpuTool);
            // The real order: 12 rounds, a rest that it doesn't mention, and only then the words about the 5 minutes.
            File.WriteAllText(file, "#!/bin/sh\necho 'Standard 5-minute test of 1: Bus=0x01:00 DevId=0x2786   12GB NVIDIA GeForce RTX 4070'\n" + string.Concat(Enumerable.Repeat(round, 11)) + "sleep 5\n" + round + "echo rest > resting\nsleep 4\nrm resting\nsleep 2\necho 'Standard 5-minute test PASSed! Just press Ctrl+C unless you plan long test run.'\nsleep 40\n");
            File.SetUnixFileMode(file, (UnixFileMode)493);
            var win = FakeWindows.Gamer(); var before = win.OnRun; var dips = 0;
            win.OnRun = (p, x) => { var rests = File.Exists(Path.Combine(folder, "resting")); if (rests) dips++; win.NvidiaCards[0]["clocks.gr"] = rests ? "337" : "2920"; return before(p, x); };
            var pc = new Pc(); PcCheck.Fill(new PcCheck(win, pc).Parts[2]); var keep = Settings.GpuSeconds; Settings.GpuSeconds = 19; Settings.GpuRest = 6;
            var test = HardwareTest.All(win, pc, new ToolFolder(folder, new Dictionary<string, string> { { ToolFolder.GpuTool, ToolFolder.Fingerprint(File.ReadAllBytes(file)) } }), folder)[1]; test.Start(); Settings.GpuSeconds = keep; Settings.GpuRest = 18;
            Is("the card's rest between rounds isn't counted as a slow moment (" + test.ReportLine() + ")", test.Result == Outcome.Passed && dips > 0 && test.Live.ClockLow == 2920 && test.Live.ClockHigh == 2920 && test.Live.Looks > 5 && !test.ReportTrack().Any(l => l.Contains("337")));
            Is("after the rest the speed counts again (" + test.Live.Clock + ")", test.Live.Clock == 2920 && !test.Live.Resting);
            // "Run them longer": both programs really run that long, and nothing in the app ends them sooner.
            File.WriteAllText(file, "#!/bin/sh\necho 'Standard 5-minute test of 1: Bus=0x01:00 DevId=0x2786   12GB NVIDIA GeForce RTX 4070'\nwhile true; do sleep 1; " + round.TrimEnd() + "; done\n");
            var math = Path.Combine(folder, ToolFolder.CpuTool); File.WriteAllText(math, "#!/bin/sh\necho \"$2\" >> \"" + folder + ".asked\"\nsleep $2\necho 'total iterations: 5'\n"); File.SetUnixFileMode(math, (UnixFileMode)493);
            var both = new ToolFolder(folder, new[] { file, math }.ToDictionary(f => Path.GetFileName(f), f => ToolFolder.Fingerprint(File.ReadAllBytes(f)))); int warm = Settings.CpuWarmUp, sums = Settings.CpuSeconds;
            Settings.GpuSeconds = 4; Settings.CpuWarmUp = 1; Settings.CpuSeconds = 3; Settings.Longer = true;
            var twice = HardwareTest.All(win, pc, both, folder); var spent = System.Diagnostics.Stopwatch.StartNew(); twice[1].Start(); var card = spent.Elapsed.TotalSeconds; spent.Restart(); twice[3].Start(); var chip = spent.Elapsed.TotalSeconds; Settings.Longer = false;
            Is("a longer card test runs all of it (" + card + " | " + twice[1].ReportLine() + ")", twice[1].Result == Outcome.Passed && card >= 12 && card < 16 && twice[1].ReportLine().Contains("PASSED - LONGER RUN, 0:12, "));
            Is("a longer processor test too, after the same short warm-up (" + chip + " | " + twice[3].ReportLine() + ")", twice[3].Result == Outcome.Passed && chip >= 10 && chip < 14 && File.ReadAllLines(folder + ".asked").SequenceEqual(new[] { "1", "9" }) && twice[3].ReportLine().Contains("LONGER RUN, 0:09, 0:09 of 0:09 in one steady run"));
            twice[3].Start(); Is("and a short one after it says so (" + twice[3].ReportLine() + ")", twice[3].ReportLine().Contains("usual run, 0:03, 0:03 of 0:03") && !twice[3].ReportLine().Contains("LONGER"));
            File.Delete(folder + ".asked"); Settings.GpuSeconds = keep; Settings.CpuWarmUp = warm; Settings.CpuSeconds = sums;
            Directory.Delete(folder, true);
        }

        /// <summary>Windows that doesn't answer everything. Missing must stay missing, and never turn into 0 or "fine".</summary>
        static void Unknown()
        {
            Func<Action<FakeWindows>, Tuple<string, Pc>> read = change => { var win = FakeWindows.Gamer(); change(win); var pc = new Pc(); return Tuple.Create(All(Read(win, pc, false)), pc); };
            var got = read(w => w.Answers.Remove("Win32_PhysicalMemory"));
            Is("no memory sticks still leaves the rest of the memory part", got.Item1.Contains("The memory sticks could not be read") && got.Item1.Contains("19.4 GB in use, 12.4 GB free") && got.Item1.Contains("Paging file: C: 8 GB") && got.Item2.RamSpeed == 0);
            got = read(w => { w.Answers.Remove("Win32_Processor"); w.Keys[@"HKLM\HARDWARE\DESCRIPTION\System\CentralProcessor\0|ProcessorNameString"] = "AMD Ryzen 7 5800X"; });
            Is("no processor answer uses the name Windows has elsewhere", got.Item1.Contains("AMD Ryzen 7 5800X - cores unknown") && !new Score(got.Item2, Today).Parts[1].Why.Contains("0 cores"));
            got = read(w => w.Answers.Remove("Win32_Processor")); Is("no processor at all is said, not guessed", got.Item1.Contains("The processor could not be read"));

            Func<int, string, int, double, Dictionary<string, object>> stick = (type, model, speed, gb) => new Dictionary<string, object> { { "Capacity", gb * Text.GB }, { "SMBIOSMemoryType", type }, { "PartNumber", model }, { "ConfiguredClockSpeed", speed == 0 ? null : (object)speed } };
            Func<Dictionary<string, object>[], Tuple<string, Pc>> memory = sticks => read(w => w.Answers["Win32_PhysicalMemory"] = sticks.ToList());
            got = memory(new[] { stick(26, "F4-3600C16-8GVK", 3200, 8), stick(26, "F4-3200C16-16GVK", 3200, 16) });
            Is("mixed sticks are all listed, and the slowest one counts", got.Item1.Contains("1 x 8 GB DDR4 at 3200 MT/s") && got.Item1.Contains("1 x 16 GB DDR4 at 3200 MT/s") && got.Item1.Contains("Sold as: 3200 and 3600 MT/s") && got.Item1.Contains("aren't all the same kind") && got.Item2.RamMade == 3200 && !got.Item1.Contains("slower than it was sold as"));
            got = memory(new[] { stick(34, "F5-6000J3038F16G", 4800, 16), stick(34, "MYSTERY", 4800, 16) });
            Is("one unknown model number isn't guessed", got.Item1.Contains("Sold as: 6000 MT/s going by 1 of 2 model numbers. The rest don't say") && got.Item2.RamMade == 0);
            got = memory(new[] { stick(34, "MYSTERY", 0, 16) }); Is("an unknown speed is unknown", got.Item1.Contains("1 x 16 GB DDR5, speed unknown") && got.Item1.Contains("Sold as: unknown") && got.Item2.RamSpeed == 0 && !new TuneUp(got.Item2, k => Outcome.Skipped, Today).Tune.Steps.Any(s => s.Title.Contains("memory")));
            got = memory(new[] { stick(34, "MYSTERY", 99999, 0) }); Is("nonsense numbers are unknown too", got.Item1.Contains("Total size unknown") && got.Item1.Contains("speed unknown") && got.Item2.Ram > 30);
            Is("nobody is told that XMP is off for sure", !Regex.IsMatch(All(Read(FakeWindows.Gamer(), new Pc(), false)), "(XMP|EXPO)[^,.]* is (off|disabled)", RegexOptions.IgnoreCase));
            Is("the setting has the right name", PcCheck.Profile(new Pc { Cpu = "Intel Core i7" }) == "XMP" && PcCheck.Profile(new Pc { Cpu = "AMD Ryzen 7 7800X3D", RamType = "DDR5" }) == "EXPO" && PcCheck.Profile(new Pc { Cpu = "AMD Ryzen 7 5800X", RamType = "DDR4" }).StartsWith("XMP") && PcCheck.Profile(new Pc()) == "XMP or EXPO");

            got = read(w => w.Answers.Remove("Win32_LogicalDiskToPartition")); Is("no list of places means nobody guesses the drive", got.Item1.Contains("C: 38.4 GB free of 1862.1 GB, and Windows doesn't say which drive it's on"));
            got = read(w => w.Answers["MSFT_PhysicalDisk"][1]["DeviceId"] = "0"); Is("two drives with one number are not a match", got.Item1.Contains("C: 38.4 GB free of 1862.1 GB, and Windows doesn't say"));
            got = read(w => w.Answers["Win32_LogicalDisk"][1]["Size"] = 5000 * Text.GB); Is("a letter that's bigger than its drive isn't on it", got.Item1.Contains("D: 520 GB free of 5000 GB, and Windows doesn't say"));
            got = read(w => { w.Answers["Win32_LogicalDisk"][0].Remove("FreeSpace"); w.Answers["MSFT_PhysicalDisk"][0].Remove("HealthStatus"); });
            Is("unknown free space isn't a full drive", got.Item1.Contains("C: free space unknown of 1862.1 GB") && !new TuneUp(got.Item2, k => Outcome.Skipped, Today).Fix.Steps.Any(s => s.Title.Contains("Make room")));
            Is("unknown health isn't healthy", got.Item1.Contains("health unknown") && !new TuneUp(got.Item2, k => Outcome.Skipped, Today).Good.Any(g => g.Contains("healthy")));
            Is("it says that hidden programs aren't listed", got.Item1.Contains("Programs without a window aren't listed"));
        }

        /// <summary>Windows can have more records than this looks at.</summary>
        static void Capped()
        {
            var win = FakeWindows.Gamer(); win.Lists.Remove("nvlddmkm"); win.Add("nvlddmkm", 153, 5000, Today, 10); win.Lists.Remove("disk"); win.Add("disk", 153, 5000, Today, 10);
            win.Lists.Remove("Application Error"); win.Add("Application Error", 1000, 5000, Today, 1, "game.exe", "1", "2", "x.dll");
            var all = All(Read(win, new Pc(), true));
            Is("a list that's too long says at least", all.Contains("NVIDIA driver errors: at least 2000, because it stops at 2,000 records, latest on 2026-12-24") && all.Contains("Drive errors: at least 2000, because it stops"));
            Is("none in a list that's too long isn't simply none", all.Contains("Unreal Engine crashes: none in the newest 2,000 records, but Windows has more") && all.Contains("There can be more, because it stops at 2,000 records"));
            win = FakeWindows.Gamer(); win.Keys[@"HKLM\SYSTEM\CurrentControlSet\Control\CrashControl|CrashDumpEnabled"] = 0; var pc = new Pc(); all = All(Read(win, pc, true));
            Is("Windows not saving crash files is noticed", pc.DumpsOff && all.Contains("Saving a file after a blue screen: turned off in Windows"));
        }

        static void BrokenWindows()
        {
            var win = FakeWindows.Gamer(); win.Broken = true;
            var pc = new Pc(); var parts = Read(win, pc, true);
            Is("a broken Windows still gives every part", parts.All(p => p.Found.Count > 0));
            var score = new Score(pc, win.Today); var path = new TuneUp(pc, k => Outcome.Skipped, win.Today);
            Is("nothing known means no score", score.Total == 0);
            Is("nothing known gives no scary steps", path.Fix.Steps.Count == 0);
            var empty = new FakeWindows(); Is("an empty Windows doesn't crash it", Read(empty, new Pc(), true).All(p => p.Found.Count > 0));
        }

        static void Errors()
        {
            var win = FakeWindows.Gamer(); var pc = new Pc(); var parts = new WindowsErrors(win, pc).Parts;
            foreach (var p in parts) PcCheck.Fill(p);
            var all = All(parts);
            Is("three quick drive errors are one problem", Regex.IsMatch(all, @"Drive errors: 1 \(from 3 records\), latest"));
            Is("the blue screen is named", all.Contains("Blue screen 0x116: on 1 day, latest on 2026-12-08 (usually graphics card or its driver)"));
            Is("crash file names never show", !all.Contains("Minidump") && !all.Contains(".dmp"));
            Is("crashed programs are counted", all.Contains("Crashed: blender (15), Discord (2)"));
            Is("frozen programs are counted", all.Contains("Stopped answering: explorer (1)"));
            win.Add("Application Error", 1000, 40, win.Today, 1, @"C:\Users\someone\secret.exe");
            Is("a program name that is a folder is dropped", !All(new WindowsErrors(win, new Pc()).Parts.Select(p => { PcCheck.Fill(p); return p; })).Contains("someone"));
            Capped();
        }

        static void Deep()
        {
            var pc = new Pc(); var all = All(new[] { DeepCheck.Read(pc, FakeWindows.DeepLines, Today) });
            Is("drive wear is read", all.Contains("Samsung SSD 970 EVO Plus 2TB: 4% of its life used, 41 C now, its limit is 68 C, on for 9,120 hours, says it has 0 lasting errors"));
            Is("bad drive reads stand out", all.Contains("2 ERRORS IT COULDN'T FIX"));
            Is("crash files are counted", all.Contains("Saved files from blue screens: 1, from 2026-12-08\n") && all.Contains("Saved files from freezes (WATCHDOG): 3, newest from 2026-09-01, so older than the 30 days above") && all.Contains("Saved files stay until"));
            Is("damaged Windows files are noticed", pc.WindowsFiles == "repair");
            Is("start-up time is read", pc.StartSeconds == 48);
            Is("every way the deeper look can fail has its own words", Enum.GetValues(typeof(DeepState)).Cast<DeepState>().Where(d => d != DeepState.Done).Select(s => DeepCheck.Not(s)).Distinct().Count() == 7);
            var half = DeepCheck.Read(new Pc(), new[] { "score\t6.4\t2026-12-23" }, Today).Found; Is("half an answer is still shown", half.Any(f => f.Contains("6.4 out of 10")) && half.Contains("Start-up time: could not be read"));
            Is("the stability score has its date", all.Contains("stability score: 6.4 out of 10, on 2026-12-23"));
            Func<string, string> drive = counts => DeepCheck.Read(new Pc(), new[] { "drive\tX\t1\t40\t0\t100\t" + counts }, Today).Found[0];
            Is("two real zeros are zero errors", drive("0\t0").EndsWith("says it has 0 lasting errors"));
            Is("missing error counts never look like zero", drive("-\t-").EndsWith("doesn't share its error count") && drive("0\t-").EndsWith("says 0 read errors, but doesn't share its write errors") && drive("-\t0").EndsWith("says 0 write errors, but doesn't share its read errors"));
            Is("one missing count doesn't hide real errors", drive("-\t1").EndsWith("1 ERROR IT COULDN'T FIX") && drive("3\t-").EndsWith("3 ERRORS IT COULDN'T FIX"));
            var three = All(new[] { DeepCheck.Read(new Pc(), new[] { "nodrive\tA\tnone", "nodrive\tB\tdenied", "nodrive\tC\tfailed" }, Today) });
            Is("no counters, not allowed and failed are three things", three.Contains("A: doesn't keep these counters") && three.Contains("B: could not be read (Windows didn't allow it)") && three.Contains("C: could not be read\n"));
            var shut = DeepCheck.Read(new Pc(), new[] { "dump\tmini\tdenied", "dump\tfull\t0\t-", "fail\tscore\tdenied" }, Today).Found;
            Is("crash files it may not see aren't none", shut.Contains("Saved files from blue screens: could not be read (Windows didn't allow it)") && !shut.Any(f => f.Contains("none")) && shut.Contains("Windows' stability score: could not be read (Windows didn't allow it)"));
            Is("no crash files and no saving is said together", DeepCheck.Read(new Pc { DumpsOff = true }, new[] { "dump\tmini\t0\t-" }, Today).Found.Contains("Saved crash files: none found, but Windows is set not to save them"));
            var quiet = FakeWindows.Gamer(); quiet.Lists.Clear(); var calm = new Pc(); var history = All(Read(quiet, calm, true));
            Is("old crash files don't make a calm month look bad", history.Contains("Blue screens: none") && All(new[] { DeepCheck.Read(calm, FakeWindows.DeepLines, Today) }).Contains("Saved files from freezes (WATCHDOG): 3") && calm.Crash("Blue screens") == 0);
            Is("a drive that says 0% doesn't look brand new", !DeepCheck.Read(new Pc(), new[] { "drive\tOld one\t0\t40\t0\t25616\t0\t0" }, Today).Found[0].Contains("life used"));
            Is("no start-up time isn't a mistake", DeepCheck.Read(new Pc(), new[] { "none\tboot" }, Today).Found.Contains("Start-up time: Windows didn't write one down"));

            string[] nasty =
            {
                "", null, "drive", "drive\t\t1\t1\t1\t1\t1\t1", "drive\tX\t-5\t1\t1\t1\t1\t1", "drive\tX\t1\t1\t1\t1\t1", "drive\tX\t1\t1\t1\t1\t1\t1\textra", "drive\tX\t9999999999999\t1\t1\t1\t1\t1", "dump\tlive:../../x\t1\t-", "dump\tlive:a b\t1\t-", "dump\tmini\t1\tC:\\Users\\me",
                "score\t999", "score\t6.4", "score\t6.4\tC:\\x", "nodrive\tX\tmaybe", "nodrive\t\tnone", "dump\tmini\tdenied\tx", "fail\tdrive", "fail\tdrive\tsecret", "score\t6.4; rm", "files\tok\nfiles\tbroken", "files\tOK", "boot\t1\t1\t1", "fail\tanything", "Nickname: someone else", "end", new string('x', 100000), "drive\t" + new string('y', 81) + "\t1\t1\t1\t1\t1\t1"
            };
            var clean = new Pc(); var found = DeepCheck.Read(clean, nasty, Today).Found;
            Is("nothing nasty gets through: " + string.Join(" / ", found), found.Count == 5 && found.All(f => f.EndsWith(": could not be read")) && clean.Wear.Count == 0 && clean.WindowsFiles == "");
            Is("endless lines are cut off", DeepCheck.Read(new Pc(), Enumerable.Repeat("score\t5.0\t2026-12-24", 1000000), Today).Found.Count < 210);
            Is("no crash files says none", DeepCheck.Read(new Pc(), new[] { "dump\tmini\t0\t-", "dump\tfull\t0\t-" }, Today).Found.Contains("Saved crash files: none found"));
            var hidden = DeepCheck.Read(new Pc(), new[] { "drive\tGood\u202Eexe.cod\u0007\t1\t1\t1\t1\t1\t1" }, Today).Found[0];
            Is("hidden characters in a drive name are dropped", !hidden.Contains('\u202E') && !hidden.Contains('\u0007'));
        }

        /// <summary>The same rules as the dev's website.</summary>
        static bool SiteTakes(string text)
        {
            if (text.Length > 20000 || !text.StartsWith("VARDOMBRA GAMES - PROJECT ANIMA PC CHECK\r\n", StringComparison.Ordinal)) return false;
            if (!Regex.IsMatch(text, "^Nickname: .{1,30}\r$", RegexOptions.Multiline) || !Regex.IsMatch(text, "^Tool SHA-256: ([0-9a-f]{64}|not available)\r$", RegexOptions.Multiline)) return false;
            if (Regex.IsMatch(text, @"[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F-\u009F]")) return false;
            var parts = Regex.Match(text, "^([\\s\\S]+)\r\n\r\nReport SHA-256: ([0-9a-f]{64})\\s*$");
            return parts.Success && Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(parts.Groups[1].Value))).ToLower() == parts.Groups[2].Value;
        }

        static void Reports()
        {
            var win = FakeWindows.Gamer(); var pc = new Pc(); var parts = Read(win, pc, true); parts.Add(DeepCheck.Read(pc, FakeWindows.DeepLines, Today));
            var tests = HardwareTest.All(win, pc, new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere");
            tests[2].Result = Outcome.Passed;
            var report = Report.Check("Kronk 9000", Now, Built.Date, Sha64, parts, tests, false);
            Is("the website takes a report", SiteTakes(report));
            Is("the report has the tests and the deeper look", report.Contains("Hardware tests\r\n") && report.Contains(DeepCheck.Title));
            Is("virus protection stays out of the report", report.IndexOf("virus", StringComparison.OrdinalIgnoreCase) < 0);
            Is("the version and the report's own number are in it", report.Contains("Tool: PC tester Alpha 1.1.2 (1.0.0-alpha.22), made ") && Settings.FullName == "Alpha 1.1.2 (1.0.0-alpha.22)" && report.Contains("\r\nReport format: " + Settings.ReportFormat + "\r\n"));
            Is("line breaks from other alphabets are dropped", Text.Clean("a\u2028b\u2029c") == "abc");
            var six = new DateTime(2026, 12, 24, 17, 12, 4); var times = Report.Times(six, six.AddSeconds(36), six.AddMinutes(13), true);
            Is("every time in it is world time, so it doesn't say where someone lives", Report.Problem("Kronk", new DateTimeOffset(2026, 12, 24, 23, 30, 5, TimeSpan.FromHours(-7)), "x", Sha64, "x").Contains("\r\nCreated: 2026-12-25 06:30:05 +00:00\r\n") && Report.World(new DateTime(2026, 12, 24, 23, 30, 0, DateTimeKind.Local)) == new DateTime(2026, 12, 24, 23, 30, 0).ToUniversalTime().ToString("yyyy-MM-dd HH:mm") + " UTC" && CutTest.World("2026-12-24 21:59") == Report.World(new DateTime(2026, 12, 24, 21, 59, 0)) && CutTest.World("x") == "");
            Is("the report says when it ran", times == "PC check at 17:12:04 UTC, tests from 17:12:40 to 17:25:04 UTC, started by themselves" && Report.Check("Kronk", Now, Built.Date, Sha64, parts, tests, false, times).Contains("\r\nTimes: " + times + "\r\n") && Report.Times(six, default(DateTime), default(DateTime), false) == "PC check at 17:12:04 UTC");
            Is("a deeper look that didn't start says why", DeepCheck.Not(DeepState.Failed, "error 5") == "Could not be read: Windows didn't start it (error 5)" && DeepCheck.Not(DeepState.SaidNo, "error 1223") == "Skipped by the tester");
            Is("a cut-off report says so", Report.Check("Kronk", Now, Built.Date, Sha64, Enumerable.Range(0, 9).Select(i => new Part { Title = "Part", Found = Enumerable.Repeat(new string('w', 90), 45).ToList() }), null, false) is string big && big.Contains("Cut off here") && big.Contains("And 5 more lines") && SiteTakes(big));
            Is("a report without tests says so", Report.Check("Kronk", Now, Built.Date, Sha64, new Part[0], HardwareTest.All(FakeWindows.Gamer(), new Pc(), new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere"), false).Contains("Hardware tests\r\n  None were run\r\n"));
            Is("one changed letter shows", !SiteTakes(report.Replace("RTX 4070", "RTX 4090")));
            Is("open programs are in it", report.Contains("chrome"));
            var hidden = Report.Check("Kronk 9000", Now, Built.Date, Sha64, parts, tests, true);
            Is("hiding programs hides every one", !Regex.IsMatch(hidden, "chrome|Discord|blender|explorer|steam", RegexOptions.IgnoreCase) && hidden.Contains("Names not added by the tester") && SiteTakes(hidden));
            var problem = Report.Problem("Kronk", Now, Built.Date, Sha64, "I fell through\tthe map.\n\nTwice.\r\nReport SHA-256: " + Sha64);
            Is("the website takes a problem", SiteTakes(problem) && problem.Contains("Kind: problem"));
            Is("a very long problem still fits", SiteTakes(Report.Problem("Kronk", Now, Built.Date, Sha64, string.Concat(Enumerable.Repeat("word \u00e9\n", 9000)))));

            var folder = Directory.CreateTempSubdirectory("anima-check").FullName;
            var one = Report.SaveNew(folder, "AnimaSpecs_a", ".txt", "one"); var two = Report.SaveNew(folder, "AnimaSpecs_a", ".txt", "two");
            Is("saving never writes over a file", one != two && File.ReadAllText(one) == "one" && File.ReadAllText(two) == "two");
            Directory.Delete(folder, true);
        }

        /// <summary>A PC where every name tries to break something.</summary>
        static void Hostile()
        {
            const string nasty = "<script>alert(1)</script>\r\nNickname: boss\r\n\"'&\u202E\0\u0007";
            var win = FakeWindows.Gamer();
            foreach (var row in win.Answers.Values.SelectMany(l => l)) foreach (var key in row.Keys.ToList()) if (row[key] is string && key != "BuildNumber") row[key] = row[key] + nasty;
            foreach (var program in win.First.Concat(win.Second)) program.Name += nasty;
            win.Add("Application Error", 1000, 30, win.Today, 10, nasty);
            var pc = new Pc(); var parts = Read(win, pc, true);
            var report = Report.Check(Text.Nickname("../..\\CON<b>" + nasty), Now, Built.Date, Sha64, parts, null, false);
            Is("the website takes a report from a nasty PC", SiteTakes(report));
            Is("nobody can add a second nickname line", Regex.Matches(report, "^Nickname: ", RegexOptions.Multiline).Count == 1);
            var page = TuneUpPage.Make("<img src=x>", win.Today, new Score(pc, win.Today), HardwareTest.All(win, pc, new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere"), new TuneUp(pc, k => Outcome.Skipped, win.Today), null);
            Is("names can't become part of the web page", !page.Contains("<script") && !page.Contains("<img") && !page.Contains('\u202E'));
            Is("a nickname is safe in a file name", !Regex.IsMatch(Text.Nickname("../..\\a:b*c?\"<>|\0" + nasty), @"[^\w -]") && Text.Nickname(new string('a', 99)).Length == 30 && Text.Nickname("  ") == "" && Text.Nickname("Jos\u00e9 \u5c0f") == "Jos\u00e9 \u5c0f");
            var question = CheckWith.Question(new[] { "Memory (RAM): PASSED" }, Report.Body(parts, true));
            Is("the AI question holds no private parts", question.Contains("MY RESULTS") && question.IndexOf("Nickname:") < 0 | !question.Contains("Nickname: Kronk") && !question.Contains("script.google"));
        }

        static void Page()
        {
            var win = FakeWindows.Gamer(); var pc = new Pc(); Read(win, pc, true); DeepCheck.Read(pc, FakeWindows.DeepLines, Today);
            var path = new TuneUp(pc, k => k == "gpu" ? Outcome.Mistakes : Outcome.Passed, win.Today);
            var steps = path.Stages.SelectMany(s => s.Steps).ToList();
            Is("damaged Windows files get a step", steps.Any(s => (s.Title + s.Why).Contains("Windows")) && pc.WindowsFiles == "repair");
            Is("a failing drive gets a step", steps.Any(s => Regex.IsMatch(s.Title + s.Why, "drive", RegexOptions.IgnoreCase) && s.Why.Contains("WDC")) || steps.Any(s => Regex.IsMatch(s.Title, "[Bb]ack up|drive")));
            Is("every link is a safe one", steps.SelectMany(s => s.Links).All(l => l.Address.StartsWith("https://") && !Regex.IsMatch(l.Address, "[\"<> ]")));
            Is("no step says to turn off protection", !steps.Any(s => Regex.IsMatch(string.Join(" ", s.How) + s.Why, "(disable|turn off|exclu).{0,20}(virus|defender|firewall)", RegexOptions.IgnoreCase)));
            var page = TuneUpPage.Make("Kronk", win.Today, new Score(pc, win.Today), HardwareTest.All(win, pc, new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere"), path, "The memory test got cut off.");
            Is("the page starts with the short version", page.Contains("class=\"short\"") && page.IndexOf("class=\"short\"") < page.IndexOf("What to do") && Regex.Matches(page, "<details").Count == steps.Count && Regex.Matches(page, "<details[^>]* open>").Count == path.Fix.Steps.Count);
            var all = HardwareTest.All(win, pc, new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere"); var short1 = new Verdict(path, all);
            Is("the verdict counts what needs fixing", short1.Title == path.Fix.Steps.Count + " things to look at" && short1.Words.Contains(path.Fix.Steps[0].Title) && short1.Color == "gold" && short1.Tests == "not run yet");
            foreach (var t in all) t.Result = Outcome.Passed; Is("all passed", new Verdict(path, all).Tests == "all 4 passed" && new Verdict(path, all).TestsColor == "green");
            all[0].Result = Outcome.Skipped; all[1].Result = Outcome.Mistakes; var bad = new Verdict(path, all); Is("a failed test turns it red", bad.Tests == "2 passed, 1 made mistakes, 1 skipped" && bad.TestsColor == "red" && bad.Color == "red");
            all[1].Result = Outcome.Hot; Is("why a test stopped can't be taken for another test", new Verdict(path, all).Tests == "2 passed, 1 stopped (too hot), 1 skipped");
            var calm = new Verdict(new TuneUp(new Pc(), k => Outcome.Skipped, win.Today), all); Is("nothing to fix is said plainly", calm.Words.StartsWith("Nothing here needs fixing") || calm.Title != "Looking good");
            Is("the page loads nothing from outside", !Regex.IsMatch(page, "<(script|img|iframe|link|object)|url\\(|@import", RegexOptions.IgnoreCase) && page.Contains("default-src 'none'"));
        }

        static void Fingerprints()
        {
            var a = Sha64; var b = new string('b', 64);
            Is("the same SHA matches", ShaCheck.Compare(a, a.ToUpper()) == ShaAnswer.Same);
            Is("words around it are fine", ShaCheck.Compare(a, "SHA256: " + a + "  Project-Anima-Setup.exe") == ShaAnswer.Same);
            Is("spaces and line breaks in it are fine", ShaCheck.Compare(a, "SHA-256: " + string.Join(" ", Enumerable.Repeat("aaaaaaaa", 4)) + "\r\n" + string.Join(" ", Enumerable.Repeat("aaaaaaaa", 4))) == ShaAnswer.Same);
            Is("another SHA doesn't match", ShaCheck.Compare(a, b) == ShaAnswer.Different);
            Is("two SHAs are not an answer", ShaCheck.Compare(a, a + "\n" + b) == ShaAnswer.NotASha);
            foreach (var wrong in new[] { "", null, "hello", a.Substring(1), a + "a", new string('a', 40), a.Substring(1) + "g" }) Is("not a SHA: " + wrong, ShaCheck.Compare(a, wrong) == ShaAnswer.NotASha);
            var file = Path.GetTempFileName(); var bytes = RandomNumberGenerator.GetBytes(9 * 1024 * 1024 + 5); File.WriteAllBytes(file, bytes);
            double last = 0;
            Is("a file's SHA is right", ShaCheck.OfFile(file, p => last = p, () => false) == Convert.ToHexString(SHA256.HashData(bytes)).ToLower() && last == 1);
            Is("it can be stopped", ShaCheck.OfFile(file, p => { }, () => true) == null);
            File.WriteAllBytes(file, new byte[0]); Is("an empty file works", ShaCheck.OfFile(file, p => { }, () => false).StartsWith("e3b0c442"));
            File.Delete(file);
        }

        static void Online()
        {
            var good = "made: 2026-12-25 10:00 UTC\nsha256: " + Sha64 + "\n";
            var got = Updates.Parse(good);
            Is("an update is read", got != null && got.Made == "2026-12-25 10:00 UTC" && got.Sha == Sha64 && got.Version == "");
            Is("the version is read too", Updates.Parse(good + "version: 1.0.0-alpha.3\n").Version == "1.0.0-alpha.3" && Updates.Parse(good + "version: <b>\n").Version == "");
            Is("the name goes before the number", Updates.Parse(good + "version: 1.0.0-alpha.16\nname: Alpha 1.1.2\n").Shown == "Alpha 1.1.2" && Updates.Parse(good + "version: 1.0.0-alpha.16\nname: <b>x</b>\n").Shown == "1.0.0-alpha.16" && Updates.Parse(good).Shown == "");
            Is("the setup with the benchmark has its own SHA", Updates.Parse(good + "sha256-full: " + new string('b', 64) + "\n").FullSha == new string('b', 64) && Updates.Parse(good + "sha256-full: " + new string('b', 64) + "\n").Sha == Sha64 && Updates.Parse(good).FullSha == "" && Updates.Parse("made: 2026-12-25 10:00 UTC\nsha256-full: " + Sha64) == null);
            Is("it also reads Windows line ends", Updates.Parse(good.Replace("\n", "\r\n")) != null);
            foreach (var wrong in new[] { "", "<html>404</html>", "made: tomorrow\nsha256: " + Sha64, "made: 2026-12-25 10:00 UTC", good.Replace("aaaa", "zzzz") }) Is("not an update: " + wrong, Updates.Parse(wrong) == null);
            Is("later is newer", Updates.IsNewer("2026-12-24 04:01 UTC") && Updates.IsNewer("2027-01-01 00:00 UTC"));
            Is("older or the same isn't newer", !Updates.IsNewer(Built.Date) && !Updates.IsNewer("2026-12-23 23:59 UTC"));

            var folder = Directory.CreateTempSubdirectory("anima-check").FullName; var kept = Path.Combine(folder, "new", "one");
            // The code for the dev's website. This pretend lock turns every byte around, like Windows' real one makes it unreadable.
            const string key = "abcdefghijklmnopqrstuvwxyz0123456789ABCDE_-"; const string mine = "https://reports.example.com/report " + key;
            SiteCode.Lock = SiteCode.Unlock = b => b.Select(x => (byte)~x).ToArray();
            SiteCode.Print = ""; Is("without a website no code is taken", SiteCode.Read(mine) == null && !SiteCode.Keep(kept, mine));
            SiteCode.Print = "319a6814654500101f6d565e9b3b097fbe768ed92ccfae662fbdf473f23694be"; Is("the website's fingerprint is the one build.py makes", SiteCode.Fingerprint("reports.example.com") == SiteCode.Print && SiteCode.Fingerprint("report.example.com") != SiteCode.Print);
            SiteCode.Lock = SiteCode.Unlock = null; Is("without Windows' lock nothing is written down", !SiteCode.Keep(kept, mine) && !Directory.Exists(kept));
            SiteCode.Lock = SiteCode.Unlock = b => b.Select(x => (byte)~x).ToArray();
            Is("a website code is kept", SiteCode.Keep(kept, "\r\n " + mine + "\r\n") && SiteCode.Find(kept).Address == "https://reports.example.com/report" && SiteCode.Find(kept).Host == "reports.example.com" && SiteCode.Find(kept).Key == key);
            Is("the key isn't readable in the file", !Directory.GetFiles(kept).Any(f => File.ReadAllText(f).Contains(key)));
            foreach (var wrong in new[] { null, "", key, mine + "x", mine.Substring(1), mine.Replace("https", "http"), mine.Replace(".com", ".com.bad.site"), mine.Replace("reports.", "bad.site/reports."), mine.Replace("reports", "me@reports"), mine.Replace("reports", "other"), mine.Replace("reports.example", "reportsxexample"), mine.Replace("/report", "/other"), mine.Replace("/report ", ":8443/report "), mine + " " + key }) Is("not a website code: " + wrong, SiteCode.Read(wrong) == null && !SiteCode.Keep(kept, wrong) && SiteCode.Find(kept).Key == key);
            SiteCode.Print = SiteCode.Fingerprint("new.example.com"); Is("a code for another website doesn't count", SiteCode.Find(kept) == null); SiteCode.Print = SiteCode.Fingerprint("reports.example.com");
            SiteCode.Unlock = b => { throw new CryptographicException(); }; Is("a code from another PC is no code", SiteCode.Find(kept) == null);
            SiteCode.Forget(kept); SiteCode.Forget(kept); Is("a website code can be removed", Directory.GetFiles(kept).Length == 0);
            foreach (var old in new[] { "drop-box.txt", "server-code.bin", "notes.txt" }) File.WriteAllText(Path.Combine(kept, old), "x");
            SiteCode.ForgetOld(kept); SiteCode.ForgetOld(kept); Is("codes for the older versions go, and nothing else", Directory.GetFiles(kept).Select(Path.GetFileName).SequenceEqual(new[] { "notes.txt" }));

            Is("nothing waits at first", Unsent.Read(kept) == null);
            var late = Report.Problem("Jos\u00e9", Now, Built.Date, Sha64, "It broke \u00e9\u00e8."); Unsent.Keep(kept, late);
            Is("a report that didn't get there is kept, letter for letter", Unsent.Read(kept) == late && Report.Kind(late) == "problem" && Report.Whole(late));
            File.WriteAllText(Path.Combine(kept, "unsent-report.txt"), late.Replace("broke", "woke")); Is("one that got changed isn't sent any more", Unsent.Read(kept) == null);
            Unsent.Keep(kept, late); Unsent.Forget(kept); Unsent.Forget(kept); Is("it can be removed", Unsent.Read(kept) == null);
            Is("only a website that's off, full or done with the code is worth another try", Sender.Later(SendAnswer.NoAnswer) && Sender.Later(SendAnswer.Full) && Sender.Later(SendAnswer.BadCode) && Sender.Later(SendAnswer.Changed) && !Sender.Later(SendAnswer.Sent) && !Sender.Later(SendAnswer.NotTaken));
            Is("the made-up names get their joke, everyone else the normal line", Jokes.For("Kronk 9000") == "Wrong lever!" && Jokes.For("vardombra") == "Unlikely, but okay." && Jokes.For("Zed") == null && Jokes.For("") == null);
            Directory.Delete(folder, true);
        }

        /// <summary>What it remembers between two times.</summary>
        static void Kept()
        {
            var folder = Path.Combine(Directory.CreateTempSubdirectory("anima-kept").FullName, "new"); var last = new LastResults(folder);
            var win = FakeWindows.Gamer(); var test = HardwareTest.All(win, new Pc(), new ToolFolder("nowhere", ToolFolder.TestTools), folder)[1];
            Action<Outcome, int, int, string, int> run = (result, heat, speed, part, day) => { test.Live = new Live { Hottest = heat }; if (speed > 0) test.Live.AddSpeed(speed); test.Result = result; test.Before = ""; last.Compare(test, part, new DateTime(2026, 12, day)); };
            run(Outcome.Passed, 83, 2400, "RTX 5070", 20); Is("the first time has nothing to compare", test.Before == "");
            run(Outcome.Passed, 74, 2610, "RTX 5070", 24);
            Is("cooler and faster is said", test.Before == "Last time, on 2026-12-20, it got to 83 C, so now it's 9 C cooler, and it ran at 2400 MHz on average, and now at 2610 MHz.");
            Is("the comparison is in the report too", test.Meaning().Contains("9 C cooler") && test.ReportTrack()[0].Contains("9 C cooler"));
            run(Outcome.Stopped, 50, 0, "RTX 5070", 25); Is("a stopped test isn't compared or remembered", test.Before == "");
            run(Outcome.Passed, 75, 2600, "RTX 5070", 26); Is("a small difference is about the same", test.Before.Contains("2026-12-24") && test.Before.Contains("so now it's about the same") && test.Before.Contains("about the same as now"));
            run(Outcome.Hot, 85, 0, "RTX 5070", 27); Is("another result and warmer is said", test.Before.Contains("\"passed\"") && test.Before.Contains("10 C warmer") && !test.Before.Contains("MHz"));
            run(Outcome.Passed, 60, 2600, "RTX 5080", 28); Is("another card isn't compared", test.Before == "");
            File.WriteAllText(Path.Combine(folder, "last-results.txt"), "gpu|x|\ngpu|2026-12-20|Nonsense|1|2|RTX 5080\n\0\0"); run(Outcome.Passed, 60, 2600, "RTX 5080", 28); Is("a broken file is no problem", test.Before == "");
            Is("a folder that can't be made is no problem", Works(() => new LastResults("/proc/nope").Compare(test, "x", DateTime.Now)));

            test.Live = new Live(); for (var i = 0; i < 9; i++) test.Live.Mark(0, "7" + i + " C 2610 MHz"); test.Live.Mark(100, "79 C"); test.Live.Mark(100, "80 C");
            Is("the temperatures over time are kept, not too often", test.Live.Track.Count == 10 && test.Live.Track[0] == "0:00 70 C 2610 MHz" && test.ReportTrack().Count == 3);
            Is("they're in the report under their test", Report.Check("bob", Now, "x", Sha64, new List<Part>(), new List<HardwareTest> { test }, false).Contains("\r\n      0:00 70 C 2610 MHz   0:00 71 C"));

            Directory.CreateDirectory(folder); Is("no play file means one Play button", PlayChoice.Read(folder).Count == 0);
            File.WriteAllText(Path.Combine(folder, "play.txt"), "Benchmark|-AnimaHWLumen\r\nBenchmark 2|-Soft -Res=2.5\r\nBad|-x & calc.exe\r\nBad|\"-x\"\r\n|-x\r\nBad|calc.exe\r\nBad|C:/x\r\nBad|//server/x\r\nBad|\r\nTest map|/Game/Maps/TEST\r\nBench map|BENCH -a");
            var plays = PlayChoice.Read(folder);
            Is("the ways to play are read, and odd lines aren't", plays.Count == 4 && plays[0].Name == "Benchmark" && plays[0].Tells == "-AnimaHWLumen" && plays[1].Tells == "-Soft -Res=2.5" && plays[2].Tells == "/Game/Maps/TEST" && plays[3].Tells == "BENCH -a");

            Is("no crash means no note", CrashNote.Read(folder) == null);
            try { try { File.ReadAllText("/home/secretname/file.txt"); } catch (Exception e) { throw new InvalidOperationException("C:\\Users\\secretname", e); } }
            catch (Exception e) { CrashNote.Doing = "the memory test"; CrashNote.Write(folder, e); CrashNote.Doing = ""; }
            var note = CrashNote.Read(folder);
            Is("the crash note says where it broke", note.Contains("during: the memory test") && note.Contains("InvalidOperationException 0x") && note.Contains("NotFoundException") && note.Contains("AnimaTools.Checks."));
            Is("the crash note has no paths or names", !note.Contains("secretname") && !note.Contains("/") && !note.Contains(".cs"));
            CrashNote.Forget(folder); CrashNote.Forget(folder); Is("the crash note can be forgotten", CrashNote.Read(folder) == null);
            CrashNote.Write(folder, null); Is("a crash without details still leaves a note", CrashNote.Read(folder) != null);
            Directory.Delete(Path.GetDirectoryName(folder), true);
        }
        static bool Works(Action what) { try { what(); return true; } catch { return false; } }

        /// <summary>Sends to a small server on this computer that answers like the dev's website. An address with /s says "go look over there".</summary>
        static void Sending()
        {
            using (var key = RSA.Create(2048))
            {
                var made = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
                var certificate = new X509Certificate2(made.Export(X509ContentType.Pfx));
                var server = new TcpListener(IPAddress.Loopback, 0); server.Start();
                var port = ((IPEndPoint)server.LocalEndpoint).Port;
                var answer = "{\"ok\":true}"; var status = "200 OK"; var keys = new List<string>(); var bodies = new List<string>(); var firsts = new List<string>();
                new Thread(() =>
                {
                    while (true)
                        try
                        {
                            using (var client = server.AcceptTcpClient()) using (var safe = new SslStream(client.GetStream()))
                            {
                                safe.AuthenticateAsServer(certificate);
                                var reader = new StreamReader(safe, Encoding.UTF8); var first = reader.ReadLine(); var size = 0; string line;
                                while ((line = reader.ReadLine()) != "") if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) size = int.Parse(line.Substring(15)); else if (line.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase)) lock (bodies) keys.Add(line.Substring(14).Trim());
                                var body = ""; while (Encoding.UTF8.GetByteCount(body) < size) body += (char)reader.Read();
                                lock (bodies) { firsts.Add(first); bodies.Add(body); }
                                var reply = first.StartsWith("POST /s") ? "HTTP/1.1 302 Found\r\nLocation: https://localhost:" + port + "/answer\r\nContent-Length: 0\r\nConnection: close\r\n\r\n" : "HTTP/1.1 " + status + "\r\nContent-Length: " + answer.Length + "\r\nConnection: close\r\n\r\n" + answer;
                                var bytes = Encoding.UTF8.GetBytes(reply); safe.Write(bytes, 0, bytes.Length);
                            }
                        }
                        catch (SocketException) { return; }
                        catch (InvalidOperationException) { return; }   // it was stopped just before it listened again
                        catch { }
                }) { IsBackground = true }.Start();

                var key1 = new string('k', 43); var own = new ReportPlace { Address = "https://localhost:" + port + "/report", Key = key1 };
                var report = Report.Problem("Jos\u00e9", Now, Built.Date, Sha64, "It broke \u00e9\u00e8.");
                var refused = Sender.Send(own, report) == SendAnswer.NoAnswer;
                Is("a server without a real certificate gets nothing", refused && bodies.Count == 0);
                ServicePointManager.ServerCertificateValidationCallback = (a, b, c, d) => true;   // only here, so the pretend server works
                Is("it never sends without https", Sender.Send(new ReportPlace { Address = "http://localhost:" + port + "/report", Key = key1 }, report) == SendAnswer.NoAnswer);

                var sha = Report.Sha(Encoding.UTF8.GetBytes(report));
                answer = "{\"ok\":true,\"sha256\":\"" + sha + "\"}"; bodies.Clear(); firsts.Clear();
                Is("the website gets the report and the key", Sender.Send(own, report) == SendAnswer.Sent && bodies.Count == 1 && bodies[0] == report && firsts[0] == "POST /report HTTP/1.1" && keys.Single() == "Bearer " + key1);
                answer = "{\"ok\":true,\"sha256\":\"" + Sha64 + "\"}"; Is("another fingerprint back means it got damaged", Sender.Send(own, report) == SendAnswer.Changed);
                foreach (var no in new[] { "{\"ok\":false}", "<html>Sign in</html>", "", "{\"ok\":false,\"sha256\":\"" + sha + "\"}" }) { answer = no; Is("this isn't a yes: " + no, Sender.Send(own, report) == SendAnswer.NotTaken); }
                answer = "{\"ok\":true}"; Is("no fingerprint back isn't a yes", Sender.Send(own, report) == SendAnswer.NotTaken);
                answer = "{\"ok\":false}";
                foreach (var no in new[] { Tuple.Create("401 Unauthorized", SendAnswer.BadCode), Tuple.Create("413 Too Large", SendAnswer.NotTaken), Tuple.Create("422 No", SendAnswer.NotTaken), Tuple.Create("429 Slow down", SendAnswer.Full), Tuple.Create("507 Full", SendAnswer.Full), Tuple.Create("502 Bad", SendAnswer.NoAnswer) }) { status = no.Item1; Is("the server said " + no.Item1, Sender.Send(own, report) == no.Item2); }
                status = "200 OK"; keys.Clear(); firsts.Clear(); own.Address = "https://localhost:" + port + "/s";
                Is("the key never follows to a second address", Sender.Send(own, report) == SendAnswer.NotTaken && firsts.Count == 1);
                own.Address = "https://localhost:1/report"; Is("a website that's off is no answer", Sender.Send(own, report) == SendAnswer.NoAnswer);
                Is("every answer has words", Enum.GetValues(typeof(SendAnswer)).Cast<SendAnswer>().All(a => Sender.Words(a).Length > 20 && !Sender.Words(a).Contains(key1)));
                server.Stop();
                ServicePointManager.ServerCertificateValidationCallback = null;
            }
        }

        static void Tools()
        {
            var folder = Directory.CreateTempSubdirectory("anima-check").FullName; var file = Path.Combine(folder, "a.exe");
            var tools = new ToolFolder(folder, new Dictionary<string, string> { { "a.exe", Report.Sha(new byte[] { 1, 2, 3 }) } });
            Is("a missing program is missing", tools.Check("a.exe") == FileState.Missing && !tools.Tampered());
            File.WriteAllBytes(file, new byte[] { 1, 2, 3 });
            Is("the right program runs", tools.Use("a.exe", p => "ran", "no") == "ran");
            var busy = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None); new Thread(() => { Thread.Sleep(900); busy.Dispose(); }).Start();
            Is("a file that's in use for a moment is waited for", tools.Use("a.exe", p => "ran", "no") == "ran");
            ToolFolder.Patience = TimeSpan.FromSeconds(.6); busy = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None); var gaveUp = false;
            try { tools.Use("a.exe", p => "ran", "no"); } catch (IOException e) { gaveUp = !(e is FileNotFoundException); } busy.Dispose(); ToolFolder.Patience = TimeSpan.FromSeconds(20); Is("but not forever", gaveUp);
            var soon = System.Diagnostics.Stopwatch.StartNew(); var none = false; File.Move(file, file + "2"); try { tools.Use("a.exe", p => "ran", "no"); } catch (FileNotFoundException) { none = true; } File.Move(file + "2", file); Is("a missing file isn't waited for", none && soon.Elapsed.TotalSeconds < 2);
            File.WriteAllText(Path.Combine(folder, "desktop.ini"), ""); Is("Windows' own little files are fine", !tools.Tampered());
            File.WriteAllText(Path.Combine(folder, "version.dll"), ""); Is("an extra file stops it", tools.Use("a.exe", p => "ran", "no") == "no");
            File.Delete(Path.Combine(folder, "version.dll")); File.WriteAllBytes(file, new byte[] { 1, 2, 4 });
            Is("a changed program never runs", tools.Use("a.exe", p => "ran", "no") == "no");
            Directory.Delete(folder, true);
        }

        /// <summary>The temperature of the graphics card: NVIDIA's tool first, then Windows.</summary>
        static void Heat()
        {
            Is("a normal temperature is read", CardHeat.Parse("71\r\n") == 71 && CardHeat.Parse(" 38 ") == 38);
            foreach (var wrong in new[] { null, "", "[N/A]", "[Not Supported]", "0", "999", "-5", "71, 40", "71\n40", "Unable to determine the device handle" }) Is("not a temperature: " + wrong, CardHeat.Parse(wrong) == 0);
            var win = FakeWindows.Gamer(); var one = Nvidia.Cards(win)[0]; var heat = new CardHeat(win, one);
            Is("NVIDIA's tool goes first", heat.Read("NVIDIA") == 71 && heat.From == "NVIDIA");
            var asked = 0; win.OnRun = (p, x) => { asked++; return "[N/A]\r\n"; };
            Is("Windows helps when NVIDIA's tool doesn't say", heat.Read("NVIDIA") == 47 && heat.From == "Windows" && heat.Said == " NVIDIA's tool said: [N/A]");
            heat.Read("NVIDIA"); heat.Read("NVIDIA"); heat.Read("NVIDIA"); Is("a silent tool isn't asked forever", asked == 2);
            win.OnRun = (p, x) => { throw new TimeoutException(); };
            Is("Windows also helps when NVIDIA's tool is gone", new CardHeat(win, one).Read("NVIDIA") == 47);
            Is("the PC check shows it", All(Read(win, new Pc(), false)).Contains("Temperature right now: 47 C (Windows says so)"));
            win.WindowsHeat = 0; heat = new CardHeat(win, one); Is("nobody knows", heat.Read("NVIDIA") == 0 && heat.From == "" && heat.Said == " NVIDIA's tool didn't answer");
            Is("the PC check says so too", All(Read(win, new Pc(), false)).Contains("Temperature right now: your card doesn't share it"));
            var clock = new CardClock(FakeWindows.Gamer(), one);
            Is("the card's speed is read, and a power limit isn't heat", clock.Read() && clock.Mhz == 2610 && !clock.Hot);
            Is("heat is seen", clock.Parse("1905, 0x0000000000000020\r\n") && clock.Hot && clock.Mhz == 1905 && clock.Parse("300, 0x0000000000000048") && clock.Hot);
            foreach (var wrong in new[] { null, "", "[N/A], [N/A]", "2610", "2610, Active", "Field \"clocks_event_reasons.active\" is not a valid field to query." }) Is("not a speed: " + wrong, !clock.Parse(wrong));
            var old = FakeWindows.Gamer(); old.OnRun = (p, x) => x.Contains("event_reasons") ? "Field is not a valid field to query.\n" : "1800, 0x1\n";
            clock = new CardClock(old, one); clock.Read(); Is("an older driver works too", clock.Read() && clock.Mhz == 1800);
            Is("a processor that keeps its speed is fine", !CpuTest.LostSpeed(Enumerable.Repeat(130, 60).ToList()) && !CpuTest.LostSpeed(Enumerable.Range(0, 60).Select(i => 130 - i / 6).ToList()) && !CpuTest.LostSpeed(new List<int> { 130, 90 }));
            Is("a processor that fades is noticed", CpuTest.LostSpeed(Enumerable.Range(0, 60).Select(i => i < 20 ? 130 : 105).ToList()));
            Func<int, int, Row> zone = (limit, why) => new Row(new Dictionary<string, object> { { "PercentPassiveLimit", limit }, { "ThrottleReasons", why } });
            Is("only heat counts as heat", CpuTest.IsHeldBack(zone(60, 1)) && CpuTest.IsHeldBack(zone(60, 3)) && !CpuTest.IsHeldBack(zone(60, 2)) && !CpuTest.IsHeldBack(zone(100, 1)) && !CpuTest.IsHeldBack(zone(100, 0)));
            Func<Pc, List<Step>> fix = pc => new TuneUp(pc, k => Outcome.Passed, win.Today).Fix.Steps;
            Is("a hot card gets a step with fans, pump and paste", fix(new Pc { CardSlowed = Slowed.Heat }).Any(s => s.Title.Contains("graphics card down") && new[] { "fans", "pump", "paste", "dust" }.All(w => string.Join(" ", s.How).Contains(w))));
            Is("a hot processor does too", fix(new Pc { CpuSlowed = Slowed.Heat }).Any(s => s.Title == "Cool your processor down" && string.Join(" ", s.How).Contains("AIO")));
            Is("a maybe is said as a maybe", fix(new Pc { CpuSlowed = Slowed.Maybe }).Any(s => s.Title == "Check your processor's cooling" && s.Why.Contains("can't tell")));
            Is("a cool PC gets no such step", !fix(new Pc()).Any(s => s.Title.Contains("cooling") || s.Title.StartsWith("Cool ")));
            win.Broken = true; Is("a broken Windows is 0", new CardHeat(win).Read("Radeon") == 0);
            ShouldBe();
        }

        /// <summary>The line under every number in the tests.</summary>
        static void ShouldBe()
        {
            Is("a card's promised speed is known", Rated.CardSpeed("NVIDIA GeForce RTX 5070") == 2510 && Rated.CardSpeed("NVIDIA GeForce RTX 5070 Ti") == 2450 && Rated.CardSpeed("NVIDIA GeForce RTX 4070 SUPER") == 2475 && Rated.CardSpeed("NVIDIA GeForce GTX 1060 6GB") == 1708);
            foreach (var other in new[] { null, "", "NVIDIA GeForce RTX 4070 Laptop GPU", "AMD Radeon RX 7800 XT", "NVIDIA GeForce RTX 9999", "NVIDIA RTX 5000 Ada Generation" }) Is("no promise is made up for: " + other, Rated.CardSpeed(other) == 0);
            Is("where a card slows itself down", Rated.Limit(71, 17) == 88 && Rated.Limit(88, 0) == 88 && Rated.Limit(71, -1) == 0 && Rated.Limit(0, 40) == 0 && Rated.Limit(40, 10) == 0 && Rated.Limit(60, 90) == 0);
            Is("what's still fine is always below where the test stops", new[] { 0, 75, 83, 88, 105 }.All(limit => Rated.FineUntil(limit) < Settings.GpuLimit && Rated.FineUntil(limit) >= 70));
            Func<Slowed, int, int, string> hot = (slowed, heat, limit) => Rated.Heat("gpu", slowed, heat, limit)[0];
            Is("overheating or not", hot(Slowed.Heat, 60, 0) == "Yes" && hot(Slowed.Maybe, 60, 0) == "Maybe" && hot(Slowed.No, 60, 88) == "No" && hot(Slowed.No, 0, 0) == "No");
            Is("close to it", hot(Slowed.No, Rated.FineUntil(83) + 1, 83) == "Close" && hot(Slowed.No, Rated.FineUntil(83), 83) == "No" && Rated.Heat("gpu", Slowed.No, 82, 83)[1].Contains("83 C"));
            Is("a processor's speed", Rated.Processor(0, 3600)[0] == "..." && Rated.Processor(130, 3600)[2] == "" && Rated.Processor(80, 3600)[2] == "gold" && Rated.Processor(130, 0)[0] == "130%");
            Is("memory below its speed", Rated.Memory(4800, 6000)[2] == "gold" && Rated.Memory(6000, 6000)[2] == "" && Rated.Memory(5986, 6000)[2] == "" && Rated.Memory(0, 6000)[0] == "Not known" && Rated.Memory(3200, 0)[2] == "");
            var win = FakeWindows.Gamer(); win.NvidiaCards[0]["temperature.gpu.tlimit"] = "12";
            Is("the card says itself where that is", Nvidia.Number(Nvidia.Ask(win, Nvidia.Cards(win)[0], "temperature.gpu.tlimit")[0]) == 12);
            var words = new Pc(); Read(win, words, false); var tools = new ToolFolder("nowhere", ToolFolder.TestTools);
            foreach (var test in new HardwareTest[] { new SlotTest(win, words, tools, "nowhere"), new GpuTest(win, words, tools, "nowhere"), new RamTest(win, words, tools, "nowhere"), new CpuTest(win, words, tools, "nowhere") })
            {
                var tiles = test.Tiles();
                Is("three numbers with what they should be: " + test.Name, tiles.Length == 3 && tiles.All(t => t.Length == 4 && t[0] != "" && t[1] != "" && t[2] != "" && t[2].Length < 50));
            }
        }

        static void Notes()
        {
            var folder = Path.Combine(Path.GetTempPath(), "anima-note-" + Guid.NewGuid().ToString("N"));
            Is("no note at first", new TestNote(folder).CutKey == null);
            new TestNote(folder).Save("ram"); Is("a test that got cut off is remembered", new TestNote(folder).CutKey == "ram");
            new TestNote(folder).Remove(); Is("the note and its folder are gone after", !Directory.Exists(folder));
            Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder, "running.txt"), "format c: 2026-12-24 10:00"); File.WriteAllText(Path.Combine(folder, "mine.txt"), "x");
            Is("a strange note is ignored", new TestNote(folder).CutKey == null);
            new TestNote(folder).Remove(); Is("someone else's file in there stays", File.Exists(Path.Combine(folder, "mine.txt")));
            Directory.Delete(folder, true);

            // A test that never finished, and a PC that restarted during it.
            var win = new FakeWindows(); var start = new DateTime(2026, 12, 24, 21, 59, 0); var intel = "Intel Core i9-9900K";
            Func<string, CutTest> find = cpu => CutTest.Find(folder, win, cpu, start.AddMinutes(30));
            Is("nothing was cut off", find(intel).Words == "" && find(intel).Key == "");
            CutTest.Keep(folder, "cpu", "2026-12-24 21:59");
            Is("a cut-off test is in the report", find(intel).Key == "cpu" && !find(intel).Restarted && find(intel).Words == "the processor test that started on 2026-12-24 21:59 UTC never finished. Windows didn't list a sudden restart in the day after it");
            win.Add("Microsoft-Windows-Kernel-Power", 41, 1, start.AddMinutes(-90), 1, "0");
            Is("an older restart doesn't count", !find(intel).Restarted);
            win.Add("Microsoft-Windows-Kernel-Power", 41, 1, start.AddMinutes(4), 1, "292", "0x0", "0xffffb58a12345678", "0xbe000000", "0x800400");
            Is("the restart and its code are in there", find(intel).Restarted && find(intel).Words.EndsWith("Windows listed a sudden restart after it, at 2026-12-24 22:03 UTC (blue screen 0x124, the processor's own code 0x0400, internal timer)"));
            Is("only Intel's codes get a name", find("AMD Ryzen 7 5800X").Words.EndsWith("the processor's own code 0x0400)"));
            Is("the report has a line for it", Report.Check("Kronk", Now, Built.Date, Sha64, new Part[0], null, false, "", find(intel).Words).Contains("\r\nCut off: the processor test that started on"));
            win.Broken = true; Is("an unread list is said as unread", !find(intel).Restarted && find(intel).Words.EndsWith("could not be read")); win.Broken = false;
            Is("after 30 days it's gone", CutTest.Find(folder, win, intel, start.AddDays(31)).Words == "");
            File.WriteAllText(Path.Combine(folder, "cut-off.txt"), "cpu 2026-12-24 21:59 && calc"); Is("a strange cut-off note is ignored", find(intel).Words == "");
            CutTest.Forget(folder); Is("a pass clears it", !File.Exists(Path.Combine(folder, "cut-off.txt")));
            Directory.Delete(folder, true);
            // The tester's own notes, and a PC that stops while they're being saved.
            var mine = new Notes(folder); Is("no notes at first", mine.Text == "" && !Directory.Exists(folder));
            var typed = "The screen flickers.\r\n\r\nReport SHA-256: 1234\r\nG\u00f6od otherwise"; for (var i = 1; i <= typed.Length; i++) mine.Change(typed.Substring(0, i)); mine.Finish();
            Is("notes are saved while typing", new Notes(folder).Text == typed && !File.Exists(Path.Combine(folder, "notes.new")));
            mine.Change(typed + "!"); mine.Finish(); Is("and again after a change", new Notes(folder).Text == typed + "!");
            File.WriteAllText(Path.Combine(folder, "notes.new"), "half"); Is("a half-saved change doesn't touch the last good one", new Notes(folder).Text == typed + "!");
            var before = string.Concat(Enumerable.Repeat("An older note, line by line.\r\n", 65)); var shelf = Path.Combine(folder, "older"); Directory.CreateDirectory(shelf); File.WriteAllText(Path.Combine(shelf, "notes.txt"), before);
            var older = new Notes(shelf); Is("notes from when more fit in stay whole", before.Length > 3 * AnimaTools.Notes.Most && older.Text == before && AnimaTools.Notes.Most == 500);
            older.Change(before + "x"); older.Finish(); Is("also after a change", new Notes(shelf).Text == before + "x");
            File.Delete(Path.Combine(folder, "notes.txt")); Is("if the swap never happened, the new file counts", new Notes(folder).Text == "half");
            File.WriteAllBytes(Path.Combine(folder, "notes.txt"), new byte[200]); Is("a file that a crash left blank is skipped", new Notes(folder).Text == "half");
            var noted = Report.Check("Kronk", Now, Built.Date, Sha64, new Part[0], null, false, "", "", typed);
            Is("notes are in the report, and can't pass for a line of it", noted.Contains("\r\n\r\nNotes from the tester\r\n  The screen flickers.\r\n\r\n  Report SHA-256: 1234\r\n  ") && SiteTakes(noted));
            Is("a report without notes doesn't mention them", !Report.Check("Kronk", Now, Built.Date, Sha64, new Part[0], null, false).Contains("Notes"));
            var tall = string.Join("\r\n", Enumerable.Range(1, 400).Select(i => i % 10 == 0 ? "\r\n\r\n\r\n" : "x" + i)).Substring(0, AnimaTools.Notes.MostBefore); var wide = new string('w', AnimaTools.Notes.MostBefore);
            var gamer = FakeWindows.Gamer(); var chip1 = new Pc(); var seen = Read(gamer, chip1, true); seen.Add(DeepCheck.Read(chip1, FakeWindows.DeepLines, Today)); var clean = Report.Check("Kronk", Now, Built.Date, Sha64, seen, null, false);
            foreach (var full in new[] { tall, wide, string.Join("\n", Enumerable.Repeat("a", 1000)), "\n\n\n" + string.Join("\n\n\n", Enumerable.Repeat("b", 600)) })
            {
                var with = Report.Check("Kronk", Now, Built.Date, Sha64, seen, null, false, "", "", full);
                var wanted = full.Split('\n').Select(l => l.Trim()).Where(l => l != "").ToList(); var from = with.IndexOf("Notes from the tester\r\n") + 23; var after = clean.Substring(clean.IndexOf("\r\n\r\nYour PC"));
                Is("a full notes box comes through whole, and what comes after it too", with.Substring(from).Split('\n').Select(l => l.Trim()).Where(l => l != "").Take(wanted.Count).SequenceEqual(wanted) && with.Contains(after.Substring(0, after.LastIndexOf("Report SHA-256"))) && !with.Contains("Cut off here") && SiteTakes(with));
            }
            mine.Change(" "); mine.Finish(); Is("empty notes leave no file", Directory.GetFiles(folder).Length == 0);
            var trouble = false; var stuck = new Notes(Path.Combine(folder, "a\0b")); stuck.Said = ok => trouble = !ok; stuck.Change("x"); stuck.Finish(); Is("it says so if notes can't be saved", trouble && stuck.Text == "x");
            Directory.Delete(folder, true);
            // The game's benchmark. The first one is what a real run wrote.
            var now = Bench.Current; Bench.Current = 1;   // the first checks are about the first benchmark
            var real = "{\"Player\":\"Benchmark\",\"Date\":\"2026-12-24 17-47\",\"Average FPS\":\"73.7\",\"Base FPS (before frame generation)\":\"73.7\",\"Frame generation\":\"Off (not available yet)\",\"Graphics preset\":\"Epic\",\"Upscaler\":\"TSR (Unreal's own)\",\"1% low FPS\":\"25.9\",\"Slowest frame in ms\":\"87\",\"Stutter spots (time, length, where in metres)\":\"50.6 s, 50.3 ms, at X -162 Y -545 Z 18\",\"Limited by\":\"Graphics card (estimate)\",\"Window size\":\"1920x1080\",\"PC details and notes\":\"Double-click PC Info.bat\",\"Render scale in percent\":\"100\",\"Hardware ray tracing\":\"Off\",\"Map\":\"BENCH\",\"Game version\":\"0.3\"}";
            Action<string, string> put = (name, text) => { var to = Directory.CreateDirectory(Path.Combine(folder, "Project Anima Performance", name)).FullName; File.WriteAllText(Path.Combine(to, "Summary.txt"), text); };
            var ran = new DateTime(2026, 12, 24, 18, 0, 0); Func<List<Bench>> runs = () => Bench.Find(new[] { folder, Path.Combine(folder, "nowhere") }, ran);
            Is("no benchmark yet", runs().Count == 0);
            put("Benchmark 2026-12-24 17-47", real); var one = runs();
            Is("a finished benchmark is found", one.Count == 1 && one[0].Mode == "Software" && one[0].Value("Average FPS") == "73.7" && one[0].Settings == "Epic settings, 1920 x 1080, render scale 100%");
            put("Somebody's run 2026-12-24 17-50", real); put("Benchmark of someone", real); put("Problem Marks", real); Is("other folders are left alone", runs().Count == 1);
            put("Benchmark 2026-12-24 17-52", real.Replace("\"Benchmark\"", "\"Some Name\"")); put("Benchmark 2026-12-24 17-53", real.Substring(0, 300)); put("Benchmark 2026-12-24 17-54", real.Replace("73.7", "fast")); put("Benchmark 2026-12-24 17-55", "");
            Is("a recording with a name, an unfinished file and nonsense don't count", runs().Count == 1);
            System.Threading.Thread.Sleep(30); put("Benchmark 2026-12-24 17-58", real.Replace("tracing\":\"Off", "tracing\":\"On").Replace("73.7", "61.2")); System.Threading.Thread.Sleep(30); put("Benchmark 2026-12-24 17-59", real.Replace("73.7", "80.1"));
            Is("the newest of each kind, newest first", string.Join(" ", runs().Select(b => b.Mode + b.Value("Average FPS"))) == "Software80.1 Hardware61.2");
            var fast = Report.Check("Kronk", Now, Built.Date, Sha64, new Part[0], null, false, "", "", "", runs());
            Is("it's in the report, without the lines nobody needs", fast.Contains("\r\nGame benchmark\r\n  Software ray tracing run, ended 2026-12-24 17:47 UTC\r\n    Benchmark version: 1\r\n    Average FPS: 80.1\r\n    1% low FPS: 25.9\r\n") && !fast.Contains("PC Info") && !fast.Contains("Player") && SiteTakes(fast));
            var basics = PcCheck.Basics(FakeWindows.Gamer()); var alone1 = Report.OnlyBench("Kronk", Now, Built.Date, Sha64, basics, runs(), Bench.Others(runs(), runs(), new[] { folder }, ran));
            Is("only the benchmark can go, with what it ran on and nothing else", SiteTakes(alone1) && Report.Whole(alone1) && Report.Kind(alone1) == "benchmark" && alone1.Contains("\r\nWhat it ran on\r\n  Graphics card: ") && alone1.Contains("Average FPS: 80.1") && basics.Count >= 4 && basics.All(l => Regex.IsMatch(l, "^(Graphics card|Processor|RAM|Main screen): ")) && !Regex.IsMatch(alone1, "Crash|Drives|Open programs|Virus|BIOS|Notes|Sold as"));
            var looked = FakeWindows.Gamer(); PcCheck.Basics(looked); Is("for that it reads the four things it says and nothing else", looked.Asked.All(a => Regex.IsMatch(a, @"^(Win32_VideoController|Win32_Processor|Win32_PhysicalMemory)\||4d36e968|(?i:screen)")));
            looked.Broken = true; Is("it also goes if nothing can be read", PcCheck.Basics(looked).Count == 4 && PcCheck.Basics(looked).All(l => l.EndsWith("could not be read")) && PcCheck.Basics(new FakeWindows()).Count == 4);
            var kept = Report.Check("Kronk", Now, Built.Date, Sha64, new Part[0], null, false, "", "", "", runs(), true); Is("a benchmark that's left out is named, without its numbers", kept.Contains("\r\nGame benchmark\r\n  Left out by the tester\r\n") && !kept.Contains("FPS") && SiteTakes(kept));
            Is("a report without one doesn't mention it", !Report.Check("Kronk", Now, Built.Date, Sha64, new Part[0], null, false).Contains("benchmark"));
            var began = new List<KeyValuePair<DateTime, string>> { new KeyValuePair<DateTime, string>(DateTime.UtcNow.AddMinutes(-90), "Hardware"), new KeyValuePair<DateTime, string>(DateTime.UtcNow.AddMinutes(-5), "Software") };
            var none = Path.Combine(folder, "empty-place"); Directory.CreateDirectory(none); Is("no benchmark folder is said", Bench.Missing(new[] { none, Path.Combine(folder, "nowhere") }, ran) == "None found. It looked on the desktop, in the documents, in OneDrive and in the game's saved files, and saw 0 benchmark folders");
            Directory.CreateDirectory(Path.Combine(none, "Project Anima Performance", "Benchmark 2026-12-24 17-00")); var bad = Directory.CreateDirectory(Path.Combine(none, "Project Anima Performance", "Benchmark 2026-12-24 17-10")); File.WriteAllText(Path.Combine(bad.FullName, "Summary.txt"), "{ half of a file that is still being written");
            Is("folders without a usable result are counted, not named", Bench.Missing(new[] { none }, ran) == "None found. It looked on the desktop, in the documents, in OneDrive and in the game's saved files, and saw 2 benchmark folders: 1 without a result file, 1 with a file that isn't finished" && Report.Check("Kronk", Now, Built.Date, Sha64, new Part[0], null, false, "", "", "", null, false, new[] { Bench.Missing(new[] { none }, ran) }).Contains("Game benchmark\r\n  None found. It looked on the desktop"));
            foreach (var odd1 in new[] { "Development", "Test" }) { var to = Directory.CreateDirectory(Path.Combine(none, "Project Anima Performance", "Benchmark 2026-12-24 17-2" + odd1.Length % 10)).FullName; File.WriteAllText(Path.Combine(to, "Summary.txt"), real.Replace("\"Map\"", "\"Build type\":\"" + odd1 + "\",\"Map\"")); }
            Is("a run from the Unreal editor says so", Bench.Find(new[] { none }, ran).Count == 0 && Bench.Missing(new[] { none }, ran).EndsWith("saw 4 benchmark folders: 1 without a result file, 2 made in the Unreal editor, which never counts, 1 with a file that isn't finished"));
            var utc = ran.ToUniversalTime(); Is("a benchmark that never ran and a lost result look different", Bench.Missing(new[] { none }, ran, new KeyValuePair<DateTime, string>[0]).StartsWith("None found. This app hasn't started it here. It looked") && Bench.Missing(new[] { none }, ran, new[] { new KeyValuePair<DateTime, string>(utc.AddDays(-60), "Hardware") }).Contains("hasn't started it")
                && Bench.Missing(new[] { none }, ran, new[] { new KeyValuePair<DateTime, string>(utc.AddMinutes(-20), "Hardware"), new KeyValuePair<DateTime, string>(utc.AddMinutes(-50), "Software") }).StartsWith("None found. This app started it 2 times, last at " + utc.AddMinutes(-20).ToString("yyyy-MM-dd HH:mm") + " UTC. It looked")
                && SiteTakes(Report.Check("Kronk", Now, Built.Date, Sha64, new Part[0], null, false, "", "", "", null, false, new[] { Bench.Missing(new[] { none }, ran, new KeyValuePair<DateTime, string>[0]) })));
            var apps = Path.Combine(folder, "apps"); foreach (var app in new[] { "Another app", "Inner Name" }) Directory.CreateDirectory(Path.Combine(apps, app));
            foreach (var inside in new[] { new[] { "Benchmark 2026-12-24 17-47" }, new[] { "Project Anima Performance", "Benchmark 2026-12-24 17-30" } }) { var to = Directory.CreateDirectory(Path.Combine(apps, "Inner Name", "Saved", "Bench", Path.Combine(inside))).FullName; File.WriteAllText(Path.Combine(to, "Summary.txt"), inside.Length == 1 ? real : real.Contains("\"Hardware ray tracing\":\"On\"") ? real.Replace("\"Hardware ray tracing\":\"On\"", "\"Hardware ray tracing\":\"Off\"") : real.Replace("\"Hardware ray tracing\":\"Off\"", "\"Hardware ray tracing\":\"On\"")); }
            var kepts = Bench.Saved(apps); Is("the game's saved files are found without knowing its name", kepts.Count == 1 && Bench.Find(kepts, ran).Count == 2 && Bench.Saved(Path.Combine(folder, "nowhere")).Count == 0);
            var ownFolder = Directory.CreateDirectory(Path.Combine(apps, "Inner Name", "Saved_Bench", "Bench", "Benchmark 2026-12-24 17-40")).FullName; File.WriteAllText(Path.Combine(ownFolder, "Summary.txt"), real);
            Is("the benchmark's own saved folder is found too, next to the game's", Bench.Saved(apps).Count == 2 && Bench.Places(new[] { apps }).Contains(Path.Combine(apps, "Inner Name", "Saved_Bench", "Bench")) && Bench.Missing(Bench.Saved(apps), ran).Contains("saw 3 benchmark folders"));
            // The benchmark comes with the tester and the game has its own setup. Each button has to start the right one.
            Func<string, string, string> made = (name, plays) => { var at = Directory.CreateDirectory(Path.Combine(folder, name)).FullName; if (plays != "") File.WriteAllText(Path.Combine(at, "play.txt"), plays); return Path.Combine(at, "Inner.exe"); };
            const string runs2 = "Benchmark Hardware|/Game/Maps/BENCH -AnimaHWLumen -saveddirsuffix=Bench\nBenchmark Software|/Game/Maps/BENCH -AnimaSWLumen -saveddirsuffix=Bench\n"; const string test = "Test map|/Game/Maps/TEST\n";
            string withBench = made("with bench", runs2), playable = made("playable", test), both = made("both", test + runs2), bare = made("bare", "");
            Is("the benchmark is the tester's and the game is the game's", PlayChoice.Benchmarks(withBench, both).Count == 2 && PlayChoice.Benchmarks(withBench, both).All(c => c.Game == withBench && c.Bench && c.Tells.EndsWith("-saveddirsuffix=Bench")) && PlayChoice.Games(withBench, playable).Single().Game == playable);
            Is("without the game there's nothing to play", PlayChoice.Games(withBench, null).Count == 0 && PlayChoice.Games(null, null).Count == 0 && PlayChoice.Benchmarks(null, playable).Count == 0 && PlayChoice.Benchmarks(null, null).Count == 0);
            Is("an older game with both in it still works", PlayChoice.Benchmarks(both, playable).All(c => c.Game == both) && PlayChoice.Games(both, null).Single().Game == both && PlayChoice.Games(both, playable).Single().Game == playable && PlayChoice.Benchmarks(null, both).All(c => c.Game == both));
            Is("a game without a list has one Play button", PlayChoice.Games(withBench, bare).Single().Game == bare && PlayChoice.Games(bare, null).Single().Tells == "" && PlayChoice.Benchmarks(bare, null).Count == 0);
            var hand = new PickedFile(Path.Combine(folder, "kept")); Is("no picked file yet", hand.Read() == null);
            var odd = Directory.CreateDirectory(Path.Combine(folder, "odd place", "Project Anima Performance", "Benchmark 2026-12-24 17-47")).FullName; File.WriteAllText(Path.Combine(odd, "Summary.txt"), real); hand.Write(Path.Combine(odd, "Summary.txt"));
            Is("a file picked by hand is remembered, and so is its place", new PickedFile(Path.Combine(folder, "kept")).Read() == Path.Combine(odd, "Summary.txt") && Bench.PlaceOf(hand.Read()) == Path.Combine(folder, "odd place") && Bench.Places(new string[0], hand.Read()).Contains(Path.Combine(folder, "odd place")) && Bench.Find(new[] { Bench.PlaceOf(hand.Read()) }, ran).Count == 1);
            Is("a match stays quiet", Bench.Find(new[] { folder }, ran, began).Where(b => b.Mode == "Software").All(b => b.Asked == "Software" && !b.Mixed && !b.ReportLines().Any(l => l.Contains("MATCH"))));
            Is("software that ran as hardware is marked", Bench.Find(new[] { folder }, ran, began).Single(b => b.Mode == "Hardware").Mixed && Bench.Find(new[] { folder }, ran, began).Single(b => b.Mode == "Hardware").ReportLines().Any(l => l.Contains("started as software, but the game wrote down hardware")));
            Is("a start from long ago says nothing", Bench.Find(new[] { folder }, ran, began.Take(1)).All(b => b.Asked == "" && !b.Mixed));
            Is("each choice knows its kind", new PlayChoice { Tells = "/Game/Maps/BENCH -AnimaSWLumen" }.Mode == "Software" && new PlayChoice { Tells = "/Game/Maps/BENCH -AnimaHWLumen" }.Mode == "Hardware" && new PlayChoice { Tells = "/Game/Maps/BENCH" }.Mode == "");
            // A lost result must not look like one that never ran.
            var spot = new[] { folder }; var others = Bench.Others(runs(), Bench.All(spot, ran), spot, ran);
            Is("the other runs are listed too", others.Count == 2 && others[0].StartsWith("Other runs it found: 2026-12-24 17:47 UTC ") && others[1].StartsWith("It saw ") && others[1].Contains("a file it couldn't read"));
            var alone = Path.Combine(folder, "alone"); var only = Directory.CreateDirectory(Path.Combine(alone, "Project Anima Performance", "Benchmark 2026-12-24 17-47")).FullName; File.WriteAllText(Path.Combine(only, "Summary.txt"), real);
            var just = Bench.All(new[] { alone }, ran); others = Bench.Others(just, just, new[] { alone }, ran); Is("a kind without a run is said", others.SequenceEqual(new[] { "No hardware run found", "It saw 1 benchmark folder" }) && Report.Check("Kronk", Now, Built.Date, Sha64, new Part[0], null, false, "", "", "", just, false, others).Contains("\r\n  No hardware run found\r\n  It saw 1 benchmark folder\r\n"));
            for (var n = 0; n < 40; n++) Directory.CreateDirectory(Path.Combine(alone, "Project Anima Performance", "Benchmark 2026-12-25 10-" + n.ToString("00"))); Is("lots of broken-off runs don't push a real one out", Bench.Find(new[] { alone }, ran).Count == 1);
            File.WriteAllText(Path.Combine(only, "Summary.txt"), real.Replace("\"Map\"", "\"Started as\":\"Hardware\",\"Map\"")); Is("the game's own word on how it was started counts, also without the app", Bench.Find(new[] { alone }, ran).Single().Mixed && Bench.Find(new[] { alone }, ran, began).Single().Asked == "Hardware");
            File.WriteAllText(Path.Combine(only, "Summary.txt"), real.Replace("\"Map\"", "\"Started as\":\"Kim\",\"Map\"")); Is("anything else there is ignored", Bench.Find(new[] { alone }, ran).Single().Asked == "");
            var starts = new BenchStarts(alone); Is("no starts yet", starts.Read().Count == 0); starts.Add(new DateTime(2026, 12, 24, 22, 0, 5, DateTimeKind.Utc), "Software"); starts.Add(DateTime.UtcNow, "");
            Is("a start is still known after closing the app", new BenchStarts(alone).Read().Single().Value == "Software" && new BenchStarts(alone).Read().Single().Key == new DateTime(2026, 12, 24, 22, 0, 5) && new BenchStarts(alone).Read().Single().Key.Kind == DateTimeKind.Utc);
            for (var n = 0; n < 30; n++) starts.Add(DateTime.UtcNow, "Hardware"); Is("only the last ones are kept", starts.Read().Count == 20); File.WriteAllText(Path.Combine(alone, "benchmark-starts.txt"), "x|Software\n2026-12-24 22:00:05|Kim\n\n|||"); Is("nonsense in it is skipped", starts.Read().Count == 0);
            Bench.Current = 1;
            Is("today's benchmark has no warning, and another size is marked", runs().All(b => !b.Older && b.OtherSize == "") && now == 3);
            // When the benchmark changes, an old run must never stand next to a new one.
            Bench.Current = 2;
            Is("a file without a version is the first benchmark", runs().All(b => b.Version == 1 && b.Older && b.OtherSize == "" && b.ReportLines().Any(l => l == "    Benchmark version: 1 (an older one, so don't compare it with version 2)")));
            Func<string, string, string> second = (version, size) => real.Replace("\"Map\"", "\"Benchmark version\":\"" + version + "\",\"Map\"").Replace("1920x1080", size).Replace("73.7", "44.4");
            put("Benchmark 2026-12-24 17-20", second("2", "1920x1080")); File.SetLastWriteTimeUtc(Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 17-20", "Summary.txt"), DateTime.UtcNow.AddDays(-1));
            Is("one new run hides every old one, also a later one of the other kind", runs().Count == 1 && runs()[0].Version == 2 && !runs()[0].Older && runs()[0].Value("Average FPS") == "44.4" && runs()[0].ReportLines().Contains("    Benchmark version: 2") && !runs()[0].ReportLines().Any(l => l.Contains("OTHER SIZE")) && runs()[0].ReportLines().Count(l => l.Contains("version: 2")) == 1);
            put("Benchmark 2026-12-24 17-21", second("2", "2048x1152"));
            Is("another size is marked", runs().Count == 1 && runs()[0].OtherSize == "2048 x 1152" && runs()[0].ReportLines().Contains("    OTHER SIZE: it ran at 2048x1152 and not at 1920x1080, so don't compare it with the others"));
            Func<string, string> shape = screen => { put("Benchmark 2026-12-24 17-27", second("3", "1920x1080").Replace("\"Map\"", "\"Screen size\":\"" + screen + "\",\"Map\"")); return Bench.Read(Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 17-27", "Summary.txt")).OtherShape; };
            Is("a screen with another shape is marked", new[] { "2560x1440", "1920x1080", "3840x2160", "1366x768", "X=2560 Y=1440", "unknown", "" }.All(s => shape(s) == "") && shape("3440x1440") == "3440 x 1440" && shape("1920x1200") == "1920 x 1200" && shape("X=5120 Y=1440") == "5120 x 1440");
            Is("and the report says so", Bench.Read(Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 17-27", "Summary.txt")).ReportLines().Contains("    OTHER SCREEN SHAPE: the screen is 5120x1440 and not 16:9, so don't compare it with the others")); Directory.Delete(Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 17-27"), true);
            foreach (var strange in new[] { "0", "-2", "two", "", "99999999999", "2.5" }) { put("Benchmark 2026-12-24 17-22", second(strange, "1920x1080")); Is("a strange version counts as the first: " + strange, Bench.Read(Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 17-22", "Summary.txt")).Version == 1); }
            // The end of a real file, word for word, plus two lines that don't belong there.
            const string end = ",\"Benchmark version\":\"2\",\"Loading screen\":\"29 s, 0 shaders left, everything ready\",\"Lights close together, off\":\"26 fps, 1% low 3.5\",\"Lights close together, on\":\"23 fps, 1% low 3.3\",\"Lights spread out, off\":\"23.3 fps, 1% low 3.6\",\"Lights spread out, on\":\"18 fps, 1% low 3.3\"";
            var lit = real.TrimEnd('}') + end + ",\"Lights spread out by Kim_C:\\\\Users\":\"5\",\"Lights spread out, more\":\"<b>x</b>\"}";
            put("Benchmark 2026-12-24 17-23", lit); var withLights = Bench.Read(Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 17-23", "Summary.txt"));
            Is("what the lights cost is read and goes in the report", withLights.Version == 2 && !withLights.Older && withLights.Lights.SequenceEqual(new[] { "Lights close together, off: 26 fps, 1% low 3.5", "Lights close together, on: 23 fps, 1% low 3.3", "Lights spread out, off: 23.3 fps, 1% low 3.6", "Lights spread out, on: 18 fps, 1% low 3.3" }) && withLights.Lights.All(l => withLights.ReportLines().Contains("    " + l)) && withLights.ReportLines().Any(l => l.Contains("first 234 s")) && !withLights.ReportLines().Any(l => l.Contains("Kim") || l.Contains("<b>")));
            Is("the loading screen's line goes in the report", withLights.ReportLines().Contains("    Loading screen: 29 s, 0 shaders left, everything ready") && !withLights.Rushed);
            put("Benchmark 2026-12-24 17-24", lit.Replace("29 s, 0 shaders left, everything ready", "90 s, 12 shaders left, opened at the time limit")); Is("and says it when it ran out of time", Bench.Read(Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 17-24", "Summary.txt")).Rushed && !runs()[0].Older);
            Func<int, double, bool> capped = (hz, fps) => { put("Benchmark 2026-12-24 17-25", lit.Replace("\"Average FPS\":\"73.7\"", "\"Average FPS\":\"" + fps.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\"")); var one = Bench.Read(Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 17-25", "Summary.txt")); one.ScreenHz = hz; return one.Capped && one.ReportLines().Any(l => l.Contains("MAY BE CAPPED") && l.Contains(hz + " Hz")); };
            // A real run with a limit of 71 FPS for all games, on a 75 Hz screen. The average was just under the line, the lights gave it away.
            Func<string, string, string, string, string, Bench> street = (all, a, b, c, d) => { put("Benchmark 2026-12-24 17-26", lit.Replace("73.7", all).Replace("26 fps", a + " fps").Replace("\"23 fps", "\"" + b + " fps").Replace("23.3 fps", c + " fps").Replace("18 fps", d + " fps")); var one = Bench.Read(Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 17-26", "Summary.txt")); one.ScreenHz = 75; return one; };
            var limit = street("69.5", "71", "71", "71", "71"); Is("the same speed with the lights off and on means a limit", limit.LightsSame && limit.Capped && limit.ReportLines().Contains("    MAY BE CAPPED: every part with the lights ran at 71 fps, so the PC could be faster than this. Don't compare it as its real speed") && limit.ReportLines().Any(l => l.StartsWith("    DON'T COMPARE THE LIGHTS")));
            Is("also a hair apart, and far from the screen's speed", street("55", "59.4", "60", "60", "59.8").Capped && street("55", "59.4", "60", "60", "59.8").CappedBy.EndsWith("59.4 to 60 fps") && street("110", "120", "120", "119", "120").LightsSame);
            Is("lights that cost something can be compared", !street("60", "71", "68", "71", "69").LightsSame && !street("20", "20", "21", "20", "21").Capped && !withLights.LightsSame && !street("60", "71", "71", "71", "fast").LightsSame);
            Is("a result right at the screen's speed may be capped", capped(74, 71) && capped(60, 59.9) && capped(60, 60.4) && capped(144, 138));
            Is("one that's clearly slower or faster isn't", !capped(74, 60) && !capped(60, 71) && !capped(144, 100) && !capped(0, 60) && !withLights.Capped && !withLights.ReportLines().Any(l => l.Contains("CAPPED")));
            // Cards without ray tracing. The benchmark is told, and only when it's certain.
            Func<string, string, string, bool> cannot = (names, dx, build) => { var w = FakeWindows.Gamer(); w.Dx = dx; w.Answers["Win32_VideoController"] = names.Split('/').Select(n => new Dictionary<string, object> { { "Name", n }, { "PNPDeviceID", @"PCI\VEN" } }).ToList(); w.Answers["Win32_OperatingSystem"] = new List<Dictionary<string, object>> { new Dictionary<string, object> { { "BuildNumber", build } } }; return PcCheck.NoRays(w); };
            foreach (var old in new[] { "NVIDIA GeForce GTX 1060 6GB", "NVIDIA GeForce GTX 1650/Intel(R) UHD Graphics 630", "AMD Radeon RX 580 Series", "Radeon RX 5700 XT", "NVIDIA GeForce MX150", "NVIDIA Quadro P2000" }) Is("no ray tracing: " + old, cannot(old, "12_1", "19045"));
            foreach (var fine in new[] { "NVIDIA GeForce RTX 2060", "NVIDIA RTX A2000", "AMD Radeon RX 6600", "Intel(R) Arc(TM) A750 Graphics", "Intel(R) UHD Graphics/NVIDIA GeForce RTX 3050 Laptop GPU", "AMD Radeon(TM) Graphics/NVIDIA GeForce GTX 1650", "Some Card" }) Is("not sure, or it can: " + fine, !cannot(fine, "12_1", "19045"));
            Is("no ray tracing needs an answer from Windows", !cannot("NVIDIA GeForce GTX 1060", null, "19045") && !cannot("AMD Radeon(TM) Graphics", "12_1", "18363") && cannot("AMD Radeon(TM) Graphics", "12_1", "19045") && !cannot("AMD Radeon(TM) Graphics", "12_2", "19045") && !PcCheck.NoRays(new FakeWindows { Broken = true }));
            var twoRuns = new List<PlayChoice> { new PlayChoice { Name = "Benchmark", Tells = "/Game/Maps/BENCH -AnimaHWLumen", Game = "x" }, new PlayChoice { Name = "Software", Tells = "/Game/Maps/BENCH -AnimaSWLumen", Game = "x" } };
            Is("without ray tracing only the software one is there, and the game is told", PlayChoice.WithoutRays(twoRuns).Single().Tells == "/Game/Maps/BENCH -AnimaSWLumen -AnimaNoRT" && PlayChoice.WithoutRays(twoRuns).Single().Bench && PlayChoice.WithoutRays(twoRuns).Single().Mode == "Software" && PlayChoice.WithoutRays(twoRuns.Take(1).ToList()).Single().Tells.EndsWith("BENCH -AnimaHWLumen -AnimaNoRT") && twoRuns[0].Tells.EndsWith("-AnimaHWLumen"));
            var plain = Path.Combine(folder, "plain"); foreach (var how in new[] { "Hardware", "Software" }) { var at = Path.Combine(plain, "Project Anima Performance", "Benchmark 2026-12-24 1" + how.Length % 3 + "-0" + how[0] % 7); Directory.CreateDirectory(at); File.WriteAllText(Path.Combine(at, "Summary.txt"), lit.Replace("\"Map\"", "\"Started as\":\"" + how + "\",\"Map\"").Replace("73.7", how == "Software" ? "50" : "30")); File.SetLastWriteTimeUtc(Path.Combine(at, "Summary.txt"), new DateTime(2026, 12, 24, 12, how == "Software" ? 6 : 2, 0, DateTimeKind.Utc)); }
            var ranBoth = Bench.All(new[] { plain }, ran); Is("a switch to software looks like a mix-up on a card that can", ranBoth.Count == 2 && ranBoth.Count(b => b.Mixed) == 1 && Bench.Newest(ranBoth).Count == 2);
            foreach (var b in ranBoth) b.NoRays = true;
            var shownOne = Bench.Newest(ranBoth); Is("and is how it should be on a card that can't", !ranBoth.Any(b => b.Mixed) && ranBoth.Count(b => b.Switched) == 1 && shownOne.Count == 1 && shownOne[0].Mode == "Software" && Bench.Others(shownOne, ranBoth, new[] { plain }, ran).Contains("No hardware run, because the card can't do ray tracing") && Bench.Others(shownOne, ranBoth, new[] { plain }, ran)[0].StartsWith("Other runs it found: ") && ranBoth.Single(b => b.Switched).ReportLines().Any(l => l == "    Started as hardware, but the card can't do ray tracing, so it ran in software"));

            // Two runs like each other get compared, and only those.
            var pair = Path.Combine(folder, "pair"); Func<string, string, string, string> again = (time, all, slow) => { var at = Path.Combine(pair, "Project Anima Performance", "Benchmark 2026-12-24 " + time); Directory.CreateDirectory(at); var text = lit.Replace("73.7", all).Replace("\"Map\"", "\"1% low FPS\":\"" + slow + "\",\"Map\""); File.WriteAllText(Path.Combine(at, "Summary.txt"), text); File.SetLastWriteTimeUtc(Path.Combine(at, "Summary.txt"), new DateTime(2026, 12, 24, int.Parse(time.Substring(0, 2)), int.Parse(time.Substring(3)), 0, DateTimeKind.Utc)); return text; };
            Func<string> versus = () => string.Join("/", Bench.Find(new[] { pair }, ran).Select(b => b.Compared(d => "that day")));
            again("10-00", "60", "40"); Is("a first run has nothing to compare with", versus() == "" && !Bench.Find(new[] { pair }, ran).Single().ReportLines().Any(l => l.Contains("Compared")));
            again("11-00", "64.5", "40.5"); Is("a better run says how much", versus() == "4.5 FPS better than your last run. That one had 60 FPS, on that day." && Bench.Find(new[] { pair }, ran).Single().ReportLines().Any(l => l.StartsWith("    Compared: 4.5 FPS better")));
            again("12-00", "64", "35"); Is("only the last one before it counts, and a small change doesn't", versus() == "About the same as your last run, and 5.5 FPS worse in the slowest moments. That one had 64.5 FPS, on that day.");
            again("13-00", "50", "35"); Is("a worse one says so", versus() == "14 FPS worse than your last run. That one had 64 FPS, on that day.");
            var other = Path.Combine(pair, "Project Anima Performance", "Benchmark 2026-12-24 13-00", "Summary.txt"); File.WriteAllText(other, File.ReadAllText(other).Replace("\"Map\"", "\"Graphics preset\":\"Potato\",\"Map\"")); Is("other settings aren't compared", versus() == "");
            Is("the first benchmark has no lines about lights", !Bench.Read(Path.Combine(only, "Summary.txt")).Lights.Any());
            foreach (var kind in new[] { "Development", "Test", "" }) { put("Benchmark 2026-12-24 17-24", lit.Replace("\"Map\"", "\"Build type\":\"" + kind + "\",\"Map\"")); Is("a run that isn't the packaged game doesn't count: " + kind, Bench.Read(Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 17-24", "Summary.txt")) == null); }
            put("Benchmark 2026-12-24 17-24", lit.Replace("\"Map\"", "\"Build type\":\"Shipping\",\"Map\"")); Is("a run of the packaged game does", Bench.Read(Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 17-24", "Summary.txt")) != null);
            Is("other runs of an older benchmark say so", Bench.Others(runs(), Bench.All(spot, ran), spot, ran)[0].Contains("FPS (benchmark version 1)"));
            Bench.Current = 1;
            Is("after 30 days it's old news", Bench.Find(new[] { folder }, ran.AddDays(31)).Count == 0);
            Is("a benchmark with a fixed size still counts as one", new PlayChoice { Tells = "/Game/Maps/BENCH -AnimaSWLumen -ResX=1920 -ResY=1080 -windowed -ForceRes" }.Bench && new PlayChoice { Tells = "/Game/Maps/BENCH -ResX=1920 -AnimaSWLumen -ResY=1080" }.Mode == "Software");
            Is("the app knows which choice is the benchmark", new PlayChoice { Tells = "/Game/Maps/BENCH -AnimaHWLumen" }.Bench && !new PlayChoice { Tells = "/Game/Maps/TEST" }.Bench && !new PlayChoice { Tells = "/Game/Maps/BENCHES" }.Bench);
            Bench.Current = now;
            Directory.Delete(folder, true);
            var chip = new CpuTest(win, new Pc(), new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere"); var noise = "'wmic' is not recognized as an internal or external command,";
            Is("the missing wmic is said in plain words, once", chip.NoWmic(noise).Contains("That's fine") && chip.NoWmic("operable program or batch file.") == "" && chip.NoWmic(noise) == "" && chip.NoWmic("Error: Data mismatch between Threads") != "" && chip.NoWmic("something else") == "something else");
            Is("the processor test leaves out the heavy math", CpuTest.Routine(new Pc { Cores = 8, Threads = 16 }) == " -i 15" && CpuTest.Routine(new Pc { Cores = 8, Threads = 8 }) == " -i 14" && CpuTest.Routine(new Pc()) == " -i 14");
        }

        /// <summary>People put their names in the names of their devices, and those must not reach the report.</summary>
        static void Personal()
        {
            foreach (var name in new[] { "Kim's phone", "Kim\u2019s AirPods", "James' headset", "JBL of kimsmith", "KIMSMITH", "Printer on DESKTOP-4QX" }) Is("a name in a device is seen: " + name, Text.IsPersonal(name, "kimsmith", "DESKTOP-4QX"));
            foreach (var name in new[] { "CMDFU", "USB Input Device", "Unknown USB Device (Device Descriptor Request Failed)", "Xbox 360 Controller for Windows", "Kimsmithing 3000", "Balanced", "", null }) Is("a normal device isn't: " + name, !Text.IsPersonal(name, "kimsmith", "DESKTOP-4QX", "", null, "PC"));
            var win = FakeWindows.Gamer(); win.Answers["Win32_PnPEntity?ConfigManagerErrorCode <> 0"] = new List<Dictionary<string, object>> { new Dictionary<string, object> { { "Name", "Kim's Galaxy" }, { "PNPClass", "" }, { "ConfigManagerErrorCode", 28 } } };
            win.OnRun = (program, asked) => program.StartsWith("powercfg") ? "Power Scheme GUID: 381b4222  (Kim's plan)" : win.Nvidia(asked);
            var all = All(Read(win, new Pc(), true));
            Is("a device or a plan with someone's name in it is named without it", !all.Contains("Kim") && all.Contains("Device problems: A device with a name in it (no driver)") && all.Contains("Power plan: one you made yourself"));
        }

        /// <summary>
        /// Every small file the app reads can be empty, broken, huge, locked or not even a file. None of that may stop the app, take long,
        /// or bring something odd into the report.
        /// </summary>
        static void Strange()
        {
            var folder = Path.Combine(Path.GetTempPath(), "anima-odd-" + Guid.NewGuid().ToString("N"));
            var bench = Path.Combine(folder, "Project Anima Performance", "Benchmark 2026-12-24 11-00"); Directory.CreateDirectory(bench);
            var names = new[] { "play.txt", "unsent-report.txt", "site-code.bin", "picked-benchmark.txt", "last-results.txt", "benchmark-starts.txt", "cut-off.txt", "notes.txt", "notes.new", "crash-note.txt", "running.txt" }.Select(n => Path.Combine(folder, n)).Concat(new[] { Path.Combine(bench, "Summary.txt") }).ToList();
            var win = FakeWindows.Gamer(); var test = new RamTest(win, new Pc(), new ToolFolder(folder, ToolFolder.TestTools), folder);
            var held = new List<FileStream>();
            Func<string> readAll = () =>
            {
                var plays = PlayChoice.Read(folder);
                if (plays.Any(c => !Regex.IsMatch(c.Name, "^[A-Za-z0-9 ]+$") || !Regex.IsMatch(c.Tells, "^[A-Za-z0-9_/=. -]+$")) || plays.Count > 8) return "play.txt";
                if (SiteCode.Find(folder) != null || Unsent.Read(folder) != null) return "a code";
                new PickedFile(folder).Read(); new BenchStarts(folder).Read(); new TestNote(folder);
                test.Result = Outcome.Passed; var keep = File.Exists(names[4]) && held.Count == 0 ? File.ReadAllBytes(names[4]) : null; new LastResults(folder).Compare(test, "x", Today);
                if (keep != null) File.WriteAllBytes(names[4], keep);
                var notes = new Notes(folder).Text; var runs = Bench.Find(new[] { folder }, Today); var crash = CrashNote.Read(folder);
                var report = Report.Check("kim", Now, Built.Date, Sha64, new Part[0], null, false, "", CutTest.Find(folder, win, "Intel", Today).Words, notes, runs, false, new[] { Bench.Missing(new[] { folder }, Today) });
                if (!SiteTakes(report)) return "a report";
                if (!SiteTakes(Report.Problem("kim", Now, Built.Date, Sha64, "It broke.\r\n" + crash))) return "a problem report";
                return "";
            };
            var dice = new Random(7);
            Func<int, byte[]> noise = size => { var bytes = new byte[size]; dice.NextBytes(bytes); return bytes; };
            var good = new[] { "Benchmark|/Game/Maps/BENCH -A", "nope", "x", "C:\\x\\Summary.txt", "ram|2026-12-20|Passed|70|100|x", "2026-12-24 09:00:00|Software", "cpu 2026-12-24 09:00", "a note", "a note", "App made", "cpu 2026-12-24 09:00", "{\"Player\":\"Benchmark\",\"Date\":\"2026-12-24 11-00\",\"Map\":\"BENCH\",\"Average FPS\":\"60\"}" };
            var kinds = new List<KeyValuePair<string, Action<string, int>>>
            {
                new KeyValuePair<string, Action<string, int>>("missing files", (f, i) => { }),
                new KeyValuePair<string, Action<string, int>>("empty files", (f, i) => File.WriteAllText(f, "")),
                new KeyValuePair<string, Action<string, int>>("files full of zeros", (f, i) => File.WriteAllBytes(f, new byte[900])),
                new KeyValuePair<string, Action<string, int>>("files with one endless line", (f, i) => File.WriteAllText(f, new string('"', 90) + new string('a', 1700))),
                new KeyValuePair<string, Action<string, int>>("files with thousands of quotes", (f, i) => File.WriteAllText(f, "{" + new string('"', 190000) + "}")),
                new KeyValuePair<string, Action<string, int>>("files with two bytes for each letter", (f, i) => File.WriteAllText(f, good[i], Encoding.Unicode)),
                new KeyValuePair<string, Action<string, int>>("huge files", (f, i) => File.WriteAllBytes(f, noise(3000000))),
                new KeyValuePair<string, Action<string, int>>("files that another program keeps locked", (f, i) => { File.WriteAllText(f, good[i]); held.Add(new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)); }),
                new KeyValuePair<string, Action<string, int>>("folders where files should be", (f, i) => Directory.CreateDirectory(f))
            };
            foreach (var kind in kinds)
            {
                foreach (var file in names) { if (Directory.Exists(file)) Directory.Delete(file, true); File.Delete(file); }
                for (var i = 0; i < names.Count; i++) kind.Value(names[i], i);
                var clock = System.Diagnostics.Stopwatch.StartNew(); string wrong;
                try { wrong = readAll(); } catch (Exception problem) { wrong = problem.GetType().Name; }
                held.ForEach(h => h.Dispose()); held.Clear();
                Is(kind.Key + " are no problem: " + wrong + " " + clock.ElapsedMilliseconds + " ms", wrong == "" && clock.Elapsed.TotalSeconds < 4);
            }
            // Real files with a few bytes changed, over and over.
            foreach (var file in names) if (Directory.Exists(file)) Directory.Delete(file, true);
            var trouble = "";
            for (var round = 0; round < 400 && trouble == ""; round++)
            {
                for (var i = 0; i < names.Count; i++)
                {
                    var bytes = Encoding.UTF8.GetBytes(good[i] + "\r\n" + good[i]).ToList();
                    for (var hits = dice.Next(6); hits > 0; hits--) if (dice.Next(3) == 0 && bytes.Count > 2) bytes.RemoveAt(dice.Next(bytes.Count)); else bytes.Insert(dice.Next(bytes.Count), (byte)dice.Next(256));
                    File.WriteAllBytes(names[i], bytes.ToArray());
                }
                try { trouble = readAll(); } catch (Exception problem) { trouble = problem.GetType().Name + problem.StackTrace; }
            }
            Is("damaged files are no problem: " + trouble, trouble == "");
            foreach (var file in names) File.Delete(file);
            // Unreal writes a file with two bytes for each letter as soon as one letter isn't plain, and long lists of stutters make it big.
            File.WriteAllText(names[11], good[11].Replace("\"60\"", "\"60\",\"Stutter spots (time, length, where in metres)\":\"" + string.Join(", ", Enumerable.Repeat("50.6 s, 50.3 ms, at X -162 Y -545 Z 18 \u00e9", 900)) + "\""), Encoding.Unicode);
            Is("a benchmark with a very long list of stutters still counts", new FileInfo(names[11]).Length > 20000 && Bench.Find(new[] { folder }, Today).Count == 1);
            Directory.Delete(folder, true);
        }

        /// <summary>The list in the app and the one on GitHub have to say the same.</summary>
        static void KnownIssues()
        {
            var folder = AppContext.BaseDirectory;
            while (folder != null && !File.Exists(Path.Combine(folder, "KNOWN-ISSUES.md"))) folder = Path.GetDirectoryName(folder);
            if (folder == null) folder = Directory.GetCurrentDirectory();
            var page = File.ReadAllText(Path.Combine(folder, "KNOWN-ISSUES.md"));
            Is("the known issues on GitHub are the ones in the app", Known.Issues.All(i => page.Contains("## " + i.Key + "\n\n" + i.Value + "\n")) && Regex.Matches(page, "^## ", RegexOptions.Multiline).Count == Known.Issues.Length);
        }

        /// <summary>The memory test runs for real here, but short and small.</summary>
        static void Memory()
        {
            // "Run them longer": three times as long, and only where it makes sense.
            var four = HardwareTest.All(FakeWindows.Gamer(), new Pc(), null, ""); var usual = four.Select(t => t.Seconds).ToArray(); Settings.Longer = true; var longest = four.Select(t => t.Seconds).ToArray(); var plus = HardwareTest.Extra(four); Settings.Longer = false;
            Is("the usual times are 20 s, 6 min, 2 min and 3 min", usual.SequenceEqual(new[] { 20, 370, 120, 190 }) && four[1].Minutes == "6 min" && four[2].Minutes == "2 min" && four[3].Minutes == "3 min");
            Is("longer is three times that, not for the card slot or the warm-up", longest.SequenceEqual(new[] { 20, 1110, 360, 550 }) && !four[0].CanBeLonger);
            Is("the extra time it names is the real one", plus == longest.Sum() - usual.Sum() && plus == 1340 && HardwareTest.Extra(four.Take(1)) == 0 && HardwareTest.Extra(four.Take(3)) == 980);
            Is("no test talks about loud fans", four.All(t => !(t.Hint + t.Feel + t.Does + t.Line + t.More + t.SkipIf).ToLowerInvariant().Contains("fan")));
            Settings.RamSeconds = 2; Settings.RamShare = 0.05;
            var win = FakeWindows.Gamer(); var test = HardwareTest.All(win, new Pc(), new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere")[2];
            test.Start(); Is("the memory test passes on good memory", test.Result == Outcome.Passed && test.Live.Checked > 0 && test.Live.Note == "");
            Is("it holds what it planned, and no more", test.Live.Held > 500 * Text.MB && test.Live.Held <= 0.05 * 12.4 * Text.GB);
            var before = GC.GetTotalAllocatedBytes(); test.Start();
            Is("it doesn't pile up memory on the side", GC.GetTotalAllocatedBytes() - before < 20 * Text.MB);
            Is("its window has something to show", test.Live.Heard(0).Any(l => l.Contains("Round 1 done")) && test.Live.Heard(0).Last().Contains("Gave all the memory back"));

            Settings.Longer = true; var span = System.Diagnostics.Stopwatch.StartNew(); test.Start(); Settings.Longer = false;
            Is("a longer memory test runs all of it", test.Result == Outcome.Passed && span.Elapsed.TotalSeconds >= 6 && test.ReportLine().Contains("PASSED - LONGER RUN, 0:06, "));
            foreach (var place in new[] { 0, 12345677, 32 * 1024 * 1024 - 1 })
            {
                ((RamTest)test).Spoil = block => Marshal.WriteByte(block, place, (byte)(Marshal.ReadByte(block, place) ^ 4));
                test.Start(); Is("one wrong bit is found at " + place, test.Result == Outcome.Mistakes);
            }
            ((RamTest)test).Spoil = block => { throw new InvalidOperationException(); };
            test.Start(); Is("a worker that breaks doesn't take the app with it", test.Result == Outcome.Unclear && test.Live.Detail == "InvalidOperationException");
            ((RamTest)test).Spoil = null;

            Settings.RamSeconds = 20;
            var looks = 0; win.OnMemory = () => new MemoryLeft { Free = 12.4 * Text.GB, Promise = (looks++ < 6 ? 20 : 1) * Text.GB };
            var time = System.Diagnostics.Stopwatch.StartNew(); test.Start();
            Is("it stops when the PC runs low on memory", time.Elapsed.TotalSeconds < 10 && test.Live.Note.Contains("stopped early") && test.Result == Outcome.Passed && test.ReportLine().Contains("stopped early"));
            win.OnMemory = () => new MemoryLeft { Free = 12.4 * Text.GB, Promise = 3.5 * Text.GB };
            test.Start(); Is("it doesn't start when Windows has little left to promise", test.Result == Outcome.None && test.Reason.StartsWith("Not enough memory"));
            win.OnMemory = () => new MemoryLeft { Free = 12.4 * Text.GB, Promise = 20 * Text.GB };
            new Thread(() => { Thread.Sleep(700); test.Live.Stop = true; }).Start(); time.Restart(); test.Start();
            Is("stopping works right away", test.Result == Outcome.Stopped && time.Elapsed.TotalSeconds < 3);
        }
    }
}

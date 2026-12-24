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
    static class Built { public const string Date = "2026-12-24 04:00 UTC", Updates = "maker/tool"; }

    /// <summary>Every check here is one plain sentence and yes or no.</summary>
    static class Checks
    {
        static int good, bad;
        static void Is(string what, bool right) { if (right) good++; else { bad++; Console.WriteLine("WRONG: " + what); } }
        static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
        static readonly string Sha64 = new string('a', 64);

        public static int Run()
        {
            Scan(); BrokenWindows(); Errors(); Deep(); Reports(); Hostile(); Page(); Fingerprints(); Online(); Sending(); Tools(); Heat(); Notes(); Memory(); Kept();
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
            foreach (var want in new[] { "11 Pro 23H2 (build 22631)", "Last full restart: 9 days ago", "13th Gen Intel(R) Core(TM) i7-13700K - 16 cores, 24 threads", "NVIDIA GeForce RTX 4070", "1 of 16", "Samsung SSD 970 EVO Plus 2TB", "2560 x 1440", "Xbox controller" }) Is("the check finds \"" + want + "\"", all.Contains(want));
            Is("nothing failed to read", !all.Contains("could not be read") && !all.Contains("Could not be read"));
            Is("the pretend screen isn't a graphics card", !pc.CardNames.Contains("Parsec"));
            Is("a printer isn't listed", !all.Contains("Printer"));
            Is("few lanes are noticed", pc.FewLanes);
            var other = new Pc(); win.OnRun = (p, x) => "1, 16, 4, P8\n";
            Is("a resting card isn't blamed for its lanes", PcCheck.ReadSlot(win, other).StartsWith("up to 16 lanes") && !other.FewLanes && !other.BadLink);
            win.OnRun = (p, x) => "1, 16, 4, P2\n";
            Is("a working card with one lane is", PcCheck.ReadSlot(win, other) == "only using 1 of 16 lanes, PCIe 4" && other.BadLink);
            win.OnRun = (p, x) => "16, 16, 4, P2\n";
            Is("a working card with every lane is fine", PcCheck.ReadSlot(win, other) == "16 lanes, PCIe 4" && !other.FewLanes);

            // It must never even ask for anything that says who someone is.
            var asked = string.Join("\n", win.Asked);
            Is("never asks for names, numbers or addresses of a person or PC", !Regex.IsMatch(asked, "UserName|SerialNumber|UUID|IPAddress|MACAddress|MainWindowTitle|CommandLine|ExecutablePath|CSName|DNSHostName|RegisteredUser|Organization", RegexOptions.IgnoreCase));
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
            Is("three quick drive errors are one problem", Regex.IsMatch(all, @"Drive errors: 1\b"));
            Is("the blue screen is named", all.Contains("Blue screen 0x116: 1, latest on 2026-12-08 (usually graphics card or its driver)"));
            Is("crash file names never show", !all.Contains("Minidump") && !all.Contains(".dmp"));
            Is("crashed programs are counted", all.Contains("Crashed: blender (15), Discord (2)"));
            Is("frozen programs are counted", all.Contains("Stopped answering: explorer (1)"));
            win.Add("Application Error", 1000, 40, win.Today, 1, @"C:\Users\someone\secret.exe");
            Is("a program name that is a folder is dropped", !All(new WindowsErrors(win, new Pc()).Parts.Select(p => { PcCheck.Fill(p); return p; })).Contains("someone"));
        }

        static void Deep()
        {
            var pc = new Pc(); var all = All(new[] { DeepCheck.Read(pc, FakeWindows.DeepLines) });
            Is("drive wear is read", all.Contains("Samsung SSD 970 EVO Plus 2TB: 4% of its life used, 41 C now, its limit is 68 C, on for 9,120 hours, no lasting errors"));
            Is("bad drive reads stand out", all.Contains("2 ERRORS IT COULDN'T FIX"));
            Is("crash files are counted", all.Contains("Blue screen files: 1, latest from 2026-12-08") && all.Contains("Freeze files (WATCHDOG): 3"));
            Is("damaged Windows files are noticed", pc.WindowsFiles == "repair");
            Is("start-up time is read", pc.StartSeconds == 48);
            Is("a drive that says 0% doesn't look brand new", !DeepCheck.Read(new Pc(), new[] { "drive\tOld one\t0\t40\t0\t25616\t0\t0" }).Found[0].Contains("life used"));
            Is("no start-up time isn't a mistake", DeepCheck.Read(new Pc(), new[] { "none\tboot" }).Found.Contains("Start-up time: Windows didn't write one down"));

            string[] nasty =
            {
                "", null, "drive", "drive\t\t1\t1\t1\t1\t1\t1", "drive\tX\t-5\t1\t1\t1\t1\t1", "drive\tX\t1\t1\t1\t1\t1", "drive\tX\t1\t1\t1\t1\t1\t1\textra", "drive\tX\t9999999999999\t1\t1\t1\t1\t1", "dump\tlive:../../x\t1\t-", "dump\tlive:a b\t1\t-", "dump\tmini\t1\tC:\\Users\\me",
                "score\t999", "score\t6.4; rm", "files\tok\nfiles\tbroken", "files\tOK", "boot\t1\t1\t1", "fail\tanything", "Nickname: someone else", "end", new string('x', 100000), "drive\t" + new string('y', 81) + "\t1\t1\t1\t1\t1\t1"
            };
            var clean = new Pc(); var found = DeepCheck.Read(clean, nasty).Found;
            Is("nothing nasty gets through: " + string.Join(" / ", found), found.Count == 5 && found.All(f => f.EndsWith(": could not be read")) && clean.Wear.Count == 0 && clean.WindowsFiles == "");
            Is("endless lines are cut off", DeepCheck.Read(new Pc(), Enumerable.Repeat("score\t5.0", 1000000)).Found.Count < 210);
            Is("no crash files says none", DeepCheck.Read(new Pc(), new[] { "dump\tmini\t0\t-", "dump\tfull\t0\t-" }).Found.Contains("Crash files: none"));
            var hidden = DeepCheck.Read(new Pc(), new[] { "drive\tGood\u202Eexe.cod\u0007\t1\t1\t1\t1\t1\t1" }).Found[0];
            Is("hidden characters in a drive name are dropped", !hidden.Contains('\u202E') && !hidden.Contains('\u0007'));
        }

        /// <summary>The same rules as the dev's drop box (isReport in DriveDropBox-code-new.txt).</summary>
        static bool DropBoxTakes(string text)
        {
            if (text.Length > 20000 || !text.StartsWith("VARDOMBRA GAMES - PROJECT ANIMA PC CHECK\r\n", StringComparison.Ordinal)) return false;
            if (!Regex.IsMatch(text, "^Nickname: .{1,30}\r$", RegexOptions.Multiline) || !Regex.IsMatch(text, "^Tool SHA-256: ([0-9a-f]{64}|not available)\r$", RegexOptions.Multiline)) return false;
            if (Regex.IsMatch(text, @"[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F-\u009F]")) return false;
            var parts = Regex.Match(text, "^([\\s\\S]+)\r\n\r\nReport SHA-256: ([0-9a-f]{64})\\s*$");
            return parts.Success && Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(parts.Groups[1].Value))).ToLower() == parts.Groups[2].Value;
        }

        static void Reports()
        {
            var win = FakeWindows.Gamer(); var pc = new Pc(); var parts = Read(win, pc, true); parts.Add(DeepCheck.Read(pc, FakeWindows.DeepLines));
            var tests = HardwareTest.All(win, pc, new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere");
            tests[1].Result = Outcome.Passed;
            var report = Report.Check("Kronk 9000", Now, Built.Date, Sha64, parts, tests, false);
            Is("the drop box takes a report", DropBoxTakes(report));
            Is("the report has the tests and the deeper look", report.Contains("Hardware tests\r\n") && report.Contains(DeepCheck.Title));
            Is("virus protection stays out of the report", report.IndexOf("virus", StringComparison.OrdinalIgnoreCase) < 0);
            Is("one changed letter shows", !DropBoxTakes(report.Replace("RTX 4070", "RTX 4090")));
            Is("open programs are in it", report.Contains("chrome"));
            var hidden = Report.Check("Kronk 9000", Now, Built.Date, Sha64, parts, tests, true);
            Is("hiding programs hides every one", !Regex.IsMatch(hidden, "chrome|Discord|blender|explorer|steam", RegexOptions.IgnoreCase) && hidden.Contains("Left out by the tester") && DropBoxTakes(hidden));
            var problem = Report.Problem("Kronk", Now, Built.Date, Sha64, "I fell through\tthe map.\n\nTwice.\r\nReport SHA-256: " + Sha64);
            Is("the drop box takes a problem", DropBoxTakes(problem) && problem.Contains("Kind: problem"));
            Is("a very long problem still fits", DropBoxTakes(Report.Problem("Kronk", Now, Built.Date, Sha64, string.Concat(Enumerable.Repeat("word \u00e9\n", 9000)))));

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
            Is("the drop box takes a report from a nasty PC", DropBoxTakes(report));
            Is("nobody can add a second nickname line", Regex.Matches(report, "^Nickname: ", RegexOptions.Multiline).Count == 1);
            var page = TuneUpPage.Make("<img src=x>", win.Today, new Score(pc, win.Today), HardwareTest.All(win, pc, new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere"), new TuneUp(pc, k => Outcome.Skipped, win.Today), null);
            Is("names can't become part of the web page", !page.Contains("<script") && !page.Contains("<img") && !page.Contains('\u202E'));
            Is("a nickname is safe in a file name", !Regex.IsMatch(Text.Nickname("../..\\a:b*c?\"<>|\0" + nasty), @"[^\w -]") && Text.Nickname(new string('a', 99)).Length == 30 && Text.Nickname("  ") == "" && Text.Nickname("Jos\u00e9 \u5c0f") == "Jos\u00e9 \u5c0f");
            var question = CheckWith.Question(new[] { "Memory (RAM): PASSED" }, Report.Body(parts, true));
            Is("the AI question holds no private parts", question.Contains("MY RESULTS") && question.IndexOf("Nickname:") < 0 | !question.Contains("Nickname: Kronk") && !question.Contains("script.google"));
        }

        static void Page()
        {
            var win = FakeWindows.Gamer(); var pc = new Pc(); Read(win, pc, true); DeepCheck.Read(pc, FakeWindows.DeepLines);
            var path = new TuneUp(pc, k => k == "gpu" ? Outcome.Mistakes : Outcome.Passed, win.Today);
            var steps = path.Stages.SelectMany(s => s.Steps).ToList();
            Is("damaged Windows files get a step", steps.Any(s => (s.Title + s.Why).Contains("Windows")) && pc.WindowsFiles == "repair");
            Is("a failing drive gets a step", steps.Any(s => Regex.IsMatch(s.Title + s.Why, "drive", RegexOptions.IgnoreCase) && s.Why.Contains("WDC")) || steps.Any(s => Regex.IsMatch(s.Title, "[Bb]ack up|drive")));
            Is("every link is a safe one", steps.SelectMany(s => s.Links).All(l => l.Address.StartsWith("https://") && !Regex.IsMatch(l.Address, "[\"<> ]")));
            Is("no step says to turn off protection", !steps.Any(s => Regex.IsMatch(string.Join(" ", s.How) + s.Why, "(disable|turn off|exclu).{0,20}(virus|defender|firewall)", RegexOptions.IgnoreCase)));
            var page = TuneUpPage.Make("Kronk", win.Today, new Score(pc, win.Today), HardwareTest.All(win, pc, new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere"), path, "The memory test got cut off.");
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
            Is("an update is read", got != null && got.Made == "2026-12-25 10:00 UTC" && got.Sha == Sha64 && got.Page == "https://github.com/maker/tool/releases/latest");
            Is("it also reads Windows line ends", Updates.Parse(good.Replace("\n", "\r\n")) != null);
            foreach (var wrong in new[] { "", "<html>404</html>", "made: tomorrow\nsha256: " + Sha64, "made: 2026-12-25 10:00 UTC", good.Replace("aaaa", "zzzz") }) Is("not an update: " + wrong, Updates.Parse(wrong) == null);
            Is("later is newer", Updates.IsNewer("2026-12-24 04:01 UTC") && Updates.IsNewer("2027-01-01 00:00 UTC"));
            Is("older or the same isn't newer", !Updates.IsNewer(Built.Date) && !Updates.IsNewer("2026-12-23 23:59 UTC"));

            var folder = Directory.CreateTempSubdirectory("anima-check").FullName; var file = Path.Combine(folder, "drop-box.txt");
            const string address = "https://script.google.com/macros/s/AAAAAAAAAAAAAAAAAAAAAAAAAAAAAA/exec";
            Is("no drop box file means no address", DropBox.Address(folder) == "");
            File.WriteAllText(file, address + "\r\n"); Is("the drop box address is read", DropBox.Address(folder) == address);
            foreach (var wrong in new[] { "http://script.google.com/macros/s/AAAAAAAAAAAAAAAAAAAAAAAAAAAAAA/exec", "https://script.google.com.bad.site/macros/s/AAAAAAAAAAAAAAAAAAAAAAAAAAAAAA/exec", "https://bad.site/?" + address, address + "?x=1", address + "\n" + address, new string(' ', 2000) + address }) { File.WriteAllText(file, wrong); Is("not a drop box: " + wrong.Trim(), DropBox.Address(folder) == ""); }
            var id = new string('A', 60); var kept = Path.Combine(folder, "new", "one");
            Is("a pasted code is kept", DropBox.Keep(kept, " " + id + "\r\n") && DropBox.Address(kept) == "https://script.google.com/macros/s/" + id + "/exec");
            Is("a whole pasted address is kept too", DropBox.Keep(kept, address) && DropBox.Address(kept) == address);
            foreach (var wrong in new[] { null, "", "hello", "https://bad.site/macros/s/" + id + "/exec", id + "/../x", id + " " + id, id + "@bad.site", new string('A', 300) }) Is("not a code: " + wrong, !DropBox.Keep(kept, wrong) && DropBox.Address(kept) == address);
            DropBox.Forget(kept); DropBox.Forget(kept); Is("a pasted code can be removed", DropBox.Address(kept) == "");
            File.WriteAllText(Path.Combine(folder, "friends.txt"), "bob|Bob the Great.\r\n|nobody\r\nx\r\nann|Hi\u202E Ann!");
            Is("a friend gets their own line", Friends.Hello(folder, "BOBBY") == "Bob the Great." && Friends.Hello(folder, "Ann") == "Hi Ann!" && Friends.Hello(folder, "Kronk 9000") == "Wrong lever!");
            Is("everyone else gets the normal one", Friends.Hello(folder, "Zed") == null && Friends.Hello(folder, "") == null && Friends.Hello("nowhere", "bob") == null);
            Directory.Delete(folder, true);
        }

        /// <summary>What it remembers between two times.</summary>
        static void Kept()
        {
            var folder = Path.Combine(Directory.CreateTempSubdirectory("anima-kept").FullName, "new"); var last = new LastResults(folder);
            var win = FakeWindows.Gamer(); var test = HardwareTest.All(win, new Pc(), new ToolFolder("nowhere", ToolFolder.TestTools), folder)[0];
            Action<Outcome, int, int, string, int> run = (result, heat, speed, part, day) => { test.Live = new Live { Hottest = heat }; if (speed > 0) test.Live.AddSpeed(speed); test.Result = result; test.Before = ""; last.Compare(test, part, new DateTime(2026, 12, day)); };
            run(Outcome.Passed, 83, 2400, "RTX 5070", 20); Is("the first time has nothing to compare", test.Before == "");
            run(Outcome.Passed, 74, 2610, "RTX 5070", 24);
            Is("cooler and faster is said", test.Before == "Last time, on 2026-12-20, it got to 83 C, so now it's 9 C cooler, and it ran at 2400 MHz on average, and now at 2610 MHz.");
            Is("the comparison is in the report too", test.Meaning().Contains("9 C cooler") && test.ReportLine().Contains("9 C cooler"));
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

        /// <summary>Sends to a small server on this computer that answers like Google does: first "go look over there", then the answer.</summary>
        static void Sending()
        {
            using (var key = RSA.Create(2048))
            {
                var made = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
                var certificate = new X509Certificate2(made.Export(X509ContentType.Pfx));
                var server = new TcpListener(IPAddress.Loopback, 0); server.Start();
                var port = ((IPEndPoint)server.LocalEndpoint).Port;
                var answer = "{\"ok\":true}"; var bodies = new List<string>(); var firsts = new List<string>();
                new Thread(() =>
                {
                    while (true)
                        try
                        {
                            using (var client = server.AcceptTcpClient()) using (var safe = new SslStream(client.GetStream()))
                            {
                                safe.AuthenticateAsServer(certificate);
                                var reader = new StreamReader(safe, Encoding.UTF8); var first = reader.ReadLine(); var size = 0; string line;
                                while ((line = reader.ReadLine()) != "") if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) size = int.Parse(line.Substring(15));
                                var body = ""; while (Encoding.UTF8.GetByteCount(body) < size) body += (char)reader.Read();
                                lock (bodies) { firsts.Add(first); bodies.Add(body); }
                                var reply = first.StartsWith("POST /s") ? "HTTP/1.1 302 Found\r\nLocation: https://localhost:" + port + "/answer\r\nContent-Length: 0\r\nConnection: close\r\n\r\n" : "HTTP/1.1 200 OK\r\nContent-Length: " + answer.Length + "\r\nConnection: close\r\n\r\n" + answer;
                                var bytes = Encoding.UTF8.GetBytes(reply); safe.Write(bytes, 0, bytes.Length);
                            }
                        }
                        catch (SocketException) { return; }
                        catch (InvalidOperationException) { return; }   // it was stopped just before it listened again
                        catch { }
                }) { IsBackground = true }.Start();

                var place = "https://localhost:" + port + "/s";
                var report = Report.Problem("Jos\u00e9", Now, Built.Date, Sha64, "It broke \u00e9\u00e8.");
                bool refused; try { refused = !Sender.Send(place, report); } catch (WebException) { refused = true; }
                Is("a server without a real certificate gets nothing", refused && bodies.Count == 0);
                ServicePointManager.ServerCertificateValidationCallback = (a, b, c, d) => true;   // only here, so the pretend server works
                Is("sending works", Sender.Send(place, report));
                Is("exactly the report arrives, once", bodies.Count == 2 && bodies[0] == report && bodies[1] == "" && firsts[1].StartsWith("GET /answer"));
                foreach (var no in new[] { "{\"ok\":false}", "<html>Sign in</html>", "", "x{\"ok\":true}" }) { answer = no; Is("this isn't a yes: " + no, !Sender.Send(place, report)); }
                Is("it never sends without https", !Sender.Send("http://localhost:" + port + "/s", report));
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
            var win = FakeWindows.Gamer(); var heat = new CardHeat(win);
            Is("NVIDIA's tool goes first", heat.Read("NVIDIA") == 71 && heat.From == "NVIDIA");
            var asked = 0; win.OnRun = (p, x) => { asked++; return "[N/A]\r\n"; };
            Is("Windows helps when NVIDIA's tool doesn't say", heat.Read("NVIDIA") == 47 && heat.From == "Windows" && heat.Said == " NVIDIA's tool said: [N/A]");
            heat.Read("NVIDIA"); heat.Read("NVIDIA"); heat.Read("NVIDIA"); Is("a silent tool isn't asked forever", asked == 2);
            win.OnRun = (p, x) => { throw new TimeoutException(); };
            Is("Windows also helps when NVIDIA's tool is gone", new CardHeat(win).Read("NVIDIA") == 47);
            Is("the PC check shows it", All(Read(win, new Pc(), false)).Contains("Temperature right now: 47 C (Windows says so)"));
            win.WindowsHeat = 0; heat = new CardHeat(win); Is("nobody knows", heat.Read("NVIDIA") == 0 && heat.From == "" && heat.Said == " NVIDIA's tool didn't answer");
            Is("the PC check says so too", All(Read(win, new Pc(), false)).Contains("Temperature right now: your card doesn't share it"));
            var clock = new CardClock(FakeWindows.Gamer());
            Is("the card's speed is read, and a power limit isn't heat", clock.Read() && clock.Mhz == 2610 && !clock.Hot);
            Is("heat is seen", clock.Parse("1905, 0x0000000000000020\r\n") && clock.Hot && clock.Mhz == 1905 && clock.Parse("300, 0x0000000000000048") && clock.Hot);
            foreach (var wrong in new[] { null, "", "[N/A], [N/A]", "2610", "2610, Active", "Field \"clocks_event_reasons.active\" is not a valid field to query." }) Is("not a speed: " + wrong, !clock.Parse(wrong));
            var old = FakeWindows.Gamer(); old.OnRun = (p, x) => x.Contains("event_reasons") ? "Field is not a valid field to query.\n" : "1800, 0x1\n";
            clock = new CardClock(old); clock.Read(); Is("an older driver works too", clock.Read() && clock.Mhz == 1800);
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
        }

        /// <summary>The memory test runs for real here, but short and small.</summary>
        static void Memory()
        {
            Settings.RamSeconds = 2; Settings.RamShare = 0.05;
            var win = FakeWindows.Gamer(); var test = HardwareTest.All(win, new Pc(), new ToolFolder("nowhere", ToolFolder.TestTools), "nowhere")[1];
            test.Start(); Is("the memory test passes on good memory", test.Result == Outcome.Passed && test.Live.Checked > 0 && test.Live.Note == "");
            Is("it holds what it planned, and no more", test.Live.Held > 500 * Text.MB && test.Live.Held <= 0.05 * 12.4 * Text.GB);
            var before = GC.GetTotalAllocatedBytes(); test.Start();
            Is("it doesn't pile up memory on the side", GC.GetTotalAllocatedBytes() - before < 20 * Text.MB);
            Is("its window has something to show", test.Live.Heard(0).Any(l => l.Contains("Round 1 done")) && test.Live.Heard(0).Last().Contains("Gave all the memory back"));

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

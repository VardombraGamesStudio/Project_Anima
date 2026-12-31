using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace AnimaTools
{
    /// <summary>The first page, the questions before a check or a test, and playing the game.</summary>
    partial class MainWindow
    {
        void Home()
        {
            var steps = new StackPanel();
            // ---- 1 ----
            var done = found != null;
            Button check = done ? Look.Press("Check again", AskCheck) : Look.Press("Check my PC", AskCheck, true);
            var deeper = Line3(Look.OldTick("Look deeper", deep, on => deep = on), "Errors, crash files, drive wear", "Windows asks you for admin");
            steps.Children.Add(Step("1", done ? Look.Moss : Look.Ember, "Check your PC", Unsent.Read(Own.Folder) != null ? (object)Look.Link("Report not sent yet", () => SendWaiting(), 14) : done ? "done" : "",
                done ? "Your results are ready. Changed something since then? Check again and compare." : "Reads your parts, settings and crash history, then runs the tests ticked below. You see it all before anything is sent.",
                deeper, done ? Look.Row(13, Look.Press("See my results", () => Results(0), true), check) : Look.Row(13, Bleeding(check))));
            steps.Children.Add(Look.Divider(20, 12));
            // ---- 2 ----
            var time = Look.Say("", Look.Dust, 13.5);
            Button start = null;
            var times = tests.Select(t => Look.Say("", Look.Dust, 13.5)).ToList();
            var more = Look.Say("", Look.Dust, 13.5);
            Action count = () =>
            {
                var picked = tests.Where(t => t.Picked).ToList();
                time.Text = picked.Count == 0 ? "" : HowLong(picked) + " for " + (picked.Count == 1 ? "this one" : picked.Count == tests.Count ? "all of them" : "these " + picked.Count);
                for (var i = 0; i < times.Count; i++) times[i].Text = tests[i].Minutes;
                var extra = HardwareTest.Extra(picked);
                more.Text = (extra > 0 ? "Adds " + Minutes(extra) + ". " : "") + "Mostly for power users and overclocks. It can help, or it might not find anything new.";
                if (start != null) start.IsEnabled = picked.Count > 0;
                check.Content = (done ? "Check " : "Check my PC") + (picked.Count > 0 ? (done ? "and test again" : " and run the tests") : done ? "again" : "");
            };
            var list = Look.Stack(tests.Select((t, i) => Line3(Look.OldTick(t.Short, t.Picked, on => { t.Picked = on; count(); }), Look.Say(t.Hint, Look.Dust, 13.5), times[i])).ToArray());
            var longer = Look.OldTick("Run them longer", Settings.Longer, on => { Settings.Longer = on; count(); });
            list.Children.Add(Line3(longer, more, Look.Say("", null, 13.5)));
            start = Look.Press("Only these tests", () => AskTests());
            count();
            steps.Children.Add(Step("2", tests.Any(t => t.Result != Outcome.Skipped) ? Look.Moss : Look.Dust, "Find weak parts", time, "Makes your PC sweat. Bad parts can freeze it, so save your work.", list, Look.Row(13, start)));
            steps.Children.Add(Look.Divider(5, 10));
            // ---- 3 ----
            var runs = Benchmarks();
            var bench = 0;
            var links = new StackPanel { Orientation = Orientation.Horizontal };
            if (Benches().Count > 0) { var results = Look.Link("Benchmark results", () => ShowBench(), 13.5); results.Margin = new Thickness(0, 0, 16, 0); links.Children.Add(results); }
            links.Children.Add(Look.Link("My notes", MyNotes, 13.5));
            // The benchmark is part of the tester. The game has its own setup, and not everyone has it.
            steps.Children.Add(Step("3", Benches().Count > 0 ? Look.Moss : Look.Dust, "Run the benchmark", links,
                runs.Count == 0 ? "It isn't on this PC yet. It comes with the full setup of the tester." : "The game flies through a test map by itself. About 5 minutes, plus loading.", null,
                Look.Row(13, runs.Count > 1 ? Look.Choose("Which benchmark", runs.Select(c => c.Name), 186, i => bench = i) : null, runs.Count > 0 ? Look.Press("Play", () => BenchNext(Home, false, bench)) : Look.Press("Get the benchmark", () => FromSite("tester")),
                    Games().Count > 0 ? Look.Press("Play the game", PlayGames) : Look.Press("Get the game", () => FromSite("game")))));
            Show(null, "Thanks for testing. Don't mind the reaper.",
                "**Nothing runs until you press its button and say yes.** It changes none of your settings, and only asks for admin if you tick \"Look deeper\".\n" + Settings.Name + ", made " + Built.Date, steps);
        }

        /// <summary>If the app or the PC stopped halfway last time, that comes first. False if nothing went wrong.</summary>
        bool CutOff()
        {
            var crash = CrashNote.Read(Own.Folder);
            if (crash == null && note.CutKey == null) return false;
            if (note.CutKey != null) CutTest.Keep(Own.Folder, note.CutKey, note.CutWhen);
            Action leave = () => { CrashNote.Forget(Own.Folder); note.Remove(); };
            var during = note.CutKey != null ? "the **" + Lower(note.CutKey) + " test**, which started at " + note.CutWhen : "";
            var view = Look.Stack(crash != null
                ? Look.Say("**This app broke last time" + (during != "" ? ", during** " + during : "**") + ". That's the app's fault, not your PC's. It wrote down where it broke:", null, 16)
                : Look.Say("Something stopped " + during + ". The app, the test or your whole PC closed before it was done.", null, 16));
            if (crash != null) { var box = Look.Type("What the app wrote down", crash, true, true); box.FontFamily = Look.Mono; box.FontSize = 12.5; box.MaxHeight = 200; box.Margin = new Thickness(0, 12, 0, 0); view.Children.Add(box); }
            else view.Children.Add(Look.Say("**Did your PC freeze or restart by itself?** Then that part may be weak. Skip that test and tell the dev, because that's already an answer.", null, 15, 10));
            view.Children.Add(Look.Say("Want to tell the dev? You can add your own words, and you see all of it before it goes. Nothing is sent by itself.", null, 15, 14));
            if (note.CutKey != null) view.Children.Add(Look.Say("**Tell the dev** also looks up one thing: if Windows wrote down a crash code around that time.", null, 15, 10));
            if (notes.Text.Trim() != "") view.Children.Add(Look.Say("**Your notes are safe.** They're under \"My notes\" on the first page.", Look.Moss, 15, 10));
            var cut = note.CutKey;
            var words = (note.CutKey != null ? "It stopped during the " + Lower(note.CutKey) + " test (" + CutTest.World(note.CutWhen) + ").\r\n" : "The app closed by itself.\r\n") + "What I saw: \r\n" + (crash != null ? "\r\nWhat the app wrote down:\r\n" + crash : "");
            Action tell = () =>
            {
                leave();
                if (cut == null) { Problem(words); return; }
                Show("One moment", "", "", Look.Say("Looking up the crash code...", Look.Cold, 16), null, true, false);
                // Windows names the maker of the processor in here, and that's all the code needs.
                Later(() => CutTest.Find(Own.Folder, win, Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER"), DateTime.Now).Words, found => Problem(words + (found == "" ? "" : "\r\nWhat Windows wrote down: " + found + ".")));
            };
            Show("Last time went wrong", "It stopped before it was done. Here's what's known.", "", view, Look.Row(0, Look.Press("Tell the dev", tell, true), Look.Press("Not now", () => { leave(); Home(); })));
            return true;
        }

        static UIElement Step(string number, Brush color, string title, object side, string words, UIElement extra, UIElement buttons)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(Look.Heading(number, 31, 0, color));
            var body = Look.Stack(Look.Ends(Look.Heading(title, 31), side as UIElement ?? Look.Say((string)side, Look.Dust, 13.5)), Look.Say(words, null, 15, 4), extra, buttons);
            Grid.SetColumn(body, 1);
            grid.Children.Add(body);
            return grid;
        }

        /// <summary>The one button to start with has a few drops under it.</summary>
        static UIElement Bleeding(Button button)
        {
            var both = new Grid();
            both.Children.Add(button);
            both.Children.Add(new Drips { Height = 30, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, -29) });
            return both;
        }

        static UIElement Line3(UIElement first, string middle, string last) { return Line3(first, Look.Say(middle, Look.Dust, 13.5), Look.Say(last, Look.Dust, 13.5)); }
        static UIElement Line3(UIElement first, TextBlock middle, TextBlock last)
        {
            var grid = new Grid { Margin = new Thickness(0, 2, 0, 0) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(172) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(first);
            var i = 1;
            foreach (var t in new[] { middle, last }) { t.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(t, i++); grid.Children.Add(t); }
            return grid;
        }

        // ---- BEFORE THE PC CHECK ----
        const string DontAgree = "Don't agree to anything you don't want to or don't understand.";
        static readonly string Reader = "Only **Vardombra Games and Claude Code** read it. That's an AI that just reads the files quickly, and the dev will tell you if that changes.";

        /// <summary>One small question, with the longer answers folded away under it.</summary>
        const string Sure = "Sure you're ready?", Risk = "You run it at your own risk. Vardombra Games and its dev aren't liable for problems or damage.";
        static UIElement SureButtons(Action yes, Action no, string other = "Not now") { return Look.Stack(Look.Say(Risk, Look.Dust, 13.5), Look.Row(12, Look.Press("Yeah, run it", yes, true), Look.Press(other, no))); }
        static UIElement More(string question, Func<UIElement> answer) { return new Fold("sure", question, "", Look.Dust, answer); }
        static UIElement More(string question, string answer) { return More(question, () => Look.Say(answer, null, 14.5)); }

        static string HowLong(List<HardwareTest> picked) { return Minutes(picked.Sum(t => t.Seconds)); }
        static string Minutes(int seconds)
        {
            var minutes = (int)Math.Round(seconds / 60.0);
            return minutes < 1 ? "under a minute" : "about " + Text.Many(minutes, "minute");
        }

        static readonly string Reads = "Your **PC parts** and controller, the **settings that affect games**, how **busy** your PC is, its **crashes** from the last 30 days, and your **open programs** by name and usage only. Program names **stay out of the report unless you add them**. I'm not after your nudes, just missing performance.\n\nIt also checks if your **virus protection** is on. Only you see that one.";

        /// <summary>The warning before the tests. This part is never folded away.</summary>
        const string Shaky = "If your PC is **overclocked or already acting up**, it could freeze or restart. **It's your call.**";
        static UIElement Hard(List<HardwareTest> picked)
        {
            return Look.Say("This shouldn't break anything, but it **pushes your PC hard for " + HowLong(picked) + "**. **Save your work first**, and stop any time with the **Stop this test** button. " + Shaky
                + (Settings.Longer && picked.Any(t => t.CanBeLonger) ? "\n\nYou ticked **Run them longer**, and that's " + Minutes(HardwareTest.Extra(picked)) + " of it. It can catch something the short run misses, or it might not find anything new." : ""), null, 17);
        }

        void AskCheck()
        {
            var picked = tests.Where(t => t.Picked).ToList();
            var hard = picked.Count > 0;
            Show(Sure, "", hard ? "Only want the check? Go back and untick the tests." : "", Look.Stack(
                hard ? Hard(picked) : Look.Say("This shouldn't break anything. It **only reads your parts, settings and crash history**, changes nothing, and takes about a minute. **It's your call.**", null, 17),
                hard ? Look.Say("First it reads your parts, settings and crash history. " + (picked.Count == 1 ? "Then this test runs by itself." : "Then these run by themselves, one after the other."), null, 15, 12) : null,
                deep ? Look.Say("**You ticked \"Look deeper\", so Windows asks for admin.** That's for one small program that only reads and then closes. It says \"Unknown publisher\", because the app isn't signed yet. Pick No there and the rest still works.", Look.Ember, 15, 12) : null,
                hard ? WhatRuns(picked) : null,
                Look.Say("**Nothing is sent.** You see it all first, and sending is a button of its own.", null, 15, 12),
                Look.Say("", null, 8),
                More("What does it read?", Reads),
                deep ? More("What does \"Look deeper\" add?", "Windows' own list of **errors**, plus **drive wear, crash files, start-up time** and whether **Windows' own files** are damaged. Windows keeps that last part for admins.") : null,
                More("What does it leave alone?", "Your **files, photos, passwords and browsing**. It never opens any of them. Your **PC name, username and serial numbers** don't go in the report either."),
                More("Who sees it?", "**You do, first.** Nothing is saved or sent without your yes. " + Reader)),
                SureButtons(() => Scan(hard ? picked : null), Home));
        }

        // ---- BEFORE THE TESTS ----
        /// <summary>Only the tests that are ticked, one line each, with a link to the program that does it. What they do exactly is folded away under it.</summary>
        static UIElement WhatRuns(List<HardwareTest> picked)
        {
            var list = Look.Stack(Look.Heading(picked.Count == 1 ? "The test" : "The tests", 21, 14));
            foreach (var test in picked)
            {
                var each = test;
                var grid = new Grid { Margin = new Thickness(0, 5, 0, 0) };
                foreach (var wide in new[] { new GridLength(118), new GridLength(1, GridUnitType.Star), new GridLength(56), new GridLength(118) }) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = wide });
                var name = Look.Say("**" + test.Short + "**", null, 14.5);
                var cells = new FrameworkElement[] { name, Look.Say(test.Line, null, 14.5), Look.Say(test.Minutes, Look.Dust, 13.5), Look.Link(test.Maker, () => Browsers.Open(each.Home), 13.5) };
                for (var i = 0; i < cells.Length; i++) { cells[i].VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(cells[i], i); grid.Children.Add(cells[i]); }
                cells[3].HorizontalAlignment = HorizontalAlignment.Right; cells[3].Margin = new Thickness(0, -2, 0, 2);
                list.Children.Add(grid);
            }
            list.Children.Add(Look.Say("", null, 6));
            list.Children.Add(More("What are these?", () => Look.Stack(picked.Select(About).ToArray())));
            return list;
        }

        static UIElement About(HardwareTest test)
        {
            return Look.Stack(Look.Ends(Look.Heading(test.Name, 20, 16), Look.Say(test.Minutes, Look.Dust, 13.5)), Look.Say(test.Does + " " + test.Feel, null, 14.5, 3), test.More == "" ? null : Look.Say(test.More, null, 14.5, 3), Look.Say("Skip it if " + test.SkipIf, Look.Gold, 14.5, 2));
        }

        string BigOnes()
        {
            var big = found == null ? new List<OpenProgram>() : found.Pc.Big;
            return big.Count == 0 ? "" : "When it checked, **" + string.Join(", ", big.Select(p => p.Name + " (" + Text.Size(p.Bytes) + ")")) + "** used a lot of memory. The tests can't look at memory that's in use, and they work best when nothing else is busy. Save your work, then close what you can.";
        }

        /// <summary>They already said yes to the tests before the PC check. So these start by themselves, after a moment to change their mind.</summary>
        void StartSoon()
        {
            var picked = tests.Where(t => t.Picked).ToList();
            // Two things still need an answer first: which of two cards to test, and a test that froze the PC last time.
            if (note.CutKey != null || (found.Pc.NvidiaCards.Count > 1 && picked.Any(t => t.Key == "slot" || t.Key == "gpu"))) { AskTests(true); return; }
            var wait = BigOnes() != "" ? 30 : 10;
            var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            Button go = null, hold = null;
            var top = Look.Heading("The tests start in", 24);
            var left = Look.Number(wait + " seconds", 46, 6, Look.Ember);
            go = Look.Press("Start now", () => { clock.Stop(); RunTests(picked); }, true);
            hold = Look.Press("Wait for me", () => { clock.Stop(); hold.IsEnabled = false; top.Text = "Take your time"; left.Text = "Waiting for you"; });
            var view = Look.Stack(top, left, Look.Say("First up: " + string.Join(", then ", picked.Select(t => "**" + t.Name + "**")) + ". You see every step while they run.", null, 15, 8));
            if (BigOnes() != "") view.Children.Add(Look.Stack(Look.Divider(16, 12), Look.Heading("Close the big programs first", 20, 0, Look.Gold), Look.Say(BigOnes() + " Need longer? Press **Wait for me**.", null, 14.5, 3)));
            Show("Tests are next", "**The PC check is done.** Now save your work and close your games.", "Changed your mind? \"Skip the tests\" goes to " + (Benchmarks().Count > 0 ? "the benchmark" : "your results") + ".", view, Look.Row(0, go, hold, Look.Press("Skip the tests", () => { clock.Stop(); AfterTests(); })), true, false);
            clock.Tick += (s, e) => { if (--wait > 0) left.Text = Text.Many(wait, "second"); else { clock.Stop(); found.ByItself = true; RunTests(picked); } };
            clock.Start();
        }

        /// <summary>Next means it comes right after the PC check, so the results are already waiting.</summary>
        void AskTests(bool next = false)
        {
            var picked = tests.Where(t => t.Picked).ToList();
            var middle = new StackPanel();
            if (note.CutKey != null)
                middle.Children.Add(Look.Stack(Look.Heading("It got cut off last time", 20, 0, Look.Ember), Look.Say("The " + Lower(note.CutKey) + " test was running at **" + note.CutWhen + "** and never finished. If your PC froze or restarted by itself, **skip that one and tell the dev**. That's already an answer.", null, 14.5, 3), Look.Divider(14, 14)));
            if (BigOnes() != "") middle.Children.Add(Look.Stack(Look.Heading("Close the big programs first", 20, middle.Children.Count == 0 ? 0 : 16, Look.Gold), Look.Say(BigOnes(), null, 14.5, 3)));
            var cards = found == null ? new List<NvidiaCard>() : found.Pc.NvidiaCards;
            if (cards.Count > 1 && picked.Any(t => t.Key == "slot" || t.Key == "gpu"))
            {
                var choose = Look.Choose("Which graphics card to test", cards.Select(c => c.Label), 330, i => found.Pc.Nvidia = cards[i]);
                choose.SelectedIndex = Math.Max(0, cards.IndexOf(found.Pc.Nvidia));
                middle.Children.Add(Look.Stack(Look.Heading("Which graphics card?", 20, middle.Children.Count == 0 ? 0 : 16), Look.Say("You have " + cards.Count + " NVIDIA cards. The tests look at one at a time.", null, 14.5, 3), Look.Row(8, choose)));
            }
            if (middle.Children.Count > 0) middle.Children.Add(Look.Divider(16, 14));
            middle.Children.Add(Hard(picked));
            if (found == null) middle.Children.Add(Look.Say("First it reads your parts, settings and crash history, because the tests need to know your parts.", null, 15, 12));
            middle.Children.Add(WhatRuns(picked));
            middle.Children.Add(More("What will you see?", "A big panel shows how it goes, which program runs and every step. **Show it in the corner** makes it small. The result of each test stays in a small file on this PC, so next time you can see if it got cooler or faster."));
            if (found == null) { middle.Children.Add(More("What does it read?", Reads)); middle.Children.Add(More("Who sees it?", "**You do, first.** Nothing is saved or sent without your yes. " + Reader)); }
            Show(Sure, next ? "The PC check is done. The tests are next." : "", "You can go back and untick a test, or stop one halfway.", middle,
                SureButtons(() => { if (found == null) Scan(picked); else { found.ByItself = false; RunTests(picked); } }, next ? (Action)(() => Results(0)) : Home, next ? "Not now, show my results" : "Not now"));
        }

        static string Lower(string key) { return key == "slot" ? "card slot" : key == "gpu" ? "graphics card" : key == "ram" ? "memory" : "processor"; }

        // ---- THE GAME ----
        /// <summary>
        /// The benchmark comes with the tester, next to the Tools folder or in the place in a small file that the setup wrote. Up to Alpha 1 that
        /// place could also have something to play in it. The playable game has a setup of its own, which writes down in Windows' list of apps
        /// where it went. Either way it's Name.exe, with its files in Name\Content\Paks. They're null if they aren't there.
        /// </summary>
        string BenchGame()
        {
            try
            {
                var home = Path.GetDirectoryName(Look.Folder);
                var place = new FileInfo(Path.Combine(home, "Setup", "game-place.txt"));
                return GameIn(place.Exists && place.Length <= 2000 ? File.ReadAllText(place.FullName).Trim() : Path.Combine(home, "Game"));
            }
            catch { return null; }
        }
        string PlayGame()
        {
            const string listed = @"\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\VardombraGames.ProjectAnimaGame";
            foreach (var root in new[] { "HKCU", "HKLM" }) try { var game = GameIn(win.Registry(root + listed, "InstallLocation") as string); if (game != null) return game; } catch { }
            return null;
        }
        static string GameIn(string folder)
        {
            return string.IsNullOrEmpty(folder) || !Directory.Exists(folder) ? null : Directory.GetFiles(folder, "*.exe").FirstOrDefault(f => Directory.Exists(Path.Combine(folder, Path.GetFileNameWithoutExtension(f), "Content", "Paks")));
        }

        List<PlayChoice> Benchmarks() { return PlayChoice.Benchmarks(BenchGame(), PlayGame()); }
        List<PlayChoice> Games() { return PlayChoice.Games(BenchGame(), PlayGame()); }

        /// <summary>
        /// Opens the game's or the tester's page on the dev's website. This app downloads neither: the browser does, and the website decides who
        /// may have what. It knows the address from the tester's own code, so without one it asks for that first.
        /// </summary>
        void FromSite(string what)
        {
            var game = what == "game";
            var title = game ? "Get the game" : "Get the benchmark";
            var place = SiteCode.Find(Own.Folder);
            var after = game ? "**This app finds the game by itself** when that's done." : "It puts the benchmark next to this app. Your notes and results stay.";
            if (place != null && Browsers.Open("https://" + place.Host + "/" + what)) { Notice(title, "Your browser has the page open now. Sign in there and download the setup, then run it. " + after + "\n\nDoes the page say you don't have access? Ask the dev: **" + Settings.Email + "**"); return; }
            var hint = Look.Say(place != null ? "The browser didn't open. The address is " + place.Host + "/" + what : "", Look.Gold, 14.5, 8);
            Show(title, game ? "The game has its own setup, on the dev's website." : "It's in the full setup of the tester, on the dev's website.", "No access? Ask the dev: " + Settings.Email, Look.Stack(
                Look.Say("**1.** Go to the dev's website, where you got this app, and sign in.\n**2.** Open the **" + (game ? "Game" : "Tester") + "** page and download the " + (game ? "" : "full ") + "setup.\n**3.** Run it. " + after, null, 16),
                place == null ? Look.Stack(Look.Say("", null, 14), CodeLine(null, hint, () => FromSite(what), "**Or let this app open the page for you.**", " The same code sends your reports.")) : null, hint));
        }

        /// <summary>Starts it right away, or asks which map if there's more than one.</summary>
        void PlayGames()
        {
            var games = Games();
            if (games.Count == 1) { Play(games[0]); return; }
            if (games.Count == 0) { Home(); return; }
            Show("Play the game", "Play like you normally would.", "Found something weird? Come back here and press **Report a problem** at the bottom.", Look.Say("Pick where to start.", null, 16), Look.Row(0, games.Select(g => (UIElement)Look.Press(g.Name, () => Play(g))).ToArray()));
        }

        void Play(PlayChoice choice)
        {
            try { playing = Process.Start(new ProcessStartInfo { FileName = choice.Game, Arguments = choice.Tells, WorkingDirectory = Path.GetDirectoryName(choice.Game), UseShellExecute = true }); Music.On = false; if (choice.Bench) { benchStarts.Add(DateTime.UtcNow, choice.Mode); ShowBench(DateTime.Now, "", choice.Name); } else Home(); }
            catch { Notice("The game didn't start", "Windows couldn't open it. Try installing it again, or tell the dev: " + Settings.Email); }
        }

        void Notice(string title, string words) { Show(title, "", "", Look.Say(words, null, 16)); }
    }
}

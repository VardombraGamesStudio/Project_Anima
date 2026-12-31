using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace AnimaTools
{
    /// <summary>Everything one check found.</summary>
    class Found { public Pc Pc = new Pc(); public List<Part> Parts = new List<Part>(); public Score Score; public TuneUp Path; public DateTime When, TestsFrom, TestsTo; public bool ByItself, DeepAgain; public string DeepNote = ""; public CutTest Cut = new CutTest();
        /// <summary>For the report, so the dev can see if a game was running at the same time.</summary>
        public string Times { get { return Report.Times(When, TestsFrom, TestsTo, ByItself); } } }

    /// <summary>Reading the PC and running the tests.</summary>
    partial class MainWindow
    {
        // Each part stays up at least this long, so there is time to see what is being read.
        const int Pace = 2600;
        /// <summary>How long a test's result stays up if nobody presses anything, in seconds.</summary>
        const int ReadTime = 30;

        readonly IWindows win = Start.Windows();
        readonly TestNote note = new TestNote(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vardombra Games", "Project Anima", "test-notes"));
        readonly LastResults last = new LastResults(Own.Folder);
        readonly Notes notes = new Notes(Own.Folder);
        readonly ToolFolder deepFolder = new ToolFolder(Path.Combine(Look.Folder, "deep-check"), new Dictionary<string, string> { { DeepRunner.Program, Built.DeepCheckSha } });
        readonly string mySha = Fingerprint();
        List<HardwareTest> tests;
        Found found;
        bool deep;
        HardwareTest running;

        static string Fingerprint() { try { return Report.Sha(File.ReadAllBytes(Assembly.GetExecutingAssembly().Location)); } catch { return "not available"; } }

        List<HardwareTest> NewTests(Pc pc) { return HardwareTest.All(win, pc, new ToolFolder(Path.Combine(Look.Folder, "tests"), ToolFolder.TestTools), note.Folder); }

        // ---- READING ----
        void Scan(List<HardwareTest> after)
        {
            var now = new Found { When = DateTime.Now };
            var parts = new PcCheck(win, now.Pc).Parts;
            if (deep) parts.AddRange(new WindowsErrors(win, now.Pc).Parts);
            var lines = new List<string>();
            var rows = new StackPanel();
            var states = new List<TextBlock>();
            Action<string, string> row = (name, why) =>
            {
                var state = Look.Say("", Look.Dust, 15);
                states.Add(state);
                var grid = new Grid { Margin = new Thickness(0, 0, 0, 10), Opacity = 0.6 };
                foreach (var width in new[] { 245, 0, 74 }) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width) });
                grid.Children.Add(Look.Say(name, Look.Bone, 16));
                var reason = Look.Say(why, Look.Text, 15); Grid.SetColumn(reason, 1); grid.Children.Add(reason);
                Grid.SetColumn(state, 2); grid.Children.Add(state);
                rows.Children.Add(grid);
            };
            foreach (var part in parts) row(part.Title, part.Why);
            if (deep) row(DeepCheck.Title, "Windows asks you first");
            var bar = new Bar();
            var words = Look.Say("Knocking politely...", Look.Cold, 15);
            // For someone who has seen it before. It still reads everything.
            var quick = false;
            Button faster = null;
            faster = Look.Link("Speed it up", () => { quick = true; faster.Visibility = Visibility.Hidden; }, 14);
            var under = Look.Ends(words, faster);
            under.Margin = new Thickness(0, 8, 0, 0);
            // A step gets bright when it's its turn, and stays that way.
            Action<int, string, System.Windows.Media.Brush> mark = (which, word, color) => { states[which].Text = word; states[which].Foreground = color; ((Grid)states[which].Parent).Opacity = 1; };
            Show("Looking at your PC", "This part only reads. Nothing gets changed, saved or sent.", "This is **open source**. Know some code? \"See the code\" on the first page shows you exactly what it does.", rows, Look.Stack(bar, under), true, false);

            // The one that needs admin goes at the same time, so Windows asks right away and not a minute later.
            Task<DeepState> helper = null;
            if (deep) { mark(parts.Count, "asking", Look.Gold); helper = Task.Run(() => Start.Deep(deepFolder, lines)); }
            var count = parts.Count;
            Later(() =>
            {
                for (var i = 0; i < count; i++)
                {
                    int at = i;
                    Now(() => mark(at, "reading", Look.Gold));
                    var clock = Stopwatch.StartNew();
                    var worked = PcCheck.Fill(parts[at]);
                    while (!quick && clock.ElapsedMilliseconds < Start.Pace(Pace))
                    {
                        var part = (at + clock.ElapsedMilliseconds / (double)Pace) / (parts.Count + (deep ? 1 : 0));
                        Now(() => { bar.Part = part; words.Text = part >= 0.75 ? "Almost there..." : part >= 0.5 ? "Still only reading..." : part >= 0.25 ? "Admiring your setup..." : "Knocking politely..."; });
                        Thread.Sleep(50);
                    }
                    Now(() => mark(at, worked ? "done" : "skipped", worked ? Look.Moss : Look.Gold));
                }
                now.Cut = CutTest.Find(Own.Folder, win, now.Pc.Cpu, now.When);
                if (helper != null)
                {
                    Now(() => { words.Text = "Waiting for the deeper look. Did Windows ask you something?"; });
                    helper.Wait();
                    var worked = helper.Result == DeepState.Done;
                    Now(() => mark(count, worked ? "done" : "skipped", worked ? Look.Moss : Look.Gold));
                }
                Now(() => { bar.Part = 1; words.Text = "That's all of it. Nothing was changed."; });
                for (var i = 0; i < 40 && !quick; i++) Thread.Sleep(Start.Pace(Pace) / 26);
                return true;
            }, ok =>
            {
                if (helper != null) AddDeep(now, parts, helper.Result, lines);
                now.Parts = parts;
                now.Score = new Score(now.Pc, now.When);
                found = now;
                var picked = tests.Where(t => t.Picked).Select(t => t.Key).ToList();
                tests = NewTests(now.Pc);
                foreach (var test in tests) test.Picked = picked.Contains(test.Key);
                Rethink();
                // Null means they only said yes to the check.
                if (after == null) Results(0); else StartSoon();
            });
        }

        static void AddDeep(Found now, List<Part> parts, DeepState state, List<string> lines)
        {
            now.DeepNote = "";
            now.DeepAgain = state == DeepState.Closed || state == DeepState.Silent || state == DeepState.Failed || state == DeepState.Stranger;
            if (state == DeepState.Done) { lock (lines) parts.Add(DeepCheck.Read(now.Pc, lines, DateTime.Now)); return; }
            now.DeepNote = state == DeepState.SaidNo ? "You said no to the admin part, and that's fine. Everything else is here."
                : state == DeepState.Changed ? "The deeper look didn't start, because its file isn't the one that came with this. Install it again with a fresh copy from the dev."
                : state == DeepState.Missing ? "The deeper look didn't start, because its file is missing. Virus protection may have removed it. Don't turn yours off, just tell the dev."
                : state == DeepState.Closed || state == DeepState.Silent ? "The deeper look didn't answer. Virus protection can hold a new program back while it checks it, so **give it a minute and try it again**. Never turn yours off for this."
                : "Windows didn't start the deeper look. Virus protection can hold a new program back while it checks it, so **give it a minute and try it again**. Never turn yours off for this.";
            parts.Add(new Part { Title = DeepCheck.Title, What = DeepCheck.What, Found = new List<string> { DeepCheck.Not(state, DeepRunner.Said) } });
        }

        /// <summary>Only the part that needs admin, once more. The rest of the results stays.</summary>
        void LookDeeperAgain()
        {
            var lines = new List<string>();
            Show("Looking deeper", "This part only reads. **Windows asks you first**, and No is a fine answer.", "Everything else you have stays as it is.", Look.Say("Waiting for the deeper look. Did Windows ask you something?", Look.Cold, 16), null, true, false);
            Later(() => Start.Deep(deepFolder, lines), state =>
            {
                found.Parts.RemoveAll(p => p.Title == DeepCheck.Title);
                found.Pc.Wear.Clear();
                AddDeep(found, found.Parts, state, lines);
                Rethink();
                Results(state == DeepState.Done ? 2 : 0);
            });
        }

        /// <summary>Works out the steps again, after a check or a test.</summary>
        void Rethink()
        {
            found.Path = new TuneUp(found.Pc, key =>
            {
                var result = tests.First(t => t.Key == key).Result;
                // A test that took the whole PC down counts as a crash, until that test has a new result.
                return result == Outcome.Skipped && found.Cut.Restarted && found.Cut.Key == key ? Outcome.Crashed : result;
            }, DateTime.Now);
        }

        // ---- TESTING ----
        void RunTests(List<HardwareTest> list)
        {
            var at = 0;
            found.TestsFrom = found.TestsTo = DateTime.Now;
            Music.Held = true;
            try { RealWindows.StayAwake(true); } catch { }
            Action next = null;
            next = () =>
            {
                running = null;
                if (at >= list.Count)
                {
                    try { RealWindows.StayAwake(false); } catch { }
                    Music.Held = false;
                    note.CutKey = null;
                    found.TestsTo = DateTime.Now;
                    Rethink();
                    // First the PC check, then the tests, then the benchmark. Only if it's on this PC.
                    AfterTests();
                    return;
                }
                var test = list[at++];
                Action run = () => { running = test; RunOne(test, at, list, next); };
                if (test.Key == "cpu") SaveFirst(test, run, next); else run();
            };
            next();
        }

        /// <summary>Right before the processor test, because a freeze or a restart there costs whatever wasn't saved. It goes on by itself, so nobody has to sit and wait.</summary>
        void SaveFirst(HardwareTest test, Action run, Action skip)
        {
            var wait = 20;
            var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            Button hold = null;
            var top = Look.Heading("The " + Lower(test.Key) + " test starts in", 24);
            var left = Look.Number(Text.Many(wait, "second"), 46, 6, Look.Ember);
            hold = Look.Press("Wait for me", () => { clock.Stop(); hold.IsEnabled = false; top.Text = "Take your time"; left.Text = "Waiting for you"; });
            Show("Save your work", "**Save anything you have open, right now.** If a PC is on the edge, this is a test that can freeze or restart it.", "Your notes save themselves.", Look.Stack(top, left,
                Look.Say("It keeps every core busy for " + Math.Round(test.Seconds / 60.0) + " minutes, a bit harder than a game does. If yours freezes or restarts, **you lose whatever you didn't save**.", null, 15, 8),
                Look.Say("Not sure? **Skip it.** The other results are still useful.", null, 15, 8)),
                Look.Row(0, Look.Press("It's saved, start now", () => { clock.Stop(); run(); }, true), hold, Look.Press("Skip this test", () => { clock.Stop(); skip(); })), true, false);
            clock.Tick += (s, e) => { if (--wait > 0) left.Text = Text.Many(wait, "second"); else { clock.Stop(); run(); } };
            clock.Start();
        }

        /// <summary>The notes, saved with every key. The line under the box says if that worked.</summary>
        TextBox NoteBox(TextBlock hint, TextBlock count)
        {
            var box = Look.Type("Your notes", notes.Text, true);
            box.MaxLength = Notes.Most;
            box.Margin = new Thickness(0, 7, 0, 5);
            Func<int, string> number = n => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            Action left = () => { count.Text = number(box.Text.Length) + " of " + number(Notes.Most); count.Foreground = box.Text.Length >= Notes.Most ? Look.Gold : Look.Dust; };
            count.Margin = new Thickness(12, 0, 0, 0);
            left();
            // The box never cuts what's already in it, so longer notes from an older version stay whole. They can only get shorter.
            hint.Text = box.Text.Length > Notes.Most ? "These are from an older version, when more fit in here. They stay whole." : "Saves while you type, even if your PC crashes. It goes in your report, and you see it first.";
            notes.Said = worked => Now(() => { if (worked && box.Text.Length >= Notes.Most) return; hint.Foreground = worked ? Look.Dust : Look.Gold; hint.Text = worked ? "Saved on this PC. It goes in your report, and you see it first." : "This couldn't be saved on your PC. Copy it somewhere before you close this."; });
            box.TextChanged += (s, e) => { notes.Change(box.Text); left(); if (box.Text.Length >= Notes.Most) Now(() => { hint.Foreground = Look.Gold; hint.Text = "That's all that fits here. For more, use \"Report a problem\" on the first page."; }); };
            return box;
        }
        static void Write(TextBox box) { box.Focus(); box.CaretIndex = box.Text.Length; }

        void RunOne(HardwareTest test, int number, List<HardwareTest> list, Action next)
        {
            var bar = new Bar { Margin = new Thickness(0, 22, 0, 0) };
            var status = Look.Say("Getting ready...", Look.Bone, 17, 12);
            var facts = Look.Say("", Look.Text, 15, 4);
            var rest = list.Skip(number).Sum(t => t.Seconds);   // the tests after this one
            var count = Look.Say("", Look.Text, 14.5);
            TextBlock hint = Look.Say("", Look.Dust, 13), written = Look.Say("", Look.Dust, 13);
            var box = NoteBox(hint, written);
            box.Height = 74;
            // The notes sit on the page, or in the panel while that covers the page.
            var jot = Look.Stack(Look.Heading("Notes for the dev", 20), Look.Say("A flicker, a stutter, a freeze or strange colors? Write it down here.", null, 14.5, 2), box, Look.Ends(hint, written));
            var jotHere = new Border { Margin = new Thickness(0, 16, 0, 0) };
            var middle = Look.Stack(Look.Ends(Look.Heading(test.Name, 30), count), Look.Say(test.Does, null, 15, 6), bar, status, facts,
                Look.Divider(18, 12), Look.Say("You can leave it alone, but don't use the PC for anything important. It stops by itself at the first mistake, when something gets too hot, or when the time is up. **Stop this test** is in the panel on the left and works right away.", null, 14.5),
                jotHere);
            Show(test.Key == "slot" ? "Waking it up" : "Working hard", test.Feel, "", middle, null, true, false);

            var panel = new TestPanel(test, jot, jotHere);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            timer.Tick += (s, e) =>
            {
                var live = test.Live;
                bar.Part = live.Part;
                var left = Math.Max(0, (1 - live.Part) * test.Seconds);
                status.Text = live.Stop ? "Stopping..." : live.Resting ? "Letting it cool down for a few seconds..." : live.Part <= 0 ? "Getting ready..." : left > 90 ? "About " + Math.Round(left / 60) + " minutes left" : left > 45 ? "About a minute left" : "Almost done";
                var seen = new List<string> { "No mistakes so far" };
                if (live.Heat > 0) seen.Add(live.Heat + " C now, hottest " + live.Hottest + " C. It stops at " + Settings.GpuLimit + " C");
                if (test.Key == "slot") seen = new List<string> { live.Link == null ? "Waking the card up" : "It uses " + live.Link.Words };
                if (live.Clock > 0) seen.Add("Speed: " + live.Clock + " MHz");
                if (live.Slowed == Slowed.Heat) seen.Add("It's too hot, so it slows itself down");
                if (live.Fast > 0) seen.Add("Speed: " + (live.Slow == live.Fast ? "" : live.Slow + "% to ") + live.Fast + "% of its base speed");
                panel.Say(live.Stop ? "Stopping..." : live.Part <= 0 ? "Getting ready..." : Text.Clock(left) + " left", list.Count > 1 ? "test " + number + " of " + list.Count : "", live.Part);
                count.Text = "test " + number + " of " + list.Count + (rest > 0 && live.Part > 0 ? ", about " + Text.Many((int)Math.Ceiling((left + rest) / 60), "minute") + " in all" : "");
                facts.Text = live.Part <= 0 ? "" : string.Join(". ", seen) + ".";
                facts.Foreground = live.Slowed == Slowed.Heat ? Look.Gold : Look.Text;
            };
            timer.Start();
            page.Children.Add(panel);
            Later(() =>
            {
                note.Save(test.Key);
                CrashNote.Doing = "the " + Lower(test.Key) + " test";
                try { test.Start(); } finally { note.Remove(); CrashNote.Doing = ""; }
                if (test.Result == Outcome.Passed && found.Cut.Key == test.Key) CutTest.Forget(Own.Folder);
                // A long run gets warmer than a short one, so those two aren't compared.
                last.Compare(test, (test.Key == "gpu" ? found.Pc.CardNames : test.Key == "cpu" ? found.Pc.Cpu + " (medium)" : Math.Round(found.Pc.Ram) + " GB") + (test.Live.Long ? " (longer)" : ""), DateTime.Now);
                return true;
            }, ok =>
            {
                timer.Stop();
                running = null;
                // Someone who was typing just goes on typing, and the page waits for them.
                var typing = box.IsKeyboardFocusWithin;
                // The result stays up long enough to read it, or until they press something. If they're away, it goes on by itself.
                var color = Look.Named(HardwareTest.Color(test.Result));
                var word = Text.Calm(HardwareTest.Word(test.Result));
                var more = number < list.Count;
                var name = more ? "Next test" : "See my results";
                var wait = ReadTime;
                Button go = null, hold = null;
                var auto = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                Action leave = () => { auto.Stop(); next(); };
                go = Look.Press(name + " (" + wait + ")", leave, true);
                hold = Look.Press("Wait for me", () => { auto.Stop(); hold.IsEnabled = false; go.Content = name; });
                var end = more ? Look.Press("Skip the rest", () => { auto.Stop(); list.Clear(); next(); }) : null;
                jotHere.Child = null;
                middle.Children.Remove(jotHere);
                var acts = new Border();
                page.Children.Remove(panel);
                Show(more ? "One done" : "All done", "", "", Look.Stack(Look.Heading(test.Name, 30), Look.Heading(word, 24, 14, color), Look.Say(test.Meaning(), null, 15.5, 6), Look.Divider(18, 12), jotHere), acts, true, false);
                page.Children.Add(panel);
                panel.Finish(word, color, test.Meaning(), list.Count > 1 ? "test " + number + " of " + list.Count + " is done" : "done", Look.Row(0, go, hold, end), acts);
                box.TextChanged += (s, e) => wait = ReadTime;
                if (typing) Dispatcher.BeginInvoke(new Action(() => Write(box)), DispatcherPriority.Input);
                auto.Tick += (s, e) => { if (--wait <= 0) leave(); else go.Content = name + " (" + wait + ")"; };
                auto.Start();
            });
        }
    }
}

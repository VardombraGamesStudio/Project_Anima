using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AnimaTools
{
    /// <summary>The results, sharing them, and "Check with...".</summary>
    partial class MainWindow
    {
        static readonly Brush[] ScoreColors = { Look.Dust, Look.Ember, Look.Ember, Look.Gold, Look.Moss, Look.Moss };
        bool hideNotes;
        /// <summary>The names of open and crashed programs only go along if the person ticks the box for it.</summary>
        bool showPrograms;
        string nickname = "";
        int helper;

        void Results(int tab)
        {
            var tabs = new StackPanel { Orientation = Orientation.Horizontal };
            var views = new Func<UIElement>[] { OverView, StepsView, ReadView, NotesView };
            var names = new[] { "Overview", "What to do", "What it read", "Notes" };
            var holder = new ContentControl { Focusable = false };
            for (var i = 0; i < names.Length; i++)
            {
                var at = i;
                var one = new RadioButton { Content = names[i], Style = (Style)Look.Styles["Tab"], FontFamily = Look.Old, IsChecked = i == tab };
                one.Checked += (s, e) => holder.Content = Look.Scroll(views[at]());
                tabs.Children.Add(one);
            }
            holder.Content = Look.Scroll(views[tab]());
            var middle = new Grid();
            middle.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            middle.RowDefinitions.Add(new RowDefinition());
            middle.Children.Add(found.DeepAgain ? Look.Stack(tabs, Look.Row(12, Look.Press("Try the deeper look again", LookDeeperAgain))) : (UIElement)tabs);
            holder.Margin = new Thickness(0, 14, 0, 0);
            Grid.SetRow(holder, 1);
            middle.Children.Add(holder);

            // ---- "CHECK WITH..." ----
            var browsers = Browsers.Installed();
            var browser = 0;
            var chooseBrowser = Look.Choose("Open it in", browsers.Select(b => b.Name), 172, i => browser = i);
            var chooseHelper = Look.Choose("Check with which AI", CheckWith.Helpers.Select(h => h.Name), 150, i => { helper = i; chooseBrowser.IsEnabled = CheckWith.Helpers[i].Site != null; });
            chooseHelper.SelectedIndex = helper;
            var label = Look.Say("Check with", Look.Dust, 14.5);
            label.VerticalAlignment = VerticalAlignment.Center;
            var bottom = Look.Stack(
                Look.Row(0, Look.Press("Send to the dev", () => Share(null), true), Look.Press("Save it", () => Share(null))),
                Look.Row(3, label, chooseHelper, chooseBrowser, Look.Press("Go", () => AskHelper(CheckWith.Helpers[helper], browsers[browser]))));
            Show("Your results", found.DeepNote != "" ? found.DeepNote : "Nothing is sent yet. Read it over, then it's your call.", found.Pc.Virus == "off" ? "**You MAY be at risk.** Windows says your virus protection is off or out of date. That doesn't mean you have a virus. \"What to do\" says how to fix it." : "A pass is good news, not a promise. These are quick checks, so they can miss a small problem.", middle, bottom, false);
        }

        /// <summary>The verdict first, then one line for each group. Everything else is one click away.</summary>
        UIElement OverView()
        {
            var verdict = new Verdict(found.Path, tests);
            var score = found.Score;
            var runs = Benches();
            var view = Look.Stack(Look.Heading(verdict.Title, 34, 0, Look.Named(verdict.Color)), Look.Raw(verdict.Words, null, 16, 4));
            if (found.Pc.Support.Warning != "") view.Children.Add(Look.Say(found.Pc.Support.Warning, Look.Gold, 14.5, 12));
            view.Children.Add(Look.Row(16, Look.Press("See what to do", () => Results(1))));
            view.Children.Add(Look.Divider(12, 8));

            view.Children.Add(new Fold("over", "Tests", verdict.Tests, Look.Named(verdict.TestsColor), TestsBody, false, "", 17));
            view.Children.Add(new Fold("over", "Benchmark", runs.Count == 0 ? "none found" : string.Join(", ", runs.Select(r => r.Value("Average FPS") + " FPS" + (runs.Count > 1 ? " " + r.Mode.ToLowerInvariant() : ""))) + (runs.Any(r => r.Older) ? ", older benchmark" : "") + (runs.Any(r => r.Capped) ? ", may be capped" : ""), runs.Count == 0 ? Look.Dust : Look.Moss, () => BenchBody(runs), false, "", 17));
            view.Children.Add(new Fold("over", "Your PC", score.Total > 0 ? score.Total + " out of 5, " + Text.Lower(score.Word) : "no total", ScoreColors[score.Total], ScoreBody, false, "", 17));
            return view;
        }

        UIElement TestsBody()
        {
            var view = new StackPanel();
            if (tests.All(t => t.Result == Outcome.Skipped))
                return Look.Stack(Look.Say("They find weak parts that reading alone can't.", null, 14.5), Look.Row(10, tests.Any(t => t.Picked) ? Look.Press("Run the tests", () => AskTests(true)) : Look.Press("Pick the tests", Home)));
            foreach (var test in tests)
            {
                var one = Look.Stack(Look.Ends(Look.Say(test.Name, Look.Bone, 15), Look.Say(Text.Calm(HardwareTest.Word(test.Result)), Look.Named(HardwareTest.Color(test.Result)), 13.5)));
                // A skipped one has nothing more to say.
                if (test.Result != Outcome.Skipped) one.Children.Add(Look.Raw(test.Meaning(), Look.Dust, 14, 2));
                one.Margin = new Thickness(0, 0, 0, 14);
                view.Children.Add(one);
            }
            return view;
        }

        UIElement BenchBody(List<Bench> runs)
        {
            var view = new StackPanel();
            if (runs.Count == 0) view.Children.Add(Look.Say("Go to \"Run the benchmark\" on the first page and press Play. It takes about 5 minutes and plays by itself.", null, 14.5));
            if (runs.Count == 0) view.Children.Add(Look.Say(NoBench() + ".", Look.Dust, 14));
            if (runs.Count == 0) view.Children.Add(Look.Link("I ran it, but it's not here", () => ShowBench(), 14));
            foreach (var run in runs)
                view.Children.Add(Look.Stack(Look.Ends(Look.Say(run.Mode + " ray tracing", Look.Bone, 15), Look.Say(run.Value("Average FPS") + " FPS", Look.Moss, 15)),
                    Look.Raw("Slowest moments: " + run.Value("1% low FPS") + " FPS. " + run.Settings + ".", Look.Dust, 14, 2), Versus(run), Look.Say(Warning(run), Look.Gold, 14, 4)));
            foreach (FrameworkElement one in view.Children) one.Margin = new Thickness(0, 0, 0, 14);
            foreach (var kind in new[] { "Hardware", "Software" }.Where(k => runs.Count > 0 && !runs.Any(r => r.Mode == k))) view.Children.Add(Look.Say(kind == "Hardware" && runs.Any(r => r.NoRays) ? "No hardware run, because your card can't do ray tracing." : "No " + kind.ToLowerInvariant() + " run found.", Look.Dust, 14));
            if (runs.Count > 0) view.Children.Add(Look.Link("More about these runs", () => ShowBench(), 14));
            return view;
        }

        UIElement ScoreBody()
        {
            var score = found.Score;
            var view = new StackPanel();
            if (score.Total > 0) view.Children.Add(Look.Ends(Look.Say(score.Quip, Look.Cold, 15), Look.Blocks(score.Total, ScoreColors[score.Total])));
            else view.Children.Add(Look.Say("Your graphics card or processor isn't on the list yet, so there's no total.", null, 15));
            foreach (var part in score.Parts)
            {
                var head = Look.Ends(Look.Say(part.Name + (part.Score == 0 || part.Note == "" ? "" : ": "), Look.Bone, 15), part.Score == 0 ? Look.Say("couldn't be scored", Look.Dust, 13.5) : Look.Blocks(part.Score, ScoreColors[part.Score]));
                if (part.Score > 0) ((TextBlock)head.Children[0]).Inlines.Add(new System.Windows.Documents.Run(part.Note) { FontWeight = FontWeights.Normal, Foreground = Look.Text });
                var one = Look.Stack(head, part.Score == 0 ? null : Look.Raw(part.Why, Look.Dust, 14, 1));
                one.Margin = new Thickness(0, 14, 0, 0);
                view.Children.Add(one);
            }
            view.Children.Add(Look.Divider(18, 12));
            if (score.Preset != "") { view.Children.Add(Look.Say("**Your likely preset:** " + score.Preset, null, 14.5)); if (score.Help != "") view.Children.Add(Look.Say("**How you help:** " + score.Help, null, 14.5, 8)); }
            view.Children.Add(Look.Say("**Low score? That's not bad news.** Older PCs help the most to find slow spots. It's a rough guess from your parts, not a speed test.", null, 14.5, 8));
            return view;
        }

        UIElement StepsView()
        {
            var folds = new List<Fold>();
            var view = new StackPanel();
            view.Children.Add(Look.Say("Go from top to bottom, **one step at a time**. Every step is optional, and you do them yourself. Click one to see how.", null, 14.5));
            view.Children.Add(Look.Row(10, Fold.All(folds)));
            var number = 0;
            foreach (var stage in found.Path.Stages.Where(s => s.Steps.Count > 0 || s.IfEmpty != ""))
            {
                var title = Look.Ends(Look.Heading(stage.Title, 25), Look.Say(stage.Steps.Count == 0 ? "" : Text.Many(stage.Steps.Count, "step"), Look.Dust, 13.5));
                title.Margin = new Thickness(0, number == 0 && stage == found.Path.Fix ? 6 : 26, 0, 6);
                view.Children.Add(title);
                if (stage.Steps.Count == 0) view.Children.Add(Look.Say(stage.IfEmpty, Look.Moss, 14.5));
                foreach (var step in stage.Steps)
                {
                    var one = step;
                    // The very first thing to fix is open, so it's clear that there's more behind the others.
                    var fold = new Fold("steps", ++number + ". " + one.Title, Text.Calm(one.LevelWord), Look.Named(one.LevelColor), () => HowBody(one), number == 1 && stage == found.Path.Fix);
                    folds.Add(fold);
                    view.Children.Add(fold);
                }
            }
            if (found.Path.Good.Count > 0)
            {
                view.Children.Add(Look.Divider(24, 8));
                var good = new Fold("steps", "Already good", Text.Many(found.Path.Good.Count, "thing"), Look.Moss, () => Look.Stack(found.Path.Good.Select(g => (UIElement)Look.Raw(g, null, 14.5, 5)).ToArray()));
                folds.Add(good);
                view.Children.Add(good);
            }
            return view;
        }

        static UIElement HowBody(Step step)
        {
            var body = Look.Stack(Look.Raw(step.Why, null, 14.5));
            foreach (var how in step.How) body.Children.Add(Look.Raw((step.How.Count > 1 ? "\u2022  " : "") + how, Look.Dust, 14.5, 7));
            if (step.Links.Count > 0) body.Children.Add(Look.Row(12, step.Links.Select(l => (UIElement)Look.Link(l.Name, () => Browsers.Open(l.Address), 14)).ToArray()));
            return body;
        }

        static string Group(string title)
        {
            return Regex.IsMatch(title, "[Cc]rash|errors|^Deeper") ? "Crashes and errors" : Regex.IsMatch(title, "^Settings|^Virus") ? "Settings and safety" : Regex.IsMatch(title, "^Controllers|^Open") ? "Plugged in and open" : "Your parts";
        }

        UIElement ReadView()
        {
            var folds = new List<Fold>();
            var view = Look.Stack(Look.Say("Everything it read. The lines in gold are worth a look, and \"What to do\" says how.", null, 14.5), Look.Row(10, Fold.All(folds)));
            var first = true;
            foreach (var group in found.Parts.GroupBy(p => Group(p.Title)))
            {
                view.Children.Add(Look.Heading(group.Key, 25, first ? 6 : 26));
                first = false;
                foreach (var part in group)
                {
                    var one = part;
                    var gold = one.Found.Count(l => LineColor(l) == Look.Gold);
                    var fold = new Fold("read", one.Title, one.Private ? "only for you" : gold > 0 ? gold + " to look at" : "", one.Private ? Look.Cold : Look.Gold, () => PartBody(one), false, one.Found.Count > 0 ? one.Found[0] : "");
                    folds.Add(fold);
                    view.Children.Add(fold);
                    var all = string.Join(" ", one.Found);
                    var card = Regex.Match(all, "RTX (4090|5080|5090)");
                    var joke = one.Title.Contains("GPU") && card.Success ? "A " + card.Groups[1].Value + "? Really? In this economy?" : one.Title.Contains("RAM") && found.Pc.Ram > 32.5 ? Math.Round(found.Pc.Ram) + " GB of RAM? In this economy?" : "";
                    if (joke != "") { var line = Look.Say(joke, Look.Cold, 14.5); line.Margin = new Thickness(24, 0, 0, 8); view.Children.Add(line); }
                }
            }
            view.Children.Add(Look.Divider());
            view.Children.Add(Look.Say("Like, again, I really don't need to see your balls or butthole or whatever. I just want the logs.", Look.Cold, 14.5));
            return view;
        }

        static UIElement PartBody(Part part)
        {
            var body = new StackPanel();
            foreach (var line in part.Found) body.Children.Add(Look.Raw(line, LineColor(line), 14.5, 4));
            if (part.Private) body.Children.Add(Look.Say("This one is just for you. It's not in the report.", Look.Cold, 13.5, 6));
            body.Children.Add(Look.Say(part.What, Look.Dust, 13.5, 12));
            return body;
        }

        UIElement NotesView()
        {
            TextBlock hint = Look.Say("", Look.Dust, 13), written = Look.Say("", Look.Dust, 13);
            var box = NoteBox(hint, written);
            box.Height = 250;
            return Look.Stack(Look.Say("How did it feel? What was weird, slow or confusing? Bits and pieces are fine. Don't put passwords or anything private in it.", null, 15), box, Look.Ends(hint, written),
                Look.Say("**Two things a scan can't see:** do you play with a controller or keyboard and mouse, and what resolution and FPS do you like?", null, 14.5, 14));
        }

        /// <summary>The same notes, without needing a PC check first.</summary>
        void MyNotes()
        {
            Show("Your notes", "For the dev, whenever something comes to mind.", "They stay on this PC until you send a report. **You see all of it before it goes.**", NotesView(),
                Look.Row(0, Look.Press("Done", Home, true), Look.Press("Tell the dev now", () => { if (notes.Text.Trim() != "") Problem(notes.Text); })));
        }

        static Brush LineColor(string line)
        {
            if (Regex.IsMatch(line, "could not be read|^Could not be read|^Nothing found|^Skipped|unknown$|doesn't (say|share)|^Programs without a window|^Saved files stay|^Security updates: unknown")) return Look.Dust;
            if (Regex.IsMatch(line, ": none$|^Working$|, healthy$|: fine$|, says it has 0 lasting errors$|^Resizable BAR: on|^Security updates: yes|^(and n|N)one of these: ")) return Look.Moss;
            if (Regex.IsMatch(line, @", latest on |^Saved files from .*: \d|HAS A PROBLEM$|ERRORS? IT|DAMAGED|^Off or|^Device problems|, can do \d+ Hz|^Resizable BAR: looks off|^Security updates: (the normal ones )?STOPPED|^Driver updates: no more|^That's slower than it was sold as|^Graphics scheduling.*: off$")) return Look.Gold;
            return Look.Text;
        }

        // ---- SHARING ----
        /// <summary>The page that shows the exact report. With words, it's a problem report instead of the PC check. With ranOn, it's only the benchmark and those lines.</summary>
        void Share(string words, List<string> ranOn = null)
        {
            var check = words == null && ranOn == null;
            // One place only, the dev's website, and this page says so.
            var place = SiteCode.Find(Own.Folder);
            var now = DateTimeOffset.Now;
            var benches = words == null ? Benches() : new List<Bench>();
            var around = words != null ? new List<string>() : benches.Count == 0 ? new List<string> { NoBench() } : Bench.Others(benches, AllBenches(), BenchPlaces(), DateTime.Now);
            Func<string> report = () =>
            {
                var name = Text.Nickname(nickname) == "" ? "(your nickname)" : Text.Nickname(nickname);
                return ranOn != null ? Report.OnlyBench(name, now, Built.Date, mySha, ranOn, benches, around) : words != null ? Report.Problem(name, now, Built.Date, mySha, words) : Report.Check(name, now, Built.Date, mySha, found.Parts, tests, !showPrograms, found.Times, found.Cut.Words, hideNotes ? "" : notes.Text, benches, hideBench && benches.Count > 0, around);
            };
            var preview = Look.Type("The report, exactly as it will be saved or sent", report(), true, true);
            preview.FontFamily = Look.Mono;
            preview.FontSize = 12.5;
            var hint = Look.Say("", Look.Gold, 14, 0);
            var name1 = Look.Type("Your nickname", nickname);
            name1.MaxLength = 30;
            name1.TextChanged += (s, e) => { nickname = name1.Text; hint.Text = ""; preview.Text = report(); };
            var also = Look.Tick("Also save a copy on my desktop", true, on => { });
            Func<bool> ready = () =>
            {
                if (Text.Nickname(nickname) != "") return true;
                hint.Text = "It needs a nickname first, with at least one letter or number.";
                name1.Focus();
                return false;
            };
            var middle = new Grid();
            foreach (var height in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) middle.RowDefinitions.Add(new RowDefinition { Height = height });
            var top = Look.Stack(Look.Say("What **nickname** should go on it, so the dev knows it's you? Make it a good one.", null, 15), name1, hint);
            name1.Margin = new Thickness(0, 7, 0, 4);
            middle.Children.Add(top);
            var options = Look.Stack(CodeLine(place, hint, () => Share(words, ranOn)), check ? Look.Tick("Add the names of my open and crashed programs", showPrograms, on => { showPrograms = on; preview.Text = report(); }) : null,
                check && notes.Text.Trim() != "" ? Look.Tick("Leave out my notes", hideNotes, on => { hideNotes = on; preview.Text = report(); }) : null,
                check && benches.Count > 0 ? Look.Tick("Leave out my benchmark", hideBench, on => { hideBench = on; preview.Text = report(); }) : null, place != null ? also : null);
            Grid.SetRow(options, 1);
            middle.Children.Add(options);
            // The hardware tests don't measure the game, so a report without its benchmark says so before it goes.
            var lost = Look.Link("I ran it, but it's not here", () => ShowBench(), 14);
            lost.VerticalAlignment = VerticalAlignment.Center;
            if (check && benches.Count == 0) options.Children.Add(Look.Stack(Look.Divider(10, 8), Look.Say("**There's no benchmark in this report**, so it doesn't show how the game runs on your PC. You can still send it.", Look.Gold, 14.5),
                Look.Row(8, Benchmarks().Count > 0 ? Look.Press("Run the benchmark first", () => BenchNext(() => Share(null))) : Look.Press("Get the benchmark", () => FromSite("tester")), lost)));
            preview.Margin = new Thickness(0, 10, 0, 0);
            Grid.SetRow(preview, 2);
            middle.Children.Add(preview);
            var send = Look.Press("Send it to the dev", () =>
            {
                if (!ready()) return;
                var text = report();
                var saved = also.IsChecked == true ? Save(words, text, check) : null;
                Send(place, text, sent =>
                {
                    // It didn't arrive, so a copy stays on the desktop. That way nothing is lost while the website is off.
                    if (sent != SendAnswer.Sent && saved == null) saved = Save(words, text, check);
                    Finished(words, sent == SendAnswer.Sent, saved, sent == SendAnswer.Sent ? null : Sender.Words(sent), ranOn);
                });
            }, true);
            var save = Look.Press("Just save it", () => { if (ready()) Finished(words, false, Save(words, report(), check), null, ranOn); }, place == null);
            Show(check ? "Send it?" : "Send this?", place != null ? Goes("the whole report, exactly as it goes", place) : "This is the whole report. Save it, then drag it into your chat with the dev.",
                Reader + " If it can't be sent, a copy goes on your desktop. " + (ranOn != null ? "Only your benchmark and what it ran on are in it." : "Your tune-up steps and virus protection are not in it."), middle, Look.Row(0, place != null ? send : null, save, Look.Press("Go back", ranOn != null ? (Action)(() => ShowBench()) : check ? (Action)(() => Results(0)) : () => Problem(words))), false);
        }

        /// <summary>Where a report goes, in one place, so every page says the same.</summary>
        static string Goes(string what, ReportPlace place) { return "This is " + what + ". It's sent over an encrypted connection to **the dev's own private website**, " + place.Host + ", which runs on Cloudflare. **No other tester or visitor can open it there.**"; }

        /// <summary>The place for the code from the website, or the links to change it. Nothing at all if this copy doesn't know a website.</summary>
        static UIElement CodeLine(ReportPlace place, TextBlock hint, Action again, string why = "**Want to send it from here?**", string more = "")
        {
            if (SiteCode.Print == "") return null;
            var code = Look.Type("Your code from the website");
            code.MaxLength = 400; code.Width = 380;
            var use = Look.Press("Use this code", () =>
            {
                if (SiteCode.Keep(Own.Folder, code.Text)) { again(); return; }
                hint.Text = SiteCode.Read(code.Text) == null ? "That isn't a code from the dev's website. Copy the whole line from the Tester page." : "The code couldn't be saved on this PC. Use \"Just save it\" instead.";
                code.Focus();
            });
            var ask = Look.Stack(Look.Say(why + " Sign in on the dev's website, where you got this app. Press **Make my code** on the Tester page and paste the line here. You only do this once." + more, null, 14.5, 4), Look.Row(6, code, use));
            if (place == null) return ask;
            var change = new StackPanel();
            change.Children.Add(Look.Link("I made a new code", () => { change.Children.Clear(); change.Children.Add(ask); code.Focus(); }, 13));
            return Look.Row(0, change, Look.Link("Remove my code from this PC", () => { SiteCode.Forget(Own.Folder); again(); }, 13));
        }

        /// <summary>Sends it once, and keeps it for later if the website doesn't answer. It never tries again by itself.</summary>
        void Send(ReportPlace place, string report, Action<SendAnswer> then)
        {
            Show("Sending...", "", "", Look.Say("It's on its way. This takes a few seconds, or half a minute if your internet is slow.", null, 16), null, true, false);
            Later(() => { try { return Sender.Send(place, report); } catch { return SendAnswer.NoAnswer; } }, sent =>
            {
                var waiting = Unsent.Read(Own.Folder);
                if (Sender.Later(sent)) Unsent.Keep(Own.Folder, report);
                // A newer report of the same kind takes the place of the one that was still waiting.
                else if (waiting != null && (waiting == report || sent == SendAnswer.Sent && Report.Kind(waiting) == Report.Kind(report))) Unsent.Forget(Own.Folder);
                then(sent);
            });
        }

        /// <summary>A report from another time that never got there. It only goes if they press Send again.</summary>
        void SendWaiting(string trouble = "")
        {
            var report = Unsent.Read(Own.Folder);
            if (report == null) { Home(); return; }
            var place = SiteCode.Find(Own.Folder);
            var hint = Look.Say(trouble, Look.Gold, 14.5, 0);
            var middle = new Grid();
            foreach (var height in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star) }) middle.RowDefinitions.Add(new RowDefinition { Height = height });
            middle.Children.Add(Look.Stack(hint, CodeLine(place, hint, () => SendWaiting())));
            var preview = Look.Type("The report, exactly as it goes", report, true, true);
            preview.FontFamily = Look.Mono; preview.FontSize = 12.5; preview.Margin = new Thickness(0, 10, 0, 0);
            Grid.SetRow(preview, 1);
            middle.Children.Add(preview);
            var send = place == null ? null : Look.Press("Send it to the dev", () => Send(place, report, sent =>
            {
                if (sent == SendAnswer.Sent) Show("All done", "Nothing keeps running after you close this.", "", Look.Say("**Sent! The dev has it now.** Thanks for trying again.", null, 17), Look.Row(0, Look.Press("Back to the start", Home, true)));
                else if (Sender.Later(sent)) SendWaiting(Sender.Words(sent) + " It's still kept here.");
                else Show("Not accepted", "Nothing keeps running after you close this.", "", Look.Say(Sender.Words(sent) + " It's called **Anima** something, on your desktop.", null, 16), Look.Row(0, Look.Press("Back to the start", Home, true)));
            }), true);
            Show("Still waiting", place != null ? Goes("the report that didn't get there last time", place) + " " + Reader : "This report didn't get there last time. Paste your code to send it.", Reader + " It stays on this PC until you send it or remove it.", middle,
                Look.Row(0, send, Look.Press("Remove it", () => { Unsent.Forget(Own.Folder); Home(); }), Look.Press("Go back", Home)), false);
        }

        /// <summary>Saves the report on the desktop, plus the page with the score and the steps. Gives back the report's path, or null.</summary>
        string Save(string words, string report, bool check)
        {
            var name = Text.Nickname(nickname);
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            try
            {
                var path = Report.SaveNew(desktop, (check ? "AnimaSpecs_" : words == null ? "AnimaBenchmark_" : "AnimaProblem_") + name, ".txt", report);
                if (check)
                    Report.SaveNew(desktop, "PCTuneUp_" + name, ".html", TuneUpPage.Make(name, DateTime.Now, found.Score, tests, found.Path, "", hideBench ? null : Benches()));
                return path;
            }
            catch { return null; }
        }

        void Finished(string words, bool sent, string saved, string trouble, List<string> ranOn)
        {
            var check = words == null && ranOn == null;
            var tried = trouble != null;
            var view = new StackPanel();
            if (sent) view.Children.Add(Look.Say("**Sent! The dev has it, so you're finished.** Thanks again, this really helps!", null, 17));
            else if (saved != null) view.Children.Add(Look.Say((tried ? "Hmm, that didn't send. No harm done, your report is safe. " + trouble + (Unsent.Read(Own.Folder) != null ? " You'll also find it on the first page, under **Report not sent yet**." : "") + "\n\n" : "") + (tried ? "**Or do it by hand:** drag" : "**One last step:** drag") + " the file below from your desktop into your chat with the dev. Thanks again, this really helps!", null, 17));
            else view.Children.Add(Look.Say(tried ? "**It didn't send, and it couldn't be saved either.** " + trouble : "**It couldn't be saved.** Virus protection sometimes guards the desktop. Take a picture of your results and send that to the dev.", Look.Gold, 17));
            if (saved != null)
            {
                view.Children.Add(Look.Divider());
                view.Children.Add(Look.Say("On your desktop:", Look.Dust, 14.5));
                view.Children.Add(Look.Raw(Path.GetFileName(saved), Look.Bone, 15.5, 3));
                if (check) view.Children.Add(Look.Say("**PCTuneUp** with your nickname: your score and steps as a page you can print. That one is just for you.", null, 14.5, 6));
            }
            var joke = Jokes.For(nickname) ?? "You just did real game testing. Yes, you can tell people that.";
            view.Children.Add(Look.Say(joke, Look.Cold, 15.5, 18));
            Button clear = null;
            if (check && !hideNotes && notes.Text.Trim() != "" && (sent || saved != null)) clear = Look.Press("Start with empty notes", () => { notes.Change(""); clear.IsEnabled = false; clear.Content = "Your notes are empty"; });
            Show(sent ? "All done" : saved != null ? "Saved" : "Not yet", "Nothing keeps running after you close this.", "If anything, I hope I helped you make your PC run better!", view, Look.Row(0, check ? Look.Press("Back to my results", () => Results(0)) : null, tried && !sent ? Look.Press("Try again", () => Share(words, ranOn), true) : null, clear));
        }

        void Problem(string words)
        {
            var box = Look.Type("What happened?", words, true);
            box.MaxLength = 4000;
            var middle = new Grid();
            middle.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            middle.RowDefinitions.Add(new RowDefinition());
            middle.Children.Add(Look.Say("Write it like you'd text a friend. These three help the most: **what you were doing**, **what happened**, and **if it happens again**.", null, 15));
            box.Margin = new Thickness(0, 10, 0, 0);
            Grid.SetRow(box, 1);
            middle.Children.Add(box);
            Button next = Look.Press("Next", () => { if (box.Text.Trim() != "") Share(box.Text); else box.Focus(); }, true);
            Show("Report a problem", "Bugs, weird stuff, or something that just felt bad. All of it helps.", "Don't put passwords or anything private in it. You see it once more before it goes.", middle, Look.Row(0, next, Look.Press("Never mind", Home)), false);
        }

        // ---- "CHECK WITH..." ----
        void AskHelper(Helper with, Browser browser)
        {
            Func<string> question = () => CheckWith.Question(tests.Where(t => t.Result != Outcome.Skipped).Select(t => t.ReportLine()), Report.Body(found.Parts, !showPrograms));
            var preview = Look.Type("What gets copied", question(), true, true);
            preview.FontFamily = Look.Mono;
            preview.FontSize = 12.5;
            preview.Margin = new Thickness(0, 10, 0, 0);
            var middle = new Grid();
            foreach (var height in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) middle.RowDefinitions.Add(new RowDefinition { Height = height });
            var hide = Look.Tick("Add the names of my open and crashed programs", showPrograms, on => { showPrograms = on; preview.Text = question(); });
            Grid.SetRow(hide, 1);
            middle.Children.Add(hide);
            var where = with.Site != null ? "opens " + with.Name + " in " + (browser.Program == null ? "your usual browser" : browser.Name) : with.Terminal ? "leaves the rest to you: open Claude Code" : "leaves the rest to you: open the AI you like";
            middle.Children.Add(Look.Say("This **copies the text below** and " + where + ". Then click in its message box, press **Ctrl + V**, and send it.", null, 15));
            Grid.SetRow(preview, 2);
            middle.Children.Add(preview);
            var said = Look.Say("", Look.Moss, 15, 8);
            Grid.SetRow(said, 3);
            middle.Children.Add(said);
            var press = Look.Press(with.Site != null ? "Copy and open " + with.Name : "Copy it", () =>
            {
                try { Clipboard.SetDataObject(question(), true); }
                catch { said.Foreground = Look.Gold; said.Text = "Another program is using the clipboard. Wait a second and try again."; return; }
                var open = with.Site == null || Browsers.Open(with.Site, browser);
                said.Foreground = open ? Look.Moss : Look.Gold;
                said.Text = !open ? "It's copied, but the browser didn't open. Open " + with.Name + " yourself and press Ctrl + V." : "It's copied. Now paste it with Ctrl + V" + (with.Site != null ? " on the page that opened." : ".");
            }, true);
            Show("Check with " + (with.Site != null || with.Terminal ? with.Name : "an AI"), "A second opinion on your setup. This app doesn't sign in, paste or send anything there. **You do that part.**",
                "Whatever you paste goes to **" + with.Company + "**, not to the dev. An AI can be wrong, so check with someone who knows PCs before you change anything big.", middle, Look.Row(0, press, Look.Press("Go back", () => Results(0))), false);
        }
    }
}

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
        bool hidePrograms, hideNotes;
        string nickname = "";
        int helper;

        void Results(int tab)
        {
            var tabs = new StackPanel { Orientation = Orientation.Horizontal };
            var views = new Func<UIElement>[] { ScoreView, StepsView, ReadView, NotesView };
            var names = new[] { "Score", "What to do", "What it read", "Notes" };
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

        UIElement ScoreView()
        {
            var score = found.Score;
            var view = new StackPanel();
            if (found.Pc.Support.Warning != "") { view.Children.Add(Look.Say(found.Pc.Support.Warning, Look.Gold, 14.5)); view.Children.Add(Look.Divider(12, 12)); }
            if (score.Total > 0)
            {
                view.Children.Add(Look.Ends(Look.Heading(score.Total + " out of 5. " + score.Word + ".", 32, 0, ScoreColors[score.Total]), Look.Blocks(score.Total, ScoreColors[score.Total])));
                view.Children.Add(Look.Say(score.Quip, Look.Cold, 15, 2));
            }
            else view.Children.Add(Look.Say("Your graphics card or processor isn't on the list yet, so there's no total.", null, 16));
            foreach (var part in score.Parts)
            {
                var grid = new Grid { Margin = new Thickness(0, 13, 0, 0) };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.Children.Add(Look.Say(part.Name, Look.Bone, 14.5));
                var body = part.Score == 0 ? (UIElement)Look.Say("couldn't be scored", Look.Dust, 14.5) : Look.Stack(Look.Ends(Look.Raw(part.Note, Look.Bone, 14.5), Look.Blocks(part.Score, ScoreColors[part.Score])), Look.Raw(part.Why, Look.Dust, 13.5, 1));
                Grid.SetColumn(body, 1);
                grid.Children.Add(body);
                view.Children.Add(grid);
            }
            view.Children.Add(Look.Divider(16, 12));
            if (score.Preset != "") { view.Children.Add(Look.Say("**Your likely preset:** " + score.Preset, null, 14.5)); if (score.Help != "") view.Children.Add(Look.Say("**How you help:** " + score.Help, null, 14.5, 5)); }
            view.Children.Add(Look.Say("**Low score? That's not bad news.** Older PCs help the most to find slow spots. It's a rough guess from your parts, not a speed test.", null, 14.5, 5));
            view.Children.Add(Look.Say("Two things a scan can't see, so tell the dev in chat: **do you play with a controller or keyboard and mouse**, and **what resolution and FPS do you like?**", null, 14.5, 5));
            return view;
        }

        UIElement StepsView()
        {
            var view = new StackPanel();
            if (tests.Any(t => t.Result != Outcome.Skipped))
            {
                view.Children.Add(Look.Heading("How the tests went", 22));
                foreach (var test in tests) view.Children.Add(Look.Stack(Look.Ends(Look.Say(test.Name, Look.Bone, 15, 8), Look.Say(Text.Calm(HardwareTest.Word(test.Result)), Look.Named(HardwareTest.Color(test.Result)), 13.5)), Look.Raw(test.Meaning(), Look.Dust, 13.5)));
                view.Children.Add(Look.Divider());
            }
            else if (tests.Any(t => t.Picked))
                view.Children.Add(Look.Stack(Look.Heading("The tests haven't run yet", 22), Look.Say("They find weak parts that reading alone can't.", null, 14.5, 3), Look.Row(10, Look.Press("Run the tests", () => AskTests(true))), Look.Divider()));
            view.Children.Add(Look.Say("Go from top to bottom, **one step at a time**, and use your PC for a bit after each one. Every step is optional, and you do them yourself.", null, 14.5));
            var number = 0;
            foreach (var stage in found.Path.Stages.Where(s => s.Steps.Count > 0 || s.IfEmpty != ""))
            {
                view.Children.Add(Look.Heading(stage.Title, 24, 20));
                if (stage.Steps.Count == 0) view.Children.Add(Look.Say(stage.IfEmpty, Look.Moss, 14.5, 2));
                foreach (var step in stage.Steps)
                {
                    var body = Look.Stack(Look.Ends(Look.Raw(++number + ". " + step.Title, Look.Bone, 16), Look.Say(Text.Calm(step.LevelWord), Look.Named(step.LevelColor), 12.5)), Look.Raw(step.Why, null, 14.5, 2));
                    foreach (var how in step.How) body.Children.Add(Look.Raw((step.How.Count > 1 ? "\u2022  " : "") + how, Look.Dust, 14, 4));
                    if (step.Links.Count > 0) body.Children.Add(Look.Row(8, step.Links.Select(l => (UIElement)Look.Link(l.Name, () => Browsers.Open(l.Address), 14)).ToArray()));
                    body.Margin = new Thickness(0, 12, 0, 4);
                    view.Children.Add(body);
                }
            }
            if (found.Path.Good.Count > 0)
            {
                view.Children.Add(Look.Heading("Already good", 24, 20));
                foreach (var good in found.Path.Good) view.Children.Add(Look.Raw(good, Look.Moss, 14.5, 4));
            }
            return view;
        }

        UIElement ReadView()
        {
            var view = new StackPanel();
            foreach (var part in found.Parts)
            {
                view.Children.Add(Look.Heading(part.Title, 21, view.Children.Count == 0 ? 0 : 20));
                view.Children.Add(Look.Say(part.What, Look.Dust, 13));
                foreach (var line in part.Found) view.Children.Add(Look.Raw(line, LineColor(line), 14.5, 4));
                if (part.Private) view.Children.Add(Look.Say("This one is just for you. It's not in the report.", Look.Cold, 13.5, 3));
                var all = string.Join(" ", part.Found);
                var card = Regex.Match(all, "RTX (4090|5080|5090)");
                if (part.Title.Contains("GPU") && card.Success) view.Children.Add(Look.Say("A " + card.Groups[1].Value + "? Really? In this economy?", Look.Cold, 14.5, 4));
                if (part.Title.Contains("RAM") && found.Pc.Ram > 32.5) view.Children.Add(Look.Say(Math.Round(found.Pc.Ram) + " GB of RAM? In this economy?", Look.Cold, 14.5, 4));
            }
            view.Children.Add(Look.Divider());
            view.Children.Add(Look.Say("Like, again, I really don't need to see your balls or butthole or whatever. I just want the logs.", Look.Cold, 14.5));
            return view;
        }

        UIElement NotesView()
        {
            var hint = Look.Say("", Look.Dust, 13);
            var box = NoteBox(hint);
            box.Height = 250;
            return Look.Stack(Look.Say("How did it feel? What was weird, loud, slow or confusing? Bits and pieces are fine. Don't put passwords or anything private in it.", null, 15), box, hint);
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
        /// <summary>The page that shows the exact report. With words, it's a problem report instead of the PC check.</summary>
        void Share(string words)
        {
            // The dev's own server goes first, then a drop box code someone pasted, then the one that came with the setup.
            // It sends to one place only, and this page says which. If that fails, it never tries another place by itself.
            var server = ServerCode.Find(DropBox.Pasted);
            var pasted = DropBox.Address(DropBox.Pasted);
            var address = pasted != "" ? pasted : DropBox.Address(Path.GetDirectoryName(Look.Folder));
            var place = server ?? (address != "" ? new ReportPlace { Address = address } : null);
            var now = DateTimeOffset.Now;
            var benches = words == null ? Benches() : new List<Bench>();
            Func<string> report = () =>
            {
                var name = Text.Nickname(nickname) == "" ? "(your nickname)" : Text.Nickname(nickname);
                return words != null ? Report.Problem(name, now, Built.Date, mySha, words) : Report.Check(name, now, Built.Date, mySha, found.Parts, tests, hidePrograms, found.Times, found.Cut.Words, hideNotes ? "" : notes.Text, hideBench ? null : benches);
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
            var code = Look.Type("The code from the dev");
            code.MaxLength = 300; code.Width = 380;
            var use = Look.Press("Use this code", () =>
            {
                if (ServerCode.Keep(DropBox.Pasted, code.Text) || DropBox.Keep(DropBox.Pasted, code.Text)) Share(words);
                else { hint.Text = DropBox.Read(code.Text) == "" && ServerCode.Read(code.Text) == null ? "That isn't a code from the dev. Copy the whole line from the dev's message." : "The code couldn't be saved on this PC. Use \"Just save it\" instead."; code.Focus(); }
            });
            var ask = Look.Stack(Look.Say("**Got a code from the dev?** Paste it here once, and this can send your report by itself. Only use a code the dev gave you.", null, 14.5, 4), Look.Row(6, code, use));
            var forget = Look.Link("Remove the code I pasted", () => { if (server != null) ServerCode.Forget(DropBox.Pasted); else DropBox.Forget(DropBox.Pasted); Share(words); }, 13);
            var change = new StackPanel();
            if (place != null) change.Children.Add(Look.Link("I got a new code from the dev", () => { change.Children.Clear(); change.Children.Add(ask); code.Focus(); }, 13));
            var options = Look.Stack(place == null ? ask : Look.Row(0, change, server != null || pasted != "" ? forget : null), words == null ? Look.Tick("Leave out the names of my programs", hidePrograms, on => { hidePrograms = on; preview.Text = report(); }) : null,
                words == null && notes.Text.Trim() != "" ? Look.Tick("Leave out my notes", hideNotes, on => { hideNotes = on; preview.Text = report(); }) : null,
                benches.Count > 0 ? Look.Tick("Leave out my benchmark", hideBench, on => { hideBench = on; preview.Text = report(); }) : null, place != null ? also : null);
            Grid.SetRow(options, 1);
            middle.Children.Add(options);
            preview.Margin = new Thickness(0, 10, 0, 0);
            Grid.SetRow(preview, 2);
            middle.Children.Add(preview);
            var send = Look.Press("Send it to the dev", () =>
            {
                if (!ready()) return;
                var text = report();
                var saved = also.IsChecked == true ? Save(words, text) : null;
                Show("Sending...", "", "", Look.Say("It's on its way. This takes a few seconds, or half a minute if your internet is slow.", null, 16), null, true, false);
                Later(() => { try { return Sender.Send(place, text); } catch { return SendAnswer.NoAnswer; } }, sent =>
                {
                    // It didn't arrive, so a copy stays on the desktop. That way nothing is lost while the server is off.
                    if (sent != SendAnswer.Sent && saved == null) saved = Save(words, text);
                    Finished(words, sent == SendAnswer.Sent, saved, sent == SendAnswer.Sent ? null : Sender.Words(sent, place.Server));
                });
            }, true);
            var save = Look.Press("Just save it", () => { if (ready()) Finished(words, false, Save(words, report()), null); }, place == null);
            Show(words == null ? "Send it?" : "Send this?", place != null ? "This is the whole report, exactly as it goes. It's sent over an encrypted connection to " + (place.Server ? "**the dev's own private server**. Only people the dev let in can reach it, so **Tailscale has to be on**." : "a **private folder in the dev's Google Drive**.") : "This is the whole report. Save it, then drag it into your chat with the dev.",
                Reader + " If it can't be sent, a copy goes on your desktop. Your tune-up steps and virus protection are not in it.", middle, Look.Row(0, place != null ? send : null, save, Look.Press("Go back", words == null ? (Action)(() => Results(0)) : () => Problem(words))), false);
        }

        /// <summary>Saves the report on the desktop, plus the page with the score and the steps. Gives back the report's path, or null.</summary>
        string Save(string words, string report)
        {
            var name = Text.Nickname(nickname);
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            try
            {
                var path = Report.SaveNew(desktop, (words == null ? "AnimaSpecs_" : "AnimaProblem_") + name, ".txt", report);
                if (words == null)
                    Report.SaveNew(desktop, "PCTuneUp_" + name, ".html", TuneUpPage.Make(name, DateTime.Now, found.Score, tests, found.Path, ""));
                return path;
            }
            catch { return null; }
        }

        void Finished(string words, bool sent, string saved, string trouble)
        {
            var tried = trouble != null;
            var view = new StackPanel();
            if (sent) view.Children.Add(Look.Say("**Sent! The dev has it, so you're finished.** Thanks again, this really helps!", null, 17));
            else if (saved != null) view.Children.Add(Look.Say((tried ? "Hmm, that didn't send. No harm done, your report is safe. " + trouble + "\n\n" : "") + (tried ? "**Or do it by hand:** drag" : "**One last step:** drag") + " the file below from your desktop into your chat with the dev. Thanks again, this really helps!", null, 17));
            else view.Children.Add(Look.Say(tried ? "**It didn't send, and it couldn't be saved either.** " + trouble : "**It couldn't be saved.** Virus protection sometimes guards the desktop. Take a picture of your results and send that to the dev.", Look.Gold, 17));
            if (saved != null)
            {
                view.Children.Add(Look.Divider());
                view.Children.Add(Look.Say("On your desktop:", Look.Dust, 14.5));
                view.Children.Add(Look.Raw(Path.GetFileName(saved), Look.Bone, 15.5, 3));
                if (words == null) view.Children.Add(Look.Say("**PCTuneUp** with your nickname: your score and steps as a page you can print. That one is just for you.", null, 14.5, 6));
            }
            var joke = Friends.Hello(Path.GetDirectoryName(Look.Folder), nickname) ?? "You just did real game testing. Yes, you can tell people that.";
            view.Children.Add(Look.Say(joke, Look.Cold, 15.5, 18));
            Button clear = null;
            if (words == null && !hideNotes && notes.Text.Trim() != "" && (sent || saved != null)) clear = Look.Press("Start with empty notes", () => { notes.Change(""); clear.IsEnabled = false; clear.Content = "Your notes are empty"; });
            Show(sent ? "All done" : saved != null ? "Saved" : "Not yet", "Nothing keeps running after you close this.", "If anything, I hope I helped you make your PC run better!", view, Look.Row(0, words == null ? Look.Press("Back to my results", () => Results(1)) : null, tried && !sent ? Look.Press("Try again", () => Share(words), true) : null, clear));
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
            Func<string> question = () => CheckWith.Question(tests.Where(t => t.Result != Outcome.Skipped).Select(t => t.ReportLine()), Report.Body(found.Parts, hidePrograms));
            var preview = Look.Type("What gets copied", question(), true, true);
            preview.FontFamily = Look.Mono;
            preview.FontSize = 12.5;
            preview.Margin = new Thickness(0, 10, 0, 0);
            var middle = new Grid();
            foreach (var height in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) middle.RowDefinitions.Add(new RowDefinition { Height = height });
            var hide = Look.Tick("Leave out the names of my programs", hidePrograms, on => { hidePrograms = on; preview.Text = question(); });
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

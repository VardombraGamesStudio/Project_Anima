using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace AnimaTools
{
    /// <summary>The game's own benchmark: waiting for it, and what came out.</summary>
    partial class MainWindow
    {
        /// <summary>A result someone picked by hand, for when the game saved it in an unusual place.</summary>
        readonly PickedFile picked = new PickedFile(Own.Folder);
        readonly BenchStarts benchStarts = new BenchStarts(Own.Folder);
        bool hideBench;
        /// <summary>The benchmark or game that was started last, only to see that it closed. Null if Windows didn't say which program that is.</summary>
        System.Diagnostics.Process playing;

        List<string> BenchPlaces() { return Bench.Places(new[] { BenchGame(), PlayGame() }.Where(g => g != null).Select(Path.GetDirectoryName), picked.Read()); }
        List<Bench> Benches() { return Bench.Newest(AllBenches()); }
        List<Bench> AllBenches()
        {
            var file = picked.Read();
            var one = file == null ? null : Bench.Read(file);
            var found = Bench.All(BenchPlaces(), DateTime.Now, benchStarts.Read());
            // The file they picked can also be in one of the usual places, and then it's already there.
            if (one != null && (DateTime.Now - one.When).TotalDays <= Settings.Days && !found.Any(f => f.Written == one.Written)) found.Add(one);
            var ask = found.Any(f => f.Mixed) || found.Count > 0 && found.All(f => f.Mode == "Software");
            foreach (var each in found) { each.ScreenHz = MainHz(); each.NoRays = ask && NoRays(); }
            return found;
        }

        string NoBench() { return Bench.Missing(BenchPlaces(), DateTime.Now, benchStarts.Read()); }

        bool PlayedOut() { try { return playing != null && playing.HasExited; } catch { return false; } }

        const string Holds = "**Your antivirus may hold the benchmark back** while it checks it. Let it finish, then run the benchmark again. Never turn your antivirus off for this.";

        /// <summary>First the PC check, then the tests, then the benchmark, also if someone skipped the tests. Only if it's on this PC.</summary>
        void AfterTests() { if (Benchmarks().Count > 0) BenchNext(() => Results(0), true); else Results(0); }

        /// <summary>Before every benchmark. It never starts by itself, because it takes over the screen for minutes. After means it's the step after the hardware tests.</summary>
        void BenchNext(Action skip, bool after = false, int pick = 0)
        {
            var runs = Benchmarks();
            if (runs.Count == 0) { skip(); return; }
            if (NoRays()) { runs = PlayChoice.WithoutRays(runs); pick = 0; }
            var which = runs.Count == 1 ? null : Look.Choose("Which benchmark", runs.Select(c => c.Name), 186, i => pick = i);
            if (which != null) which.SelectedIndex = pick;
            // Someone who ran it a moment ago can keep that result. It still asks, because most people wouldn't look for it.
            var fresh = after ? Benches().FirstOrDefault(b => !b.Older && DateTime.UtcNow - b.Written < TimeSpan.FromHours(12)) : null;
            var view = Look.Stack(
                fresh == null ? null : Look.Say("**You already have a result from " + fresh.When.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) + ", with " + fresh.Value("Average FPS") + " FPS.** Run it again to compare the two, or skip it and that one goes with your results.", Look.Moss, 15),
                Look.Say("This shouldn't break anything, but it works your PC hard for **about 5 minutes**. Expect loud fans, **save your work first**, and stop any time by **holding Esc for a second**. " + Shaky, null, 17, fresh == null ? 0 : 12),
                Look.Say("The game opens, loads, flies through a test map by itself, and closes. **The first time, loading can take a few minutes.** Close other games and videos, and leave the PC alone until it's done. It moves fast, so look away if that makes you queasy.", null, 15, 12),
                Look.Say("**Do you limit your FPS?** Turn that off for this run, and put it back after. Otherwise it measures your limit and not your PC.", Look.Gold, 15, 12),
                Look.Say(Holds, Look.Gold, 15, 8),
                NoRays() ? Look.Say("**Your card can't do ray tracing**, so this runs in software. That's fine, the dev needs those results too.", null, 15, 8) : null,
                which == null ? null : Look.Stack(Look.Heading("Which one?", 20, 14), Look.Say("Leave it like this, unless the dev asked for another one.", null, 14.5, 3), Look.Row(8, which)));
            Show(after ? "Now the benchmark" : Sure, after ? "The PC check looked at your parts. This one shows how the game itself runs, and that helps the dev the most." : "It shows how the game itself runs on your PC.", after ? "Without it, you can still see your results and send them." : "Same map, same route for everyone.", view,
                SureButtons(() => Play(runs[Math.Max(0, Math.Min(pick, runs.Count - 1))]), skip, after ? "Skip it" : "Not now"));
        }

        /// <summary>For someone who only wants to send the benchmark. It says what it reads first, and that's less than the PC check.</summary>
        void OnlyBench()
        {
            Show("Only the benchmark", "No PC check and no tests, just your result.", "**" + DontAgree + "** Nothing is sent yet. You see the whole report first.", Look.Stack(
                Fact("What does it read?", "The dev needs to know which parts got that FPS. So it reads **your graphics card and its driver, your processor, your RAM and your main screen**. Nothing else.", null, 0),
                Fact("What goes in the report?", "Those four things, your benchmark results and your nickname. Your notes stay here."),
                Fact("Want to help more?", "**The PC check** also finds settings and problems that cost you FPS. It takes under a minute, and you can do it any time.")),
                Look.Row(0, Look.Press("Yes, read those four", () =>
                {
                    Show("One moment", "", "", Look.Say("Reading four things...", Look.Cold, 16), null, true, false);
                    Later(() => PcCheck.Basics(win), ranOn => Share(null, ranOn));
                }, true), Look.Press("No thanks", () => ShowBench())));
        }

        bool? noRays;
        /// <summary>If the card surely can't do ray tracing. Asked once, before a benchmark starts. If Windows takes too long to say, it counts as a card that can.</summary>
        bool NoRays()
        {
            if (noRays == null) { var asked = System.Threading.Tasks.Task.Run(() => PcCheck.NoRays(win)); noRays = asked.Wait(4000) && asked.Result; }
            return noRays.Value;
        }

        int mainHz = -1;
        /// <summary>How many pictures a second the main screen shows, or 0 if Windows doesn't say. Asked once, because these pages look for results every two seconds.</summary>
        int MainHz()
        {
            if (mainHz < 0) try { mainHz = win.Screens().Where(s => s != null && s.Main).Select(s => s.Hz).FirstOrDefault(); } catch { mainHz = 0; }
            return mainHz;
        }

        /// <summary>With a time, the benchmark was started just then, and this waits for its result.</summary>
        void ShowBench(DateTime? started = null, string trouble = "", string what = "", bool ended = false)
        {
            var runs = Benches();
            var newest = runs.Count == 0 ? DateTime.MinValue : runs[0].Written;
            var view = new StackPanel();
            var state = Look.Say("", Look.Cold, 15, 6);
            var top = Look.Heading((what == "" ? "It" : what) + (what == "" ? "'s" : " is") + " running now", 24, 0, Look.Ember);
            TextBlock about = null;
            if (trouble != "") view.Children.Add(Look.Stack(Look.Say(trouble, Look.Gold, 15), Look.Divider(12, 12)));
            if (started != null)
                view.Children.Add(Look.Stack(top, about = Look.Say("First it loads. **The first time, that can take a few minutes**, and after that it's quicker. Then the game flies through a test map by itself for **about 5 minutes**, and then closes. **Don't touch anything until then**, because that changes the result. Near the end it flies a dark street, and the lights come on the second time. It moves fast, so look away if that makes you queasy.", null, 15, 5), state, Look.Divider(18, 14)));
            // Results from before this run look the same as a new one, so they get a title of their own.
            if (started != null && runs.Count > 0) view.Children.Add(Look.Stack(Look.Heading("From earlier runs", 22), Look.Say("Not from this run.", Look.Dust, 14, 0), Look.Divider(12, 12)));
            foreach (var run in runs)
                view.Children.Add(Look.Stack(Look.Ends(Look.Number(run.Value("Average FPS") + " FPS", 36, 0, Look.Moss), Look.Say((ended && run == runs[0] ? "**Just now:** " : "") + run.Mode + " ray tracing, " + run.When.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture), Look.Dust, 13.5)),
                    Look.Raw("On average. In the slowest moments it was " + run.Value("1% low FPS") + " FPS, and the longest single frame took " + run.Value("Slowest frame in ms") + " ms.", null, 14.5, 3), Versus(run),
                    Look.Raw(run.Settings + ". Held back by: " + run.Value("Limited by") + ".", Look.Dust, 14, 4),
                    run.Lights.Any() ? Look.Raw(string.Join("\n", run.Lights), Look.Dust, 14, 4) : null,
                    Look.Say(Warning(run), Look.Gold, 14.5, 6), Look.Divider(16, 14)));
            if (runs.Count == 0 && started == null) view.Children.Add(Look.Say("There's no benchmark result yet. Go to \"Run the benchmark\" on the first page and press Play. This finds the result by itself.", null, 15));
            if (runs.Count > 0)
                view.Children.Add(Look.Say(found != null ? "**Nothing has been sent yet.** This goes in the same report as your PC check. You see all of it before it's sent, and you can leave it out. Or send only the benchmark." : "**Nothing has been sent yet.** You can send only this, without the PC check or the tests. The dev just needs to know which parts got that FPS.", null, 15));
            if (runs.Count > 0 && started == null) view.Children.Add(Look.Say("**Changed something on your PC?** Run it again, and this page shows if it got better or worse.", null, 15, 10));
            var send = runs.Count == 0 ? null : found != null ? Look.Press("Send to the dev", () => Share(null), started == null) : Look.Press("Check my PC too", AskCheck);
            var only = runs.Count == 0 ? null : Look.Press("Send only the benchmark", OnlyBench, found == null && started == null);
            // Only there when the benchmark closed without a result.
            var again = Look.Press("Run it again", () => BenchNext(() => ShowBench()));
            again.Visibility = Visibility.Collapsed;
            Show(started != null && runs.Count == 0 ? "Benchmark" : "Your benchmark", "How fast the game runs on your PC.", "Same map, same route for everyone. The game picks settings that fit each PC, so those are listed too.", view,
                Look.Row(0, again, found == null ? only : send, found == null ? send : only, started == null && found != null ? Look.Press("See all my results", () => Results(0)) : null, Look.Press("Pick the file myself", () => PickBench(started, what))));

            // Looks again now and then while this page is open, and only at the names of the benchmark's own folders.
            var mine = shown;
            var closed = 0;
            var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            clock.Tick += (s, e) =>
            {
                if (shown != mine) { clock.Stop(); return; }
                var now = Benches();
                if (now.Count > 0 && now[0].Written != newest) { clock.Stop(); ShowBench(null, "", "", true); Activate(); return; }
                if (started == null) return;
                // The game writes its result before it closes. A few more looks, and then it isn't coming.
                if (PlayedOut() && ++closed > 5)
                {
                    top.Text = "It closed without a result";
                    about.Visibility = Visibility.Collapsed;
                    if (Benchmarks().Count > 0) again.Visibility = Visibility.Visible;
                    state.Foreground = Look.Gold;
                    state.Text = "Did you stop it, or did it stop halfway? Then run it again, because only a whole run counts. Your antivirus can also hold it back while it checks it. Let it finish, then run it again.\n\nPlayed to the end and still nothing? Then Windows or your antivirus may have kept it from saving on your desktop. Never turn anything off for that. Tell the dev with \"Report a problem\" on the first page.";
                    return;
                }
                var minutes = (DateTime.Now - started.Value).TotalMinutes;
                state.Text = minutes < 20 ? "The result shows up here by itself. " + (minutes < 1 ? "Just started." : Text.Many((int)minutes, "minute") + " so far.") : "Still nothing, and that's longer than it should take. If the game already closed, press \"Pick the file myself\". It's a Summary.txt in a folder called Project Anima Performance, probably on your desktop.";
                state.Foreground = minutes < 20 ? Look.Cold : Look.Gold;
            };
            clock.Start();
        }

        /// <summary>One line about the run before it, or nothing if there's none like it.</summary>
        static UIElement Versus(Bench run)
        {
            var words = run.Compared(when => when.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture));
            return words == "" ? null : Look.Say("**Compared with last time:** " + words, words.Contains("worse") ? Look.Gold : words.Contains("better") ? Look.Moss : null, 14.5, 4);
        }

        /// <summary>What the person should know before they compare this result with another one, or empty.</summary>
        static string Warning(Bench run)
        {
            return string.Join("\n", new[] { run.Older ? "**This is from an older benchmark**, so it can't be compared with new results. The new one comes with the full setup of the tester. Run it once when you have time." : "",
                run.OtherSize != "" ? "**It ran at " + run.OtherSize + " and not at 1920 x 1080**, so it can't be compared with everyone else's. It's marked in the report." : "", run.OtherShape != "" ? "**Your screen is " + run.OtherShape + "**, and most are 16:9. Then the game draws more or less of the map, so this can't be compared with everyone else's. It's marked in the report." : "", run.Rushed ? "**The game wasn't fully loaded when it started measuring**, so this can be a bit low. Another run can fix that." : "",
                run.Capped ? "**Your PC may be faster than this**, because " + run.CappedBy + ". Do you limit your FPS? Turn that off, run this again, and put it back after. It's marked in the report." : "", run.Switched ? "**Your card can't do ray tracing, so this ran in software.** That's how it should be." : "", run.Mixed ? MixedWords(run) : "" }.Where(w => w != ""));
        }

        static string MixedWords(Bench run) { return "**You started the " + run.Asked.ToLowerInvariant() + " one, but the game wrote down " + run.Mode.ToLowerInvariant() + " ray tracing.** That's a mix-up in the game, not your PC. It's marked in the report."; }

        void PickBench(DateTime? started, string what)
        {
            var ask = new Microsoft.Win32.OpenFileDialog { Title = "Pick the benchmark's Summary.txt", Filter = "Benchmark result|Summary.txt", CheckFileExists = true };
            if (ask.ShowDialog(this) != true) return;
            var one = Bench.Read(ask.FileName);
            if (one == null) { ShowBench(started, "That file isn't a finished benchmark result. Look for Summary.txt in a folder that starts with \"Benchmark\".", what); return; }
            var newest = Benches().Select(b => b.Version).DefaultIfEmpty(1).Max();
            if (one.Version < newest) { ShowBench(started, "That one is from an older benchmark. There's a result from the new one already, so that's the one it uses.", what); return; }
            picked.Write(ask.FileName);
            ShowBench();
        }
    }
}

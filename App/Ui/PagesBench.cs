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

        List<string> BenchPlaces() { return Bench.Places(new[] { BenchGame(), PlayGame() }.Where(g => g != null).Select(Path.GetDirectoryName), picked.Read()); }
        List<Bench> Benches() { return Bench.Newest(AllBenches()); }
        List<Bench> AllBenches()
        {
            var file = picked.Read();
            var one = file == null ? null : Bench.Read(file);
            var found = Bench.All(BenchPlaces(), DateTime.Now, benchStarts.Read());
            // The file they picked can also be in one of the usual places, and then it's already there.
            if (one != null && (DateTime.Now - one.When).TotalDays <= Settings.Days && !found.Any(f => f.Written == one.Written)) found.Add(one);
            foreach (var each in found) each.ScreenHz = MainHz();
            return found;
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
            if (trouble != "") view.Children.Add(Look.Stack(Look.Say(trouble, Look.Gold, 15), Look.Divider(12, 12)));
            if (started != null)
                view.Children.Add(Look.Stack(Look.Heading((what == "" ? "It" : what) + (what == "" ? "'s" : " is") + " running now", 24, 0, Look.Ember), Look.Say("First it loads. **The first time, that can take a few minutes**, and after that it's quicker. Then the game flies through a test map by itself for **a few minutes**, and then closes. **Don't touch anything until then**, because that changes the result. Near the end it flies a dark street, and the lights come on the second time. It moves fast, so look away if that makes you queasy.", null, 15, 5), state, Look.Divider(18, 14)));
            // Results from before this run look the same as a new one, so they get a title of their own.
            if (started != null && runs.Count > 0) view.Children.Add(Look.Stack(Look.Heading("From earlier runs", 22), Look.Say("Not from the one that's running now.", Look.Dust, 14, 0), Look.Divider(12, 12)));
            foreach (var run in runs)
                view.Children.Add(Look.Stack(Look.Ends(Look.Number(run.Value("Average FPS") + " FPS", 36, 0, Look.Moss), Look.Say((ended && run == runs[0] ? "**Just now:** " : "") + run.Mode + " ray tracing, " + run.When.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture), Look.Dust, 13.5)),
                    Look.Raw("On average. In the slowest moments it was " + run.Value("1% low FPS") + " FPS, and the longest single frame took " + run.Value("Slowest frame in ms") + " ms.", null, 14.5, 3),
                    Look.Raw(run.Settings + ". Held back by: " + run.Value("Limited by") + ".", Look.Dust, 14, 4),
                    run.Lights.Any() ? Look.Raw(string.Join("\n", run.Lights), Look.Dust, 14, 4) : null,
                    Look.Say(Warning(run), Look.Gold, 14.5, 6), Look.Divider(16, 14)));
            if (runs.Count == 0 && started == null) view.Children.Add(Look.Say("There's no benchmark result yet. Go to \"Run the benchmark\" on the first page and press Play. This finds the result by itself.", null, 15));
            if (runs.Count > 0)
                view.Children.Add(Look.Say(found != null ? "This goes in the same report as your PC check. You see all of it before it's sent, and you can leave it out." : "**One more thing before you send it:** the dev needs to know which PC did this. The check only reads, and takes under a minute.", null, 15));
            var send = runs.Count == 0 ? null : found != null ? Look.Press("Send to the dev", () => Share(null), started == null) : Look.Press("Check my PC first", AskCheck, started == null);
            Show(started != null && runs.Count == 0 ? "Benchmark" : "Your benchmark", "How fast the game runs on your PC.", "Same map, same route for everyone. The game picks settings that fit each PC, so those are listed too.", view,
                Look.Row(0, send, Look.Press("Pick the file myself", () => PickBench(started, what))));

            // Looks again now and then while this page is open, and only at the names of the benchmark's own folders.
            var mine = shown;
            var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            clock.Tick += (s, e) =>
            {
                if (shown != mine) { clock.Stop(); return; }
                var now = Benches();
                if (now.Count > 0 && now[0].Written != newest) { clock.Stop(); ShowBench(null, "", "", true); Activate(); return; }
                if (started == null) return;
                var minutes = (DateTime.Now - started.Value).TotalMinutes;
                state.Text = minutes < 20 ? "The result shows up here by itself. " + (minutes < 1 ? "Just started." : Text.Many((int)minutes, "minute") + " so far.") : "Still nothing, and that's longer than it should take. If the game already closed, press \"Pick the file myself\". It's a Summary.txt in a folder called Project Anima Performance, probably on your desktop.";
                state.Foreground = minutes < 20 ? Look.Cold : Look.Gold;
            };
            clock.Start();
        }

        /// <summary>What the person should know before they compare this result with another one, or empty.</summary>
        static string Warning(Bench run)
        {
            return string.Join("\n", new[] { run.Older ? "**This is from an older benchmark**, so it can't be compared with new results. The new one comes with the full setup of the tester. Run it once when you have time." : "",
                run.OtherSize != "" ? "**It ran at " + run.OtherSize + " and not at 1920 x 1080**, so it's a bit off from everyone else's. It's marked in the report." : "", run.Rushed ? "**The game wasn't fully loaded when it started measuring**, so this can be a bit low. Another run can fix that." : "",
                run.Capped ? "**Your PC may be faster than this.** Your screen shows " + run.ScreenHz + " pictures a second, and this is right around that, so something may have held the game there. It's marked in the report." : "", run.Mixed ? MixedWords(run) : "" }.Where(w => w != ""));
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

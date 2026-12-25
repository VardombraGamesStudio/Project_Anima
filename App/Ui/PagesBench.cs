using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace AnimaTools
{
    /// <summary>The game's own benchmark: waiting for it, and what came out.</summary>
    partial class MainWindow
    {
        /// <summary>Results someone byHand by hand, for when the game saved them in an unusual place.</summary>
        readonly List<Bench> byHand = new List<Bench>();
        bool hideBench;

        List<Bench> Benches() { return Bench.Newest(Bench.Find(Bench.Places(Game()), DateTime.Now).Concat(byHand)); }

        /// <summary>With a time, the benchmark was started just then, and this waits for its result.</summary>
        void ShowBench(DateTime? started = null, string trouble = "")
        {
            var runs = Benches();
            var newest = runs.Count == 0 ? DateTime.MinValue : runs[0].Written;
            var view = new StackPanel();
            var state = Look.Say("", Look.Cold, 15, 6);
            if (trouble != "") view.Children.Add(Look.Stack(Look.Say(trouble, Look.Gold, 15), Look.Divider(12, 12)));
            if (started != null)
                view.Children.Add(Look.Stack(Look.Heading("It's running now", 24, 0, Look.Ember), Look.Say("The game flies through a test map by itself for **about 5 minutes**, and then closes. **Don't touch anything until then**, because that changes the result. It moves fast, so look away if that makes you queasy.", null, 15, 5), state, Look.Divider(18, 14)));
            foreach (var run in runs)
                view.Children.Add(Look.Stack(Look.Ends(Look.Heading(run.Value("Average FPS") + " FPS", 32, 0, Look.Moss), Look.Say(run.Mode + " ray tracing, " + run.When.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture), Look.Dust, 13.5)),
                    Look.Raw("On average. In the slowest moments it was " + run.Value("1% low FPS") + " FPS, and the longest single frame took " + run.Value("Slowest frame in ms") + " ms.", null, 14.5, 3),
                    Look.Raw(run.Settings + ". Held back by: " + run.Value("Limited by") + ".", Look.Dust, 14, 4), Look.Divider(16, 14)));
            if (runs.Count == 0 && started == null) view.Children.Add(Look.Say("There's no benchmark result yet. Pick a benchmark under \"Play the test build\" and press Play. This finds the result by itself.", null, 15));
            if (runs.Count > 0)
                view.Children.Add(Look.Say(found != null ? "This goes in the same report as your PC check. You see all of it before it's sent, and you can leave it out." : "**One more thing before you send it:** the dev needs to know which PC did this. The check only reads, and takes about 20 seconds.", null, 15));
            var send = runs.Count == 0 ? null : found != null ? Look.Press("Send to the dev", () => Share(null), started == null) : Look.Press("Check my PC first", AskCheck, started == null);
            Show(started != null && runs.Count == 0 ? "Benchmark" : "Your benchmark", "How fast the game runs on your PC.", "Same map, same route for everyone. The game picks settings that fit each PC, so those are listed too.", view,
                Look.Row(0, send, Look.Press("Pick the file myself", () => PickBench(started))));

            // Looks again now and then while this page is open, and only at the names of the benchmark's own folders.
            var mine = shown;
            var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            clock.Tick += (s, e) =>
            {
                if (shown != mine) { clock.Stop(); return; }
                var now = Benches();
                if (now.Count > 0 && now[0].Written != newest) { clock.Stop(); ShowBench(); Activate(); return; }
                if (started == null) return;
                var minutes = (DateTime.Now - started.Value).TotalMinutes;
                state.Text = minutes < 12 ? "The result shows up here by itself. " + (minutes < 1 ? "Just started." : Text.Many((int)minutes, "minute") + " so far.") : "Still nothing, and that's longer than it should take. If the game already closed, press \"Pick the file myself\". It's a Summary.txt in a folder called Project Anima Performance, probably on your desktop.";
                state.Foreground = minutes < 12 ? Look.Cold : Look.Gold;
            };
            clock.Start();
        }

        void PickBench(DateTime? started)
        {
            var ask = new Microsoft.Win32.OpenFileDialog { Title = "Pick the benchmark's Summary.txt", Filter = "Benchmark result|Summary.txt", CheckFileExists = true };
            if (ask.ShowDialog(this) != true) return;
            var one = Bench.Read(ask.FileName);
            if (one == null) { ShowBench(started, "That file isn't a finished benchmark result. Look for Summary.txt in a folder that starts with \"Benchmark\"."); return; }
            byHand.Add(one);
            ShowBench();
        }
    }
}

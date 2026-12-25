using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace AnimaTools
{
    /// <summary>
    /// The panel in the bottom left corner while a test runs: how warm and fast the part is right now.
    /// "Details" adds which program runs and a log with every step. It starts big, over the whole
    /// window, and "Show it in the corner" makes it small.
    /// </summary>
    class TestPanel : Grid
    {
        readonly HardwareTest test;
        readonly TextBox log = Look.Type("What the test is doing", "", true, true);
        readonly TextBlock[] numbers = new TextBlock[3], names = new TextBlock[3];
        readonly TextBlock title, uses, verdict = Look.Heading("", 24, 6), left = Look.Say("", Look.Bone, 15), last = Look.Say("", Look.Dust, 13.5);
        readonly Graph graph = new Graph();
        readonly Button details, full, stop;
        readonly Grid inside = new Grid();
        readonly RoughBox back = new RoughBox { Line = Look.Line };
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        Live live;
        int seen;

        /// <summary>Open or not, for the whole run, so the next test looks the same as this one.</summary>
        public static bool Details, Full = true;
        /// <summary>The notes, and their place on the page behind this panel.</summary>
        readonly UIElement jot;
        readonly Border jotThere, jotHere = new Border { Margin = new Thickness(36, 6, 0, 0) };
        /// <summary>The buttons for what comes next, and their place on the page. Only once the test is over.</summary>
        UIElement acts;
        Border actsThere;
        readonly Border actsHere = new Border();

        public TestPanel(HardwareTest test, UIElement jot, Border jotThere)
        {
            this.test = test;
            this.jot = jot;
            this.jotThere = jotThere;
            AutomationProperties.SetName(this, "Test: " + test.Name);
            title = Look.Heading(test.Name, 21);
            uses = Look.Say(test.Uses, null, 13.5, 6);
            var tiles = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            for (var i = 0; i < 3; i++)
            {
                tiles.ColumnDefinitions.Add(new ColumnDefinition());
                names[i] = Look.Say("", Look.Text, 14);
                numbers[i] = Look.Say("", Look.Bone, 23);
                numbers[i].FontWeight = FontWeights.SemiBold;
                numbers[i].TextWrapping = TextWrapping.NoWrap;
                var tile = Look.Stack(names[i], numbers[i]);
                SetColumn(tile, i);
                tiles.Children.Add(tile);
            }
            log.FontFamily = Look.Mono;
            log.FontSize = 12;
            log.Margin = new Thickness(0, 10, 0, 0);
            last.TextWrapping = TextWrapping.NoWrap;
            last.TextTrimming = TextTrimming.CharacterEllipsis;
            last.FontFamily = Look.Mono;
            last.Margin = new Thickness(0, 8, 0, 0);
            details = Look.Press("Details", () => { Details = !Details; Arrange(); });
            full = Look.Press("Full screen", () => { Full = !Full; Arrange(); });
            stop = Look.Press("Stop this test", () => { test.Live.Stop = true; stop.IsEnabled = false; }, true);
            var buttons = Look.Row(12, actsHere, details, full, stop);
            actsHere.Margin = new Thickness(0);
            verdict.Visibility = Visibility.Collapsed;
            var rows = new UIElement[] { Look.Stack(Look.Ends(title, left), verdict), uses, tiles, graph, log, last, buttons };
            inside.ColumnDefinitions.Add(new ColumnDefinition());
            inside.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            SetRow(jotHere, 4);
            SetColumn(jotHere, 1);
            inside.Children.Add(jotHere);
            for (var i = 0; i < rows.Length; i++)
            {
                if (rows[i] != log) SetColumnSpan(rows[i], 2);
                inside.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                SetRow(rows[i], i);
                inside.Children.Add(rows[i]);
            }
            Children.Add(back);
            Children.Add(inside);
            Arrange();
            More();
            timer.Tick += (s, e) => More();
            timer.Start();
            Unloaded += (s, e) => timer.Stop();
        }

        /// <summary>Small in the corner, taller with the details, or over the whole window.</summary>
        public void Arrange()
        {
            var open = Details || Full;
            (Full ? jotThere : jotHere).Child = null;
            (Full ? jotHere : jotThere).Child = jot;
            if (acts != null)
            {
                (Full ? actsThere : actsHere).Child = null;
                (Full ? actsHere : actsThere).Child = acts;
            }
            inside.ColumnDefinitions[1].Width = Full ? new GridLength(.55, GridUnitType.Star) : new GridLength(0);
            SetColumnSpan(this, Full ? 2 : 1);
            HorizontalAlignment = Full ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
            VerticalAlignment = Full ? VerticalAlignment.Stretch : VerticalAlignment.Bottom;
            Width = Full ? double.NaN : 462;
            Height = Full ? double.NaN : Details ? 470 : double.NaN;
            Margin = Full ? new Thickness(0) : new Thickness(26, 0, 0, 22);
            back.Fill = Full ? Look.Black : Look.Shade;
            back.Margin = Full ? new Thickness(-4) : new Thickness(0);
            inside.Margin = Full ? new Thickness(48, 34, 48, 26) : new Thickness(20, 14, 20, 8);
            title.FontSize = Full ? 34 : 21;
            for (var i = 0; i < 3; i++) { numbers[i].FontSize = Full ? 38 : 23; numbers[i].LineHeight = Full ? 52 : 33; names[i].FontSize = Full ? 18 : 14; names[i].LineHeight = Full ? 26 : 20; }
            uses.FontSize = Full ? 16 : 14;
            uses.LineHeight = Full ? 24 : 20;
            left.FontSize = Full ? 18 : 15;
            verdict.FontSize = Full ? 30 : 22;
            graph.Height = Full ? (acts == null ? 170 : 90) : 58;
            graph.Margin = new Thickness(0, Full ? 18 : 10, 0, 0);
            uses.Visibility = log.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            last.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
            inside.RowDefinitions[4].Height = open ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
            details.Visibility = Full ? Visibility.Collapsed : Visibility.Visible;
            details.Content = Details ? "Hide details" : "Details";
            full.Content = Full ? "Show it in the corner" : "Make it big";
            log.FontSize = Full ? 15 : 13;
            log.ScrollToEnd();
        }

        /// <summary>The time that's left, in words. The page knows that.</summary>
        public void Say(string words, string which = "") { left.Text = (Full && which != "" ? which + ", " : "") + words; }

        /// <summary>The test is over. The numbers and the log stay, and the result comes on top, with the buttons for what comes next.</summary>
        public void Finish(string word, Brush color, string meaning, string which, UIElement acts, Border actsThere)
        {
            timer.Stop();
            More();
            // Nothing more is coming, so the dots would only look like it's stuck.
            foreach (var number in numbers.Where(n => n.Text == "...")) number.Text = "Not known";
            verdict.Text = word;
            verdict.Foreground = color;
            verdict.Visibility = Visibility.Visible;
            uses.Text = meaning;
            left.Text = which;
            stop.Visibility = Visibility.Collapsed;
            this.acts = acts;
            this.actsThere = actsThere;
            Arrange();
        }

        /// <summary>Puts in the newest numbers, and the lines that are new since the last look.</summary>
        void More()
        {
            if (live != test.Live) { live = test.Live; seen = 0; log.Clear(); last.Text = ""; }
            if (test.Key == "slot")
            {
                var link = live.Link;
                Tile(0, link == null ? "..." : link.Lanes + " of " + link.MostLanes, "Lanes in use");
                Tile(1, link == null || link.Gen < 0 ? "..." : link.Gen + (link.MostGen > 0 ? " of " + link.MostGen : ""), "PCIe generation");
                Tile(2, link == null || link.Busy < 0 ? "..." : link.Busy + "%", "Card busy");
                numbers[2].Foreground = Look.Bone;
                Log();
                return;
            }
            Tile(0, live.Heat > 0 ? live.Heat + " C" : live.Held > 0 ? Text.Size(live.Held) : live.Steady > 0 ? Text.Clock(live.Steady) + " of " + Text.Clock(Settings.CpuSeconds) : live.Fast > 0 ? "Warming up" : "...", test.Key == "gpu" ? "Temperature" : test.Key == "ram" ? "Memory in the test" : "Steady run");
            Tile(1, live.Clock > 0 ? live.Clock + " MHz" : live.Now > 0 ? live.Now + "%" : test.Key == "ram" && live.Checked > 0 ? Text.Size(live.Checked) : "...", test.Key == "gpu" ? "Card speed" : test.Key == "ram" ? "Checked so far" : "Of its base speed");
            Tile(2, live.Slowed == Slowed.Heat ? "Yes" : live.Slowed == Slowed.Maybe ? "Maybe" : test.Key == "ram" ? "0" : "No", test.Key == "ram" ? "Mistakes" : "Slowed by heat?");
            numbers[2].Foreground = live.Slowed == Slowed.No ? Look.Moss : Look.Gold;
            graph.Show(live.Line(), test.Key == "gpu" ? " C" : "%");
            Log();
        }

        void Log()
        {
            var lines = live.Heard(seen);
            if (lines.Count == 0) return;
            seen += lines.Count;
            log.AppendText(string.Concat(lines.Select(l => l + "\r\n")));
            log.ScrollToEnd();
            last.Text = lines[lines.Count - 1];
        }

        void Tile(int at, string number, string name) { numbers[at].Text = number; names[at].Text = name; }

        /// <summary>The temperature or speed as a line, from the start of the test until now. Hidden while there's nothing to draw.</summary>
        class Graph : FrameworkElement
        {
            List<int> values = new List<int>();
            string unit = "";
            public Graph() { Visibility = Visibility.Collapsed; AutomationProperties.SetName(this, "How it went so far"); }

            public void Show(List<int> now, string unit)
            {
                if (now.Count == values.Count) return;
                values = now;
                this.unit = unit;
                Visibility = values.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
                InvalidateVisual();
            }

            protected override void OnRender(DrawingContext to)
            {
                if (values.Count < 2 || ActualWidth < 80) return;
                const double side = 44;
                // At least 10 apart, so a tiny wobble doesn't look like a mountain.
                int low = values.Min(), high = values.Max();
                if (high - low < 10) { low = Math.Max(0, low - (10 - high + low) / 2); high = low + 10; }
                double wide = ActualWidth - side, tall = ActualHeight - 12;
                Func<int, Point> at = i => new Point(side + wide * i / (values.Count - 1), 6 + tall * (high - values[i]) / (high - low));
                var thin = new Pen(Look.Line, 1);
                foreach (var end in new[] { high, low })
                {
                    var y = 6 + (end == high ? 0 : tall);
                    to.DrawLine(thin, new Point(side, y), new Point(ActualWidth, y));
                    var words = new FormattedText(end + unit, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Look.Plain, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 13, Look.Text, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                    to.DrawText(words, new Point(0, y - words.Height / 2));
                }
                var line = new StreamGeometry();
                using (var pen = line.Open())
                {
                    pen.BeginFigure(at(0), false, false);
                    for (var i = 1; i < values.Count; i++) pen.LineTo(at(i), true, true);
                }
                line.Freeze();
                to.DrawGeometry(null, new Pen(Look.Ember, 2) { LineJoin = PenLineJoin.Round }, line);
            }
        }
    }
}

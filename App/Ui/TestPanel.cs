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
        readonly TextBlock[] numbers = new TextBlock[3], names = new TextBlock[3], shoulds = new TextBlock[3];
        readonly TextBlock title, uses, verdict = Look.Heading("", 24, 6), left = Look.Say("", Look.Bone, 15), time = Look.Number("", 88), under = Look.Number("", 22, 0), last = Look.Say("", Look.Dust, 13.5);
        readonly Graph graph = new Graph();
        readonly Button details, full, stop;
        readonly BloodMoon moon = new BloodMoon { MaxWidth = 548, MaxHeight = 548 };
        readonly Border stopHere = new Border { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) }, stopThere = new Border { Margin = new Thickness(0, 0, 11, 8) };
        /// <summary>The moon with the time in it. Only there when the panel is big.</summary>
        readonly Grid sky = new Grid { Margin = new Thickness(58, 56, 0, 60) };
        readonly Grid inside = new Grid();
        readonly RoughBox back = new RoughBox { Line = Look.Line };
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        Live live;
        int seen;

        /// <summary>Open or not, for the whole run, so the next test looks the same as this one.</summary>
        public static bool Details, Full = true;
        /// <summary>The notes, and their place on the page behind this panel.</summary>
        readonly UIElement jot;
        readonly Border jotThere, jotHere = new Border { Margin = new Thickness(0, 10, 0, 0) };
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
            title = Look.Heading(test.Name, 24);
            uses = Look.Say(test.Uses, null, 13.5, 6);
            var tiles = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            for (var i = 0; i < 3; i++)
            {
                tiles.ColumnDefinitions.Add(new ColumnDefinition());
                names[i] = Look.Number("", 16);
                numbers[i] = Look.Number("", 26);
                numbers[i].TextWrapping = TextWrapping.NoWrap;
                shoulds[i] = Look.Say("", Look.Dust, 13);
                var tile = Look.Stack(names[i], numbers[i], shoulds[i]);
                tile.Margin = new Thickness(0, 0, 12, 0);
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
            stop = Look.Press("Stop this test", () => { test.Live.Stop = true; stop.IsEnabled = false; });
            var buttons = Look.Row(12, actsHere, stopThere, details, full);
            actsHere.Margin = new Thickness(0);
            verdict.Visibility = Visibility.Collapsed;
            var rows = new UIElement[] { Look.Stack(Look.Ends(title, left), verdict), uses, tiles, graph, log, last, jotHere, buttons };
            for (var i = 0; i < rows.Length; i++)
            {
                inside.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                SetRow(rows[i], i);
                inside.Children.Add(rows[i]);
            }
            foreach (var width in new[] { 45, 55 }) ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
            SetColumnSpan(back, 2);
            Children.Add(back);
            sky.RowDefinitions.Add(new RowDefinition());
            sky.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var clock = Look.Stack(time, under);
            clock.VerticalAlignment = VerticalAlignment.Center;
            time.TextAlignment = under.TextAlignment = TextAlignment.Center;
            time.HorizontalAlignment = under.HorizontalAlignment = HorizontalAlignment.Center;
            foreach (var words in new[] { time, under }) words.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 12, ShadowDepth = 1, Opacity = .9, Color = Colors.Black };
            sky.Children.Add(moon);
            sky.Children.Add(clock);
            SetRow(stopHere, 1);
            sky.Children.Add(stopHere);
            Children.Add(sky);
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
            (Full ? stopThere : stopHere).Child = null;
            (Full ? stopHere : stopThere).Child = stop;
            stopThere.Visibility = Full || acts != null ? Visibility.Collapsed : Visibility.Visible;
            sky.Visibility = Full ? Visibility.Visible : Visibility.Collapsed;
            SetColumn(inside, Full ? 1 : 0);
            SetColumnSpan(inside, Full ? 1 : 2);
            SetColumnSpan(this, Full ? 2 : 1);
            HorizontalAlignment = Full ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
            VerticalAlignment = Full ? VerticalAlignment.Stretch : VerticalAlignment.Bottom;
            Width = Full ? double.NaN : 500;
            Height = Full ? double.NaN : Details ? 480 : double.NaN;
            Margin = Full ? new Thickness(0) : new Thickness(66, 0, 0, 62);
            back.Fill = Look.Black;
            back.Margin = Full ? new Thickness(-4) : new Thickness(0);
            inside.Margin = Full ? new Thickness(20, 80, 68, 58) : new Thickness(20, 12, 20, 8);
            title.FontSize = Full ? 44 : 25;
            for (var i = 0; i < 3; i++) { numbers[i].FontSize = Full ? 40 : 25; names[i].FontSize = Full ? 20 : 16; shoulds[i].FontSize = Full ? 14 : 12.5; shoulds[i].LineHeight = Full ? 19 : 17; }
            uses.FontSize = Full ? 16 : 14;
            uses.LineHeight = Full ? 24 : 20;
            left.FontSize = 15;
            verdict.FontSize = Full ? 30 : 22;
            graph.Height = Full ? 72 : 58;
            graph.Margin = new Thickness(0, Full ? 12 : 10, 0, 0);
            uses.Visibility = log.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            last.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
            inside.RowDefinitions[4].Height = open ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
            details.Visibility = Full ? Visibility.Collapsed : Visibility.Visible;
            details.Content = Details ? "Hide details" : "Details";
            full.Content = Full ? "Show it in the corner" : "Make it big";
            log.FontSize = Full ? 14 : 13;
            log.ScrollToEnd();
        }

        /// <summary>The time that's left, in words, and how far it is. The page knows that.</summary>
        public void Say(string words, string which, double part)
        {
            left.Text = Full ? which : words;
            var clock = words.EndsWith(" left");
            time.Text = clock ? words.Substring(0, words.Length - 5) : "";
            under.Text = clock ? "left in this test" : words;
            moon.Part = part;
        }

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
            stop.Visibility = stopThere.Visibility = Visibility.Collapsed;
            time.Text = "Done";
            time.FontSize = 64;
            moon.Part = 1;
            under.Text = word;
            under.Foreground = color;
            this.acts = acts;
            this.actsThere = actsThere;
            Arrange();
        }

        /// <summary>Puts in the newest numbers, and the lines that are new since the last look.</summary>
        void More()
        {
            if (live != test.Live) { live = test.Live; seen = 0; log.Clear(); last.Text = ""; }
            var tiles = test.Tiles();
            for (var i = 0; i < 3; i++)
            {
                names[i].Text = tiles[i][0];
                numbers[i].Text = tiles[i][1];
                shoulds[i].Text = tiles[i][2];
                numbers[i].Foreground = tiles[i][3] == "" ? Look.Bone : Look.Named(tiles[i][3]);
            }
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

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
    /// The window that opens with each test, so everyone can see what it's doing: which program runs, how warm and fast
    /// the part is, and a log with every step. Closing it stops the test.
    /// </summary>
    class TestWindow : Window
    {
        readonly HardwareTest test;
        readonly TextBox log = Look.Type("What the test is doing", "", true, true);
        readonly TextBlock[] numbers = new TextBlock[3], names = new TextBlock[3];
        readonly Graph graph = new Graph { Height = 62, Margin = new Thickness(0, 12, 0, 0) };
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        Live live;
        int seen;
        bool over;

        public TestWindow(Window main, HardwareTest test)
        {
            this.test = test;
            Title = "Project Anima test: " + test.Name;
            Icon = Look.Picture("anima.ico");
            Background = Look.Black;
            FontFamily = Look.Plain;
            UseLayoutRounding = true;
            Resources = Look.Styles;
            Owner = main;                 // stays in front of the main window, and closes with it
            ShowActivated = false;        // doesn't take the keyboard away
            Width = 496; Height = 470; MinWidth = 420; MinHeight = 380;
            // Over the picture on the left, so the text and the stop button of the main window stay in view.
            WindowStartupLocation = WindowStartupLocation.Manual;
            var room = SystemParameters.WorkArea;
            var corner = main.WindowState == WindowState.Normal ? new Point(main.Left, main.Top) : room.TopLeft;
            Left = Math.Max(room.Left, corner.X + 20);
            Top = Math.Max(room.Top, Math.Min(corner.Y + 205, room.Bottom - Height));

            var tiles = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            for (var i = 0; i < 3; i++)
            {
                tiles.ColumnDefinitions.Add(new ColumnDefinition());
                numbers[i] = Look.Say("", Look.Bone, 24);
                numbers[i].FontWeight = FontWeights.SemiBold;
                names[i] = Look.Say("", Look.Dust, 12.5);
                var tile = Look.Stack(numbers[i], names[i]);
                Grid.SetColumn(tile, i);
                tiles.Children.Add(tile);
            }
            log.FontFamily = Look.Mono;
            log.FontSize = 12;
            log.Margin = new Thickness(0, 12, 0, 10);
            var stop = Look.Press("Stop this test", () => { test.Live.Stop = true; });
            var hint = Look.Say("Closing this window stops the test too.", Look.Dust, 12.5);
            hint.VerticalAlignment = VerticalAlignment.Center;
            var page = new Grid { Margin = new Thickness(20, 14, 20, 14) };
            var rows = new UIElement[] { Look.Stack(Look.Heading(test.Name, 23), Look.Say(test.Uses, null, 13.5, 3)), tiles, graph, log, Look.Ends(hint, stop) };
            for (var i = 0; i < rows.Length; i++)
            {
                page.RowDefinitions.Add(new RowDefinition { Height = rows[i] == log ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
                Grid.SetRow(rows[i], i);
                page.Children.Add(rows[i]);
            }
            Content = page;
            More();

            SourceInitialized += (s, e) => MainWindow.DarkTitle(this);
            Closing += (s, e) => { timer.Stop(); if (!over) test.Live.Stop = true; };
            timer.Tick += (s, e) => More();
            timer.Start();
        }

        /// <summary>Puts in the newest numbers, and the lines that are new since the last look.</summary>
        void More()
        {
            if (live != test.Live) { live = test.Live; seen = 0; log.Clear(); }
            if (test.Key == "slot")
            {
                var link = live.Link;
                Tile(0, link == null ? "..." : link.Lanes + " of " + link.MostLanes, "lanes");
                Tile(1, link == null || link.Gen < 0 ? "..." : link.Gen + (link.MostGen > 0 ? " of " + link.MostGen : ""), "PCIe generation");
                Tile(2, link == null || link.Busy < 0 ? "..." : link.Busy + "%", "card busy");
                numbers[2].Foreground = Look.Bone;
                Log();
                return;
            }
            Tile(0, live.Heat > 0 ? live.Heat + " C" : live.Held > 0 ? Text.Size(live.Held) : live.Fast > 0 ? live.Bursts + " of " + Settings.CpuRounds.Length : "...", test.Key == "gpu" ? "temperature" : test.Key == "ram" ? "memory in the test" : "bursts done");
            Tile(1, live.Clock > 0 ? live.Clock + " MHz" : live.Now > 0 ? live.Now + "%" : test.Key == "ram" && live.Checked > 0 ? Text.Size(live.Checked) : "...", test.Key == "gpu" ? "card speed" : test.Key == "ram" ? "checked so far" : "of its base speed");
            Tile(2, live.Slowed == Slowed.Heat ? "Too warm" : live.Slowed == Slowed.Maybe ? "Slowed" : test.Key == "ram" ? "0" : "No", test.Key == "ram" ? "mistakes" : "slowed by heat");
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
        }

        void Tile(int at, string number, string name) { numbers[at].Text = number; names[at].Text = name; }

        /// <summary>The test is done, so this window goes away. The result is in the main window.</summary>
        public void Finish() { over = true; Close(); }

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
                    var words = new FormattedText(end + unit, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Look.Plain, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 11, Look.Dust, VisualTreeHelper.GetDpi(this).PixelsPerDip);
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

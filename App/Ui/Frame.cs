using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AnimaTools
{
    /// <summary>
    /// The carved stone around the window, in one piece, with knotwork in the corners. The picture has four corners and one repeat of each side.
    /// Those repeats fit onto each other, so the sides grow with the window and nobody sees where one ends.
    /// </summary>
    class StoneFrame : FrameworkElement
    {
        // How big a corner and a repeat are in the picture, in its own pixels, and how many of those make one of the window's.
        const int Corner = 506, Repeat = 810;
        const double Dots = 2.5;
        /// <summary>How far the frame comes into the page.</summary>
        public const double Thick = 52;

        readonly BitmapSource[,] parts;
        /// <summary>The same number as the page's zoom, so the frame gets bigger together with the letters.</summary>
        public double Scale { get { return scale; } set { if (scale != value) { scale = value; InvalidateVisual(); } } }
        double scale = 1;

        public StoneFrame()
        {
            IsHitTestVisible = false;
            var all = Look.Picture("frame.png");
            if (all == null || all.PixelWidth != 2 * Corner + Repeat || all.PixelHeight != all.PixelWidth) return;
            parts = new BitmapSource[3, 3];
            int[] from = { 0, Corner, Corner + Repeat }, size = { Corner, Repeat, Corner };
            for (var x = 0; x < 3; x++)
                for (var y = 0; y < 3; y++)
                    if (x != 1 || y != 1) { var part = new CroppedBitmap(all, new Int32Rect(from[x], from[y], size[x], size[y])); part.Freeze(); parts[x, y] = part; }
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }

        protected override void OnRender(DrawingContext to)
        {
            if (parts == null || ActualWidth < 60 || ActualHeight < 60) return;
            // Everything starts and ends on a whole dot of the screen. Between two dots there would be a thin line.
            var dots = VisualTreeHelper.GetDpi(this).DpiScaleX;
            Func<double, double> snap = n => Math.Round(n * dots) / dots;
            double wide = snap(ActualWidth), tall = snap(ActualHeight), corner = snap(Math.Min(Corner / Dots * scale, Math.Min(wide, tall) / 2));
            Action<int, int, double, double, double, double> put = (x, y, x1, y1, x2, y2) => to.DrawImage(parts[x, y], new Rect(new Point(x1, y1), new Point(x2, y2)));
            Action<double, Action<double, double>> along = (length, piece) =>
            {
                var between = length - 2 * corner;
                if (between <= 0) return;
                var times = Math.Max(1, (int)Math.Round(between / (Repeat / Dots * scale)));
                for (var i = 0; i < times; i++) piece(snap(corner + between * i / times), snap(corner + between * (i + 1) / times));
            };
            along(wide, (a, b) => { put(1, 0, a, 0, b, corner); put(1, 2, a, tall - corner, b, tall); });
            along(tall, (a, b) => { put(0, 1, 0, a, corner, b); put(2, 1, wide - corner, a, wide, b); });
            put(0, 0, 0, 0, corner, corner);
            put(2, 0, wide - corner, 0, wide, corner);
            put(0, 2, 0, tall - corner, corner, tall);
            put(2, 2, wide - corner, tall - corner, wide, tall);
        }
    }

    /// <summary>Short words for the brushes of the glass moon and the glass bar.</summary>
    static class Glass
    {
        public static Color Tint(double see, byte red, byte green, byte blue) { return Color.FromArgb((byte)Math.Round(255 * Math.Max(0, Math.Min(1, see))), red, green, blue); }
        public static GradientStopCollection Stops(params object[] all) { var stops = new GradientStopCollection(); for (var i = 0; i < all.Length; i += 2) stops.Add(new GradientStop((Color)all[i + 1], Convert.ToDouble(all[i]))); return stops; }
        public static Brush Fade(Point from, Point to, params object[] stops) { var brush = new LinearGradientBrush(Stops(stops), from, to) { MappingMode = BrushMappingMode.Absolute }; brush.Freeze(); return brush; }
        public static Brush Flat(Color color) { var brush = new SolidColorBrush(color); brush.Freeze(); return brush; }
    }

    /// <summary>
    /// A moon of glass in a ring of carved stone. It fills up with blood while a test runs. It has no clock of its own then: it's only drawn again
    /// when the test got further, so it takes nothing from what's being measured. At the end, when nothing gets measured anymore, it glows up once.
    /// </summary>
    class BloodMoon : FrameworkElement
    {
        const double Round = 236;
        readonly BitmapSource ring = Look.Picture("ring.png"), moon = Look.Picture("moon.jpg"), liquid = Look.Picture("liquid.jpg"), glass = Look.Picture("glass.png");
        double part, flash;

        public BloodMoon() { IsHitTestVisible = false; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }

        /// <summary>From 0, empty, to 1, full.</summary>
        public double Part { get { return part; } set { value = Math.Max(0, Math.Min(1, value)); if (Math.Abs(value - part) < .002 && value != 1 && value != 0 || value == part) return; part = value; InvalidateVisual(); } }

        /// <summary>Full, with a glow that's gone after two seconds. Only for when the test is over.</summary>
        public void Finish()
        {
            Part = 1;
            if (flash > 0 || !SystemParameters.ClientAreaAnimation) return;
            flash = 1;
            var began = DateTime.UtcNow;
            var clock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            clock.Tick += (s, e) =>
            {
                flash = Math.Exp(-1.8 * (DateTime.UtcNow - began).TotalSeconds);
                if (flash < .03 || flash > 1 || !IsLoaded) { flash = 0; clock.Stop(); }
                InvalidateVisual();
            };
            clock.Start();
        }

        static void Ball(DrawingContext to, BitmapSource picture) { if (picture != null) to.DrawImage(picture, new Rect(-Round * 44 / 43, -Round * 44 / 43, Round * 88 / 43, Round * 88 / 43)); }

        protected override void OnRender(DrawingContext to)
        {
            // The ring's picture is 640 wide, and the moon in it goes 236 to each side of the middle.
            // The stone ends 260 from the middle, so the picture may stick out a little.
            var unit = Math.Min(ActualWidth, ActualHeight) / 560;
            if (unit <= 0) return;
            to.PushTransform(new MatrixTransform(unit, 0, 0, unit, ActualWidth / 2, ActualHeight / 2));
            // A red glow around the stone, stronger when there's more blood in it.
            var halo = .10 + .42 * part + .5 * flash;
            to.DrawEllipse(new RadialGradientBrush(Glass.Stops(.74, Glass.Tint(halo, 179, 22, 15), .83, Glass.Tint(halo * .45, 110, 10, 8), 1, Glass.Tint(0, 60, 0, 0))), null, new Point(), 320, 320);
            var round = new EllipseGeometry(new Point(), Round, Round);
            to.PushClip(round);
            to.DrawRectangle(Look.Black, null, new Rect(-240, -240, 480, 480));
            Ball(to, moon);
            to.DrawRectangle(Glass.Flat(Glass.Tint(.42, 6, 1, 2)), null, new Rect(-240, -240, 480, 480));
            if (part > .002) Fill(to);
            if (flash > 0) to.DrawRectangle(Glass.Flat(Glass.Tint(flash * .22, 255, 74, 38)), null, new Rect(-240, -240, 480, 480));
            to.Pop();
            Ball(to, glass);
            if (ring != null) to.DrawImage(ring, new Rect(-320, -320, 640, 640));
            to.Pop();
        }

        /// <summary>The blood: seen through the glass in front, with its round surface on top. It leans a little to one side and then the other as it rises.</summary>
        void Fill(DrawingContext to)
        {
            double level = Round - 2 * Round * part, wide = Math.Sqrt(Math.Max(0, Round * Round - level * level)), deep = Math.Max(1, wide * .13), lean = 1.3 * Math.Sin(part * 60) * Math.Min(1, 8 * (1 - part));
            var tilt = new TransformGroup();
            tilt.Children.Add(new RotateTransform(lean));
            tilt.Children.Add(new TranslateTransform(0, level));
            var front = new StreamGeometry();
            using (var pen = front.Open())
            {
                pen.BeginFigure(new Point(wide + 2, 0), true, true);
                pen.ArcTo(new Point(-wide - 2, 0), new Size(wide + 2, deep), 0, false, SweepDirection.Clockwise, true, false);
                foreach (var corner in new[] { new Point(-500, 0), new Point(-500, 800), new Point(500, 800), new Point(500, 0) }) pen.LineTo(corner, true, false);
            }
            front.Transform = tilt;
            to.PushClip(front);
            Ball(to, liquid);
            var all = new Rect(-240, -240, 480, 480);
            to.DrawRectangle(Glass.Fade(new Point(0, level), new Point(0, Round + .1), 0, Glass.Tint(0, 20, 0, 1), .35, Glass.Tint(.22, 20, 0, 1), 1, Glass.Tint(.62, 10, 0, 1)), null, all);
            to.DrawRectangle(Glass.Fade(new Point(0, level), new Point(0, level + deep + Round * .16), 0, Glass.Tint(0, 255, 70, 50), .45, Glass.Tint(.26, 255, 72, 48), 1, Glass.Tint(0, 255, 60, 40)), null, all);
            to.Pop();
            to.PushTransform(tilt);
            to.DrawEllipse(Glass.Fade(new Point(-wide, -deep), new Point(wide, deep), 0, Color.FromRgb(168, 26, 20), .38, Color.FromRgb(124, 13, 13), 1, Color.FromRgb(58, 4, 6)), null, new Point(), wide, deep);
            to.DrawEllipse(Glass.Flat(Glass.Tint(.10, 255, 120, 95)), null, new Point(-wide * .25, -deep * .15), wide * .5, deep * .4);
            var rim = new StreamGeometry();
            using (var pen = rim.Open())
            {
                pen.BeginFigure(new Point(wide, 0), false, false);
                pen.ArcTo(new Point(-wide, 0), new Size(wide, deep), 0, false, SweepDirection.Clockwise, true, false);
            }
            to.DrawGeometry(null, new Pen(Glass.Fade(new Point(-wide, 0), new Point(wide + .1, 0), 0, Glass.Tint(.75, 255, 170, 150), .5, Glass.Tint(.30, 255, 120, 100), 1, Glass.Tint(.08, 255, 120, 100)), 1.6), rim);
            to.Pop();
        }
    }

    /// <summary>A glass tube that fills up with blood. Like the moon, it's only drawn again when there's more in it.</summary>
    class Bar : FrameworkElement
    {
        const double Tall = 16, Edge = 4;
        double part;

        public Bar() { Height = Tall + 2 * Edge; IsHitTestVisible = false; }

        /// <summary>From 0, empty, to 1, full.</summary>
        public double Part { get { return part; } set { value = Math.Max(0, Math.Min(1, value)); if (value == part) return; part = value; InvalidateVisual(); } }

        protected override void OnRender(DrawingContext to)
        {
            double full = ActualWidth - 2 * Edge, wide = full * part, round = Tall / 2;
            if (full < 2 * Tall) return;
            to.PushTransform(new TranslateTransform(Edge, Edge));
            to.DrawRoundedRectangle(Glass.Fade(new Point(0, -3), new Point(0, Tall + 3), 0, Color.FromRgb(76, 59, 56), .18, Color.FromRgb(36, 26, 25), .8, Color.FromRgb(21, 14, 14), 1, Color.FromRgb(59, 43, 41)), null, new Rect(-3, -3, full + 6, Tall + 6), round + 3, round + 3);
            var tube = new Rect(0, 0, full, Tall);
            to.DrawRoundedRectangle(Glass.Fade(new Point(), new Point(0, Tall), 0, Color.FromRgb(2, 1, 1), .5, Color.FromRgb(11, 5, 6), 1, Color.FromRgb(23, 11, 11)), null, tube, round, round);
            if (wide > 1)
            {
                to.PushClip(new RectangleGeometry(tube, round, round));
                var blood = new Rect(-Tall, 0, wide + Tall, Tall);
                to.DrawRoundedRectangle(Glass.Fade(new Point(), new Point(0, Tall), 0, Color.FromRgb(92, 8, 10), .3, Color.FromRgb(163, 20, 20), .62, Color.FromRgb(109, 9, 12), 1, Color.FromRgb(142, 21, 18)), null, blood, round, round);
                // The front end is a little brighter, until it's full.
                var near = .35 * Math.Min(1, (1 - part) * 9);
                if (near > 0) to.DrawRoundedRectangle(Glass.Fade(new Point(wide - 70, 0), new Point(wide, 0), 0, Glass.Tint(0, 255, 90, 40), .8, Glass.Tint(.35 * near, 255, 92, 44), 1, Glass.Tint(.95 * near, 255, 176, 120)), null, blood, round, round);
                to.Pop();
            }
            to.DrawRoundedRectangle(Glass.Flat(Glass.Tint(.20, 255, 225, 215)), null, new Rect(Tall * .35, Tall * .14, full - Tall * .7, Tall * .2), Tall * .1, Tall * .1);
            to.DrawRoundedRectangle(null, new Pen(Glass.Flat(Glass.Tint(.16, 255, 210, 200)), 1), tube, round, round);
            to.Pop();
        }
    }

    /// <summary>A few drops of blood under the main button of the first page.</summary>
    class Drips : FrameworkElement
    {
        static readonly Brush Fill = Freeze(new LinearGradientBrush(Color.FromRgb(0x56, 0x06, 0x09), Color.FromRgb(0x7E, 0x0B, 0x0E), 90)), Wet = Freeze(new SolidColorBrush(Color.FromArgb(170, 229, 141, 128)));
        static Brush Freeze(Brush brush) { brush.Freeze(); return brush; }

        public Drips() { IsHitTestVisible = false; }

        /// <summary>One drop: wide where it hangs, then a thin run, and round at the end.</summary>
        public static Geometry Shape(double x, double y, double r, double length)
        {
            var shape = new StreamGeometry();
            using (var pen = shape.Open())
            {
                pen.BeginFigure(new Point(x - r * 2.6, y), true, true);
                pen.BezierTo(new Point(x - r * 1.1, y), new Point(x - r, y + r), new Point(x - r * .85, y + r * 2.4), true, true);
                pen.LineTo(new Point(x - r * .7, y + length), true, true);
                pen.ArcTo(new Point(x + r * .7, y + length), new Size(r * .95, r * 1.15), 0, true, SweepDirection.Counterclockwise, true, true);
                pen.LineTo(new Point(x + r * .85, y + r * 2.4), true, true);
                pen.BezierTo(new Point(x + r, y + r), new Point(x + r * 1.1, y), new Point(x + r * 2.6, y), true, true);
            }
            shape.Freeze();
            return shape;
        }

        protected override void OnRender(DrawingContext to)
        {
            foreach (var drop in new[] { new[] { .12, 3.1, 21 }, new double[] { .21, 2.1, 9 }, new[] { .68, 3.6, 27 }, new[] { .78, 2.2, 12 }, new[] { .91, 2.4, 7 } })
            {
                double x = drop[0] * ActualWidth, r = drop[1], length = drop[2];
                to.DrawGeometry(Fill, null, Shape(x, 0, r, length));
                to.DrawEllipse(Wet, null, new Point(x - r * .3, length + r * .3), r * .2, r * .45);
            }
        }
    }
}

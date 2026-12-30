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

    /// <summary>The moon in a ring of carved stone. It fills up with blood while a test runs.</summary>
    class BloodMoon : FrameworkElement
    {
        static Brush Down(string top, string middle, string bottom)
        {
            Func<string, Color> color = hex => (Color)ColorConverter.ConvertFromString(hex);
            var brush = new LinearGradientBrush(new GradientStopCollection { new GradientStop(color(top), 0), new GradientStop(color(middle), .3), new GradientStop(color(bottom), 1) }, 90);
            brush.Freeze();
            return brush;
        }
        static readonly Brush Blood = Down("#A01113", "#6D080B", "#2A0204"), Fresh = Down("#5C080A", "#7C0A0D", "#8A0C0F");
        readonly BitmapSource ring = Look.Picture("ring.png"), moon = Look.Picture("moon.jpg");
        double part;

        public BloodMoon() { IsHitTestVisible = false; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }

        /// <summary>From 0, empty, to 1, full.</summary>
        public double Part { get { return part; } set { value = Math.Max(0, Math.Min(1, value)); if (Math.Abs(value - part) < .002 && value != 1 && value != 0 || value == part) return; part = value; InvalidateVisual(); } }

        protected override void OnRender(DrawingContext to)
        {
            // The ring's picture is 640 wide, and the moon in it goes 236 to each side of the middle.
            // The stone ends 260 from the middle, so the picture may stick out a little.
            var unit = Math.Min(ActualWidth, ActualHeight) / 560;
            if (unit <= 0) return;
            to.PushTransform(new MatrixTransform(unit, 0, 0, unit, ActualWidth / 2, ActualHeight / 2));
            var round = new EllipseGeometry(new Point(), 236, 236);
            to.PushClip(round);
            to.DrawRectangle(Look.Black, null, new Rect(-240, -240, 480, 480));
            if (moon != null) to.DrawImage(moon, new Rect(-240, -240, 480, 480));
            foreach (var drop in new[] { new double[] { -118, 5, 96, -206 }, new double[] { -40, 3.4, 60, -234 }, new double[] { 72, 5.6, 132, -226 }, new double[] { 126, 3.4, 54, -202 } })
                to.DrawGeometry(Fresh, null, Drips.Shape(drop[0], drop[3], drop[1], drop[2] * Math.Min(1, .35 + part)));
            if (part > 0)
            {
                // The waves get flat at the very top and bottom.
                double level = 236 - 472 * part, wave = Math.Min(1, 6 * Math.Min(part, 1 - part));
                Func<double, double, Point> at = (x, y) => new Point(x, level + y * wave);
                Func<bool, Geometry> top = whole =>
                {
                    var shape = new StreamGeometry();
                    using (var pen = shape.Open())
                    {
                        pen.BeginFigure(at(-240, -6), whole, whole);
                        pen.PolyBezierTo(new[] { at(-190, -26), at(-150, -22), at(-96, -4), at(-42, 14), at(0, 18), at(60, 0), at(120, -18), at(170, -24), at(240, -2) }, true, true);
                        if (whole) { pen.LineTo(new Point(240, 260), true, false); pen.LineTo(new Point(-240, 260), true, false); }
                    }
                    shape.Freeze();
                    return shape;
                };
                to.PushOpacity(.93);
                to.DrawGeometry(Blood, null, top(true));
                to.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(205, 216, 69, 60)), 2.2), top(false));
                to.Pop();
            }
            to.DrawGeometry(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(26, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0, 255, 255, 255), .45), new GradientStop(Color.FromArgb(0, 0, 0, 0), .45), new GradientStop(Color.FromArgb(200, 0, 0, 0), 1) }) { Center = new Point(.38, .3), GradientOrigin = new Point(.38, .3), RadiusX = .75, RadiusY = .75 }, null, round);
            to.Pop();
            if (ring != null) to.DrawImage(ring, new Rect(-320, -320, 640, 640));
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

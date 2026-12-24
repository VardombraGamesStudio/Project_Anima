using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AnimaTools
{
    /// <summary>A box with torn edges. Buttons, tick boxes and bars are all made of these.</summary>
    public class RoughBox : Decorator
    {
        static DependencyProperty Make(string name, Type type, object start) { return DependencyProperty.Register(name, type, typeof(RoughBox), new FrameworkPropertyMetadata(start, FrameworkPropertyMetadataOptions.AffectsRender)); }
        public static readonly DependencyProperty FillProperty = Make("Fill", typeof(Brush), null);
        public static readonly DependencyProperty LineProperty = Make("Line", typeof(Brush), null);
        public static readonly DependencyProperty TearProperty = Make("Tear", typeof(double), 1.7);
        public Brush Fill { get { return (Brush)GetValue(FillProperty); } set { SetValue(FillProperty, value); } }
        public Brush Line { get { return (Brush)GetValue(LineProperty); } set { SetValue(LineProperty, value); } }
        public double Tear { get { return (double)GetValue(TearProperty); } set { SetValue(TearProperty, value); } }

        Size drawn;
        Geometry shape;

        protected override void OnRender(DrawingContext to)
        {
            if (RenderSize.Width < 2 || RenderSize.Height < 2) return;
            if (shape == null || drawn != RenderSize) { drawn = RenderSize; shape = Torn(RenderSize, Tear); }
            var pen = Line == null ? null : new Pen(Line, 1.3) { LineJoin = PenLineJoin.Bevel };
            to.DrawGeometry(Fill, pen, shape);
        }

        /// <summary>Walks around the box and nudges each point a little. The same size always gives the same shape.</summary>
        static Geometry Torn(Size size, double tear)
        {
            var random = new Random((int)(size.Width * 31 + size.Height * 7));
            double inset = tear / 2 + 0.5, w = size.Width - inset * 2, h = size.Height - inset * 2, drift = 0;
            Func<double> nudge = () => { drift = drift * 0.5 + (random.NextDouble() - 0.5) * tear * 1.5; return drift; };
            var geometry = new StreamGeometry();
            using (var pen = geometry.Open())
            {
                pen.BeginFigure(new Point(inset + nudge(), inset + nudge()), true, true);
                Action<double, double, double, double> side = (x1, y1, x2, y2) =>
                {
                    var steps = Math.Max(2, (int)((Math.Abs(x2 - x1) + Math.Abs(y2 - y1)) / 6));
                    for (var i = 1; i <= steps; i++)
                    {
                        var t = (i - (i == steps ? 0 : random.NextDouble() * 0.6)) / steps;
                        pen.LineTo(new Point(x1 + (x2 - x1) * t + (y1 == y2 ? 0 : nudge()), y1 + (y2 - y1) * t + (x1 == x2 ? 0 : nudge())), true, false);
                    }
                };
                side(inset, inset, inset + w, inset);
                side(inset + w, inset, inset + w, inset + h);
                side(inset + w, inset + h, inset, inset + h);
                side(inset, inset + h, inset, inset);
            }
            geometry.Freeze();
            return geometry;
        }
    }
}

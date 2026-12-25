using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AnimaTools
{
    /// <summary>One line that opens and closes. The details under it are only there when someone wants them.</summary>
    class Fold : StackPanel
    {
        // What someone opened stays open when they come back to the page.
        static readonly Dictionary<string, bool> Remembered = new Dictionary<string, bool>();
        readonly string key, name;
        readonly Func<UIElement> body;
        readonly ContentControl under = new ContentControl { Focusable = false, Margin = new Thickness(24, 7, 0, 14) };
        readonly RotateTransform turn = new RotateTransform();
        readonly Button head;
        bool open;

        /// <param name="side">A few words on the right, like a result.</param>
        /// <param name="below">One line under the title that also shows while it's closed. It's cut off if it doesn't fit.</param>
        public Fold(string page, string title, string side, Brush color, Func<UIElement> body, bool open = false, string below = "", double size = 16)
        {
            this.body = body;
            key = page + "|" + title;
            name = title + (side == "" ? "" : ", " + side);
            var line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            line.ColumnDefinitions.Add(new ColumnDefinition());
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var arrow = new Path { Data = Geometry.Parse("M0,0 L6,5 L0,10 Z"), Fill = Look.Dust, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(3, size * 0.42, 0, 0), RenderTransform = turn, RenderTransformOrigin = new Point(0.5, 0.5) };
            var first = Look.Raw(title, Look.Bone, size);
            first.FontWeight = FontWeights.SemiBold;
            var words = Look.Stack(first);
            if (below != "") { var small = Look.Raw(below, Look.Dust, 13.5); small.TextWrapping = TextWrapping.NoWrap; small.TextTrimming = TextTrimming.CharacterEllipsis; words.Children.Add(small); }
            var last = Look.Raw(side, color, 13.5, 1);
            last.Margin = new Thickness(14, 2, 0, 0);
            Grid.SetColumn(words, 1);
            Grid.SetColumn(last, 2);
            line.Children.Add(arrow);
            line.Children.Add(words);
            line.Children.Add(last);
            head = new Button { Content = line, Style = (Style)Look.Styles["Fold"] };
            head.Click += (s, e) => { Open = !Open; Remembered[key] = Open; };
            Children.Add(head);
            Children.Add(under);
            bool was;
            Open = Remembered.TryGetValue(key, out was) ? was : open;
        }

        public bool Open
        {
            get { return open; }
            set
            {
                open = value;
                if (open && under.Content == null) under.Content = body();
                under.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                turn.Angle = open ? 90 : 0;
                AutomationProperties.SetName(head, name + (open ? ", open" : ", closed"));
            }
        }

        /// <summary>A link that opens or closes all of them.</summary>
        public static Button All(List<Fold> folds)
        {
            Button link = null;
            link = Look.Link("Open all", () =>
            {
                var opening = folds.Exists(f => !f.Open);
                foreach (var fold in folds) { fold.Open = opening; Remembered[fold.key] = opening; }
                link.Content = opening ? "Close all" : "Open all";
            });
            return link;
        }
    }
}

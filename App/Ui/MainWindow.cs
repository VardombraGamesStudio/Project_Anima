using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace AnimaTools
{
    /// <summary>
    /// The window. One page at a time: the reaper and a few words on the left, the page itself on the right.
    /// The pages are in the other files that start with "Pages".
    /// </summary>
    partial class MainWindow : Window
    {
        // The window was drawn at this size. Any other size is the same picture, bigger or smaller.
        const double Wide = 1220, Tall = 770;

        readonly Grid page = new Grid { Width = Wide, Height = Tall, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        readonly ScaleTransform zoom = new ScaleTransform(1, 1);
        readonly Grid all = new Grid { Background = Look.Black };

        public MainWindow()
        {
            Title = "Project Anima tester tools";
            Icon = Look.Picture("anima.ico");
            Background = Look.Black;
            FontFamily = Look.Plain;
            UseLayoutRounding = true;
            Resources = Look.Styles;
            // As big as it was drawn, or smaller if the screen is.
            var room = SystemParameters.WorkArea;
            var fit = Math.Min(1, Math.Min((room.Width - 40) / (Wide + 16), (room.Height - 40) / (Tall + 39)));
            Width = (Wide + 16) * fit;
            Height = (Tall + 39) * fit;
            MinWidth = 720;
            MinHeight = 480;
            // This is where the window goes when someone leaves full screen.
            Left = room.Left + (room.Width - Width) / 2;
            Top = room.Top + (room.Height - Height) / 2;

            var back = Look.Picture("background.jpg");
            // It's as tall as the window, and right of the reaper it's as dark as the rest.
            var art = new Image { Source = back, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            all.Children.Add(art);
            all.Children.Add(dim);
            all.Children.Add(shade);
            all.ClipToBounds = true;
            page.LayoutTransform = zoom;
            all.Children.Add(page);
            // Full screen has no title bar, so its buttons are here, on top of every page. A window has its own, and only needs the way back.
            foreach (var link in new[] { size = Look.Link("Leave full screen (Esc)", () => FullScreen(WindowStyle != WindowStyle.None), 12.5), Look.Link("Minimize", () => WindowState = WindowState.Minimized, 12.5), Look.Link("Close", Close, 12.5) }) { link.Margin = new Thickness(18, 0, 0, 0); corner.Children.Add(link); }
            corner.LayoutTransform = zoom;
            all.Children.Add(corner);
            var frame = new StoneFrame();
            all.Children.Add(frame);
            Content = all;
            all.SizeChanged += (s, e) =>
            {
                var scale = Math.Min(all.ActualWidth / Wide, all.ActualHeight / Tall);
                if (scale <= 0) return;
                zoom.ScaleX = zoom.ScaleY = scale;
                art.Height = all.ActualHeight;
                art.Width = all.ActualHeight * 16 / 9;
                // A window that isn't that wide moves him a bit to the left, away from the words.
                var over = art.Width - all.ActualWidth;
                art.Margin = new Thickness(-Math.Max(0, Math.Min(over, all.ActualHeight * .055)), 0, 0, 0);
                // What's still behind the words then gets darker.
                shade.Margin = new Thickness(all.ActualWidth * .40, 0, 0, 0);
                shade.Opacity = Math.Max(0, Math.Min(1, over / all.ActualHeight * 4 - .2));
                frame.Scale = scale;
                corner.Margin = new Thickness(0, 58 * scale, 74 * scale, 0);
                page.Width = all.ActualWidth / scale;
                page.Height = all.ActualHeight / scale;
            };
            SourceInitialized += (s, e) => DarkTitle(this);
            Closing += (s, e) => { notes.Finish(); if (running != null) { running.Live.Stop = true; note.Remove(); } Music.Held = true; };
            PreviewKeyDown += (s, e) => { if (e.Key == Key.F11) FullScreen(WindowStyle != WindowStyle.None); else if (e.Key == Key.Escape && WindowStyle == WindowStyle.None) FullScreen(false); else return; e.Handled = true; };
            // The maximize button of the window does the same as the link. A moment later, because Windows is still busy making it bigger right now.
            StateChanged += (s, e) => { if (WindowState == WindowState.Maximized && WindowStyle != WindowStyle.None) Dispatcher.BeginInvoke(new Action(() => FullScreen(true))); };
            FullScreen(true);
            tests = NewTests(new Pc());
            if (!CutOff()) Home();
        }

        /// <summary>Makes the lower half of the reaper darker, on pages with words there.</summary>
        readonly Border dim = new Border { IsHitTestVisible = false, Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 7, 3, 4), .30), new GradientStop(Color.FromArgb(225, 7, 3, 4), .62), new GradientStop(Color.FromArgb(255, 7, 3, 4), 1) }, 90) };
        readonly Border shade = new Border { IsHitTestVisible = false, Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 7, 3, 4), 0), new GradientStop(Color.FromArgb(225, 7, 3, 4), .16), new GradientStop(Color.FromArgb(240, 7, 3, 4), 1) }, 0) };
        readonly StackPanel corner = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        Button size;
        /// <summary>Over the whole screen without a title bar, or back to how it was.</summary>
        void FullScreen(bool on)
        {
            if (on == (WindowStyle == WindowStyle.None)) return;
            // Windows only covers the taskbar if the window wasn't already maximized.
            WindowState = WindowState.Normal;
            WindowStyle = on ? WindowStyle.None : WindowStyle.SingleBorderWindow;
            ResizeMode = on ? ResizeMode.NoResize : ResizeMode.CanResize;
            WindowState = on ? WindowState.Maximized : WindowState.Normal;
            size.Content = on ? "Leave full screen (Esc)" : "Full screen (F11)";
            foreach (UIElement link in corner.Children) if (link != size) link.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Asks Windows for a dark title bar. Older versions just keep theirs.</summary>
        public static void DarkTitle(Window window)
        {
            try
            {
                var handle = new WindowInteropHelper(window).Handle;
                int dark = 1, color = 0x040307;
                DwmSetWindowAttribute(handle, 20, ref dark, 4);
                DwmSetWindowAttribute(handle, 35, ref color, 4);
            }
            catch { }
        }
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);

        // ---- EVERY PAGE ----
        static T Shadow<T>(T item) where T : UIElement { item.Effect = new DropShadowEffect { BlurRadius = 9, ShadowDepth = 1, Opacity = 0.95, Color = Colors.Black }; return item; }

        /// <summary>
        /// Shows a page. The middle part scrolls if it doesn't fit, and the bottom part always stays in view.
        /// </summary>
        void Show(string title, string words, string small, UIElement middle, UIElement bottom = null, bool scroll = true, bool canLeave = true)
        {
            shown++;
            page.Children.Clear();
            page.ColumnDefinitions.Clear();
            page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(520, GridUnitType.Star) });
            page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(600, GridUnitType.Star) });

            var home = title == null;
            dim.Visibility = home ? Visibility.Collapsed : Visibility.Visible;
            var side = home ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            var left = new StackPanel { HorizontalAlignment = side, VerticalAlignment = VerticalAlignment.Bottom, Width = home ? 500 : 440, Margin = new Thickness(home ? 62 : 76, 0, 0, home ? 62 : 70) };
            var name = home ? Look.Picture("title.png") : null;
            if (name != null) left.Children.Add(new Image { Source = name, Width = 490, HorizontalAlignment = side });
            else left.Children.Add(Shadow(Look.Heading(title ?? "Project Anima", 46)));
            var said = Shadow(home ? Look.Number(words, 21, 6) : Look.Say(words, Look.Text, 16, 6));
            var below = Shadow(Look.Say(small, home ? Look.Dust : Look.Text, home ? 13 : 14, home ? 6 : 10));
            foreach (var text in new[] { said, below }) { text.HorizontalAlignment = side; if (text.Inlines.Count > 0 || text.Text != "") left.Children.Add(text); }
            page.Children.Add(left);
            if (home) page.Children.Add(Carl());

            var right = new Grid { FocusVisualStyle = null, Margin = new Thickness(0, home ? 60 : 84, 66, 68) };
            right.RowDefinitions.Add(new RowDefinition());
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(right, 1);
            right.Children.Add(scroll ? Look.Scroll(middle) : middle);
            if (bottom != null)
            {
                var box = Look.Stack(Look.Divider(8, 12), bottom);
                Grid.SetRow(box, 1);
                right.Children.Add(box);
            }
            var foot = Foot(home, canLeave);
            Grid.SetRow(foot, 2);
            right.Children.Add(foot);
            page.Children.Add(right);
            // The arrow keys scroll the new page. No button is picked yet, so a stray Enter or Space never says yes to anything.
            var start = scroll ? (UIElement)right.Children[0] : right;
            start.Focusable = true;
            if (IsLoaded) Dispatcher.BeginInvoke(new Action(() => { if (!right.IsKeyboardFocusWithin) start.Focus(); }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>The reaper has a name. Someone who clicks on him finds out.</summary>
        static UIElement Carl()
        {
            var hello = Shadow(Look.Number("Hi, I'm Carl!", 30));
            hello.Visibility = Visibility.Collapsed;
            hello.HorizontalAlignment = HorizontalAlignment.Center;
            var place = new Grid { Background = Brushes.Transparent, Width = 270, Height = 300, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(218, 160, 0, 0) };
            hello.Margin = new Thickness(0, 172, 0, 0);
            place.Children.Add(hello);
            var clock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            clock.Tick += (s, e) => { clock.Stop(); hello.Visibility = Visibility.Collapsed; };
            place.MouseLeftButtonDown += (s, e) => { hello.Visibility = Visibility.Visible; clock.Stop(); clock.Start(); };
            return place;
        }

        FrameworkElement Foot(bool home, bool canLeave)
        {
            var links = new StackPanel { Orientation = Orientation.Horizontal };
            Action<string, Action> add = (text, act) => { var link = Look.Link(text, act); link.Margin = new Thickness(16, 0, 0, 0); links.Children.Add(link); };
            if (home)
            {
                add("Report a problem", () => Problem(""));
                add("What does it read?", WhatItReads);
                add("Check the SHA", () => Sha(null));
                add("Updates", CheckUpdates);
                add("See the code", SeeCode);
                add("Get help", Help);
            }
            else if (canLeave) add("Back to the start", Home);
            FrameworkElement sound = new TextBlock();
            if (Music.Exists)
            {
                Button link = null;
                link = Look.Link(Music.On ? "Mute" : "Music on", () => { Music.On = !Music.On; link.Content = Music.On ? "Mute" : "Music on"; });
                sound = link;
            }
            var foot = Look.Ends(sound, links);
            foot.Margin = new Thickness(0, 12, 16, 0);
            return foot;
        }

        /// <summary>Runs work in the background, then goes on in the window. A page that has gone away is left alone.</summary>
        int shown;   // goes up with every new page
        async void Later<T>(Func<T> work, Action<T> then) { var result = await Task.Run(work); if (IsLoaded) then(result); }
        void Now(Action act) { Dispatcher.BeginInvoke(act); }

        static UIElement Fact(string question, string answer, Brush color = null, double above = 16)
        {
            return Look.Stack(Look.Heading(question, 21, above, color), Look.Say(answer, null, 14.5, 3));
        }
        /// <summary>The waiver. It sits right above the buttons, so it's always in view.</summary>
        static UIElement Agree(params string[] promises)
        {
            var list = Look.Stack(Look.Say("By saying yes, you agree that:", Look.Bone, 14.5));
            for (var i = 0; i < promises.Length; i++) list.Children.Add(Promise(i + 1, promises[i], 13.5, 2));
            list.Margin = new Thickness(0, 0, 0, 13);
            return list;
        }
        static UIElement Promise(int number, string text, double size = 14.5, double above = 6)
        {
            var grid = new Grid { Margin = new Thickness(0, above, 0, 0) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(Look.Say(number + ".", Look.Ember, size));
            var words = Look.Say(text, null, size);
            Grid.SetColumn(words, 1);
            grid.Children.Add(words);
            return grid;
        }
        /// <summary>A bar that fills up.</summary>
        class Bar : Grid
        {
            readonly RoughBox fill = new RoughBox { Fill = Look.Blood, Line = Look.Ember, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            double part;
            public Bar() { Height = 18; Children.Add(new RoughBox { Fill = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)), Line = Look.Line }); Children.Add(fill); SizeChanged += (s, e) => Part = part; }
            public double Part { get { return part; } set { part = Math.Max(0, Math.Min(1, value)); fill.Width = ActualWidth * part; } }
        }
    }
}

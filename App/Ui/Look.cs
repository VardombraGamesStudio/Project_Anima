using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AnimaTools
{
    /// <summary>The colors, letters and small building blocks of the window.</summary>
    static class Look
    {
        static Brush Color(string hex) { var b = (Brush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b; }
        public static readonly Brush Bone = Color("#EFE6D8"), Text = Color("#D9D2C6"), Dust = Color("#B3A99E"), Blood = Color("#7A0C0F"), Ember = Color("#E8604A"), Moss = Color("#B7CB86"), Gold = Color("#E2B25A"), Cold = Color("#C9B7A6"), Line = Color("#5A2A27"), Black = Color("#070304"), Shade = Color("#F0070304");

        /// <summary>The colors that the results and steps use, by name.</summary>
        public static Brush Named(string name)
        {
            switch (name) { case "green": return Moss; case "red": return Ember; case "gold": return Gold; case "blue": return Cold; case "dim": return Dust; case "white": return Bone; default: return Text; }
        }

        public static readonly string Folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        public static readonly FontFamily Plain = new FontFamily("Segoe UI, Selawik");
        public static readonly FontFamily Mono = new FontFamily("Consolas, Courier New");
        /// <summary>The small old letters: names, numbers and short titles.</summary>
        public static readonly FontFamily Old = Letters("Anima Old");
        /// <summary>The heavy ones, for big titles.</summary>
        public static readonly FontFamily Heavy = Letters("Grenze Gotisch");

        static FontFamily Letters(string name)
        {
            try { return new FontFamily(new Uri(Path.Combine(Folder, "art") + "\\"), "./#" + name + ", Georgia"); }
            catch { return new FontFamily("Georgia"); }
        }

        /// <summary>A picture from the art folder, or null if it's gone. The window works without them.</summary>
        public static BitmapSource Picture(string name)
        {
            try
            {
                var picture = new BitmapImage();
                picture.BeginInit();
                picture.CacheOption = BitmapCacheOption.OnLoad;
                picture.UriSource = new Uri(Path.Combine(Folder, "art", name));
                picture.EndInit();
                picture.Freeze();
                return picture;
            }
            catch { return null; }
        }

        // ---- LETTERS ----
        /// <summary>Text that can have **bold** in it.</summary>
        public static TextBlock Say(string text, Brush color = null, double size = 15, double above = 0)
        {
            var block = new TextBlock { TextWrapping = TextWrapping.Wrap, FontFamily = Plain, FontSize = size, LineHeight = Math.Round(size * 1.45), Foreground = color ?? Text, Margin = new Thickness(0, above, 0, 0) };
            foreach (var part in Regex.Split(text, @"(\*\*.+?\*\*)").Where(p => p != ""))
                block.Inlines.Add(part.StartsWith("**") && part.Length > 4 ? new Run(part.Substring(2, part.Length - 4)) { FontWeight = FontWeights.SemiBold, Foreground = color ?? Bone } : new Run(part));
            return block;
        }

        /// <summary>For anything that was read from the PC. It's shown exactly as it is, without looking for **bold**.</summary>
        public static TextBlock Raw(string text, Brush color = null, double size = 15, double above = 0)
        {
            return new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontFamily = Plain, FontSize = size, LineHeight = Math.Round(size * 1.45), Foreground = color ?? Text, Margin = new Thickness(0, above, 0, 0) };
        }

        public static TextBlock Heading(string text, double size = 26, double above = 0, Brush color = null)
        {
            // The heavy letters get hard to read when they're small.
            var heavy = size >= 24;
            var block = new TextBlock { Text = text, FontFamily = heavy ? Heavy : Old, FontSize = heavy ? size * 1.06 : size + 1, Foreground = color ?? Bone, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, above, 0, 0) };
            return block;
        }

        /// <summary>A number, or a few words about one. Always in the old letters, however big.</summary>
        public static TextBlock Number(string text, double size, double above = 0, Brush color = null) { var block = Heading(text, size, above, color); block.FontFamily = Old; block.FontSize = size; return block; }

        public static UIElement Divider(double above = 18, double below = 16) { return new RoughBox { Height = 3, Tear = 1.2, Fill = Line, Margin = new Thickness(0, above, 0, below) }; }

        // ---- LAYOUT ----
        public static StackPanel Stack(params UIElement[] items) { var p = new StackPanel(); foreach (var i in items.Where(i => i != null)) p.Children.Add(i); return p; }
        public static WrapPanel Row(double above, params UIElement[] items)
        {
            var row = new WrapPanel { Margin = new Thickness(0, above, 0, 0) };
            foreach (var item in items.Where(i => i != null)) { ((FrameworkElement)item).Margin = new Thickness(0, 0, 11, 8); row.Children.Add(item); }
            return row;
        }
        /// <summary>Something on the left and something on the right, on one line.</summary>
        public static Grid Ends(UIElement left, UIElement right)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(left);
            Grid.SetColumn(right, 1);
            ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Bottom;
            grid.Children.Add(right);
            return grid;
        }

        // ---- THINGS TO PRESS ----
        public static Button Press(string text, Action act, bool main = false)
        {
            var button = new Button { Content = text, Style = (Style)Styles[main ? "Main" : "Normal"] };
            // The second half of a double click lands on the next page, and it must never say yes to something there.
            button.PreviewMouseLeftButtonDown += (s, e) => { if (e.ClickCount > 1) e.Handled = true; };
            button.Click += (s, e) => act();
            return button;
        }
        public static Button Link(string text, Action act, double size = 13)
        {
            var button = new Button { Content = text, FontSize = size, Style = (Style)Styles["Link"] };
            button.Click += (s, e) => act();
            return button;
        }
        public static CheckBox Tick(string text, bool on, Action<bool> changed)
        {
            var box = new CheckBox { Content = text, IsChecked = on, Style = (Style)Styles["Tick"] };
            box.Checked += (s, e) => changed(true);
            box.Unchecked += (s, e) => changed(false);
            return box;
        }
        /// <summary>A tick box with its words in the old letters, for the first page.</summary>
        public static CheckBox OldTick(string text, bool on, Action<bool> changed) { var box = Tick(text, on, changed); box.FontFamily = Old; box.FontSize = 19; return box; }
        public static ComboBox Choose(string name, IEnumerable<string> names, double width, Action<int> changed)
        {
            var box = new ComboBox { Style = (Style)Styles["Choose"], Width = width, ItemsSource = names.ToList(), SelectedIndex = 0 };
            AutomationProperties.SetName(box, name);
            box.SelectionChanged += (s, e) => changed(box.SelectedIndex);
            return box;
        }
        public static TextBox Type(string name, string text = "", bool big = false, bool readOnly = false)
        {
            var box = new TextBox { Text = text, Style = (Style)Styles["Type"], IsReadOnly = readOnly };
            if (big) { box.AcceptsReturn = !readOnly; box.TextWrapping = TextWrapping.Wrap; box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; box.VerticalContentAlignment = VerticalAlignment.Top; }
            AutomationProperties.SetName(box, name);
            return box;
        }
        public static ScrollViewer Scroll(UIElement content)
        {
            return new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, FocusVisualStyle = null, Padding = new Thickness(0, 0, 16, 0) };
        }

        /// <summary>A score of 0 to 5 as five small torn blocks.</summary>
        public static UIElement Blocks(int score, Brush color)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) };
            for (var i = 1; i <= 5; i++) row.Children.Add(new RoughBox { Width = 26, Height = 13, Fill = i <= score ? color : Line, Margin = new Thickness(0, 0, 4, 0) });
            AutomationProperties.SetName(row, score + " out of 5");
            return row;
        }

        // ---- HOW THEY LOOK ----
        public static readonly ResourceDictionary Styles = (ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:a='clr-namespace:AnimaTools;assembly=" + Assembly.GetExecutingAssembly().GetName().Name + @"'>
  <Style x:Key='Focus'><Setter Property='Control.Template'><Setter.Value><ControlTemplate><Rectangle Margin='-3' Stroke='#EFE6D8' StrokeThickness='1.5' StrokeDashArray='2 2'/></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key='Normal' TargetType='{x:Type Button}'>
    <Setter Property='Foreground' Value='#EFE6D8'/><Setter Property='FontFamily' Value='Segoe UI, Selawik'/><Setter Property='FontSize' Value='14.5'/><Setter Property='FontWeight' Value='SemiBold'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Focus}'/>
    <Setter Property='Background'><Setter.Value><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#292323' Offset='0'/><GradientStop Color='#151011' Offset='1'/></LinearGradientBrush></Setter.Value></Setter><Setter Property='BorderBrush' Value='#6E5652'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type Button}'>
      <a:RoughBox x:Name='box' Fill='{TemplateBinding Background}' Line='{TemplateBinding BorderBrush}'><ContentPresenter Margin='18,8,18,9' HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='False'/></a:RoughBox>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Line' Value='#EFE6D8'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='box' Property='Opacity' Value='0.75'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='box' Property='Opacity' Value='0.4'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Main' TargetType='{x:Type Button}' BasedOn='{StaticResource Normal}'>
    <Setter Property='Background'><Setter.Value><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#931013' Offset='0'/><GradientStop Color='#560609' Offset='1'/></LinearGradientBrush></Setter.Value></Setter><Setter Property='BorderBrush' Value='#B8433B'/>
  </Style>
  <Style x:Key='Link' TargetType='{x:Type Button}'>
    <Setter Property='Foreground' Value='#D3CFC3'/><Setter Property='FontFamily' Value='Segoe UI, Selawik'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Focus}'/><Setter Property='HorizontalAlignment' Value='Left'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type Button}'>
      <Border x:Name='box' Background='Transparent' Padding='0,1,0,0'><Border BorderBrush='#8CD3CFC3' BorderThickness='0,0,0,1'><TextBlock x:Name='words' Text='{TemplateBinding Content}' Foreground='{TemplateBinding Foreground}'/></Border></Border>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='words' Property='Foreground' Value='White'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Fold' TargetType='{x:Type Button}'>
    <Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Focus}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type Button}'>
      <Border x:Name='box' Background='Transparent' Padding='0,7,4,7'><ContentPresenter/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Background' Value='#16E4DCCB'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Tab' TargetType='{x:Type RadioButton}'>
    <Setter Property='Foreground' Value='#A89D93'/><Setter Property='FontSize' Value='23'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Focus}'/><Setter Property='Margin' Value='0,0,28,0'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type RadioButton}'>
      <Grid Background='Transparent'><ContentPresenter Margin='0,0,0,7'/><a:RoughBox x:Name='line' Height='3' Tear='1.2' VerticalAlignment='Bottom' Fill='#00000000'/></Grid>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Foreground' Value='#EFE6D8'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter Property='Foreground' Value='#EFE6D8'/><Setter TargetName='line' Property='Fill' Value='#C2503F'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Tick' TargetType='{x:Type CheckBox}'>
    <Setter Property='Foreground' Value='#EFE6D8'/><Setter Property='FontFamily' Value='Segoe UI, Selawik'/><Setter Property='FontSize' Value='15'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Focus}'/><Setter Property='HorizontalAlignment' Value='Left'/><Setter Property='VerticalAlignment' Value='Center'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type CheckBox}'>
      <StackPanel Orientation='Horizontal' Background='Transparent'>
        <a:RoughBox x:Name='box' Width='20' Height='20' Fill='#60000000' Line='#8F7D76' Margin='0,2,10,2'><Path x:Name='mark' Data='M4,10 L8.5,15 L16,4.5' Stroke='#F0E6D2' StrokeThickness='2.3' Visibility='Hidden'/></a:RoughBox>
        <ContentPresenter VerticalAlignment='Center'/>
      </StackPanel>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Line' Value='#EFE6D8'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='mark' Property='Visibility' Value='Visible'/><Setter TargetName='box' Property='Fill' Value='#7C0D10'/><Setter TargetName='box' Property='Line' Value='#C2503F'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Type' TargetType='{x:Type TextBox}'>
    <Setter Property='Foreground' Value='#EFE6D8'/><Setter Property='CaretBrush' Value='#EFE6D8'/><Setter Property='SelectionBrush' Value='#C2503F'/><Setter Property='FontFamily' Value='Segoe UI, Selawik'/><Setter Property='FontSize' Value='15'/><Setter Property='VerticalContentAlignment' Value='Center'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type TextBox}'>
      <a:RoughBox x:Name='box' Fill='#8A000000' Line='#6E5652'><ScrollViewer x:Name='PART_ContentHost' Margin='10,7,6,7' Focusable='False'/></a:RoughBox>
      <ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='box' Property='Line' Value='#EFE6D8'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='ChooseItem' TargetType='{x:Type ComboBoxItem}'>
    <Setter Property='Foreground' Value='#EFE6D8'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type ComboBoxItem}'><Border x:Name='box' Background='Transparent' Padding='12,7'><ContentPresenter/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='box' Property='Background' Value='#6A090C'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Choose' TargetType='{x:Type ComboBox}'>
    <Setter Property='Foreground' Value='#EFE6D8'/><Setter Property='FontFamily' Value='Segoe UI, Selawik'/><Setter Property='FontSize' Value='14.5'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Focus}'/><Setter Property='ItemContainerStyle' Value='{StaticResource ChooseItem}'/><Setter Property='MaxDropDownHeight' Value='320'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type ComboBox}'><Grid>
      <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'><ToggleButton.Template><ControlTemplate TargetType='{x:Type ToggleButton}'>
        <a:RoughBox x:Name='box' Fill='#8A000000' Line='#6E5652'><Path Data='M0,0 L10,0 L5,6 Z' Fill='#B9B6AB' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,12,0'/></a:RoughBox>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Line' Value='#EFE6D8'/></Trigger></ControlTemplate.Triggers></ControlTemplate></ToggleButton.Template></ToggleButton>
      <ContentPresenter Content='{TemplateBinding SelectionBoxItem}' IsHitTestVisible='False' Margin='13,8,28,9' VerticalAlignment='Center' HorizontalAlignment='Left'/>
      <Popup x:Name='PART_Popup' Placement='Top' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False'>
        <Border Background='#120A0B' BorderBrush='#6E5652' BorderThickness='1' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'><ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer></Border></Popup>
    </Grid></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Page' TargetType='{x:Type RepeatButton}'><Setter Property='Focusable' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type RepeatButton}'><Border Background='Transparent'/></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='{x:Type ScrollBar}'>
    <Setter Property='Width' Value='11'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type ScrollBar}'><Grid Background='#30000000'>
      <Track x:Name='PART_Track' IsDirectionReversed='True'>
        <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Style='{StaticResource Page}'/></Track.DecreaseRepeatButton>
        <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Style='{StaticResource Page}'/></Track.IncreaseRepeatButton>
        <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='{x:Type Thumb}'><a:RoughBox x:Name='box' Fill='#5B5750' Margin='1,0'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Fill' Value='#8F7D76'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
      </Track></Grid></ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>");
    }
}

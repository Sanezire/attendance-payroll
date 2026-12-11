using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using Attendance.Shared;

namespace Attendance_Payroll
{
    public abstract class UserDialogBase : Window
    {
        private readonly TextBlock _error;

        protected StackPanel Body { get; }

        protected UserDialogBase(Window owner, string title, double width)
        {
            Owner = owner;
            Title = title;
            Width = width;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            SetResourceReference(BackgroundProperty, "AppBgBrush");
            SetResourceReference(ForegroundProperty, "TextPrimaryBrush");
            SetResourceReference(FontFamilyProperty, "AppFont");
            Icon = new BitmapImage(new Uri("pack://application:,,,/TTP.png"));

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 40,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                UseAeroCaptionButtons = false,
                CornerRadius = new CornerRadius(0)
            });

            NameScope.SetNameScope(this, new NameScope());
            var layout = new Grid { ClipToBounds = true };
            RegisterName("RootLayout", layout);

            var backdrop = new ContentControl();
            backdrop.SetResourceReference(FrameworkElement.StyleProperty, "BackdropShapes");
            backdrop.SetBinding(FrameworkElement.WidthProperty, new Binding("ActualWidth") { Source = layout });
            backdrop.SetBinding(FrameworkElement.HeightProperty, new Binding("ActualHeight") { Source = layout });
            var backdropHost = new Canvas { IsHitTestVisible = false };
            backdropHost.Children.Add(backdrop);
            layout.Children.Add(backdropHost);

            var column = new StackPanel();
            layout.Children.Add(column);
            column.Children.Add(BuildTitleBar());

            Body = new StackPanel { Margin = new Thickness(28, 22, 28, 24) };
            column.Children.Add(Body);

            _error = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(0xE0, 0x52, 0x52)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 14, 0, 0),
                Visibility = Visibility.Collapsed
            };

            Content = layout;
            WindowChromeSupport.Attach(this);
            Loaded += (s, e) => ThemeManager.ApplyToWindow(this);
        }

        protected void AddHeading(string title, string subtitle)
        {
            var heading = new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeights.SemiBold };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            Body.Children.Add(heading);

            var sub = new TextBlock
            {
                Text = subtitle,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 18)
            };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            Body.Children.Add(sub);
        }

        protected StackPanel AddCard()
        {
            var card = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18, 4, 18, 18)
            };
            card.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
            card.SetResourceReference(Border.BorderBrushProperty, "GlassEdgeBrush");
            var inner = new StackPanel();
            card.Child = inner;
            Body.Children.Add(card);
            return inner;
        }

        protected void AddFooter(string primaryText, Action submit)
        {
            Body.Children.Add(_error);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };
            var cancel = DialogButton("Cancel", "GlassButton");
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(0, 0, 10, 0);

            var primary = DialogButton(primaryText, "AccentButton");
            primary.IsDefault = true;
            primary.Click += (s, e) => submit();

            buttons.Children.Add(cancel);
            buttons.Children.Add(primary);
            Body.Children.Add(buttons);
        }

        protected void ShowError(string message)
        {
            _error.Text = message;
            _error.Visibility = Visibility.Visible;
        }

        protected void HideError()
        {
            _error.Visibility = Visibility.Collapsed;
        }

        protected TextBlock FieldLabel(string text)
        {
            var t = new TextBlock { Text = text, FontSize = 12, Margin = new Thickness(0, 14, 0, 6) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            return t;
        }

        protected StackPanel Field(string label, UIElement input)
        {
            var panel = new StackPanel();
            panel.Children.Add(FieldLabel(label));
            panel.Children.Add(input);
            return panel;
        }

        protected TextBlock Hint(string text)
        {
            var hint = new TextBlock
            {
                Text = text,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0)
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TextSubtleBrush");
            return hint;
        }

        protected Button DialogButton(string text, string styleKey)
        {
            var b = new Button { Content = text, Height = 38, Padding = new Thickness(18, 0, 18, 0) };
            b.SetResourceReference(FrameworkElement.StyleProperty, styleKey);
            return b;
        }

        private Grid BuildTitleBar()
        {
            var bar = new Grid { Height = 40 };
            var line = new Border { BorderThickness = new Thickness(0, 0, 0, 1) };
            line.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            bar.Children.Add(line);

            var left = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0),
                IsHitTestVisible = false
            };
            var logoHost = new Border { Width = 28, Height = 20, CornerRadius = new CornerRadius(5), Background = Brushes.White };
            var logo = new Image
            {
                Source = new BitmapImage(new Uri("pack://application:,,,/TTP.png")),
                Stretch = Stretch.Uniform,
                Margin = new Thickness(2)
            };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            logoHost.Child = logo;
            var text = new TextBlock
            {
                Text = Title,
                FontSize = 12,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            text.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            left.Children.Add(logoHost);
            left.Children.Add(text);
            bar.Children.Add(left);

            var close = new Button { Command = SystemCommands.CloseWindowCommand, HorizontalAlignment = HorizontalAlignment.Right };
            close.SetResourceReference(FrameworkElement.StyleProperty, "CaptionCloseButton");
            var glyph = new Path { Data = Geometry.Parse("M0,0 L10,10 M10,0 L0,10"), StrokeThickness = 1, SnapsToDevicePixels = true };
            glyph.SetBinding(Shape.StrokeProperty, new Binding("Foreground")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1)
            });
            close.Content = glyph;
            bar.Children.Add(close);
            return bar;
        }
    }
}

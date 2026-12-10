using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using Attendance.Shared;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  PayPeriodWindow — "New Pay Period" dialog (Payroll → + New period).
    //  Built in code, like PayslipWindow. On success CreatedPeriodId holds
    //  the new period's id and DialogResult is true.
    // ─────────────────────────────────────────────────────────────────
    public class PayPeriodWindow : Window
    {
        private readonly TextBox _name;
        private readonly DatePicker _start;
        private readonly DatePicker _end;
        private readonly DatePicker _pay;
        private readonly TextBlock _error;
        private readonly TextBlock _span;

        // Used to tell "the user typed this" apart from "we filled this in",
        // so changing the dates doesn't overwrite a name or pay date they chose.
        private string _lastSuggestedName = "";
        private DateTime? _lastDefaultPayDate;
        private bool _applyingPreset;

        public int? CreatedPeriodId { get; private set; }

        public PayPeriodWindow(Window owner)
        {
            Owner = owner;
            Title = "New Pay Period";
            Width = 520;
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

            var root = new StackPanel { Margin = new Thickness(28, 22, 28, 24) };
            column.Children.Add(root);

            var heading = new TextBlock { Text = "New pay period", FontSize = 20, FontWeight = FontWeights.SemiBold };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            root.Children.Add(heading);

            var sub = new TextBlock
            {
                Text = "Created as a draft. You can then process payroll for it.",
                FontSize = 12,
                Margin = new Thickness(0, 3, 0, 18)
            };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            root.Children.Add(sub);

            var presetLabel = FieldLabel("Quick fill");
            presetLabel.Margin = new Thickness(0, 0, 0, 6);
            root.Children.Add(presetLabel);
            var presets = new UniformGrid { Rows = 1, Columns = 3 };
            presets.Children.Add(PresetButton("1st \u2013 15th", PayPeriodPreset.FirstHalf, new Thickness(0, 0, 4, 0)));
            presets.Children.Add(PresetButton("16th \u2013 end", PayPeriodPreset.SecondHalf, new Thickness(4, 0, 4, 0)));
            presets.Children.Add(PresetButton("Whole month", PayPeriodPreset.WholeMonth, new Thickness(4, 0, 0, 0)));
            root.Children.Add(presets);
            var presetHint = new TextBlock
            {
                Text = "Uses the month of the start date, or this month.",
                FontSize = 11,
                Margin = new Thickness(0, 6, 0, 16)
            };
            presetHint.SetResourceReference(TextBlock.ForegroundProperty, "TextSubtleBrush");
            root.Children.Add(presetHint);

            var card = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18, 4, 18, 18)
            };
            card.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
            card.SetResourceReference(Border.BorderBrushProperty, "GlassEdgeBrush");
            var cardBody = new StackPanel();
            card.Child = cardBody;

            _start = new DatePicker { Height = 38, VerticalContentAlignment = VerticalAlignment.Center };
            _end = new DatePicker { Height = 38, VerticalContentAlignment = VerticalAlignment.Center };
            _pay = new DatePicker { Height = 38, VerticalContentAlignment = VerticalAlignment.Center };

            var dates = new Grid();
            dates.ColumnDefinitions.Add(new ColumnDefinition());
            dates.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            dates.ColumnDefinitions.Add(new ColumnDefinition());
            var startBox = Field("Start date", _start);
            var endBox = Field("End date", _end);
            Grid.SetColumn(startBox, 0);
            Grid.SetColumn(endBox, 2);
            dates.Children.Add(startBox);
            dates.Children.Add(endBox);
            cardBody.Children.Add(dates);

            _span = new TextBlock { FontSize = 11, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
            _span.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextBrush");
            cardBody.Children.Add(_span);

            cardBody.Children.Add(Field("Pay date (shown on the payslip)", _pay));

            _name = new TextBox { Height = 38, VerticalContentAlignment = VerticalAlignment.Center, MaxLength = PayPeriods.MaxNameLength };
            cardBody.Children.Add(Field("Name", _name));
            root.Children.Add(card);

            _start.SelectedDateChanged += (s, e) => OnPeriodDatesChanged();
            _end.SelectedDateChanged += (s, e) => OnPeriodDatesChanged();

            _error = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(0xE0, 0x52, 0x52)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 14, 0, 0),
                Visibility = Visibility.Collapsed
            };
            root.Children.Add(_error);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };
            var cancel = DialogButton("Cancel", "GlassButton");
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(0, 0, 10, 0);

            var create = DialogButton("Create period", "AccentButton");
            create.IsDefault = true;
            create.Click += Create_Click;

            buttons.Children.Add(cancel);
            buttons.Children.Add(create);
            root.Children.Add(buttons);

            Content = layout;
            WindowChromeSupport.Attach(this);
            Loaded += (s, e) =>
            {
                ThemeManager.ApplyToWindow(this);
                _start.Focus();
            };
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

        private void OnPeriodDatesChanged()
        {
            if (_applyingPreset) return;

            if (_start.SelectedDate.HasValue && _end.SelectedDate.HasValue
                && _end.SelectedDate.Value >= _start.SelectedDate.Value)
            {
                string suggestion = PayPeriods.SuggestName(_start.SelectedDate.Value, _end.SelectedDate.Value);
                if (string.IsNullOrWhiteSpace(_name.Text) || _name.Text == _lastSuggestedName)
                    _name.Text = suggestion;
                _lastSuggestedName = suggestion;
            }

            if (_start.SelectedDate.HasValue && _end.SelectedDate.HasValue
                && _end.SelectedDate.Value >= _start.SelectedDate.Value)
            {
                int days = (_end.SelectedDate.Value - _start.SelectedDate.Value).Days + 1;
                _span.Text = days + (days == 1 ? " day" : " days");
                _span.Visibility = Visibility.Visible;
            }
            else
            {
                _span.Visibility = Visibility.Collapsed;
            }

            // Default the pay date to the end date until the user picks their own.
            if (_end.SelectedDate.HasValue
                && (!_pay.SelectedDate.HasValue || _pay.SelectedDate == _lastDefaultPayDate))
            {
                _pay.SelectedDate = _end.SelectedDate;
                _lastDefaultPayDate = _end.SelectedDate;
            }
        }

        private void ApplyPreset(PayPeriodPreset preset)
        {
            DateTime start, end;
            PayPeriods.GetPresetRange(_start.SelectedDate ?? DateTime.Today, preset, out start, out end);

            _applyingPreset = true;
            _start.SelectedDate = start;
            _end.SelectedDate = end;
            _applyingPreset = false;
            OnPeriodDatesChanged();
            HideError();
        }

        private void Create_Click(object sender, RoutedEventArgs e)
        {
            string problem = PayPeriods.Validate(_name.Text, _start.SelectedDate, _end.SelectedDate, _pay.SelectedDate);
            if (problem != null)
            {
                ShowError(problem);
                return;
            }

            try
            {
                CreatedPeriodId = PayPeriods.Create(_name.Text, _start.SelectedDate.Value,
                                                    _end.SelectedDate.Value, _pay.SelectedDate.Value);
                DialogResult = true;
            }
            catch (InvalidOperationException ex)       // validation / overlap / duplicate
            {
                ShowError(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                ShowError(ex.Message);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not create pay period", ex);
                ShowError("Could not create the pay period: " + ex.Message);
            }
        }

        private void ShowError(string message)
        {
            _error.Text = message;
            _error.Visibility = Visibility.Visible;
        }

        private void HideError() => _error.Visibility = Visibility.Collapsed;

        private TextBlock FieldLabel(string text)
        {
            var t = new TextBlock { Text = text, FontSize = 12, Margin = new Thickness(0, 14, 0, 6) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            return t;
        }

        private StackPanel Field(string label, UIElement input)
        {
            var p = new StackPanel();
            p.Children.Add(FieldLabel(label));
            p.Children.Add(input);
            return p;
        }

        private Button PresetButton(string text, PayPeriodPreset preset, Thickness margin)
        {
            var b = DialogButton(text, "GlassButton");
            b.Height = 34;
            b.Margin = margin;
            b.Click += (s, e) => ApplyPreset(preset);
            return b;
        }

        private Button DialogButton(string text, string styleKey)
        {
            var b = new Button { Content = text, Height = 38, Padding = new Thickness(18, 0, 18, 0) };
            b.SetResourceReference(FrameworkElement.StyleProperty, styleKey);
            return b;
        }
    }
}

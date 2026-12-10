using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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

        // Used to tell "the user typed this" apart from "we filled this in",
        // so changing the dates doesn't overwrite a name or pay date they chose.
        private string _lastSuggestedName = "";
        private DateTime? _lastDefaultPayDate;
        private bool _applyingPreset;

        public int? CreatedPeriodId { get; private set; }

        public PayPeriodWindow(Window owner)
        {
            Owner = owner;   // also where the app's shared styles are looked up (see FindStyle)
            Title = "New Pay Period";
            Width = 480;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            SetResourceReference(BackgroundProperty, "ContentBgBrush");

            var root = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };

            var heading = new TextBlock
            {
                Text = "New pay period",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 2)
            };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            root.Children.Add(heading);

            var sub = new TextBlock
            {
                Text = "Created as a draft. You can then process payroll for it.",
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 6)
            };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
            root.Children.Add(sub);

            // Presets
            root.Children.Add(FieldLabel("Quick fill (uses the month of the start date, or this month)"));
            var presets = new WrapPanel();
            presets.Children.Add(PresetButton("1st \u2013 15th", PayPeriodPreset.FirstHalf));
            presets.Children.Add(PresetButton("16th \u2013 end of month", PayPeriodPreset.SecondHalf));
            presets.Children.Add(PresetButton("Whole month", PayPeriodPreset.WholeMonth));
            root.Children.Add(presets);

            // Dates
            _start = new DatePicker { Height = 36, VerticalContentAlignment = VerticalAlignment.Center };
            _end = new DatePicker { Height = 36, VerticalContentAlignment = VerticalAlignment.Center };
            _pay = new DatePicker { Height = 36, VerticalContentAlignment = VerticalAlignment.Center };

            var dates = new Grid();
            dates.ColumnDefinitions.Add(new ColumnDefinition());
            dates.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            dates.ColumnDefinitions.Add(new ColumnDefinition());
            var startBox = Field("Start date", _start);
            var endBox = Field("End date", _end);
            Grid.SetColumn(startBox, 0);
            Grid.SetColumn(endBox, 2);
            dates.Children.Add(startBox);
            dates.Children.Add(endBox);
            root.Children.Add(dates);

            root.Children.Add(Field("Pay date (shown on the payslip)", _pay));

            // Name
            _name = new TextBox { Height = 36, VerticalContentAlignment = VerticalAlignment.Center, MaxLength = PayPeriods.MaxNameLength };
            var inputStyle = FindStyle("FormInputStyle");
            if (inputStyle != null) _name.Style = inputStyle;
            root.Children.Add(Field("Name", _name));

            _start.SelectedDateChanged += (s, e) => OnPeriodDatesChanged();
            _end.SelectedDateChanged += (s, e) => OnPeriodDatesChanged();

            // Error line
            _error = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(0xE0, 0x52, 0x52)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 0),
                Visibility = Visibility.Collapsed
            };
            root.Children.Add(_error);

            // Buttons
            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0)
            };
            var cancel = DialogButton("Cancel", null);
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(0, 0, 8, 0);

            var create = DialogButton("Create period", Color.FromRgb(0x1D, 0xB9, 0x54));
            create.IsDefault = true;
            create.Margin = new Thickness(0);
            create.Click += Create_Click;

            buttons.Children.Add(cancel);
            buttons.Children.Add(create);
            root.Children.Add(buttons);

            Content = root;
            Loaded += (s, e) => _start.Focus();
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

        // EmpActionBtn / FormInputStyle are defined in MainWindow's own resources, which a
        // separate window doesn't inherit, so look them up through the owner.
        private Style FindStyle(string key)
            => (Owner?.TryFindResource(key) ?? TryFindResource(key)) as Style;

        // ── small UI helpers ──
        private TextBlock FieldLabel(string text)
        {
            var t = new TextBlock { Text = text, FontSize = 12, Margin = new Thickness(0, 12, 0, 4) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
            return t;
        }

        private StackPanel Field(string label, UIElement input)
        {
            var p = new StackPanel();
            p.Children.Add(FieldLabel(label));
            p.Children.Add(input);
            return p;
        }

        private Button PresetButton(string text, PayPeriodPreset preset)
        {
            var b = DialogButton(text, null);
            b.Height = 30;
            b.Margin = new Thickness(0, 0, 8, 0);
            b.Click += (s, e) => ApplyPreset(preset);
            return b;
        }

        private Button DialogButton(string text, Color? color)
        {
            var b = new Button { Content = text, Height = 36, Padding = new Thickness(16, 0, 16, 0) };
            var style = FindStyle("EmpActionBtn");
            if (style != null) b.Style = style;
            b.Height = 36;
            b.Padding = new Thickness(16, 0, 16, 0);
            if (color.HasValue)
            {
                b.Background = new SolidColorBrush(color.Value);
                b.Foreground = Brushes.White;
            }
            return b;
        }
    }
}

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Attendance_Payroll
{
    public class MarqueeText : Panel
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
            "Text", typeof(string), typeof(MarqueeText), new PropertyMetadata("", OnTextChanged));

        private const double PixelsPerSecond = 40.0;
        private const double PauseSeconds = 1.2;

        private readonly TextBlock _text;
        private readonly TranslateTransform _shift = new TranslateTransform();

        public string Text
        {
            get { return (string)GetValue(TextProperty); }
            set { SetValue(TextProperty, value); }
        }

        public MarqueeText()
        {
            ClipToBounds = true;
            _text = new TextBlock
            {
                TextWrapping = TextWrapping.NoWrap,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransform = _shift
            };
            Children.Add(_text);
            SizeChanged += (s, e) => Restart();
            Loaded += (s, e) => Restart();
            Unloaded += (s, e) => Stop();
        }

        private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var m = (MarqueeText)d;
            m._text.Text = (string)e.NewValue ?? "";
            m.InvalidateMeasure();
            m.Dispatcher.BeginInvoke(new Action(m.Restart), DispatcherPriority.Loaded);
        }

        protected override Size MeasureOverride(Size constraint)
        {
            _text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double width = _text.DesiredSize.Width;
            if (!double.IsInfinity(constraint.Width)) width = Math.Min(width, constraint.Width);
            return new Size(width, _text.DesiredSize.Height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            _text.Arrange(new Rect(0, 0, Math.Max(_text.DesiredSize.Width, finalSize.Width), finalSize.Height));
            return finalSize;
        }

        private void Stop()
        {
            _shift.BeginAnimation(TranslateTransform.XProperty, null);
            _shift.X = 0;
        }

        private void Restart()
        {
            Stop();
            double available = ActualWidth;
            if (available <= 0 || !IsLoaded) return;

            double overflow = _text.DesiredSize.Width - available;
            if (overflow <= 1.0) return;

            double distance = overflow + 6.0;
            double travel = distance / PixelsPerSecond;
            double t1 = PauseSeconds;
            double t2 = t1 + travel;
            double t3 = t2 + PauseSeconds;
            double t4 = t3 + 0.5;

            var animation = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t1))));
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(-distance, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t2))));
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(-distance, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t3))));
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t4))));
            _shift.BeginAnimation(TranslateTransform.XProperty, animation);
        }
    }
}

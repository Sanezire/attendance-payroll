using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Attendance.Shared
{
    public sealed class TypedConfirmWindow : Window
    {
        private readonly string _word;
        private readonly TextBox _input;
        private readonly Button _confirm;

        private TypedConfirmWindow(string title, string message, string word, string confirmText)
        {
            _word = word;
            Title = title;
            Width = 460;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            SetResourceReference(FontFamilyProperty, "AppFont");

            var card = new Border
            {
                CornerRadius = new CornerRadius(18),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(24, 22, 24, 20)
            };
            card.SetResourceReference(Border.BackgroundProperty, "PopupBgBrush");
            card.SetResourceReference(Border.BorderBrushProperty, "GlassEdgeBrush");
            card.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState != MouseButtonState.Pressed) return;
                try { DragMove(); } catch (InvalidOperationException) { }
            };

            var stack = new StackPanel();
            var heading = new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            stack.Children.Add(heading);

            var body = new TextBlock { Text = message, FontSize = 13, TextWrapping = TextWrapping.Wrap, LineHeight = 20, Margin = new Thickness(0, 10, 0, 0) };
            body.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            stack.Children.Add(body);

            var prompt = new TextBlock { FontSize = 12.5, Margin = new Thickness(0, 16, 0, 6), TextWrapping = TextWrapping.Wrap };
            prompt.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            prompt.Inlines.Add(new System.Windows.Documents.Run("Type "));
            var bold = new System.Windows.Documents.Run(word) { FontWeight = FontWeights.Bold };
            bold.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "AccentTextBrush");
            prompt.Inlines.Add(bold);
            prompt.Inlines.Add(new System.Windows.Documents.Run(" to confirm."));
            stack.Children.Add(prompt);

            _input = new TextBox { Height = 40, FontSize = 13.5, Padding = new Thickness(12, 0, 12, 0) };
            _input.TextChanged += (s, e) => _confirm.IsEnabled = IsMatch();
            stack.Children.Add(_input);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
            var cancel = new Button { Content = "Cancel", Height = 38, Padding = new Thickness(18, 0, 18, 0), Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
            cancel.SetResourceReference(StyleProperty, "GlassButton");
            cancel.Click += (s, e) => { DialogResult = false; };
            _confirm = new Button { Content = confirmText, Height = 38, Padding = new Thickness(18, 0, 18, 0), IsEnabled = false };
            _confirm.SetResourceReference(StyleProperty, "AccentButton");
            _confirm.Click += (s, e) => { if (IsMatch()) DialogResult = true; };
            buttons.Children.Add(cancel);
            buttons.Children.Add(_confirm);
            stack.Children.Add(buttons);

            card.Child = stack;
            Content = card;

            _input.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && IsMatch()) DialogResult = true;
            };
            Loaded += (s, e) => _input.Focus();
        }

        private bool IsMatch()
            => string.Equals((_input.Text ?? "").Trim(), _word, StringComparison.Ordinal);

        public static bool Ask(Window owner, string title, string message, string word, string confirmText)
        {
            var dialog = new TypedConfirmWindow(title, message, word, confirmText);
            if (owner != null && owner.IsVisible) dialog.Owner = owner;
            return dialog.ShowDialog() == true;
        }
    }
}

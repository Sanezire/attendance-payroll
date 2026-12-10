using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Attendance.Shared
{
    public static class WindowChromeSupport
    {
        private const string MaximizeGlyph = "M0.5,0.5 H9.5 V9.5 H0.5 Z";
        private const string RestoreGlyph = "M2.5,0.5 H9.5 V7.5 M0.5,2.5 H7.5 V9.5 H0.5 Z";

        public static void Attach(Window window)
        {
            if (window == null) return;

            window.CommandBindings.Add(new CommandBinding(
                SystemCommands.MinimizeWindowCommand,
                (s, e) => window.WindowState = WindowState.Minimized));

            window.CommandBindings.Add(new CommandBinding(
                SystemCommands.MaximizeWindowCommand,
                (s, e) => window.WindowState = window.WindowState == WindowState.Maximized
                    ? WindowState.Normal
                    : WindowState.Maximized,
                (s, e) => e.CanExecute = window.ResizeMode == ResizeMode.CanResize
                                         || window.ResizeMode == ResizeMode.CanResizeWithGrip));

            window.CommandBindings.Add(new CommandBinding(
                SystemCommands.CloseWindowCommand,
                (s, e) => window.Close()));

            window.StateChanged += (s, e) => UpdateWindowState(window);
            window.SourceInitialized += (s, e) => UpdateWindowState(window);
        }

        private static void UpdateWindowState(Window window)
        {
            bool maximized = window.WindowState == WindowState.Maximized;

            var root = window.FindName("RootLayout") as FrameworkElement;
            if (root != null)
            {
                root.Margin = maximized
                    ? SystemParameters.WindowResizeBorderThickness
                    : new Thickness(0);
            }

            var glyph = window.FindName("MaximizeGlyph") as Path;
            if (glyph != null)
            {
                glyph.Data = Geometry.Parse(maximized ? RestoreGlyph : MaximizeGlyph);
            }
        }
    }
}

using System;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace Attendance.Shared
{
    public static class WindowChromeSupport
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OsVersionInfo
        {
            public int Size;
            public int Major;
            public int Minor;
            public int Build;
            public int Platform;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Csd;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Margins
        {
            public int Left;
            public int Right;
            public int Top;
            public int Bottom;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);

        private const int WmDwmCompositionChanged = 0x031E;

        [DllImport("ntdll.dll")]
        private static extern int RtlGetVersion(ref OsVersionInfo info);

        public static bool UseAcrylic = true;

        private static readonly bool AcrylicSupported = DetectAcrylic();

        private static bool DetectAcrylic()
        {
            try
            {
                var info = new OsVersionInfo();
                info.Size = Marshal.SizeOf(typeof(OsVersionInfo));
                return RtlGetVersion(ref info) == 0 && info.Major >= 10 && info.Build >= 22621;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private const string MaximizeGlyph = "M0.5,0.5 H9.5 V9.5 H0.5 Z";
        private const string RestoreGlyph = "M2.5,0.5 H9.5 V7.5 M0.5,2.5 H7.5 V9.5 H0.5 Z";

        public static void Attach(Window window, bool allowAcrylic = true)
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

            bool acrylic = allowAcrylic && UseAcrylic && AcrylicSupported;
            if (acrylic) PrepareAcrylic(window);

            window.StateChanged += (s, e) => UpdateWindowState(window);
            window.SourceInitialized += (s, e) =>
            {
                UpdateWindowState(window);
                RoundCorners(window);
                if (acrylic) ApplyAcrylic(window);
            };
        }

        private static void PrepareAcrylic(Window window)
        {
            window.Background = Brushes.Transparent;
            window.ContentRendered += (s, e) => window.Background = Brushes.Transparent;

            var root = window.FindName("RootLayout") as Panel;
            if (root != null) root.SetResourceReference(Panel.BackgroundProperty, "AcrylicTintBrush");
        }

        private static void ApplyAcrylic(Window window)
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            var source = HwndSource.FromHwnd(handle);
            ExtendFrame(handle, source);
            SetBackdrop(handle);

            HwndSourceHook hook = (IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
            {
                if (msg == WmDwmCompositionChanged && hwnd != IntPtr.Zero)
                {
                    ExtendFrame(hwnd, HwndSource.FromHwnd(hwnd));
                    SetBackdrop(hwnd);
                }
                return IntPtr.Zero;
            };
            if (source != null) source.AddHook(hook);

            EventHandler themeChanged = (s, e) => window.Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    if (!window.IsLoaded) return;
                    SetBackdrop(handle);
                    window.Background = Brushes.Transparent;
                }),
                System.Windows.Threading.DispatcherPriority.Background);
            ThemeManager.ThemeChanged += themeChanged;
            window.Closed += (s, e) =>
            {
                ThemeManager.ThemeChanged -= themeChanged;
                if (source != null) source.RemoveHook(hook);
            };
        }

        private static void ExtendFrame(IntPtr handle, HwndSource source)
        {
            try
            {
                if (source != null && source.CompositionTarget != null)
                    source.CompositionTarget.BackgroundColor = Colors.Transparent;
                var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
                DwmExtendFrameIntoClientArea(handle, ref margins);
            }
            catch (Exception)
            {
            }
        }

        private static void SetBackdrop(IntPtr handle)
        {
            try
            {
                int dark = ThemeManager.IsDark ? 1 : 0;
                DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
                int acrylic = 3;
                DwmSetWindowAttribute(handle, 38, ref acrylic, sizeof(int));
            }
            catch (Exception)
            {
            }
        }

        private static void RoundCorners(Window window)
        {
            try
            {
                var handle = new WindowInteropHelper(window).Handle;
                int round = 2;
                DwmSetWindowAttribute(handle, 33, ref round, sizeof(int));
            }
            catch (Exception)
            {
            }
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

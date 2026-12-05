using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Attendance.Shared
{
    public static class ThemeManager
    {
        public const string Dark = "Dark";
        public const string Light = "Light";

        private const string DarkThemeUri = "pack://application:,,,/Attendance.Shared;component/Themes/DarkTheme.xaml";
        private const string LightThemeUri = "pack://application:,,,/Attendance.Shared;component/Themes/LightTheme.xaml";

        public static string CurrentTheme { get; private set; } = Dark;

        public static bool IsDark =>
            !string.Equals(CurrentTheme, Light, StringComparison.OrdinalIgnoreCase);

        public static event EventHandler ThemeChanged;

        public static Func<string> LoadSavedTheme { get; set; }

        public static Action<string> SaveTheme { get; set; }

        public static Action<string, string> ActivityLogger { get; set; }

        public static void Initialize()
        {
            var saved = LoadSavedTheme?.Invoke();
            ApplyTheme(string.IsNullOrWhiteSpace(saved) ? Dark : saved, persist: false, logActivity: false);
        }

        public static void ApplyTheme(string theme, bool persist = true, bool logActivity = false)
        {
            theme = string.Equals(theme, Light, StringComparison.OrdinalIgnoreCase) ? Light : Dark;

            var app = Application.Current;
            if (app == null) return;

            RemoveThemeDictionary(app);
            app.Resources.MergedDictionaries.Insert(0, LoadDictionary(theme));

            var previous = CurrentTheme;
            CurrentTheme = theme;

            if (persist)
            {
                SaveTheme?.Invoke(theme);
            }

            if (logActivity && !string.Equals(previous, theme, StringComparison.OrdinalIgnoreCase))
            {
                ActivityLogger?.Invoke("Theme Changed", $"Switched to {theme} mode.");
            }

            ThemeChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void ToggleTheme(bool logActivity = true)
        {
            ApplyTheme(IsDark ? Light : Dark, persist: true, logActivity: logActivity);
        }

        public static SolidColorBrush GetBrush(string key)
        {
            try
            {
                return Application.Current.FindResource(key) as SolidColorBrush;
            }
            catch
            {
                return new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88));
            }
        }

        public static Color GetColor(string key, Color fallback)
        {
            var brush = GetBrush(key);
            return brush?.Color ?? fallback;
        }

        public static void ApplyToWindow(Window window)
        {
            if (window == null) return;
            try
            {
                window.Background = GetBrush("AppBgBrush");
            }
            catch (Exception ex)
            {
                SharedLog.Warn("Could not apply theme background to window " + window.GetType().Name, ex);
            }
        }

        private static ResourceDictionary LoadDictionary(string theme)
        {
            var path = string.Equals(theme, Light, StringComparison.OrdinalIgnoreCase)
                ? LightThemeUri
                : DarkThemeUri;

            return new ResourceDictionary
            {
                Source = new Uri(path, UriKind.Absolute)
            };
        }

        private static void RemoveThemeDictionary(Application app)
        {
            var toRemove = app.Resources.MergedDictionaries
                .Where(d => d.Contains("ThemeName"))
                .ToList();

            foreach (var dict in toRemove)
                app.Resources.MergedDictionaries.Remove(dict);
        }
    }
}

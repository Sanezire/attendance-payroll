using System;
using System.Linq;
using System.Windows;

namespace Attendance_System.Services;

public static class ThemeManager
{
    public const string Dark = "Dark";
    public const string Light = "Light";

    public static string CurrentTheme { get; private set; } = Dark;

    public static bool IsDark => !string.Equals(CurrentTheme, Light, StringComparison.OrdinalIgnoreCase);

    public static event EventHandler? ThemeChanged;

    public static void ApplyTheme(string theme)
    {
        theme = string.Equals(theme, Light, StringComparison.OrdinalIgnoreCase) ? Light : Dark;

        var app = Application.Current;
        if (app == null) return;

        RemoveThemeDictionary(app);
        app.Resources.MergedDictionaries.Insert(0, LoadDictionary(theme));
        CurrentTheme = theme;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void ToggleTheme()
        => ApplyTheme(IsDark ? Light : Dark);

    private static ResourceDictionary LoadDictionary(string theme)
    {
        var path = string.Equals(theme, Light, StringComparison.OrdinalIgnoreCase)
            ? "Themes/LightTheme.xaml"
            : "Themes/DarkTheme.xaml";

        return new ResourceDictionary { Source = new Uri(path, UriKind.Relative) };
    }

    private static void RemoveThemeDictionary(Application app)
    {
        var dictionaries = app.Resources.MergedDictionaries
            .Where(d => d.Contains("ThemeName"))
            .ToList();

        foreach (var dictionary in dictionaries)
        {
            app.Resources.MergedDictionaries.Remove(dictionary);
        }
    }
}

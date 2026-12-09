using System.Windows;
using System.Windows.Media;

namespace Attendance_System;

/// <summary>
/// Gives the borderless pop-up windows rounded corners (no square window outline).
/// The window itself is transparent; its root element is clipped to a rounded rectangle.
/// </summary>
public static class DialogChrome
{
    public const double CornerRadius = 26;

    public static void ApplyRoundedClip(FrameworkElement root)
    {
        void UpdateClip()
        {
            root.Clip = new RectangleGeometry(
                new Rect(0, 0, root.ActualWidth, root.ActualHeight), CornerRadius, CornerRadius);
        }

        root.SizeChanged += (_, _) => UpdateClip();
        UpdateClip();
    }
}

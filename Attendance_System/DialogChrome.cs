using System.Windows;
using System.Windows.Media;

namespace Attendance_System;

/// <summary>
/// Makes the borderless pop-up windows look like a single glass card: the window itself is
/// transparent and its root element is clipped to the card's rounded rectangle, so there is
/// no frame or square outline around the card.
/// </summary>
public static class DialogChrome
{
    public const double CornerRadius = 20;   // matches the glass card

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

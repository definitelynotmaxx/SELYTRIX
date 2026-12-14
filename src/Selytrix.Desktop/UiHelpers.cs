using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Selytrix.Desktop;

/// <summary>Brand palette (spec PART 9.2) and shared UI helpers.</summary>
public static class Ui
{
    public static Color Rgb(byte r, byte g, byte b) => Color.FromArgb(255, r, g, b);

    public static Color Primary => Rgb(0x56, 0xD6, 0xF5);
    public static Color Secondary => Rgb(0x9B, 0x7B, 0xFF);
    public static Color Text => Rgb(0xF3, 0xF7, 0xFC);
    public static Color Muted => Rgb(0x9A, 0xAA, 0xBD);
    public static Color Success => Rgb(0x48, 0xC9, 0x95);
    public static Color Warning => Rgb(0xF3, 0xB8, 0x5B);
    public static Color Critical => Rgb(0xF1, 0x6C, 0x7A);
    public static Color Info => Rgb(0x5C, 0x8D, 0xFF);
    public static Color Border => Rgb(0x28, 0x38, 0x4A);
    public static Color Surface => Rgb(0x12, 0x1C, 0x28);
    public static Color SurfaceElevated => Rgb(0x18, 0x25, 0x36);

    public static SolidColorBrush Brush(Color color) => new(color);
}

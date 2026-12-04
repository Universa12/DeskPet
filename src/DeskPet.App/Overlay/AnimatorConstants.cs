using System.Windows.Media;

namespace DeskPet.App.Overlay;

internal static class AnimatorConstants
{
    public const double NightVeilOpacity = 0.22;

    public const int SleepZFontSize = 12;
    public const int HeartFontSize = 11;
    public const int AskFontSize = 14;

    public const string SleepZGlyph = "z";
    public const string HeartGlyph = "<3";
    public const string AskGlyph = "?";

    public static readonly Color Outline = Color.FromRgb(0x3B, 0x2F, 0x2F);
    public static readonly Color Cheek = Color.FromRgb(0xE8, 0x8B, 0x7A);
    public static readonly Color Heart = Color.FromRgb(0xF2, 0x5A, 0x8A);
    public static readonly Color NightVeil = Color.FromRgb(0x4A, 0x5A, 0x88);

    public static readonly (double X, double Y) SleepZPos = (48, 2);
    public static readonly (double X, double Y) HeartLeft = (8, 0);
    public static readonly (double X, double Y) HeartRight = (46, 6);
    public static readonly (double X, double Y) AskPos = (50, 4);
}

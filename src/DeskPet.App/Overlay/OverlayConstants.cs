using DeskPet.Core.Abstractions;

namespace DeskPet.App.Overlay;

internal static class OverlayConstants
{
    public const double MaxWalkDistanceDip = 96;
    public const double MinWalkDistanceDip = 4;
    public const double MinWindowWidthDip = 96;
    public const double ToastMarqueeEndGraceSeconds = 0.4;
    public const double DefaultMarginX = 24;
    public const double DefaultMarginY = 8;

    public const double WindowWidthPadding = 32;
    public const double WindowHeightPadding = 64;
    public const double BubbleViewportWidth = 84;
    public const double MarqueePixelsPerSecond = 28;
    public const double MarqueeHoldSec = 0.7;
    public const double MarqueeWidthFudge = 6;
    public const double MarqueeEndPadding = 8;
    public static readonly TimeSpan ToastDuration = TimeSpan.FromSeconds(2.5);
    public static readonly TimeSpan ToastMarqueeMinDuration = TimeSpan.FromSeconds(5);
    public const string PixelFontFamily = "Consolas";

    public static readonly TimeSpan HitPollInterval = TimeSpan.FromMilliseconds(50);
    public const byte PetHitAlphaThreshold = 8;
    public const int QuietMinStride = 3;

    public static string PromptLabel(IContentCatalog catalog, string messageKey)
    {

        foreach (var action in catalog.CareActions)
        {
            if (string.Equals(action.MessageKey, messageKey, StringComparison.Ordinal))
                return action.DisplayLabel;
        }

        return "care?";
    }
}

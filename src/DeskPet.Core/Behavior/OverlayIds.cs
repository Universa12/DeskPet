namespace DeskPet.Core.Behavior;

public static class OverlayIds
{
    public const string SleepZ = "sleepZ";
    public const string Hearts = "hearts";
    public const string Ask = "ask";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        SleepZ,
        Hearts,
        Ask
    };
}

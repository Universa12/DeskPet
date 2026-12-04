using DeskPet.Core.Persistence;

namespace DeskPet.Core.Presence;

public static class QuietHours
{
    public static bool IsActive(DateTimeOffset localNow, SettingsSave settings)
    {
        if (!settings.QuietHoursEnabled)
            return false;

        var hour = localNow.Hour;
        var start = ClampHour(settings.QuietHoursStartHour);
        var end = ClampHour(settings.QuietHoursEndHour);

        if (start == end)
            return true;

        if (start < end)
            return hour >= start && hour < end;

        return hour >= start || hour < end;
    }

    public static int ClampHour(int hour) => Math.Clamp(hour, 0, 23);

    public static double ClampOpacity(double opacity) =>
        Math.Clamp(opacity, 0.2, 1.0);
}

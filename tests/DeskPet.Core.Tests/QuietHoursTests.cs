using DeskPet.Core.Persistence;
using DeskPet.Core.Presence;

namespace DeskPet.Core.Tests;

public class QuietHoursTests
{
    private static SettingsSave Hours(int start, int end, bool enabled = true) => new()
    {
        QuietHoursEnabled = enabled,
        QuietHoursStartHour = start,
        QuietHoursEndHour = end
    };

    private static DateTimeOffset AtLocalHour(int hour) =>
        new DateTimeOffset(2026, 8, 2, hour, 30, 0, TimeSpan.FromHours(3));

    [Fact]
    public void Disabled_never_active()
    {
        Assert.False(QuietHours.IsActive(AtLocalHour(23), Hours(22, 8, enabled: false)));
    }

    [Fact]
    public void Overnight_window_covers_night_and_morning()
    {
        var settings = Hours(22, 8);
        Assert.True(QuietHours.IsActive(AtLocalHour(23), settings));
        Assert.True(QuietHours.IsActive(AtLocalHour(3), settings));
        Assert.False(QuietHours.IsActive(AtLocalHour(8), settings));
        Assert.False(QuietHours.IsActive(AtLocalHour(12), settings));
        Assert.True(QuietHours.IsActive(AtLocalHour(22), settings));
    }

    [Fact]
    public void Same_day_window()
    {
        var settings = Hours(9, 17);
        Assert.False(QuietHours.IsActive(AtLocalHour(8), settings));
        Assert.True(QuietHours.IsActive(AtLocalHour(9), settings));
        Assert.True(QuietHours.IsActive(AtLocalHour(16), settings));
        Assert.False(QuietHours.IsActive(AtLocalHour(17), settings));
    }

    [Fact]
    public void Same_start_and_end_means_all_day()
    {
        var settings = Hours(12, 12);
        Assert.True(QuietHours.IsActive(AtLocalHour(0), settings));
        Assert.True(QuietHours.IsActive(AtLocalHour(12), settings));
        Assert.True(QuietHours.IsActive(AtLocalHour(23), settings));
    }
}

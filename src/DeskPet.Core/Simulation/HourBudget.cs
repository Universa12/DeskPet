namespace DeskPet.Core.Simulation;

public static class HourBudget
{
    public static DateTimeOffset Align(DateTimeOffset utc) =>
        new(utc.Year, utc.Month, utc.Day, utc.Hour, 0, 0, TimeSpan.Zero);
}

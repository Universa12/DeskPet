namespace DeskPet.Core.Abstractions;

public interface IPresenceService
{
    DayPhase CurrentPhase(DateTimeOffset localNow);
}

public enum DayPhase
{
    Morning,
    Day,
    Evening,
    Night
}

public enum PowerSignalKind
{
    Sleep,
    Resume,
    Shutdown
}

public readonly record struct PresenceSignal(
    PowerSignalKind Kind,
    DateTimeOffset UtcTimestamp,
    TimeSpan? SleepDuration);

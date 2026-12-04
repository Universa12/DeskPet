using DeskPet.Core.Abstractions;

namespace DeskPet.Core.Presence;

public sealed class PresenceService : IPresenceService
{
    private const int MorningStartHour = 5;
    private const int DayStartHour = 11;
    private const int EveningStartHour = 17;
    private const int NightStartHour = 22;

    public DayPhase CurrentPhase(DateTimeOffset localNow) => PhaseFromHour(localNow.Hour);

    public static DayPhase PhaseFromHour(int hour) => hour switch
    {
        >= MorningStartHour and < DayStartHour => DayPhase.Morning,
        >= DayStartHour and < EveningStartHour => DayPhase.Day,
        >= EveningStartHour and < NightStartHour => DayPhase.Evening,
        _ => DayPhase.Night
    };
}

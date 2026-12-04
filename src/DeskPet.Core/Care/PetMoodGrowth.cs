using DeskPet.Core.Model;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Care;

public sealed class PetMoodGrowth
{
    private DateTimeOffset _lastPetMoodUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _hourlyUtcHour;
    private float _hourlyGained;

    public PetMoodGrowth(DateTimeOffset utcNow)
    {
        _hourlyUtcHour = AlignHour(utcNow);
    }

    public float TryGainFromPet(float currentMood, DateTimeOffset utcNow, out float applied)
    {
        EnsureHour(utcNow);
        applied = 0f;
        if (utcNow - _lastPetMoodUtc < SimConstants.PetMoodCooldown)
            return currentMood;

        applied = Cap(SimConstants.PetMoodBoost);
        if (applied <= 0f)
            return currentMood;

        _lastPetMoodUtc = utcNow;
        _hourlyGained += applied;
        return PetNeedLimits.Clamp(currentMood + applied);
    }

    private float Cap(float requested)
    {
        var room = SimConstants.HourlyPetMoodCap - _hourlyGained;
        if (room <= 0f) return 0f;
        return Math.Min(requested, room);
    }

    private void EnsureHour(DateTimeOffset utcNow)
    {
        var hour = AlignHour(utcNow);
        if (hour == _hourlyUtcHour) return;
        _hourlyUtcHour = hour;
        _hourlyGained = 0f;
    }

    private static DateTimeOffset AlignHour(DateTimeOffset utc) => HourBudget.Align(utc);
}

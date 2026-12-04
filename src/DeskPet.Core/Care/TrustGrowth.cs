using DeskPet.Core.Simulation;

namespace DeskPet.Core.Care;

public sealed class TrustGrowth
{
    private DateTimeOffset _lastPetTrustUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _hourlyUtcHour;
    private float _hourlyGained;

    public TrustGrowth(DateTimeOffset utcNow)
    {
        _hourlyUtcHour = AlignHour(utcNow);
    }

    public float TryGainFromPet(float currentTrust, DateTimeOffset utcNow, out float applied)
    {
        EnsureHour(utcNow);
        applied = 0f;
        if (utcNow - _lastPetTrustUtc < SimConstants.TrustPetCooldown)
            return currentTrust;

        applied = Cap(SimConstants.TrustPerPet);
        if (applied <= 0f)
            return currentTrust;

        _lastPetTrustUtc = utcNow;
        _hourlyGained += applied;
        return currentTrust + applied;
    }

    public float TryGainFromCare(float currentTrust, DateTimeOffset utcNow, out float applied)
    {
        EnsureHour(utcNow);
        applied = Cap(SimConstants.TrustPerCare);
        if (applied <= 0f)
            return currentTrust;

        _hourlyGained += applied;
        return currentTrust + applied;
    }

    private float Cap(float requested)
    {
        var room = SimConstants.HourlyTrustCap - _hourlyGained;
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

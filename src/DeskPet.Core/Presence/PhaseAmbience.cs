using DeskPet.Core.Abstractions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Presence;

public readonly record struct PhaseAmbienceProfile(
    DayPhase Phase,
    float HungerDecayScale,
    float MoodDecayScale,
    string? TransitionBehaviorId,
    string FallbackClipId,
    string ToastKey);

public static class PhaseAmbience
{
    private static readonly PhaseAmbienceProfile[] ByPhase =
    [
        new(DayPhase.Morning, SimConstants.MorningHungerDecayScale, 1f, BehaviorIds.PhaseMorning, ClipIds.Happy, "morning"),
        new(DayPhase.Day, 1f, 1f, TransitionBehaviorId: null, ClipIds.Idle, "day"),
        new(DayPhase.Evening, 1f, SimConstants.EveningMoodDecayScale, BehaviorIds.PhaseEvening, ClipIds.Happy, "evening"),
        new(DayPhase.Night, 1f, 1f, BehaviorIds.PhaseNight, ClipIds.Idle, "night")
    ];

    public static PhaseAmbienceProfile For(DayPhase phase)
    {
        var i = (int)phase;
        if ((uint)i < (uint)ByPhase.Length && ByPhase[i].Phase == phase)
            return ByPhase[i];

        foreach (var row in ByPhase)
        {
            if (row.Phase == phase)
                return row;
        }

        return new PhaseAmbienceProfile(phase, 1f, 1f, null, ClipIds.Idle, phase.ToString().ToLowerInvariant());
    }

    public static float HungerDecayScale(DayPhase phase) => For(phase).HungerDecayScale;

    public static float MoodDecayScale(DayPhase phase) => For(phase).MoodDecayScale;
}

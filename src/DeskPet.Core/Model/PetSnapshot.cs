using DeskPet.Core.Behavior;

namespace DeskPet.Core.Model;

public sealed record PetSnapshot(
    string PetId,
    string DisplayName,
    PetBehaviorRef Behavior,
    PetNeeds Needs,
    Abstractions.DayPhase Phase,
    bool IsSleeping,
    bool DoNotDisturb,
    bool IsQuiet,
    bool SoundEnabled,
    PetPrompt? ActivePrompt,
    string? EquippedCosmeticId,
    IReadOnlyDictionary<string, int> Resources,
    DateTimeOffset LastTickUtc);

public sealed record PetNeeds(
    float Hunger,
    float Mood,
    float Energy,
    float Thirst,
    float Trust);

public sealed record PetPrompt(
    string ActionId,
    int RemainingClicks,
    string MessageKey);

public static class PetNeedLimits
{
    public const float Min = 0f;
    public const float Max = 1f;

    public static float Clamp(float v) => Math.Clamp(v, Min, Max);
}

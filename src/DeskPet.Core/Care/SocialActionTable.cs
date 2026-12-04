using DeskPet.Core.Actions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Care;

public readonly record struct SocialActionEffect(
    string ActionId,
    float MoodDelta,
    string? ReactionId,
    bool ClearAfk,
    bool TrustFromPet,
    bool DismissPrompt);

public static class SocialActionTable
{
    public static readonly SocialActionEffect Pet = new(
        PetActionIds.Pet,
        MoodDelta: SimConstants.PetMoodBoost,
        ReactionId: BehaviorIds.Stroke,
        ClearAfk: true,
        TrustFromPet: true,
        DismissPrompt: false);

    public static readonly SocialActionEffect Dismiss = new(
        PetActionIds.DismissPrompt,
        MoodDelta: 0f,
        ReactionId: null,
        ClearAfk: false,
        TrustFromPet: false,
        DismissPrompt: true);

    private static readonly Dictionary<string, SocialActionEffect> ById =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [PetActionIds.Pet] = Pet,
            [PetActionIds.DismissPrompt] = Dismiss
        };

    public static bool TryGet(string actionId, out SocialActionEffect effect) =>
        ById.TryGetValue(actionId, out effect);
}

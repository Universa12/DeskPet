using DeskPet.Core.Actions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Economy;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Care;

public sealed record CareActionDefinition(
    string Id,
    string MessageKey,
    string DisplayLabel,
    float HungerDelta,
    float MoodDelta,
    float EnergyDelta,
    float ThirstDelta,

    string? ReactionId,
    CareAskRule? Ask,

    IReadOnlyList<WeightedReaction>? ReactionPool = null,

    IReadOnlyDictionary<string, int>? Costs = null,

    bool GrantsCareToken = true,
    bool RequiresAvailableReaction = false);

public readonly record struct WeightedReaction(
    string Id,
    int Weight,
    string? RequiresOwnedItemId = null,
    float HungerBonus = 0f,
    float MoodBonus = 0f,
    float EnergyBonus = 0f,
    float ThirstBonus = 0f);

public readonly record struct CareAskRule(
    NeedAxis Axis,
    float MaxNeedInclusive,
    int Priority,

    int ClickCost);

public enum NeedAxis : byte
{
    Hunger,
    Mood,
    Energy,
    Thirst
}

public static class BuiltInCareActions
{
    public static readonly IReadOnlyList<CareActionDefinition> All =
    [
        new CareActionDefinition(
            PetActionIds.Feed,
            SimConstants.PromptFoodKey,
            DisplayLabel: "Покормить",
            HungerDelta: SimConstants.FeedHungerBoost,
            MoodDelta: 0f,
            EnergyDelta: 0f,
            ThirstDelta: 0f,
            ReactionId: BehaviorIds.Eating,
            Ask: new CareAskRule(NeedAxis.Hunger, SimConstants.PromptHungerThreshold, Priority: 20, SimConstants.PromptClickCost)),
        new CareActionDefinition(
            PetActionIds.Water,
            SimConstants.PromptWaterKey,
            DisplayLabel: "Напоить",
            HungerDelta: 0f,
            MoodDelta: 0f,
            EnergyDelta: SimConstants.WaterEnergyBoost,
            ThirstDelta: SimConstants.WaterThirstBoost,
            ReactionId: BehaviorIds.Drinking,
            Ask: new CareAskRule(NeedAxis.Thirst, SimConstants.PromptThirstThreshold, Priority: 10, SimConstants.PromptClickCost)),
        new CareActionDefinition(
            PetActionIds.Treat,
            MessageKey: SimConstants.PromptTreatKey,
            DisplayLabel: "Угостить",
            HungerDelta: 0f,
            MoodDelta: SimConstants.TreatMoodBoost,
            EnergyDelta: 0f,
            ThirstDelta: 0f,
            ReactionId: BehaviorIds.Happy,
            Ask: null,
            ReactionPool: null,
            Costs: new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                [ResourceIds.Coins] = SimConstants.TreatCoinCost
            },
            GrantsCareToken: false)
    ];
}

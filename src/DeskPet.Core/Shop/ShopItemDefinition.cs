namespace DeskPet.Core.Shop;

public sealed record ShopItemDefinition(
    string Id,
    string DisplayName,
    string Description,
    IReadOnlyDictionary<string, int> Costs,
    string? GrantsCosmeticId,
    string? GrantsBlueprintId,
    IReadOnlyList<string> ReplacesOwnedIds,
    float HungerDecayScale,
    float MoodDecayScale,
    float MoodOnBuy);

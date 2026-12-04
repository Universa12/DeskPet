namespace DeskPet.Core.Shop;

public sealed record CraftRecipeDefinition(
    string Id,
    string DisplayName,
    string Description,
    string? RequiresBlueprintId,
    IReadOnlyDictionary<string, int> ResourceCosts,
    IReadOnlyList<string> ConsumeOwnedIds,
    string? ResultOwnedId,
    string? ResultCosmeticId,
    string? ResultBlueprintId);

public static class CraftRecipeRules
{
    public static bool IsAlreadyProduced(
        this CraftRecipeDefinition recipe,
        IReadOnlySet<string> ownedItems,
        IReadOnlySet<string> unlockedCosmetics,
        IReadOnlySet<string> unlockedBlueprints) =>
        (!string.IsNullOrWhiteSpace(recipe.ResultOwnedId) && ownedItems.Contains(recipe.ResultOwnedId!))
        || (!string.IsNullOrWhiteSpace(recipe.ResultCosmeticId) && unlockedCosmetics.Contains(recipe.ResultCosmeticId!))
        || (!string.IsNullOrWhiteSpace(recipe.ResultBlueprintId) && unlockedBlueprints.Contains(recipe.ResultBlueprintId!));
}

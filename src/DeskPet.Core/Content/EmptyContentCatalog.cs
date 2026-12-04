using DeskPet.Core.Abstractions;
using DeskPet.Core.Care;
using DeskPet.Core.Lore;
using DeskPet.Core.Secrets;
using DeskPet.Core.Shop;

namespace DeskPet.Core.Content;

public sealed class EmptyContentCatalog : IContentCatalog
{
    public static EmptyContentCatalog Instance { get; } = new();

    public IReadOnlyList<SecretDefinition> Secrets { get; } = Array.Empty<SecretDefinition>();
    public IReadOnlyList<Cosmetics.CosmeticDefinition> Cosmetics { get; } = Array.Empty<Cosmetics.CosmeticDefinition>();
    public IReadOnlyList<LoreDefinition> Lore { get; } = Array.Empty<LoreDefinition>();
    public IReadOnlyList<DreamDefinition> Dreams { get; } = Array.Empty<DreamDefinition>();
    public IReadOnlyList<ShopItemDefinition> ShopItems { get; } = Array.Empty<ShopItemDefinition>();
    public IReadOnlyList<CraftRecipeDefinition> CraftRecipes { get; } = Array.Empty<CraftRecipeDefinition>();
    public IReadOnlyList<CareActionDefinition> CareActions => BuiltInCareActions.All;
    public int FrameWidth => 32;
    public int FrameHeight => 32;
    public double PixelScale => 2;
    public double Fps => 11;
    public string SpritesRoot => string.Empty;
    public IReadOnlyCollection<string> AllClipIds { get; } = Array.Empty<string>();
    public IReadOnlyCollection<string> AllBehaviorIds { get; } = Array.Empty<string>();

    public bool TryGetBehavior(string behaviorId, out BehaviorContent behavior)
    {
        behavior = default;
        return false;
    }

    public bool TryGetClip(string clipId, out ClipContent clip)
    {
        clip = default;
        return false;
    }

    public bool TryGetCosmetic(string cosmeticId, out Cosmetics.CosmeticDefinition cosmetic)
    {
        cosmetic = null!;
        return false;
    }

    public bool TryGetLore(string loreId, out LoreDefinition lore)
    {
        lore = null!;
        return false;
    }

    public bool TryGetDream(string dreamId, out DreamDefinition dream)
    {
        dream = null!;
        return false;
    }

    public bool TryGetSecret(string secretId, out SecretDefinition secret)
    {
        secret = null!;
        return false;
    }

    public bool TryGetShopItem(string itemId, out ShopItemDefinition item)
    {
        item = null!;
        return false;
    }

    public bool TryGetCraftRecipe(string recipeId, out CraftRecipeDefinition recipe)
    {
        recipe = null!;
        return false;
    }

    public bool TryGetCareAction(string actionId, out CareActionDefinition action)
    {
        foreach (var candidate in BuiltInCareActions.All)
        {
            if (string.Equals(candidate.Id, actionId, StringComparison.OrdinalIgnoreCase))
            {
                action = candidate;
                return true;
            }
        }

        action = null!;
        return false;
    }
}

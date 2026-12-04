using DeskPet.Core.Abstractions;
using DeskPet.Core.Care;
using DeskPet.Core.Cosmetics;
using DeskPet.Core.Lore;
using DeskPet.Core.Secrets;
using DeskPet.Core.Shop;

namespace DeskPet.Core.Tests;

internal class TestCatalog : IContentCatalog
{
    public virtual IReadOnlyList<SecretDefinition> Secrets => [];
    public virtual IReadOnlyList<CosmeticDefinition> Cosmetics => [];
    public virtual IReadOnlyList<LoreDefinition> Lore => [];
    public virtual IReadOnlyList<DreamDefinition> Dreams => [];
    public virtual IReadOnlyList<ShopItemDefinition> ShopItems => [];
    public virtual IReadOnlyList<CraftRecipeDefinition> CraftRecipes => [];
    public virtual IReadOnlyList<CareActionDefinition> CareActions => BuiltInCareActions.All;

    public virtual int FrameWidth => 32;
    public virtual int FrameHeight => 32;
    public virtual double PixelScale => 2;
    public virtual double Fps => 11;
    public virtual string SpritesRoot => string.Empty;

    public virtual IReadOnlyCollection<string> AllClipIds => [];
    public virtual IReadOnlyCollection<string> AllBehaviorIds => [];

    public virtual bool TryGetBehavior(string id, out BehaviorContent behavior)
    {
        behavior = default;
        return false;
    }

    public virtual bool TryGetClip(string id, out ClipContent clip)
    {
        clip = default;
        return false;
    }

    public bool TryGetCosmetic(string id, out CosmeticDefinition cosmetic) =>
        (cosmetic = Cosmetics.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))!) is not null;

    public bool TryGetLore(string id, out LoreDefinition lore) =>
        (lore = Lore.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))!) is not null;

    public bool TryGetDream(string id, out DreamDefinition dream) =>
        (dream = Dreams.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))!) is not null;

    public bool TryGetSecret(string id, out SecretDefinition secret) =>
        (secret = Secrets.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))!) is not null;

    public bool TryGetShopItem(string id, out ShopItemDefinition item) =>
        (item = ShopItems.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))!) is not null;

    public bool TryGetCraftRecipe(string id, out CraftRecipeDefinition recipe) =>
        (recipe = CraftRecipes.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))!) is not null;

    public bool TryGetCareAction(string id, out CareActionDefinition action) =>
        (action = CareActions.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))!) is not null;
}

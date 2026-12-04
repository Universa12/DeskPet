using DeskPet.Core.Care;
using DeskPet.Core.Cosmetics;
using DeskPet.Core.Lore;
using DeskPet.Core.Persistence;
using DeskPet.Core.Secrets;
using DeskPet.Core.Shop;

namespace DeskPet.Core.Abstractions;

public interface ISaveStore
{
    Task<PetSaveData?> LoadAsync(CancellationToken ct = default);
    Task SaveAsync(PetSaveData data, CancellationToken ct = default);
}

public interface IAppClock
{
    DateTimeOffset UtcNow { get; }
    DateTimeOffset LocalNow { get; }
}

public interface IContentCatalog
{
    IReadOnlyList<SecretDefinition> Secrets { get; }
    IReadOnlyList<CosmeticDefinition> Cosmetics { get; }
    IReadOnlyList<LoreDefinition> Lore { get; }
    IReadOnlyList<DreamDefinition> Dreams { get; }
    IReadOnlyList<ShopItemDefinition> ShopItems { get; }
    IReadOnlyList<CraftRecipeDefinition> CraftRecipes { get; }
    IReadOnlyList<CareActionDefinition> CareActions { get; }

    int FrameWidth { get; }
    int FrameHeight { get; }
    double PixelScale { get; }
    double Fps { get; }
    string SpritesRoot { get; }

    bool TryGetBehavior(string behaviorId, out BehaviorContent behavior);
    bool TryGetClip(string clipId, out ClipContent clip);
    bool TryGetCosmetic(string cosmeticId, out CosmeticDefinition cosmetic);
    bool TryGetLore(string loreId, out LoreDefinition lore);
    bool TryGetDream(string dreamId, out DreamDefinition dream);
    bool TryGetSecret(string secretId, out SecretDefinition secret);
    bool TryGetShopItem(string itemId, out ShopItemDefinition item);
    bool TryGetCraftRecipe(string recipeId, out CraftRecipeDefinition recipe);
    bool TryGetCareAction(string actionId, out CareActionDefinition action);
    IReadOnlyCollection<string> AllClipIds { get; }
    IReadOnlyCollection<string> AllBehaviorIds { get; }
}

public readonly record struct BehaviorContent(
    string Id,
    string ClipId,
    int Priority,
    TimeSpan? Duration,
    int Stride,
    string? Overlay);

public readonly record struct ClipContent(
    string Id,
    string Folder,
    bool Loop,
    int Stride,
    string? Overlay,
    int FrameCount = 0);

public interface ISaveMigrator
{
    PetSaveData Migrate(PetSaveData data);
}

public interface IAutostartService
{
    bool IsEnabled();
    void SetEnabled(bool enabled);
}

public interface ISoundService
{
    void Play(string cueId);
}

public static class SoundCueIds
{
    public const string Wake = "wake";
    public const string Care = "care";
    public const string Secret = "secret";
    public const string Cosmetic = "cosmetic";
    public const string Phase = "phase";
    public const string Shop = "shop";
}

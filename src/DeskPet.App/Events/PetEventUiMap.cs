using DeskPet.App.Overlay;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Events;
using DeskPet.Core.Simulation;

namespace DeskPet.App.Events;

internal static class PetEventUiMap
{
    private static readonly Dictionary<string, string> ReactionToasts =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [SimConstants.ReactionMissedYou] = "missed you",
            [SimConstants.ReactionRested] = "rested"
        };

    private static readonly Dictionary<Type, string> Cues = new()
    {
        [typeof(PetWokeFromSleep)] = SoundCueIds.Wake,
        [typeof(PetAskedForCare)] = SoundCueIds.Care,
        [typeof(PetTrustChanged)] = SoundCueIds.Care,
        [typeof(SecretUnlocked)] = SoundCueIds.Secret,
        [typeof(LoreUnlocked)] = SoundCueIds.Secret,
        [typeof(DreamUnlocked)] = SoundCueIds.Wake,
        [typeof(CosmeticUnlocked)] = SoundCueIds.Cosmetic,
        [typeof(ItemPurchased)] = SoundCueIds.Shop,
        [typeof(ItemCrafted)] = SoundCueIds.Shop,
        [typeof(PetPhaseChanged)] = SoundCueIds.Phase
    };

    private static readonly Dictionary<Type, Func<IContentCatalog, IPetEvent, string?>> Toasts = new()
    {
        [typeof(SecretUnlocked)] = (c, e) =>
        {
            var x = (SecretUnlocked)e;
            return $"secret: {(c.TryGetSecret(x.SecretId, out var s) ? s.DisplayName : x.SecretId)}";
        },
        [typeof(LoreUnlocked)] = (c, e) =>
        {
            var x = (LoreUnlocked)e;
            return $"lore: {(c.TryGetLore(x.LoreId, out var l) ? l.Title : x.LoreId)}";
        },
        [typeof(DreamUnlocked)] = (c, e) =>
        {
            var x = (DreamUnlocked)e;
            return $"dream: {(c.TryGetDream(x.DreamId, out var d) ? d.Title : x.DreamId)}";
        },
        [typeof(CosmeticUnlocked)] = (c, e) => $"cosmetic: {CosmeticName(c, ((CosmeticUnlocked)e).CosmeticId)}",
        [typeof(ResourceGained)] = (_, e) =>
        {
            var r = (ResourceGained)e;
            return $"+{r.Amount} {r.ResourceId}";
        },
        [typeof(ResourceSpent)] = (_, e) =>
        {
            var r = (ResourceSpent)e;
            return $"-{r.Amount} {r.ResourceId}";
        },
        [typeof(ItemPurchased)] = (_, e) => $"bought: {((ItemPurchased)e).ItemId}",
        [typeof(ItemCrafted)] = (_, e) => $"crafted: {((ItemCrafted)e).RecipeId}",
        [typeof(BlueprintUnlocked)] = (_, e) => $"blueprint: {((BlueprintUnlocked)e).BlueprintId}",
        [typeof(CosmeticEquipped)] = (c, e) =>
        {
            var id = ((CosmeticEquipped)e).CosmeticId;
            return id is null ? "unequipped" : $"equip: {CosmeticName(c, id)}";
        },
        [typeof(PetWokeFromSleep)] = (_, e) => ReactionToast(((PetWokeFromSleep)e).ReactionKey),
        [typeof(PetLeftAfk)] = (_, e) =>
            ((PetLeftAfk)e).ReactionKey is { } key ? ReactionToast(key) : null,
        [typeof(PetAskedForCare)] = (c, e) => OverlayConstants.PromptLabel(c, ((PetAskedForCare)e).MessageKey),
        [typeof(PetEnteredAfk)] = (_, _) => "afk…",
        [typeof(PetPhaseChanged)] = (_, e) => ((PetPhaseChanged)e).ToastKey
    };

    private static readonly Dictionary<Type, Func<IPetEvent, string>> Details = new()
    {
        [typeof(SecretUnlocked)] = e => ((SecretUnlocked)e).SecretId,
        [typeof(LoreUnlocked)] = e => ((LoreUnlocked)e).LoreId,
        [typeof(DreamUnlocked)] = e => ((DreamUnlocked)e).DreamId,
        [typeof(CosmeticUnlocked)] = e => ((CosmeticUnlocked)e).CosmeticId,
        [typeof(ResourceGained)] = e =>
        {
            var r = (ResourceGained)e;
            return $"{r.ResourceId}+{r.Amount}";
        },
        [typeof(ResourceSpent)] = e =>
        {
            var r = (ResourceSpent)e;
            return $"{r.ResourceId}-{r.Amount}";
        },
        [typeof(ItemPurchased)] = e => ((ItemPurchased)e).ItemId,
        [typeof(ItemCrafted)] = e => ((ItemCrafted)e).RecipeId,
        [typeof(BlueprintUnlocked)] = e => ((BlueprintUnlocked)e).BlueprintId,
        [typeof(CosmeticEquipped)] = e => ((CosmeticEquipped)e).CosmeticId ?? "none",
        [typeof(PetWokeFromSleep)] = e =>
        {
            var w = (PetWokeFromSleep)e;
            return $"{w.ReactionKey} slept={w.Slept.TotalHours:0.#}h";
        },
        [typeof(PetAskedForCare)] = e => ((PetAskedForCare)e).ActionId,
        [typeof(PetPromptDismissed)] = e => ((PetPromptDismissed)e).ActionId,
        [typeof(PetEnteredAfk)] = e => $"idle={((PetEnteredAfk)e).Idle.TotalMinutes:0.#}m",
        [typeof(PetLeftAfk)] = e =>
        {
            var left = (PetLeftAfk)e;
            return $"idle={left.Idle.TotalMinutes:0.#}m key={left.ReactionKey}";
        },
        [typeof(PetPhaseChanged)] = e => ((PetPhaseChanged)e).Phase.ToString(),
        [typeof(PetTrustChanged)] = e =>
        {
            var t = (PetTrustChanged)e;
            return $"{t.OldTrust:0.###}->{t.NewTrust:0.###}";
        }
    };

    public static string? Cue(IPetEvent e) =>
        Cues.TryGetValue(e.GetType(), out var cue) ? cue : null;

    public static string? Toast(IContentCatalog catalog, IPetEvent e) =>
        Toasts.TryGetValue(e.GetType(), out var fmt) ? fmt(catalog, e) : null;

    public static string Detail(IPetEvent e) =>
        Details.TryGetValue(e.GetType(), out var fmt) ? fmt(e) : e.UtcTimestamp.ToString("O");

    private static string ReactionToast(string reactionKey) =>
        ReactionToasts.TryGetValue(reactionKey, out var toast) ? toast : reactionKey;

    private static string CosmeticName(IContentCatalog catalog, string id) =>
        catalog.TryGetCosmetic(id, out var cosmetic) ? cosmetic.DisplayName : id;
}

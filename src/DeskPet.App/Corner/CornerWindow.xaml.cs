using System.Windows;
using DeskPet.App.Windows;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Actions;
using DeskPet.Core.Economy;
using DeskPet.Core.Shop;

namespace DeskPet.App.Corner;

public partial class CornerWindow : Window
{
    private readonly IPetSession _session;
    private readonly IContentCatalog _catalog;

    public CornerWindow(IPetSession session, IContentCatalog catalog)
    {
        _session = session;
        _catalog = catalog;
        InitializeComponent();
        UtilityWindowChrome.AttachHideOnClose(this, Reload);
    }

    public void ShowCorner() => UtilityWindowChrome.ShowOrReload(this, Reload);

    private void Reload()
    {
        var progress = _session.CaptureSave().Progress;
        var resources = progress.Resources;
        ResourcesLabel.Text =
            $"{ResourceIds.Coins} {ResourceLedger.Get(resources, ResourceIds.Coins)} · " +
            $"{ResourceIds.Care} {ResourceLedger.Get(resources, ResourceIds.Care)} · " +
            $"{ResourceIds.Dreams} {ResourceLedger.Get(resources, ResourceIds.Dreams)}";

        var owned = new HashSet<string>(progress.OwnedItemIds, StringComparer.OrdinalIgnoreCase);
        var blueprints = new HashSet<string>(progress.UnlockedBlueprintIds, StringComparer.OrdinalIgnoreCase);
        var unlockedCosmetics = new HashSet<string>(progress.UnlockedCosmeticIds, StringComparer.OrdinalIgnoreCase);
        var equipped = progress.EquippedCosmeticId;

        var snapshot = _session.Snapshot;
        CareList.ItemsSource = _catalog.CareActions
            .Where(action => action.Ask is null)
            .Select(action =>
            {
                var costs = action.Costs;
                var priced = costs is { Count: > 0 };
                var silent = action.RequiresAvailableReaction && (snapshot.IsQuiet || snapshot.IsSleeping);
                var canAct = !silent && (!priced || ResourceLedger.CanAfford(resources, costs!));
                var meta = silent ? "Available when the cat is awake and not quiet"
                    : priced ? ResourceLedger.FormatCosts(costs!) : "free";
                return new CornerRowVm(
                    action.DisplayLabel,
                    string.Empty,
                    meta,
                    priced ? "Give" : "Do",
                    canAct,
                    action.Id);
            })
            .OrderByDescending(r => r.CanAct)
            .ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        ShopList.ItemsSource = _catalog.ShopItems
            .Select(item =>
            {
                var have = owned.Contains(item.Id);
                var canBuy = !have && ResourceLedger.CanAfford(resources, item.Costs);
                return (
                    Have: have,
                    Row: new CornerRowVm(
                        item.DisplayName,
                        item.Description,
                        ResourceLedger.FormatCosts(item.Costs) + (have ? " · owned" : ""),
                        have ? "Owned" : "Buy",
                        canBuy,
                        PetActionIds.Buy(item.Id)));
            })
            .OrderBy(x => x.Have)
            .ThenBy(x => x.Row.Title, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Row)
            .ToList();

        CraftList.ItemsSource = _catalog.CraftRecipes
            .Select(recipe =>
            {
                var locked = !string.IsNullOrWhiteSpace(recipe.RequiresBlueprintId) &&
                             !blueprints.Contains(recipe.RequiresBlueprintId!);
                var already = recipe.IsAlreadyProduced(owned, unlockedCosmetics, blueprints);
                var missingParts = recipe.ConsumeOwnedIds.Any(id => !owned.Contains(id));
                var canCraft = !locked && !already && !missingParts &&
                               ResourceLedger.CanAfford(resources, recipe.ResourceCosts);
                var meta = locked
                    ? "needs blueprint"
                    : ResourceLedger.FormatCosts(recipe.ResourceCosts) + FormatConsume(recipe) + (already ? " · done" : "");
                return (
                    Already: already,
                    Row: new CornerRowVm(
                        recipe.DisplayName,
                        recipe.Description,
                        meta,
                        locked ? "Locked" : already ? "Done" : "Craft",
                        canCraft,
                        PetActionIds.Craft(recipe.Id)));
            })
            .OrderBy(x => x.Already)
            .ThenBy(x => x.Row.Title, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Row)
            .ToList();

        CosmeticsList.ItemsSource = _catalog.Cosmetics
            .Select(cosmetic =>
            {
                var unlocked = unlockedCosmetics.Contains(cosmetic.Id);
                var isEquipped = string.Equals(equipped, cosmetic.Id, StringComparison.OrdinalIgnoreCase);
                var (label, canAct, actionId) = !unlocked
                    ? ("—", false, string.Empty)
                    : isEquipped
                        ? ("Unequip", true, PetActionIds.Unequip)
                        : ("Equip", true, PetActionIds.Equip(cosmetic.Id));
                return (
                    Equipped: isEquipped,
                    Row: new CornerRowVm(
                        cosmetic.DisplayName,
                        string.Empty,
                        unlocked
                            ? (isEquipped ? "equipped" : "unlocked")
                            : cosmetic.MinTrust is { } min
                                ? $"trust ≥ {min:0.##}"
                                : "shop / craft",
                        label,
                        canAct,
                        actionId));
            })
            .OrderByDescending(x => x.Equipped)
            .ThenBy(x => x.Row.Title, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Row)
            .ToList();

        var collection = new List<CollectionRowVm>();
        foreach (var itemId in owned.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            var title = _catalog.TryGetShopItem(itemId, out var item) ? item.DisplayName : itemId;
            collection.Add(new CollectionRowVm("Item", title, "owned"));
        }

        foreach (var cosmetic in _catalog.Cosmetics.OrderBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase))
        {
            var have = unlockedCosmetics.Contains(cosmetic.Id);
            var isEquipped = string.Equals(equipped, cosmetic.Id, StringComparison.OrdinalIgnoreCase);
            collection.Add(new CollectionRowVm(
                "Cosmetic",
                have ? cosmetic.DisplayName : "???",
                have
                    ? (isEquipped ? "unlocked · equipped" : "unlocked")
                    : "locked"));
        }

        CollectionList.ItemsSource = collection;
        CollectionSummary.Text =
            $"items {owned.Count}/{_catalog.ShopItems.Count} · " +
            $"cosmetics {unlockedCosmetics.Count}/{_catalog.Cosmetics.Count} · " +
            $"blueprints {blueprints.Count}";
    }

    private void OnActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: string actionId } ||
            string.IsNullOrWhiteSpace(actionId))
            return;

        _session.Interact(actionId);
        Reload();
    }

    private static string FormatConsume(CraftRecipeDefinition recipe) =>
        recipe.ConsumeOwnedIds.Count == 0
            ? ""
            : " · needs " + string.Join(", ", recipe.ConsumeOwnedIds);

    private sealed record CornerRowVm(
        string Title,
        string Body,
        string Meta,
        string ActionLabel,
        bool CanAct,
        string ActionId);

    private sealed record CollectionRowVm(string KindLabel, string Title, string Meta);
}

using DeskPet.Core.Abstractions;
using DeskPet.Core.Events;
using DeskPet.Core.Model;
using DeskPet.Core.Persistence;
using DeskPet.Core.Shop;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Economy;

public sealed class PetEconomy
{
    private readonly IContentCatalog _content;
    private readonly Dictionary<string, int> _resources = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _ownedItems = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _unlockedBlueprints = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _unlockedCosmetics = new(StringComparer.OrdinalIgnoreCase);
    private string? _equippedCosmeticId;
    private DateTimeOffset _hourlyBudgetUtcHour;
    private double _hourlyResourceGained;
    private double _resourceFractional;
    private IReadOnlyDictionary<string, int>? _resourcesView;

    public PetEconomy(IContentCatalog content)
    {
        _content = content;
    }

    public string? EquippedCosmeticId => _equippedCosmeticId;

    public bool IsCosmeticUnlocked(string cosmeticId) => _unlockedCosmetics.Contains(cosmeticId);

    public bool OwnsItem(string itemId) =>
        !string.IsNullOrWhiteSpace(itemId) && _ownedItems.Contains(itemId);

    public void LoadFrom(ProgressSave progress, DateTimeOffset utcNow)
    {
        _hourlyBudgetUtcHour = HourBudget.Align(progress.HourlyBudgetUtcHour == default
            ? utcNow
            : progress.HourlyBudgetUtcHour);
        _hourlyResourceGained = progress.HourlyResourceBudgetUsed;
        _resourceFractional = 0;

        _unlockedCosmetics.Clear();
        foreach (var id in progress.UnlockedCosmeticIds)
            _unlockedCosmetics.Add(id);
        _ownedItems.Clear();
        foreach (var id in progress.OwnedItemIds)
            _ownedItems.Add(id);
        _unlockedBlueprints.Clear();
        foreach (var id in progress.UnlockedBlueprintIds)
            _unlockedBlueprints.Add(id);
        _resources.Clear();
        foreach (var (key, value) in progress.Resources)
            _resources[key] = value;
        _resourcesView = null;
        _equippedCosmeticId = progress.EquippedCosmeticId;
    }

    public ProgressSave CaptureProgress(ProgressSave progress) => progress with
    {
        HourlyResourceBudgetUsed = _hourlyResourceGained,
        UnlockedCosmeticIds = SortedIds(_unlockedCosmetics),
        OwnedItemIds = SortedIds(_ownedItems),
        UnlockedBlueprintIds = SortedIds(_unlockedBlueprints),
        Resources = ResourceLedger.Copy(_resources),
        EquippedCosmeticId = _equippedCosmeticId
    };

    public void EnsureHour(DateTimeOffset utcNow)
    {
        var hour = HourBudget.Align(utcNow);
        if (hour == _hourlyBudgetUtcHour) return;

        _hourlyBudgetUtcHour = hour;
        _hourlyResourceGained = 0;
        _resourceFractional = 0;
    }

    public IReadOnlyDictionary<string, int> SnapshotResources() =>
        _resourcesView ??= ResourceLedger.Copy(_resources);

    public (float HungerScale, float MoodScale) DecayScales() =>
        OwnedItemEffects.Scales(_ownedItems, _content);

    public void GainResource(string resourceId, int amount, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        if (amount <= 0 || string.IsNullOrWhiteSpace(resourceId)) return;
        ResourceLedger.Gain(_resources, resourceId, amount);
        _resourcesView = null;
        PetEventLog.Add(ref events, new ResourceGained(resourceId, amount, utcNow));
    }

    public bool TrySpend(
        IReadOnlyDictionary<string, int> costs,
        DateTimeOffset utcNow,
        ref List<IPetEvent>? events)
    {
        if (costs.Count == 0) return true;
        if (!ResourceLedger.TrySpend(_resources, costs))
            return false;

        _resourcesView = null;
        AddSpentEvents(costs, utcNow, ref events);
        return true;
    }

    public void ApplyCoinDrip(ActivitySample activity, float trust, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        if (activity.Clicks == 0 && activity.Keys == 0) return;

        var trustMult = 1f + Math.Clamp(trust, 0f, 1f) * SimConstants.TrustCoinDropBonus;
        var raw = (activity.Clicks * SimConstants.CoinsPerClick
                   + activity.Keys * SimConstants.CoinsPerKey) * trustMult;
        var room = Math.Max(0, SimConstants.HourlyCoinCap - (float)_hourlyResourceGained);
        var gained = Math.Min(raw, room);
        if (gained <= 0) return;

        _hourlyResourceGained += gained;
        _resourceFractional += gained;
        var whole = (int)_resourceFractional;
        if (whole <= 0) return;

        _resourceFractional -= whole;
        GainResource(ResourceIds.Coins, whole, utcNow, ref events);
    }

    public bool TryBuyShopItem(string itemId, ref PetNeeds needs, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        if (!_content.TryGetShopItem(itemId, out var item))
            return false;
        if (_ownedItems.Contains(item.Id))
            return false;
        if (!ResourceLedger.TrySpend(_resources, item.Costs))
            return false;

        _resourcesView = null;
        AddSpentEvents(item.Costs, utcNow, ref events);

        OwnItem(item.Id);

        if (item.MoodOnBuy != 0)
            needs = needs with { Mood = Clamp(needs.Mood + item.MoodOnBuy) };

        if (!string.IsNullOrWhiteSpace(item.GrantsCosmeticId))
            UnlockCosmetic(item.GrantsCosmeticId, utcNow, ref events);
        if (!string.IsNullOrWhiteSpace(item.GrantsBlueprintId))
            UnlockBlueprint(item.GrantsBlueprintId, utcNow, ref events);

        PetEventLog.Add(ref events, new ItemPurchased(item.Id, utcNow));
        return true;
    }

    public bool TryCraft(string recipeId, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        if (!_content.TryGetCraftRecipe(recipeId, out var recipe))
            return false;

        if (!string.IsNullOrWhiteSpace(recipe.RequiresBlueprintId) &&
            !_unlockedBlueprints.Contains(recipe.RequiresBlueprintId))
            return false;

        foreach (var ownedId in recipe.ConsumeOwnedIds)
        {
            if (!_ownedItems.Contains(ownedId))
                return false;
        }

        if (recipe.IsAlreadyProduced(_ownedItems, _unlockedCosmetics, _unlockedBlueprints))
            return false;

        if (!ResourceLedger.TrySpend(_resources, recipe.ResourceCosts))
            return false;

        _resourcesView = null;
        AddSpentEvents(recipe.ResourceCosts, utcNow, ref events);

        foreach (var ownedId in recipe.ConsumeOwnedIds)
            _ownedItems.Remove(ownedId);

        if (!string.IsNullOrWhiteSpace(recipe.ResultOwnedId))
            OwnItem(recipe.ResultOwnedId);

        if (!string.IsNullOrWhiteSpace(recipe.ResultCosmeticId))
            UnlockCosmetic(recipe.ResultCosmeticId, utcNow, ref events);
        if (!string.IsNullOrWhiteSpace(recipe.ResultBlueprintId))
            UnlockBlueprint(recipe.ResultBlueprintId, utcNow, ref events);

        PetEventLog.Add(ref events, new ItemCrafted(recipe.Id, recipe.ResultOwnedId, utcNow));
        return true;
    }

    public void EquipCosmetic(string? cosmeticId, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        var next = string.IsNullOrWhiteSpace(cosmeticId) ? null : cosmeticId;
        if (string.Equals(_equippedCosmeticId, next, StringComparison.OrdinalIgnoreCase))
            return;

        _equippedCosmeticId = next;
        PetEventLog.Add(ref events, new CosmeticEquipped(next, utcNow));
    }

    public void UnlockCosmetic(string cosmeticId, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        if (!_unlockedCosmetics.Add(cosmeticId))
            return;

        if (string.IsNullOrWhiteSpace(_equippedCosmeticId))
            _equippedCosmeticId = cosmeticId;

        PetEventLog.Add(ref events, new CosmeticUnlocked(cosmeticId, utcNow));
    }

    public void UnlockBlueprint(string blueprintId, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        if (!_unlockedBlueprints.Add(blueprintId))
            return;

        PetEventLog.Add(ref events, new BlueprintUnlocked(blueprintId, utcNow));
    }

    public void TryUnlockCosmetics(float trust, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        foreach (var cosmetic in _content.Cosmetics)
        {
            if (cosmetic.MinTrust is not { } minTrust) continue;
            if (trust < minTrust) continue;
            UnlockCosmetic(cosmetic.Id, utcNow, ref events);
        }
    }

    private void OwnItem(string itemId)
    {
        if (_content.TryGetShopItem(itemId, out var def))
        {
            foreach (var id in def.ReplacesOwnedIds)
                _ownedItems.Remove(id);
        }

        _ownedItems.Add(itemId);
    }

    private static void AddSpentEvents(
        IReadOnlyDictionary<string, int> costs,
        DateTimeOffset utcNow,
        ref List<IPetEvent>? events)
    {
        foreach (var (resId, cost) in costs)
        {
            if (cost > 0)
                PetEventLog.Add(ref events, new ResourceSpent(resId, cost, utcNow));
        }
    }

    private static List<string> SortedIds(HashSet<string> source) =>
        source.OrderBy(x => x, StringComparer.Ordinal).ToList();

    private static float Clamp(float v) => PetNeedLimits.Clamp(v);
}

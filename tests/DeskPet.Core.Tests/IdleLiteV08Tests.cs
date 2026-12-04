using DeskPet.Core.Abstractions;
using DeskPet.Core.Actions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Cosmetics;
using DeskPet.Core.Economy;
using DeskPet.Core.Events;
using DeskPet.Core.Lore;
using DeskPet.Core.Persistence;
using DeskPet.Core.Shop;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Tests;

public class IdleLiteV08Tests
{
    private sealed class FakeClock : IAppClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.Parse("2026-08-02T12:00:00Z");
        public DateTimeOffset LocalNow => UtcNow;
    }

    private sealed class EconomyCatalog : TestCatalog
    {
        public override IReadOnlyList<CosmeticDefinition> Cosmetics { get; } =
        [
            new("cosmetic.cap.pixel", "Pixel cap", null),
            new("cosmetic.collar.red", "Red collar", 0.25f),
            new("cosmetic.scarf.craft", "Crafted scarf", null)
        ];
        public override IReadOnlyList<DreamDefinition> Dreams { get; } =
        [
            new("dream.test.short", "Short", "a short dream", 0.5),
            new("dream.test.long", "Long", "a long dream", 4)
        ];
        public override IReadOnlyList<ShopItemDefinition> ShopItems { get; } =
        [
            Item("item.bowl.wood", 5, blueprint: "bp.bowl.upgrade", hunger: 0.9f, moodOnBuy: 0.05f),
            Item("item.bowl.ceramic", 15, replaces: ["item.bowl.wood"], hunger: 0.8f, moodDecay: 0.95f, moodOnBuy: 0.06f),
            Item("item.toy.mouse", 10, cosmetic: "cosmetic.cap.pixel", moodDecay: 0.9f, moodOnBuy: 0.02f)
        ];
        public override IReadOnlyList<CraftRecipeDefinition> CraftRecipes { get; } =
        [
            new(
                "recipe.bowl.upgrade",
                "Upgrade",
                "up",
                "bp.bowl.upgrade",
                Dict(ResourceIds.Coins, 8),
                ["item.bowl.wood"],
                "item.bowl.ceramic",
                null,
                null),
            new(
                "recipe.scarf",
                "Scarf",
                "c",
                null,
                Dict(ResourceIds.Care, 1),
                [],
                null,
                "cosmetic.scarf.craft",
                null)
        ];

        private static Dictionary<string, int> Dict(string id, int amount) =>
            new(StringComparer.OrdinalIgnoreCase) { [id] = amount };

        private static ShopItemDefinition Item(
            string id,
            int coins,
            string? cosmetic = null,
            string? blueprint = null,
            string[]? replaces = null,
            float hunger = 1f,
            float moodDecay = 1f,
            float moodOnBuy = 0f) =>
            new(
                id,
                id,
                id,
                Dict(ResourceIds.Coins, coins),
                cosmetic,
                blueprint,
                replaces ?? [],
                hunger,
                moodDecay,
                moodOnBuy);
    }

    private static (PetSimulation Sim, FakeClock Clock) Create(
        Dictionary<string, int>? resources = null,
        float trust = 0.5f,
        Func<double>? unitRandom = null)
    {
        var clock = new FakeClock();
        var sim = new PetSimulation(clock, new EconomyCatalog(), unitRandom: unitRandom);
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = 0.7f, Mood = 0.7f, Energy = 0.5f, Trust = trust },
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow },
            Progress = new ProgressSave
            {
                Resources = resources is null
                    ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, int>(resources, StringComparer.OrdinalIgnoreCase)
            }
        });
        return (sim, clock);
    }

    [Fact]
    public void Buy_shop_item_spends_coins_and_grants_blueprint()
    {
        var (sim, _) = Create(new Dictionary<string, int> { [ResourceIds.Coins] = 10 });
        var events = sim.Interact(PetActionIds.Buy("item.bowl.wood"));

        Assert.Contains(events, e => e is ItemPurchased);
        Assert.Contains(events, e => e is BlueprintUnlocked);
        Assert.Contains(events, e => e is ResourceSpent);
        var save = sim.CaptureSave().Progress;
        Assert.Contains("item.bowl.wood", save.OwnedItemIds);
        Assert.Contains("bp.bowl.upgrade", save.UnlockedBlueprintIds);
        Assert.Equal(5, save.Resources[ResourceIds.Coins]);
    }

    [Fact]
    public void Buy_fails_when_cannot_afford()
    {
        var (sim, _) = Create(new Dictionary<string, int> { [ResourceIds.Coins] = 2 });
        var events = sim.Interact(PetActionIds.Buy("item.bowl.wood"));
        Assert.Empty(events);
        Assert.Empty(sim.CaptureSave().Progress.OwnedItemIds);
    }

    [Fact]
    public void Craft_upgrades_bowl_when_blueprint_and_parts_ready()
    {
        var (sim, _) = Create(new Dictionary<string, int> { [ResourceIds.Coins] = 20 });
        sim.Interact(PetActionIds.Buy("item.bowl.wood"));
        var events = sim.Interact(PetActionIds.Craft("recipe.bowl.upgrade"));

        Assert.Contains(events, e => e is ItemCrafted);
        var save = sim.CaptureSave().Progress;
        Assert.DoesNotContain("item.bowl.wood", save.OwnedItemIds);
        Assert.Contains("item.bowl.ceramic", save.OwnedItemIds);
        Assert.Equal(7, save.Resources[ResourceIds.Coins]);
    }

    [Fact]
    public void Craft_cosmetic_only_is_one_shot()
    {
        var (sim, _) = Create(new Dictionary<string, int> { [ResourceIds.Care] = 3 });
        var first = sim.Interact(PetActionIds.Craft("recipe.scarf"));
        Assert.Contains(first, e => e is ItemCrafted);
        Assert.Contains("cosmetic.scarf.craft", sim.CaptureSave().Progress.UnlockedCosmeticIds);

        var second = sim.Interact(PetActionIds.Craft("recipe.scarf"));
        Assert.Empty(second);
        Assert.Equal(2, sim.CaptureSave().Progress.Resources[ResourceIds.Care]);
    }

    [Fact]
    public void Buy_ceramic_replaces_wood_bowl()
    {
        var (sim, _) = Create(new Dictionary<string, int> { [ResourceIds.Coins] = 30 });
        sim.Interact(PetActionIds.Buy("item.bowl.wood"));
        sim.Interact(PetActionIds.Buy("item.bowl.ceramic"));
        var owned = sim.CaptureSave().Progress.OwnedItemIds;
        Assert.DoesNotContain("item.bowl.wood", owned);
        Assert.Contains("item.bowl.ceramic", owned);
    }

    [Fact]
    public void Care_grants_care_tokens()
    {
        var (sim, _) = Create();
        var events = sim.Interact(PetActionIds.Feed);
        Assert.Contains(events, e => e is ResourceGained g && g.ResourceId == ResourceIds.Care);
        Assert.Equal(1, sim.CaptureSave().Progress.Resources[ResourceIds.Care]);
    }

    [Fact]
    public void Treat_spends_coins_boosts_mood_without_care_token()
    {
        var (sim, _) = Create(new Dictionary<string, int> { [ResourceIds.Coins] = 100 });
        var before = sim.Snapshot.Needs.Mood;
        var events = sim.Interact(PetActionIds.Treat);

        Assert.Contains(events, e => e is ResourceSpent s && s.ResourceId == ResourceIds.Coins && s.Amount == SimConstants.TreatCoinCost);
        Assert.DoesNotContain(events, e => e is ResourceGained g && g.ResourceId == ResourceIds.Care);
        Assert.Equal(100 - SimConstants.TreatCoinCost, sim.CaptureSave().Progress.Resources[ResourceIds.Coins]);
        Assert.InRange(sim.Snapshot.Needs.Mood - before, SimConstants.TreatMoodBoost - 0.001f, SimConstants.TreatMoodBoost + 0.001f);
        Assert.Equal(BehaviorIds.Happy, sim.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Treat_fails_without_coins()
    {
        var (sim, _) = Create(new Dictionary<string, int> { [ResourceIds.Coins] = 5 });
        var mood = sim.Snapshot.Needs.Mood;
        Assert.Empty(sim.Interact(PetActionIds.Treat));
        Assert.Equal(5, sim.CaptureSave().Progress.Resources[ResourceIds.Coins]);
        Assert.Equal(mood, sim.Snapshot.Needs.Mood);
    }

    [Fact]
    public void Activity_drops_coins_faster_with_higher_trust()
    {
        var low = Create(trust: 0.1f);
        var high = Create(trust: 1.0f);

        var sample = new ActivitySample(20, 20, false, TimeSpan.Zero);
        for (var i = 0; i < 3; i++)
        {
            low.Sim.Tick(new SimTickContext(
                low.Clock.UtcNow, low.Clock.LocalNow, TimeSpan.FromSeconds(2), sample, false));
            high.Sim.Tick(new SimTickContext(
                high.Clock.UtcNow, high.Clock.LocalNow, TimeSpan.FromSeconds(2), sample, false));
        }

        var lowCoins = low.Sim.CaptureSave().Progress.Resources.GetValueOrDefault(ResourceIds.Coins);
        var highCoins = high.Sim.CaptureSave().Progress.Resources.GetValueOrDefault(ResourceIds.Coins);
        Assert.True(highCoins > lowCoins, $"expected high ({highCoins}) > low ({lowCoins})");
    }

    [Fact]
    public void Equip_cosmetic_updates_snapshot()
    {
        var (sim, clock) = Create(trust: 0.3f);
        sim.Tick(new SimTickContext(
            clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(2), default, false));
        Assert.Contains("cosmetic.collar.red", sim.CaptureSave().Progress.UnlockedCosmeticIds);

        sim.Interact(PetActionIds.Unequip);
        var events = sim.Interact(PetActionIds.Equip("cosmetic.collar.red"));
        Assert.Contains(events, e => e is CosmeticEquipped);
        Assert.Equal("cosmetic.collar.red", sim.Snapshot.EquippedCosmeticId);
    }

    [Fact]
    public void Shop_only_cosmetic_does_not_unlock_from_trust()
    {
        var (sim, clock) = Create(trust: 1f);
        sim.Tick(new SimTickContext(
            clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(2), default, false));
        Assert.DoesNotContain("cosmetic.cap.pixel", sim.CaptureSave().Progress.UnlockedCosmeticIds);
    }

    [Fact]
    public void Wake_from_long_sleep_grants_dreams()
    {
        var (sim, clock) = Create(unitRandom: static () => 0.0);
        sim.ApplyPresence(new PresenceSignal(
            PowerSignalKind.Sleep, clock.UtcNow, SleepDuration: null));
        clock.UtcNow = clock.UtcNow.AddHours(6);
        sim.ApplyPresence(new PresenceSignal(
            PowerSignalKind.Resume, clock.UtcNow, SleepDuration: TimeSpan.FromHours(6)));

        clock.UtcNow = clock.UtcNow.Add(SimConstants.PostSleepLinger);
        var result = sim.Tick(new SimTickContext(
            clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(1), default, false));

        Assert.Contains(result.Events, e => e is ResourceGained g && g.ResourceId == ResourceIds.Dreams);
        Assert.True(sim.CaptureSave().Progress.Resources[ResourceIds.Dreams] >= 1);
        Assert.Contains(result.Events, e => e is DreamUnlocked);
        Assert.NotEmpty(sim.CaptureSave().Progress.DreamDiscoveries);
    }

    [Fact]
    public void Wake_from_long_sleep_may_miss_journal_unlock()
    {
        var (sim, clock) = Create(unitRandom: static () => 0.99);
        sim.ApplyPresence(new PresenceSignal(
            PowerSignalKind.Sleep, clock.UtcNow, SleepDuration: null));
        clock.UtcNow = clock.UtcNow.AddHours(6);
        sim.ApplyPresence(new PresenceSignal(
            PowerSignalKind.Resume, clock.UtcNow, SleepDuration: TimeSpan.FromHours(6)));

        clock.UtcNow = clock.UtcNow.Add(SimConstants.PostSleepLinger);
        var result = sim.Tick(new SimTickContext(
            clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(1), default, false));

        Assert.Contains(result.Events, e => e is ResourceGained g && g.ResourceId == ResourceIds.Dreams);
        Assert.DoesNotContain(result.Events, e => e is DreamUnlocked);
        Assert.Empty(sim.CaptureSave().Progress.DreamDiscoveries);
    }

    [Fact]
    public void Load_with_sleep_started_publishes_wake_events_after_linger()
    {
        var clock = new FakeClock();
        var sim = new PetSimulation(clock, new EconomyCatalog());
        var loadEvents = sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = 0.7f, Mood = 0.7f, Energy = 0.5f, Trust = 0.2f },
            Presence = new PresenceSave
            {
                LastTickUtc = clock.UtcNow.AddHours(-4),
                LastWakeUtc = clock.UtcNow.AddHours(-10),
                SleepStartedUtc = clock.UtcNow.AddHours(-4)
            }
        });

        Assert.Empty(loadEvents);
        Assert.True(sim.Snapshot.IsSleeping);

        clock.UtcNow = clock.UtcNow.Add(SimConstants.PostSleepLinger);
        var result = sim.Tick(new SimTickContext(
            clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(1), default, false));

        Assert.Contains(result.Events, e => e is PetWokeFromSleep);
        Assert.Contains(result.Events, e => e is ResourceGained g && g.ResourceId == ResourceIds.Dreams);
    }
}

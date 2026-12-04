using DeskPet.Core.Abstractions;
using DeskPet.Core.Actions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Care;
using DeskPet.Core.Economy;
using DeskPet.Core.Persistence;
using DeskPet.Core.Simulation;
using DeskPet.Infrastructure.Content;

namespace DeskPet.Core.Tests;

public class ContentCatalogTests
{
    private sealed class FakeClock : IAppClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.Parse("2026-08-03T12:00:00Z");
        public DateTimeOffset LocalNow => UtcNow;
    }

    private static JsonFileContentCatalog Load() => new(AppContext.BaseDirectory);

    [Fact]
    public void Real_content_loads_without_validation_errors()
    {
        var catalog = Load();

        Assert.NotEmpty(catalog.Secrets);
        Assert.NotEmpty(catalog.ShopItems);
        Assert.NotEmpty(catalog.CraftRecipes);
        Assert.NotEmpty(catalog.CareActions);
        Assert.NotEmpty(catalog.AllBehaviorIds);
        Assert.NotEmpty(catalog.AllClipIds);
    }

    [Fact]
    public void Care_actions_match_simulation_fallbacks()
    {
        var catalog = Load();

        Assert.True(catalog.TryGetCareAction(PetActionIds.Feed, out var feed));
        Assert.True(catalog.TryGetCareAction(PetActionIds.Water, out var water));

        Assert.Equal(SimConstants.FeedHungerBoost, feed.HungerDelta);
        Assert.Equal(BehaviorIds.Eating, feed.ReactionId);
        Assert.NotNull(feed.ReactionPool);
        Assert.Equal(2, feed.ReactionPool!.Count);
        Assert.Contains(feed.ReactionPool, e => e.Id == BehaviorIds.Eating && e.Weight == 70);
        Assert.Contains(
            feed.ReactionPool,
            e => e.Id == BehaviorIds.EatingTwo
                 && e.Weight == 30
                 && e.RequiresOwnedItemId == "item.bowl.ceramic"
                 && e.HungerBonus == 0.05f);
        Assert.Equal(
            new CareAskRule(NeedAxis.Hunger, SimConstants.PromptHungerThreshold, 20, SimConstants.PromptClickCost),
            feed.Ask);

        Assert.Equal(0f, water.MoodDelta);
        Assert.Equal(SimConstants.WaterThirstBoost, water.ThirstDelta);
        Assert.Equal(SimConstants.WaterEnergyBoost, water.EnergyDelta);
        Assert.Equal(BehaviorIds.Drinking, water.ReactionId);
        Assert.Equal(
            new CareAskRule(NeedAxis.Thirst, SimConstants.PromptThirstThreshold, 10, SimConstants.PromptClickCost),
            water.Ask);

        Assert.Equal(feed.DisplayLabel, BuiltInCareActions.All[0].DisplayLabel);
        Assert.Equal(water.DisplayLabel, BuiltInCareActions.All[1].DisplayLabel);

        Assert.True(catalog.TryGetCareAction(PetActionIds.Treat, out var treat));
        Assert.Equal(SimConstants.TreatMoodBoost, treat.MoodDelta);
        Assert.Equal(BehaviorIds.Happy, treat.ReactionId);
        Assert.False(treat.GrantsCareToken);
        Assert.NotNull(treat.Costs);
        Assert.Equal(SimConstants.TreatCoinCost, treat.Costs![ResourceIds.Coins]);
        Assert.Null(treat.Ask);

        Assert.True(catalog.TryGetClip(ClipIds.Eating, out _));
        Assert.True(catalog.TryGetClip(ClipIds.EatingTwo, out _));
        Assert.True(catalog.TryGetClip(ClipIds.Drinking, out _));
        Assert.True(catalog.TryGetClip(ClipIds.Stroke, out _));
        Assert.True(catalog.TryGetClip(ClipIds.Sleep, out _));
        Assert.True(catalog.TryGetClip(ClipIds.StartRepose, out _));
        Assert.True(catalog.TryGetClip(ClipIds.Repose, out _));
        Assert.True(catalog.TryGetClip(ClipIds.WakeUp, out _));
        Assert.True(catalog.TryGetClip(ClipIds.WantDrink, out var wantDrinkClip));
        Assert.Equal("want-drink", wantDrinkClip.Folder);
        Assert.True(wantDrinkClip.Loop);
        Assert.True(catalog.TryGetClip(ClipIds.IdleTwo, out var idleTwoClip));
        Assert.Equal("idle-2", idleTwoClip.Folder);
        Assert.False(idleTwoClip.Loop);
        Assert.True(catalog.TryGetBehavior(BehaviorIds.Eating, out _));
        Assert.True(catalog.TryGetBehavior(BehaviorIds.EatingTwo, out _));
        Assert.True(catalog.TryGetBehavior(BehaviorIds.Drinking, out _));
        Assert.True(catalog.TryGetBehavior(BehaviorIds.Stroke, out _));
        Assert.True(catalog.TryGetBehavior(BehaviorIds.Sleep, out var sleep));
        Assert.Equal(ClipIds.Sleep, sleep.ClipId);
        Assert.True(catalog.TryGetBehavior(BehaviorIds.StartRepose, out _));
        Assert.True(catalog.TryGetBehavior(BehaviorIds.Repose, out _));
        Assert.True(catalog.TryGetBehavior(BehaviorIds.WakeUp, out _));
        Assert.True(catalog.TryGetBehavior(BehaviorIds.WantDrink, out var wantDrink));
        Assert.Equal(ClipIds.WantDrink, wantDrink.ClipId);
        Assert.True(catalog.TryGetBehavior(BehaviorIds.IdleTwo, out var idleTwo));
        Assert.Equal(ClipIds.IdleTwo, idleTwo.ClipId);
        Assert.Equal(SimConstants.IdleTwoFlash, idleTwo.Duration);
    }


    [Fact]
    public void Yarn_play_uses_its_animation_and_spends_coins_without_issuing_care_tokens()
    {
        var clock = new FakeClock();
        var sim = new PetSimulation(clock, Load());
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Mood = .5f, Energy = .5f },
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow },
            Progress = new ProgressSave { Resources = new() { [ResourceIds.Coins] = 8 } }
        });
        sim.Interact("play.toy");
        Assert.Equal("play.toy", sim.Snapshot.Behavior.Id);
        Assert.Equal(.60f, sim.Snapshot.Needs.Mood, precision: 3);
        Assert.Equal(.465f, sim.Snapshot.Needs.Energy, precision: 3);
        Assert.Equal(0, sim.Snapshot.Resources.GetValueOrDefault(ResourceIds.Coins));
        Assert.Equal(0, sim.Snapshot.Resources.GetValueOrDefault(ResourceIds.Care));
        sim.Interact("play.toy");
        Assert.Equal(.60f, sim.Snapshot.Needs.Mood, precision: 3);
    }


    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Yarn_play_does_not_spend_when_quiet_or_animating_a_higher_priority_action(bool quiet)
    {
        var clock = new FakeClock();
        var sim = new PetSimulation(clock, Load());
        sim.Load(new PetSaveData
        {
            Settings = new SettingsSave { DoNotDisturb = quiet },
            Needs = new NeedsSave { Mood = .5f },
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow },
            Progress = new ProgressSave { Resources = new() { [ResourceIds.Coins] = 8 } }
        });
        if (!quiet) sim.PreviewAnimation(BehaviorIds.Eating);
        var events = sim.Interact(BehaviorIds.PlayToy);
        Assert.Empty(events);
        Assert.Equal(8, sim.Snapshot.Resources.GetValueOrDefault(ResourceIds.Coins));
        Assert.Equal(.5f, sim.Snapshot.Needs.Mood, precision: 3);
    }

    [Fact]
    public void Real_catalog_buying_ceramic_bowl_unlocks_fish_meal_pool()
    {
        var clock = new FakeClock();
        var catalog = Load();
        var sim = new PetSimulation(clock, catalog);
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = 0.2f, Mood = 0.7f, Energy = 0.5f, Thirst = 0.7f, Trust = 0.2f },
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow },
            Progress = new ProgressSave
            {
                Resources = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    [ResourceIds.Coins] = 200
                }
            }
        });

        for (var i = 0; i < 30; i++)
        {
            sim.Load(sim.CaptureSave() with { Needs = sim.CaptureSave().Needs with { Hunger = 0.2f } });
            sim.Interact(PetActionIds.Feed);
            Assert.NotEqual(BehaviorIds.EatingTwo, sim.Snapshot.Behavior.Id);
        }

        sim.Interact(PetActionIds.Buy("item.bowl.ceramic"));
        Assert.Contains("item.bowl.ceramic", sim.CaptureSave().Progress.OwnedItemIds);

        var sawFish = false;
        for (var i = 0; i < 100; i++)
        {
            sim.Load(sim.CaptureSave() with { Needs = sim.CaptureSave().Needs with { Hunger = 0.2f } });
            var before = sim.Snapshot.Needs.Hunger;
            sim.Interact(PetActionIds.Feed);
            if (sim.Snapshot.Behavior.Id != BehaviorIds.EatingTwo)
                continue;

            sawFish = true;
            Assert.InRange(sim.Snapshot.Needs.Hunger - before, 0.329f, 0.331f);
            break;
        }

        Assert.True(sawFish, "real care.v0.json pool should hit eating.two ~30% after ceramic bowl");
    }
}

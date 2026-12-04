using DeskPet.Core.Abstractions;
using DeskPet.Core.Actions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Care;
using DeskPet.Core.Economy;
using DeskPet.Core.Persistence;
using DeskPet.Core.Shop;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Tests;

public class CareReactionUnlockTests
{
    private const string CeramicBowl = "item.bowl.ceramic";

    private sealed class FakeClock : IAppClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.Parse("2026-08-03T12:00:00Z");
        public DateTimeOffset LocalNow => UtcNow;
    }

    private sealed class FeedCatalog : TestCatalog
    {
        public override IReadOnlyList<ShopItemDefinition> ShopItems { get; } =
        [
            new(
                CeramicBowl,
                "Ceramic bowl",
                "fish meals",
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [ResourceIds.Coins] = 1 },
                null,
                null,
                [],
                0.82f,
                0.95f,
                0.06f)
        ];

        public override IReadOnlyList<CareActionDefinition> CareActions { get; } =
        [
            new CareActionDefinition(
                PetActionIds.Feed,
                SimConstants.PromptFoodKey,
                "Feed",
                HungerDelta: 0.28f,
                MoodDelta: 0f,
                EnergyDelta: 0f,
                ThirstDelta: 0f,
                ReactionId: BehaviorIds.Eating,
                Ask: null,
                ReactionPool:
                [
                    new WeightedReaction(BehaviorIds.Eating, Weight: 70),
                    new WeightedReaction(
                        BehaviorIds.EatingTwo,
                        Weight: 30,
                        RequiresOwnedItemId: CeramicBowl,
                        HungerBonus: 0.05f)
                ]),
            BuiltInCareActions.All[1]
        ];
    }

    private static PetSimulation Create(out FakeClock clock, bool ownCeramic)
    {
        clock = new FakeClock();
        var sim = new PetSimulation(clock, new FeedCatalog());
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = 0.2f, Mood = 0.7f, Energy = 0.5f, Thirst = 0.7f, Trust = 0.2f },
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow },
            Progress = new ProgressSave
            {
                OwnedItemIds = ownCeramic ? [CeramicBowl] : [],
                Resources = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    [ResourceIds.Coins] = 100
                }
            }
        });
        return sim;
    }

    [Fact]
    public void Feed_without_ceramic_bowl_never_plays_fish_variant()
    {
        var sim = Create(out _, ownCeramic: false);

        for (var i = 0; i < 40; i++)
        {
            sim.Load(sim.CaptureSave() with
            {
                Needs = sim.CaptureSave().Needs with { Hunger = 0.2f }
            });

            var before = sim.Snapshot.Needs.Hunger;
            sim.Interact(PetActionIds.Feed);
            Assert.Equal(BehaviorIds.Eating, sim.Snapshot.Behavior.Id);
            Assert.InRange(sim.Snapshot.Needs.Hunger - before, 0.279f, 0.281f);
        }
    }

    [Fact]
    public void Feed_with_ceramic_bowl_can_play_fish_variant_with_bonus()
    {
        var sim = Create(out _, ownCeramic: true);
        var sawFish = false;
        var sawBonus = false;

        for (var i = 0; i < 80; i++)
        {
            sim.Load(sim.CaptureSave() with
            {
                Needs = sim.CaptureSave().Needs with { Hunger = 0.2f },
                Progress = sim.CaptureSave().Progress with { OwnedItemIds = [CeramicBowl] }
            });

            var before = sim.Snapshot.Needs.Hunger;
            sim.Interact(PetActionIds.Feed);
            var gained = sim.Snapshot.Needs.Hunger - before;

            if (sim.Snapshot.Behavior.Id == BehaviorIds.EatingTwo)
            {
                sawFish = true;
                Assert.InRange(gained, 0.329f, 0.331f);
                sawBonus = true;
            }
            else
            {
                Assert.Equal(BehaviorIds.Eating, sim.Snapshot.Behavior.Id);
                Assert.InRange(gained, 0.279f, 0.281f);
            }
        }

        Assert.True(sawFish, "expected eating.two at least once with ceramic bowl owned");
        Assert.True(sawBonus);
    }

    [Fact]
    public void Buying_ceramic_bowl_unlocks_fish_meal_gate()
    {
        var sim = Create(out _, ownCeramic: false);
        sim.Interact(PetActionIds.Buy(CeramicBowl));
        Assert.Contains(CeramicBowl, sim.CaptureSave().Progress.OwnedItemIds);

        var unlocked = false;
        for (var i = 0; i < 80; i++)
        {
            sim.Load(sim.CaptureSave() with
            {
                Needs = sim.CaptureSave().Needs with { Hunger = 0.2f }
            });
            sim.Interact(PetActionIds.Feed);
            if (sim.Snapshot.Behavior.Id == BehaviorIds.EatingTwo)
            {
                unlocked = true;
                break;
            }
        }

        Assert.True(unlocked);
    }
}

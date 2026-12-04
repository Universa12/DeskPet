using DeskPet.Core.Abstractions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Economy;
using DeskPet.Core.Events;
using DeskPet.Core.Persistence;
using DeskPet.Core.Secrets;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Tests;

public class SecretMatcherTests
{
    private sealed class FakeClock : IAppClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.Parse("2026-07-29T12:00:00Z");
        public DateTimeOffset LocalNow => UtcNow.ToLocalTime();
    }

    private static byte[] Keys(params string[] tokens) =>
        tokens.Select(t =>
        {
            Assert.True(SecretKeyCodes.TryParse(t, out var vk));
            return vk;
        }).ToArray();

    private static SecretDefinition HungrySecret() => new(
        "secret.hungry",
        "Hungry",
        [
            Keys("H", "U", "N", "G", "R", "Y"),
            Keys("U", "J", "K", "J", "L"),
            Keys("U", "J", "K", "J", "L", "Y", "S", "Q")
        ],
        SecretKind.Keys,
        new SecretConditions(null, null, null),
        new SecretReward(
            LoreId: "lore.first-word",
            CosmeticId: null,
            ResourceId: null,
            Coins: null,
            ReactionId: "secret.hungry",
            ClipId: "happy",
            ReactionDurationSec: 4));

    private static SecretDefinition TapRitual() => new(
        "secret.tap",
        "Tap Ritual",
        [Keys("T", "A", "P")],
        SecretKind.Ritual,
        new SecretConditions(null, null, null, RepeatCount: 3),
        new SecretReward(null, null, null, null, "secret.ritual", "happy", 5));

    private static SecretDefinition MoonNight() => new(
        "secret.moon",
        "Moon",
        [Keys("M", "O", "O", "N")],
        SecretKind.Contextual,
        new SecretConditions([DayPhase.Night], null, null),
        new SecretReward("lore.night-watch", null, null, null, "secret.night", "idle", 4));

    private static SecretDefinition SudoJoke() => new(
        "secret.sudo",
        "Sudo",
        [Keys("S", "U", "D", "O")],
        SecretKind.Joke,
        new SecretConditions(null, null, null),
        new SecretReward("lore.joke-book", null, null, null, "secret.joke", "happy", 3));

    private static SecretDefinition AwakeAfterSleep() => new(
        "secret.awake",
        "Awake",
        [Keys("A", "W", "A", "K", "E")],
        SecretKind.Contextual,
        new SecretConditions(null, RequiresAfterSleep: true, null),
        new SecretReward("lore.after-sleep", null, null, null, "secret.strange", "idle", 5));

    private static SecretMatch? PushAll(ISecretMatcher matcher, byte[] keys, in SecretMatchContext ctx)
    {
        SecretMatch? last = null;
        foreach (var vk in keys)
        {
            if (matcher.TryPushKey(vk, ctx, out var match))
                last = match;
        }

        return last;
    }

    [Fact]
    public void KeyMatcher_detects_hungry_sequence()
    {
        var matcher = CompositeSecretMatcher.FromSecrets([HungrySecret()]);
        var ctx = new SecretMatchContext(
            DateTimeOffset.UtcNow, DayPhase.Day, false, 0.5f, false);

        var last = PushAll(matcher, Keys("H", "U", "N", "G", "R", "Y"), ctx);
        Assert.NotNull(last);
        Assert.Equal("secret.hungry", last!.SecretId);
    }

    [Fact]
    public void KeyMatcher_detects_golod_physical_keys()
    {
        var matcher = CompositeSecretMatcher.FromSecrets([HungrySecret()]);
        var ctx = new SecretMatchContext(
            DateTimeOffset.UtcNow, DayPhase.Day, false, 0.5f, false);

        var last = PushAll(matcher, Keys("U", "J", "K", "J", "L"), ctx);
        Assert.NotNull(last);
        Assert.Equal("secret.hungry", last!.SecretId);
    }

    [Fact]
    public void Ritual_matches_only_after_repeat_count()
    {
        var matcher = CompositeSecretMatcher.FromSecrets([TapRitual()]);
        var ctx = new SecretMatchContext(
            DateTimeOffset.UtcNow, DayPhase.Day, false, 0.5f, false);

        Assert.Null(PushAll(matcher, Keys("T", "A", "P", "T", "A", "P"), ctx));

        var last = PushAll(matcher, Keys("T", "A", "P"), ctx);
        Assert.NotNull(last);
        Assert.Equal("secret.tap", last!.SecretId);
    }

    [Fact]
    public void Contextual_requires_phase()
    {
        var matcher = CompositeSecretMatcher.FromSecrets([MoonNight()]);
        var day = new SecretMatchContext(DateTimeOffset.UtcNow, DayPhase.Day, false, 0.5f, false);
        var night = day with { Phase = DayPhase.Night };

        Assert.Null(PushAll(matcher, Keys("M", "O", "O", "N"), day));

        var last = PushAll(matcher, Keys("M", "O", "O", "N"), night);
        Assert.NotNull(last);
        Assert.Equal("secret.moon", last!.SecretId);
    }

    [Fact]
    public void Contextual_requires_after_sleep()
    {
        var matcher = CompositeSecretMatcher.FromSecrets([AwakeAfterSleep()]);
        var asleep = new SecretMatchContext(DateTimeOffset.UtcNow, DayPhase.Morning, false, 0.5f, false);
        var woke = asleep with { JustWokeFromSleep = true };

        Assert.Null(PushAll(matcher, Keys("A", "W", "A", "K", "E"), asleep));

        var last = PushAll(matcher, Keys("A", "W", "A", "K", "E"), woke);
        Assert.NotNull(last);
        Assert.Equal("secret.awake", last!.SecretId);
    }

    [Fact]
    public void Joke_matches_like_keys()
    {
        var matcher = CompositeSecretMatcher.FromSecrets([SudoJoke()]);
        var ctx = new SecretMatchContext(
            DateTimeOffset.UtcNow, DayPhase.Day, false, 0.5f, false);

        var last = PushAll(matcher, Keys("S", "U", "D", "O"), ctx);
        Assert.NotNull(last);
        Assert.Equal("secret.sudo", last!.SecretId);
    }

    [Fact]
    public void Simulation_unlocks_secret_and_triggers_reaction()
    {
        var clock = new FakeClock();
        var catalog = new StubCatalog([HungrySecret()]);
        var sim = new PetSimulation(clock, catalog, new CompositeSecretMatcher(catalog));
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = 0.7f, Mood = 0.7f, Energy = 0.5f, Trust = 0.2f },
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow }
        });

        var sample = new ActivitySample(
            0, 6, false, TimeSpan.Zero, SecretKeys: Keys("H", "U", "N", "G", "R", "Y"));
        var result = sim.Tick(new SimTickContext(
            clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(2), sample, false));

        Assert.Contains(result.Events, e => e is SecretUnlocked);
        Assert.Contains(result.Events, e => e is LoreUnlocked);
        Assert.Equal("secret.hungry", result.Snapshot.Behavior.Id);
        Assert.Equal(ClipIds.Happy, result.Snapshot.Behavior.ClipId);
        var progress = sim.CaptureSave().Progress;
        Assert.Contains("secret.hungry", progress.DiscoveredSecretIds);
        Assert.Contains(progress.SecretDiscoveries, d => d.Id == "secret.hungry" && d.DiscoveredAtUtc == clock.UtcNow);
        Assert.Contains(progress.LoreDiscoveries, d => d.Id == "lore.first-word" && d.DiscoveredAtUtc == clock.UtcNow);
        Assert.Equal(1, progress.SecretEntryCounts["secret.hungry"]);
    }

    [Fact]
    public void Simulation_counts_repeat_secret_entries_after_discovery()
    {
        var clock = new FakeClock();
        var catalog = new StubCatalog([HungrySecret()]);
        var sim = new PetSimulation(clock, catalog, new CompositeSecretMatcher(catalog));
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = 0.7f, Mood = 0.7f, Energy = 0.5f, Trust = 0.2f },
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow }
        });

        var sample = new ActivitySample(
            0, 6, false, TimeSpan.Zero, SecretKeys: Keys("H", "U", "N", "G", "R", "Y"));
        sim.Tick(new SimTickContext(clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(2), sample, false));

        clock.UtcNow = clock.UtcNow.AddSeconds(10);
        sim.Tick(new SimTickContext(
            clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(2),
            new ActivitySample(0, 6, false, TimeSpan.Zero, SecretKeys: Keys("H", "U", "N", "G", "R", "Y")),
            false));

        Assert.Equal(2, sim.CaptureSave().Progress.SecretEntryCounts["secret.hungry"]);
    }

    [Fact]
    public void Simulation_ignores_repeat_match_after_discovery()
    {
        var clock = new FakeClock();
        var catalog = new StubCatalog([HungrySecret()]);
        var sim = new PetSimulation(clock, catalog, new CompositeSecretMatcher(catalog));
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = 0.7f, Mood = 0.7f, Energy = 0.5f, Trust = 0.2f },
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow }
        });

        var sample = new ActivitySample(
            0, 6, false, TimeSpan.Zero, SecretKeys: Keys("H", "U", "N", "G", "R", "Y"));
        var first = sim.Tick(new SimTickContext(
            clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(2), sample, false));
        Assert.Contains(first.Events, e => e is SecretUnlocked);
        Assert.Equal("secret.hungry", first.Snapshot.Behavior.Id);

        clock.UtcNow = clock.UtcNow.AddSeconds(10);
        var second = sim.Tick(new SimTickContext(
            clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(2),
            new ActivitySample(0, 6, false, TimeSpan.Zero, SecretKeys: Keys("U", "J", "K", "J", "L")),
            false));

        Assert.DoesNotContain(second.Events, e => e is SecretUnlocked);
        Assert.DoesNotContain(second.Events, e => e is LoreUnlocked);
        Assert.NotEqual("secret.hungry", second.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Simulation_skips_secrets_when_disabled_in_settings()
    {
        var clock = new FakeClock();
        var catalog = new StubCatalog([HungrySecret()]);
        var sim = new PetSimulation(clock, catalog, new CompositeSecretMatcher(catalog));
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = 0.7f, Mood = 0.7f, Energy = 0.5f, Trust = 0.2f },
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow },
            Settings = new SettingsSave { SecretsEnabled = false }
        });

        var sample = new ActivitySample(
            0, 6, false, TimeSpan.Zero, SecretKeys: Keys("H", "U", "N", "G", "R", "Y"));
        var result = sim.Tick(new SimTickContext(
            clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(2), sample, false));

        Assert.DoesNotContain(result.Events, e => e is SecretUnlocked);
        Assert.Empty(sim.CaptureSave().Progress.DiscoveredSecretIds);
    }

    [Fact]
    public void Simulation_persists_resource_rewards()
    {
        var clock = new FakeClock();
        var secret = HungrySecret() with
        {
            Reward = HungrySecret().Reward with { ResourceId = ResourceIds.Coins, Coins = 5 }
        };
        var catalog = new StubCatalog([secret]);
        var sim = new PetSimulation(clock, catalog, new CompositeSecretMatcher(catalog));
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = 0.7f, Mood = 0.7f, Energy = 0.5f, Trust = 0.2f },
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow }
        });

        var sample = new ActivitySample(
            0, 6, false, TimeSpan.Zero, SecretKeys: Keys("H", "U", "N", "G", "R", "Y"));
        sim.Tick(new SimTickContext(
            clock.UtcNow, clock.LocalNow, TimeSpan.FromSeconds(2), sample, false));

        Assert.Equal(5, sim.CaptureSave().Progress.Resources[ResourceIds.Coins]);
    }

    private sealed class StubCatalog(IReadOnlyList<SecretDefinition> secrets) : TestCatalog
    {
        public override IReadOnlyList<SecretDefinition> Secrets { get; } = secrets;
    }
}

using DeskPet.Core.Abstractions;
using DeskPet.Core.Actions;
using DeskPet.Core.Activity;
using DeskPet.Core.Behavior;
using DeskPet.Core.Cosmetics;
using DeskPet.Core.Events;
using DeskPet.Core.Persistence;
using DeskPet.Core.Secrets;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Tests;

public class CharacterV03Tests
{
    private sealed class FakeClock : IAppClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.Parse("2026-08-02T12:00:00Z");
        public DateTimeOffset LocalNow { get; set; } = DateTimeOffset.Parse("2026-08-02T12:00:00+03:00");
    }

    private sealed class CosmeticsCatalog : TestCatalog
    {
        public override IReadOnlyList<CosmeticDefinition> Cosmetics { get; } =
        [
            new("cosmetic.collar.red", "Red collar", 0.25f),
            new("cosmetic.bow.blue", "Blue bow", 0.4f)
        ];
    }

    private sealed class AnimPreviewCatalog : TestCatalog
    {
        public override bool TryGetBehavior(string id, out BehaviorContent behavior)
        {
            behavior = id.ToLowerInvariant() switch
            {
                BehaviorIds.Sleep => new(BehaviorIds.Sleep, ClipIds.Sleep, 100, null, 3, null),
                BehaviorIds.StartRepose => new(BehaviorIds.StartRepose, ClipIds.StartRepose, 55, SimConstants.StartReposeFlash, 3, null),
                BehaviorIds.Repose => new(BehaviorIds.Repose, ClipIds.Repose, 25, null, 3, null),
                BehaviorIds.WakeUp => new(BehaviorIds.WakeUp, ClipIds.WakeUp, 65, SimConstants.WakeUpFlash, 3, null),
                _ => default
            };
            return behavior.Id is not null;
        }

        public override bool TryGetClip(string id, out ClipContent clip)
        {
            clip = id.ToLowerInvariant() switch
            {
                ClipIds.Sleep => new(ClipIds.Sleep, "sleep", true, 3, null),
                ClipIds.StartRepose => new(ClipIds.StartRepose, "start-repose", false, 3, null),
                ClipIds.Repose => new(ClipIds.Repose, "repose", true, 3, null),
                ClipIds.WakeUp => new(ClipIds.WakeUp, "wake-up", false, 3, null),
                _ => default
            };
            return clip.Id is not null;
        }
    }

    private static (PetSimulation Sim, FakeClock Clock) Create(
        float trust = 0.1f,
        IContentCatalog? content = null,
        float hunger = 0.7f,
        float mood = 0.7f)
    {
        var clock = new FakeClock();
        var sim = new PetSimulation(clock, content);
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = hunger, Mood = mood, Energy = 0.5f, Trust = trust },
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow }
        });
        return (sim, clock);
    }

    private static SimTickContext Ctx(
        FakeClock clock,
        TimeSpan delta,
        ActivitySample? activity = null,
        DateTimeOffset? local = null) =>
        new(clock.UtcNow, local ?? clock.LocalNow, delta, activity ?? default, false);

    [Fact]
    public void Pet_mood_grows_with_cooldown()
    {
        var (sim, clock) = Create(mood: 0.5f);
        sim.Interact(PetActionIds.Pet);
        Assert.True(sim.Snapshot.Needs.Mood > 0.5f);
        var afterPet = sim.Snapshot.Needs.Mood;

        sim.Interact(PetActionIds.Pet);
        Assert.Equal(afterPet, sim.Snapshot.Needs.Mood);

        clock.UtcNow = clock.UtcNow.Add(SimConstants.PetMoodCooldown).AddSeconds(1);
        sim.Interact(PetActionIds.Pet);
        Assert.True(sim.Snapshot.Needs.Mood > afterPet);
    }

    [Fact]
    public void Pet_mood_hourly_cap_limits_gains()
    {
        var (sim, clock) = Create(mood: 0.5f);

        for (var i = 0; i < 10; i++)
        {
            sim.Interact(PetActionIds.Pet);
            clock.UtcNow = clock.UtcNow.Add(SimConstants.PetMoodCooldown).AddSeconds(1);
        }

        Assert.True(sim.Snapshot.Needs.Mood <= 0.5f + SimConstants.HourlyPetMoodCap + 0.001f);
    }

    [Fact]
    public void Trust_grows_from_care_and_pet_with_cooldown()
    {
        var (sim, clock) = Create(trust: 0.1f);
        var events = sim.Interact(PetActionIds.Feed);
        Assert.Contains(events, e => e is PetTrustChanged);
        Assert.True(sim.Snapshot.Needs.Trust > 0.1f);
        var afterCare = sim.Snapshot.Needs.Trust;

        events = sim.Interact(PetActionIds.Pet);
        Assert.Contains(events, e => e is PetTrustChanged);
        Assert.True(sim.Snapshot.Needs.Trust > afterCare);
        var afterPet = sim.Snapshot.Needs.Trust;

        events = sim.Interact(PetActionIds.Pet);
        Assert.DoesNotContain(events, e => e is PetTrustChanged);
        Assert.Equal(afterPet, sim.Snapshot.Needs.Trust);

        clock.UtcNow = clock.UtcNow.Add(SimConstants.TrustPetCooldown).AddSeconds(1);
        events = sim.Interact(PetActionIds.Pet);
        Assert.Contains(events, e => e is PetTrustChanged);
    }

    [Fact]
    public void Trust_hourly_cap_limits_gains()
    {
        var (sim, _) = Create(trust: 0.1f);

        for (var i = 0; i < 10; i++)
            sim.Interact(PetActionIds.Feed);

        Assert.True(sim.Snapshot.Needs.Trust <= 0.1f + SimConstants.HourlyTrustCap + 0.001f);
    }

    [Fact]
    public void SteadyTyping_boosts_mood_with_cooldown()
    {
        var (sim, clock) = Create(mood: 0.5f);
        var before = sim.Snapshot.Needs.Mood;
        var typing = new ActivitySample(0, 0, false, TimeSpan.Zero, StyleId: InputStyleIds.SteadyTyping);

        sim.Tick(Ctx(clock, TimeSpan.FromSeconds(2), typing));
        Assert.True(sim.Snapshot.Needs.Mood > before);
        var after = sim.Snapshot.Needs.Mood;

        clock.UtcNow = clock.UtcNow.AddSeconds(2);
        sim.Tick(Ctx(clock, TimeSpan.FromSeconds(2), typing));

        Assert.True(sim.Snapshot.Needs.Mood < after + SimConstants.SteadyTypingMoodBoost * 0.5f);

        clock.UtcNow = clock.UtcNow.Add(SimConstants.SteadyTypingCooldown);
        var beforeSecond = sim.Snapshot.Needs.Mood;
        sim.Tick(Ctx(clock, TimeSpan.FromSeconds(2), typing));
        Assert.True(sim.Snapshot.Needs.Mood > beforeSecond);
    }

    [Fact]
    public void ClickChaos_triggers_style_reaction()
    {
        var (sim, clock) = Create();
        var chaos = new ActivitySample(12, 0, false, TimeSpan.Zero, StyleId: InputStyleIds.ClickChaos);
        sim.Tick(Ctx(clock, TimeSpan.FromSeconds(2), chaos));
        Assert.Equal(BehaviorIds.StyleChaos, sim.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Phase_change_emits_event_and_reaction()
    {
        var (sim, clock) = Create();

        sim.Tick(Ctx(clock, TimeSpan.FromSeconds(2)));

        clock.UtcNow = clock.UtcNow.AddHours(6);
        clock.LocalNow = DateTimeOffset.Parse("2026-08-02T19:00:00+03:00");
        var result = sim.Tick(Ctx(clock, TimeSpan.FromSeconds(2)));

        Assert.Contains(result.Events, e => e is PetPhaseChanged p && p.Phase == DayPhase.Evening);
        Assert.Equal(BehaviorIds.PhaseEvening, result.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Long_sleep_wake_uses_missed_you_reaction()
    {
        var (sim, clock) = Create();
        sim.ApplyPresence(new PresenceSignal(PowerSignalKind.Sleep, clock.UtcNow, null));
        clock.UtcNow = clock.UtcNow.AddHours(7);
        var resumeEvents = sim.ApplyPresence(new PresenceSignal(
            PowerSignalKind.Resume, clock.UtcNow, TimeSpan.FromHours(7)));
        Assert.Empty(resumeEvents);
        Assert.Equal(BehaviorIds.Sleep, sim.Snapshot.Behavior.Id);

        clock.UtcNow = clock.UtcNow.Add(SimConstants.PostSleepLinger);
        var result = sim.Tick(Ctx(clock, TimeSpan.FromSeconds(1)));

        Assert.Contains(result.Events, e => e is PetWokeFromSleep w && w.ReactionKey == SimConstants.ReactionMissedYou);
        Assert.Equal(BehaviorIds.MissedYou, result.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Long_afk_leave_emits_missed_you()
    {
        var (sim, clock) = Create();
        var idle = SimConstants.LongAbsenceForWakeEvent.Add(TimeSpan.FromMinutes(5));
        sim.Tick(Ctx(clock, TimeSpan.FromSeconds(2),
            new ActivitySample(0, 0, true, idle)));
        Assert.True(sim.Snapshot.Behavior.Id is BehaviorIds.Bored or BehaviorIds.Idle or BehaviorIds.StartRepose or BehaviorIds.Repose
            || sim.Snapshot.Needs.Mood < 1f);

        clock.UtcNow = clock.UtcNow.AddSeconds(2);
        var result = sim.Tick(Ctx(clock, TimeSpan.FromSeconds(2),
            new ActivitySample(3, 0, false, TimeSpan.FromSeconds(1))));

        Assert.Contains(result.Events, e =>
            e is PetLeftAfk left && left.ReactionKey == SimConstants.ReactionMissedYou);
        Assert.Equal(BehaviorIds.MissedYou, result.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Afk_repose_threshold_plays_start_repose_then_repose()
    {
        var (sim, clock) = Create();
        var idle = SimConstants.ReposeThreshold;
        sim.Tick(Ctx(clock, TimeSpan.FromSeconds(2),
            new ActivitySample(0, 0, true, idle)));
        Assert.Equal(BehaviorIds.StartRepose, sim.Snapshot.Behavior.Id);

        clock.UtcNow = clock.UtcNow.Add(SimConstants.StartReposeFlash).AddSeconds(1);
        sim.Tick(Ctx(clock, TimeSpan.FromSeconds(1),
            new ActivitySample(0, 0, true, idle + TimeSpan.FromSeconds(3))));
        Assert.Equal(BehaviorIds.Repose, sim.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Short_sleep_wake_plays_wake_up()
    {
        var (sim, clock) = Create();
        sim.ApplyPresence(new PresenceSignal(PowerSignalKind.Sleep, clock.UtcNow, null));
        clock.UtcNow = clock.UtcNow.AddHours(1);
        sim.ApplyPresence(new PresenceSignal(
            PowerSignalKind.Resume, clock.UtcNow, TimeSpan.FromHours(1)));

        clock.UtcNow = clock.UtcNow.Add(SimConstants.PostSleepLinger);
        var result = sim.Tick(Ctx(clock, TimeSpan.FromSeconds(1)));

        Assert.Contains(result.Events, e => e is PetWokeFromSleep w && w.ReactionKey == SimConstants.ReactionRested);
        Assert.Equal(BehaviorIds.WakeUp, result.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Preview_repose_chain_keeps_repose_without_idle()
    {
        var (sim, clock) = Create(content: new AnimPreviewCatalog());
        sim.PreviewAnimationSequence([BehaviorIds.StartRepose, BehaviorIds.Repose]);
        Assert.Equal(BehaviorIds.StartRepose, sim.Snapshot.Behavior.Id);

        clock.UtcNow = clock.UtcNow.Add(SimConstants.StartReposeFlash).AddSeconds(1);
        Assert.NotEqual(BehaviorIds.Idle, sim.PeekBehavior(clock.UtcNow).Id);
        sim.Tick(Ctx(clock, TimeSpan.FromSeconds(1)));
        Assert.Equal(BehaviorIds.Repose, sim.Snapshot.Behavior.Id);

        clock.UtcNow = clock.UtcNow.AddSeconds(30);
        sim.Tick(Ctx(clock, TimeSpan.FromSeconds(1)));
        Assert.Equal(BehaviorIds.Repose, sim.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Preview_sleep_wake_chain_holds_sleep_until_wake_up()
    {
        var (sim, clock) = Create(content: new AnimPreviewCatalog());
        sim.PreviewAnimationSequence([BehaviorIds.Sleep, BehaviorIds.WakeUp]);
        Assert.Equal(BehaviorIds.Sleep, sim.Snapshot.Behavior.Id);

        clock.UtcNow = clock.UtcNow.AddSeconds(6).AddMilliseconds(100);
        Assert.Equal(BehaviorIds.Sleep, sim.PeekBehavior(clock.UtcNow).Id);
        Assert.NotEqual(BehaviorIds.Idle, sim.PeekBehavior(clock.UtcNow).Id);

        var result = sim.Tick(Ctx(clock, TimeSpan.FromSeconds(1)));
        Assert.Equal(BehaviorIds.WakeUp, result.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Cosmetic_unlocks_at_trust_threshold()
    {
        var (sim, _) = Create(trust: 0.24f, content: new CosmeticsCatalog());
        var events = sim.Interact(PetActionIds.Feed);
        Assert.Contains(events, e => e is CosmeticUnlocked c && c.CosmeticId == "cosmetic.collar.red");
        Assert.Equal("cosmetic.collar.red", sim.Snapshot.EquippedCosmeticId);
        Assert.Equal("cosmetic.collar.red", sim.CaptureSave().Progress.EquippedCosmeticId);
        Assert.Contains("cosmetic.collar.red", sim.CaptureSave().Progress.UnlockedCosmeticIds);
    }
}

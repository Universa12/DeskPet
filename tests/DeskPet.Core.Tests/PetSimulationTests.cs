using DeskPet.Core.Abstractions;
using DeskPet.Core.Actions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Care;
using DeskPet.Core.Events;
using DeskPet.Core.Model;
using DeskPet.Core.Persistence;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Tests;

public class PetSimulationTests
{
    private sealed class FakeClock : IAppClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.Parse("2026-07-29T12:00:00Z");
        public DateTimeOffset LocalNow => UtcNow.ToLocalTime();
    }

    private static (PetSimulation Sim, FakeClock Clock) CreateLoaded(
        float hunger = 0.7f,
        float mood = 0.7f,
        float energy = 0.5f,
        float thirst = 0.7f,
        Func<double>? unitRandom = null)
    {
        var clock = new FakeClock();
        var sim = new PetSimulation(clock, unitRandom: unitRandom);
        sim.Load(new PetSaveData
        {
            DisplayName = SimConstants.DefaultDisplayName,
            Needs = new NeedsSave { Hunger = hunger, Mood = mood, Energy = energy, Thirst = thirst, Trust = 0.1f },
            Presence = new PresenceSave
            {
                LastTickUtc = clock.UtcNow,
                LastWakeUtc = clock.UtcNow
            }
        });
        return (sim, clock);
    }

    private static SimTickContext Ctx(
        DateTimeOffset utc,
        TimeSpan delta,
        ActivitySample? activity = null,
        bool fullscreen = false) =>
        new(utc, utc.ToLocalTime(), delta, activity ?? default, fullscreen);

    [Fact]
    public void Hunger_decays_while_awake()
    {
        var (sim, clock) = CreateLoaded(hunger: 0.8f);
        var before = sim.Snapshot.Needs.Hunger;

        sim.Tick(Ctx(clock.UtcNow.AddHours(1), TimeSpan.FromHours(1)));

        Assert.True(sim.Snapshot.Needs.Hunger < before);
        Assert.InRange(sim.Snapshot.Needs.Hunger, 0f, 1f);
    }

    [Fact]
    public void Activity_increases_energy_with_hourly_cap()
    {
        var (sim, clock) = CreateLoaded(energy: 0.2f);
        var activity = new ActivitySample(200, 200, false, TimeSpan.Zero);

        var result = sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(2), activity));
        Assert.True(result.Snapshot.Needs.Energy > 0.2f);
        var afterFirst = result.Snapshot.Needs.Energy;

        result = sim.Tick(Ctx(clock.UtcNow.AddSeconds(2), TimeSpan.FromSeconds(2), activity));
        Assert.True(result.Snapshot.Needs.Energy <= afterFirst + 0.05f);
        Assert.True(result.Snapshot.Needs.Energy >= afterFirst - 0.02f);
    }

    [Fact]
    public void Low_hunger_asks_for_food()
    {
        var (sim, clock) = CreateLoaded(hunger: 0.2f, mood: 0.8f);

        var result = sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(2)));

        Assert.Contains(result.Events, e => e is PetAskedForCare);
        Assert.NotNull(result.Snapshot.ActivePrompt);
        Assert.Equal(PetActionIds.Feed, result.Snapshot.ActivePrompt.ActionId);
        Assert.Equal(BehaviorIds.Asking, result.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Low_thirst_asks_for_water_with_want_drink()
    {
        var (sim, clock) = CreateLoaded(hunger: 0.9f, mood: 0.8f, thirst: 0.2f);

        var result = sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(2)));

        Assert.Contains(result.Events, e => e is PetAskedForCare);
        Assert.NotNull(result.Snapshot.ActivePrompt);
        Assert.Equal(PetActionIds.Water, result.Snapshot.ActivePrompt.ActionId);
        Assert.Equal(BehaviorIds.WantDrink, result.Snapshot.Behavior.Id);
        Assert.Equal(ClipIds.WantDrink, result.Snapshot.Behavior.ClipId);
    }

    [Fact]
    public void Idle_two_plays_at_scheduled_offset_when_idle()
    {
        var (sim, clock) = CreateLoaded(unitRandom: () => 0.5);

        var before = sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(2)));
        Assert.Equal(BehaviorIds.Idle, before.Snapshot.Behavior.Id);

        clock.UtcNow = clock.UtcNow.AddMinutes(30);
        var fired = sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromMinutes(30)));
        Assert.Equal(BehaviorIds.IdleTwo, fired.Snapshot.Behavior.Id);
        Assert.Equal(ClipIds.IdleTwo, fired.Snapshot.Behavior.ClipId);
    }

    [Fact]
    public void Idle_two_skips_when_not_idle_and_does_not_retry_same_hour()
    {
        var (sim, clock) = CreateLoaded(hunger: 0.2f, mood: 0.8f, unitRandom: () => 0.5);

        sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(2)));
        Assert.Equal(BehaviorIds.Asking, sim.Snapshot.Behavior.Id);

        clock.UtcNow = clock.UtcNow.AddMinutes(30);
        var atFire = sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromMinutes(30)));
        Assert.Equal(BehaviorIds.Asking, atFire.Snapshot.Behavior.Id);
        Assert.NotEqual(BehaviorIds.IdleTwo, atFire.Snapshot.Behavior.Id);

        sim.Interact(PetActionIds.Feed);
        clock.UtcNow = clock.UtcNow.Add(SimConstants.EatingFlash).AddSeconds(1);
        var afterCare = sim.Tick(Ctx(clock.UtcNow, SimConstants.EatingFlash + TimeSpan.FromSeconds(1)));
        Assert.Equal(BehaviorIds.Idle, afterCare.Snapshot.Behavior.Id);
    }

    [Fact]
    public void DoNotDisturb_suppresses_prompts_without_stealing_behavior()
    {
        var (sim, clock) = CreateLoaded(hunger: 0.1f);
        sim.SetDoNotDisturb(true);

        var result = sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(2)));

        Assert.Null(result.Snapshot.ActivePrompt);
        Assert.DoesNotContain(result.Events, e => e is PetAskedForCare);
        Assert.True(result.Snapshot.IsQuiet);
        Assert.Equal(BehaviorIds.Idle, result.Snapshot.Behavior.Id);
    }

    [Fact]
    public void Fullscreen_quiet_keeps_expression_behavior()
    {
        var (sim, clock) = CreateLoaded();
        sim.Interact(PetActionIds.Pet);
        Assert.Equal(BehaviorIds.Stroke, sim.Snapshot.Behavior.Id);

        var result = sim.Tick(Ctx(clock.UtcNow.AddSeconds(1), TimeSpan.FromSeconds(1), fullscreen: true));

        Assert.Equal(BehaviorIds.Stroke, result.Snapshot.Behavior.Id);
        Assert.True(result.Snapshot.IsQuiet);
    }

    [Fact]
    public void Sleep_wake_lingers_then_applies_soft_drift()
    {
        var (sim, clock) = CreateLoaded(hunger: 0.8f, mood: 0.8f, energy: 0.3f);
        var sleepAt = DateTimeOffset.Parse("2026-07-29T01:00:00Z");
        var wakeAt = sleepAt.AddHours(8);

        sim.ApplyPresence(new PresenceSignal(PowerSignalKind.Sleep, sleepAt, null));
        Assert.True(sim.Snapshot.IsSleeping);
        Assert.Equal(BehaviorIds.Sleep, sim.Snapshot.Behavior.Id);

        var events = sim.ApplyPresence(new PresenceSignal(PowerSignalKind.Resume, wakeAt, TimeSpan.FromHours(8)));
        Assert.Empty(events);
        Assert.True(sim.Snapshot.IsSleeping);
        Assert.Equal(BehaviorIds.Sleep, sim.Snapshot.Behavior.Id);

        clock.UtcNow = wakeAt + SimConstants.PostSleepLinger;
        var result = sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(1)));

        Assert.False(result.Snapshot.IsSleeping);
        Assert.True(result.Snapshot.Needs.Hunger < 0.8f);
        Assert.True(result.Snapshot.Needs.Energy > 0.3f);
        Assert.Equal(BehaviorIds.MissedYou, result.Snapshot.Behavior.Id);
        Assert.Contains(result.Events, e => e is PetWokeFromSleep w && w.ReactionKey == SimConstants.ReactionMissedYou);
    }

    [Fact]
    public void Load_with_sleep_started_lingers_asleep_then_wakes()
    {
        var clock = new FakeClock { UtcNow = DateTimeOffset.Parse("2026-07-29T12:00:00Z") };
        var sim = new PetSimulation(clock);
        var loadEvents = sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = 0.8f, Mood = 0.8f, Energy = 0.3f },
            Presence = new PresenceSave
            {
                LastTickUtc = clock.UtcNow.AddHours(-8),
                SleepStartedUtc = clock.UtcNow.AddHours(-8),
                LastWakeUtc = clock.UtcNow.AddHours(-24)
            }
        });

        Assert.Empty(loadEvents);
        Assert.True(sim.Snapshot.IsSleeping);
        Assert.Equal(BehaviorIds.Sleep, sim.Snapshot.Behavior.Id);
        Assert.NotNull(sim.CaptureSave().Presence.SleepStartedUtc);

        clock.UtcNow = clock.UtcNow.Add(SimConstants.PostSleepLinger);
        var result = sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(1)));

        Assert.False(result.Snapshot.IsSleeping);
        Assert.Null(sim.CaptureSave().Presence.SleepStartedUtc);
        Assert.True(result.Snapshot.Needs.Hunger < 0.8f);
        Assert.Equal(BehaviorIds.MissedYou, result.Snapshot.Behavior.Id);
        Assert.Contains(result.Events, e => e is PetWokeFromSleep);
    }

    [Fact]
    public void Load_from_sleep_then_tick_does_not_double_apply_drift()
    {
        var clock = new FakeClock { UtcNow = DateTimeOffset.Parse("2026-07-29T12:00:00Z") };
        var sim = new PetSimulation(clock);
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave { Hunger = 0.8f, Mood = 0.8f, Energy = 0.3f },
            Presence = new PresenceSave
            {
                LastTickUtc = clock.UtcNow.AddHours(-8),
                SleepStartedUtc = clock.UtcNow.AddHours(-8),
                LastWakeUtc = clock.UtcNow.AddHours(-24)
            }
        });

        clock.UtcNow = clock.UtcNow.Add(SimConstants.PostSleepLinger);
        var afterWake = sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(1))).Snapshot.Needs.Hunger;

        clock.UtcNow = clock.UtcNow.AddSeconds(2);
        sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(2)));

        Assert.InRange(sim.Snapshot.Needs.Hunger, afterWake - 0.01f, afterWake + 0.001f);
    }

    [Fact]
    public void Offline_catchup_does_not_double_decay()
    {
        var (sim, clock) = CreateLoaded(hunger: 0.9f);
        var before = sim.Snapshot.Needs.Hunger;

        var now = clock.UtcNow.AddHours(3);
        sim.Tick(Ctx(now, TimeSpan.FromHours(3)));

        var after = sim.Snapshot.Needs.Hunger;
        Assert.InRange(before - after, 0.04f, 0.10f);
    }

    [Fact]
    public void Feed_interaction_restores_hunger_and_plays_eating()
    {
        var (sim, _) = CreateLoaded(hunger: 0.2f);
        var before = sim.Snapshot.Needs.Hunger;
        sim.Interact(PetActionIds.Feed);
        Assert.True(sim.Snapshot.Needs.Hunger > before);
        Assert.Equal(BehaviorIds.Eating, sim.Snapshot.Behavior.Id);
        Assert.Equal(ClipIds.Eating, sim.Snapshot.Behavior.ClipId);
    }

    [Fact]
    public void TriggerReaction_supports_distinct_secret_clips()
    {
        var (sim, clock) = CreateLoaded();

        sim.TriggerReaction("secret.moon", "idle", TimeSpan.FromSeconds(2));
        Assert.Equal("secret.moon", sim.Snapshot.Behavior.Id);
        Assert.Equal(ClipIds.Idle, sim.Snapshot.Behavior.ClipId);

        sim.TriggerReaction("secret.sun", "eating", TimeSpan.FromSeconds(2), BehaviorPriorities.Secret + 1);
        Assert.Equal("secret.sun", sim.Snapshot.Behavior.Id);
        Assert.Equal(ClipIds.Eating, sim.Snapshot.Behavior.ClipId);

        clock.UtcNow = clock.UtcNow.AddSeconds(3);
        sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(3)));
        Assert.Equal(BehaviorIds.Idle, sim.Snapshot.Behavior.Id);
    }

    [Fact]
    public void CaptureSave_roundtrips_needs()
    {
        var (sim, clock) = CreateLoaded(hunger: 0.55f, mood: 0.66f, energy: 0.44f);
        sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(2)));
        var save = sim.CaptureSave();

        var sim2 = new PetSimulation(clock);
        sim2.Load(save);

        Assert.Equal(save.Needs.Hunger, sim2.Snapshot.Needs.Hunger, 3);
        Assert.Equal(SimConstants.DefaultDisplayName, sim2.Snapshot.DisplayName);
    }

    [Fact]
    public void UpdateSettings_persists_sound_and_privacy_flags()
    {
        var (sim, _) = CreateLoaded();
        sim.UpdateSettings(new SettingsSave
        {
            SoundEnabled = true,
            AutoDndOnFullscreen = false,
            AccumulateActivityInDnd = false,
            Autostart = true,
            ToggleVisibilityHotkeyEnabled = false,
            OnboardingCompleted = true
        });

        Assert.True(sim.Snapshot.SoundEnabled);
        var save = sim.CaptureSave().Settings;
        Assert.True(save.SoundEnabled);
        Assert.False(save.AutoDndOnFullscreen);
        Assert.False(save.AccumulateActivityInDnd);
        Assert.True(save.Autostart);
        Assert.False(save.ToggleVisibilityHotkeyEnabled);
        Assert.True(save.OnboardingCompleted);
    }

    [Fact]
    public void Prompt_clicks_complete_care()
    {
        var (sim, clock) = CreateLoaded(hunger: 0.2f);
        sim.Tick(Ctx(clock.UtcNow, TimeSpan.FromSeconds(2)));
        Assert.NotNull(sim.Snapshot.ActivePrompt);

        var activity = new ActivitySample(
            SimConstants.PromptClickCost, 0, false, TimeSpan.Zero);
        var result = sim.Tick(Ctx(clock.UtcNow.AddSeconds(2), TimeSpan.FromSeconds(2), activity));

        Assert.Null(result.Snapshot.ActivePrompt);
        Assert.True(result.Snapshot.Needs.Hunger > 0.2f);
        Assert.Equal(BehaviorIds.Eating, result.Snapshot.Behavior.Id);
    }

    [Fact]
    public void SetDisplayName_updates_snapshot_and_save()
    {
        var (sim, _) = CreateLoaded();
        sim.SetDisplayName("  Mochi  ");
        Assert.Equal("Mochi", sim.Snapshot.DisplayName);
        Assert.Equal("Mochi", sim.CaptureSave().DisplayName);

        sim.SetDisplayName("   ");
        Assert.Equal(SimConstants.DefaultDisplayName, sim.Snapshot.DisplayName);

        sim.SetDisplayName(new string('A', SimConstants.MaxDisplayNameLength + 5));
        Assert.Equal(SimConstants.MaxDisplayNameLength, sim.Snapshot.DisplayName.Length);
    }
}

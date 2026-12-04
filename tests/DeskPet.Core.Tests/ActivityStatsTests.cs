using DeskPet.Core.Abstractions;
using DeskPet.Core.Activity;
using DeskPet.Core.Persistence;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Tests;

public class ActivityStatsTests
{
    private sealed class FakeClock : IAppClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.Parse("2026-08-02T12:00:00Z");
        public DateTimeOffset LocalNow { get; set; } = DateTimeOffset.Parse("2026-08-02T15:00:00+03:00");
    }

    [Fact]
    public void WordBoundary_counts_space_terminated_words()
    {
        var inWord = false;
        Assert.Equal(0, WordBoundary.OnKey(0x48, ref inWord));
        Assert.Equal(0, WordBoundary.OnKey(0x49, ref inWord));
        Assert.Equal(1, WordBoundary.OnKey(0x20, ref inWord));
        Assert.Equal(0, WordBoundary.OnKey(0x20, ref inWord));
        Assert.Equal(0, WordBoundary.OnKey(0x41, ref inWord));
        Assert.Equal(1, WordBoundary.OnKey(0x0D, ref inWord));
    }

    [Fact]
    public void Ingress_samples_words_with_keys()
    {
        var clock = new FakeClock();
        var ingress = new ActivityIngress(clock);
        foreach (var vk in new[] { 0x43, 0x41, 0x54, 0x20 })
            ingress.OnKey(new KeySignal(vk), clock.UtcNow);

        var sample = ingress.SampleAndReset();
        Assert.Equal(4, sample.Keys);
        Assert.Equal(1, sample.Words);
    }

    [Fact]
    public void Activity_rolls_day_and_accumulates_lifetime()
    {
        var clock = new FakeClock();
        var sim = new PetSimulation(clock);
        sim.Load(new PetSaveData
        {
            Needs = new NeedsSave(),
            Presence = new PresenceSave { LastTickUtc = clock.UtcNow, LastWakeUtc = clock.UtcNow }
        });

        sim.Tick(new SimTickContext(
            clock.UtcNow,
            clock.LocalNow,
            TimeSpan.FromSeconds(2),
            new ActivitySample(3, 5, false, TimeSpan.Zero, Words: 2),
            false));

        var stats = sim.CaptureSave().Progress.Activity;
        Assert.Equal("2026-08-02", stats.DayLocal);
        Assert.Equal("2026-08", stats.MonthLocal);
        Assert.Equal(3, stats.DayClicks);
        Assert.Equal(5, stats.DayKeys);
        Assert.Equal(2, stats.DayWords);
        Assert.Equal(3, stats.LifetimeClicks);
        Assert.Equal(5, stats.LifetimeKeys);
        Assert.Equal(2, stats.LifetimeWords);

        clock.LocalNow = DateTimeOffset.Parse("2026-08-03T10:00:00+03:00");
        clock.UtcNow = clock.UtcNow.AddDays(1);
        sim.Tick(new SimTickContext(
            clock.UtcNow,
            clock.LocalNow,
            TimeSpan.FromSeconds(2),
            new ActivitySample(1, 0, false, TimeSpan.Zero),
            false));

        stats = sim.CaptureSave().Progress.Activity;
        Assert.Equal("2026-08-03", stats.DayLocal);
        Assert.Equal(1, stats.DayClicks);
        Assert.Equal(0, stats.DayKeys);
        Assert.Equal(4, stats.LifetimeClicks);
        Assert.Equal(5, stats.LifetimeKeys);
        Assert.Equal(2, stats.LifetimeWords);
        Assert.Equal(4, stats.MonthClicks);
    }

    [Fact]
    public void Migrator_v6_seeds_activity_lifetime()
    {
        var migrator = new SaveMigrator();
        var data = migrator.Migrate(new PetSaveData
        {
            SaveVersion = 6,
            Progress = new ProgressSave { LifetimeClicks = 100, LifetimeKeys = 50 }
        });

        Assert.Equal(11, data.SaveVersion);
        Assert.Equal(100, data.Progress.Activity.LifetimeClicks);
        Assert.Equal(50, data.Progress.Activity.LifetimeKeys);
    }
}

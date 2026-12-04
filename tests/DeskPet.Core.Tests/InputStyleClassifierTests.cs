using DeskPet.Core.Abstractions;
using DeskPet.Core.Activity;
using DeskPet.Core.Behavior;

namespace DeskPet.Core.Tests;

public class InputStyleCatalogTests
{
    [Theory]
    [InlineData(0, 8, InputStyleIds.SteadyTyping)]
    [InlineData(2, 10, InputStyleIds.SteadyTyping)]
    [InlineData(10, 0, InputStyleIds.ClickChaos)]
    [InlineData(12, 2, InputStyleIds.ClickChaos)]
    [InlineData(5, 5, InputStyleIds.Neutral)]
    [InlineData(0, 0, InputStyleIds.Neutral)]
    public void Classify_matches_rules(int clicks, int keys, string expected)
    {
        Assert.Equal(expected, InputStyleCatalog.Classify(clicks, keys));
    }

    [Fact]
    public void SampleAndReset_attaches_style_id()
    {
        var clock = new FixedClock(DateTimeOffset.Parse("2026-08-02T12:00:00Z"));
        var ingress = new ActivityIngress(clock);
        for (var i = 0; i < 10; i++)
            ingress.OnKey(new KeySignal(0x41), clock.UtcNow);

        var sample = ingress.SampleAndReset();
        Assert.Equal(InputStyleIds.SteadyTyping, sample.StyleId);
        Assert.Equal(10, sample.Keys);
    }

    [Fact]
    public void TryGetEffect_skips_neutral()
    {
        Assert.False(InputStyleCatalog.TryGetEffect(InputStyleIds.Neutral, out _));
        Assert.True(InputStyleCatalog.TryGetEffect(InputStyleIds.ClickChaos, out var chaos));
        Assert.Equal(BehaviorIds.StyleChaos, chaos.ReactionBehaviorId);
    }

    private sealed class FixedClock(DateTimeOffset utc) : IAppClock
    {
        public DateTimeOffset UtcNow { get; set; } = utc;
        public DateTimeOffset LocalNow => UtcNow;
    }
}

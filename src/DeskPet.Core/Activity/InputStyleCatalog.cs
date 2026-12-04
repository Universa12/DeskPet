using DeskPet.Core.Behavior;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Activity;

public static class InputStyleIds
{
    public const string Neutral = "neutral";
    public const string SteadyTyping = "style.steady_typing";
    public const string ClickChaos = "style.click_chaos";
}

public readonly record struct InputStyleRule(
    string Id,
    int MinKeys,
    int MaxKeys,
    int MinClicks,
    int MaxClicks,
    int Priority);

public readonly record struct InputStyleEffect(
    string Id,
    float MoodDelta,
    string? ReactionBehaviorId,
    string FallbackClipId,
    int ReactionPriority,
    TimeSpan ReactionDuration,
    TimeSpan Cooldown);

public static class InputStyleCatalog
{
    private static readonly InputStyleRule[] Rules =
    [
        new(InputStyleIds.SteadyTyping,
            MinKeys: SimConstants.SteadyTypingMinKeys,
            MaxKeys: int.MaxValue,
            MinClicks: 0,
            MaxClicks: SimConstants.SteadyTypingMaxClicks,
            Priority: 20),
        new(InputStyleIds.ClickChaos,
            MinKeys: 0,
            MaxKeys: SimConstants.ClickChaosMaxKeys,
            MinClicks: SimConstants.ClickChaosMinClicks,
            MaxClicks: int.MaxValue,
            Priority: 20)
    ];

    private static readonly Dictionary<string, InputStyleEffect> Effects = new(StringComparer.OrdinalIgnoreCase)
    {
        [InputStyleIds.SteadyTyping] = new(
            InputStyleIds.SteadyTyping,
            MoodDelta: SimConstants.SteadyTypingMoodBoost,
            ReactionBehaviorId: null,
            FallbackClipId: ClipIds.Happy,
            ReactionPriority: BehaviorPriorities.Style,
            ReactionDuration: TimeSpan.Zero,
            Cooldown: SimConstants.SteadyTypingCooldown),
        [InputStyleIds.ClickChaos] = new(
            InputStyleIds.ClickChaos,
            MoodDelta: 0f,
            ReactionBehaviorId: BehaviorIds.StyleChaos,
            FallbackClipId: ClipIds.Happy,
            ReactionPriority: BehaviorPriorities.Style,
            ReactionDuration: SimConstants.ClickChaosFlash,
            Cooldown: SimConstants.ClickChaosCooldown)
    };

    public static string Classify(int clicks, int keys)
    {
        InputStyleRule? best = null;
        foreach (var rule in Rules)
        {
            if (keys < rule.MinKeys || keys > rule.MaxKeys) continue;
            if (clicks < rule.MinClicks || clicks > rule.MaxClicks) continue;
            if (best is { } b && b.Priority >= rule.Priority) continue;
            best = rule;
        }

        return best?.Id ?? InputStyleIds.Neutral;
    }

    public static bool TryGetEffect(string styleId, out InputStyleEffect effect)
    {
        if (string.IsNullOrWhiteSpace(styleId) ||
            string.Equals(styleId, InputStyleIds.Neutral, StringComparison.OrdinalIgnoreCase))
        {
            effect = default;
            return false;
        }

        return Effects.TryGetValue(styleId, out effect);
    }
}

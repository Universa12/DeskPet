using DeskPet.Core.Abstractions;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Behavior;

public static class BehaviorResolver
{
    public static PetBehaviorRef Resolve(
        BaseBehavior baseBehavior,
        in ActiveReaction? reaction,
        DateTimeOffset utcNow,
        string? promptActionId = null)
    {
        var baseRef = BehaviorCatalog.ForBase(baseBehavior, promptActionId);
        var basePriority = PriorityOf(baseBehavior);

        if (reaction is { } r && r.IsActive(utcNow) && r.Priority > basePriority)
            return new PetBehaviorRef(r.BehaviorId, r.ClipId);

        return baseRef;
    }

    public static BaseBehavior ResolveBase(
        bool isSleeping,
        bool isReposing,
        bool hasPrompt,
        bool isBored)
    {
        if (isSleeping) return BaseBehavior.Sleep;
        if (isReposing) return BaseBehavior.Repose;
        if (hasPrompt) return BaseBehavior.Asking;
        if (isBored) return BaseBehavior.Bored;
        return BaseBehavior.Idle;
    }

    public static ActiveReaction Happy(DateTimeOffset utcNow, IContentCatalog? content = null) =>
        FromContentOrDefault(
            content,
            BehaviorIds.Happy,
            ClipIds.Happy,
            BehaviorPriorities.Happy,
            SimConstants.HappyFlash,
            utcNow);

    public static ActiveReaction Eating(DateTimeOffset utcNow, IContentCatalog? content = null) =>
        FromContentOrDefault(
            content,
            BehaviorIds.Eating,
            ClipIds.Eating,
            BehaviorPriorities.Eating,
            SimConstants.EatingFlash,
            utcNow);

    public static ActiveReaction Drinking(DateTimeOffset utcNow, IContentCatalog? content = null) =>
        FromContentOrDefault(
            content,
            BehaviorIds.Drinking,
            ClipIds.Drinking,
            BehaviorPriorities.Drinking,
            SimConstants.DrinkingFlash,
            utcNow);

    public static ActiveReaction Stroke(DateTimeOffset utcNow, IContentCatalog? content = null) =>
        FromContentOrDefault(
            content,
            BehaviorIds.Stroke,
            ClipIds.Stroke,
            BehaviorPriorities.Stroke,
            SimConstants.StrokeFlash,
            utcNow);

    public static ActiveReaction ForBehaviorId(
        IContentCatalog? content,
        string behaviorId,
        DateTimeOffset utcNow)
    {
        if (!FallbackById.TryGetValue(behaviorId, out var fb))
            fb = (behaviorId, BehaviorPriorities.Happy, SimConstants.HappyFlash);

        return FromContentOrDefault(content, behaviorId, fb.ClipId, fb.Priority, fb.Duration, utcNow);
    }

    private static readonly Dictionary<string, (string ClipId, int Priority, TimeSpan Duration)> FallbackById =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [BehaviorIds.Eating] = (ClipIds.Eating, BehaviorPriorities.Eating, SimConstants.EatingFlash),
            [BehaviorIds.EatingTwo] = (ClipIds.EatingTwo, BehaviorPriorities.Eating, SimConstants.EatingFlash),
            [BehaviorIds.Drinking] = (ClipIds.Drinking, BehaviorPriorities.Drinking, SimConstants.DrinkingFlash),
            [BehaviorIds.Stroke] = (ClipIds.Stroke, BehaviorPriorities.Stroke, SimConstants.StrokeFlash),
            [BehaviorIds.Happy] = (ClipIds.Happy, BehaviorPriorities.Happy, SimConstants.HappyFlash),
            [BehaviorIds.MissedYou] = (ClipIds.Happy, BehaviorPriorities.MissedYou, SimConstants.MissedYouFlash),
            [BehaviorIds.StartRepose] = (ClipIds.StartRepose, BehaviorPriorities.StartRepose, SimConstants.StartReposeFlash),
            [BehaviorIds.WakeUp] = (ClipIds.WakeUp, BehaviorPriorities.WakeUp, SimConstants.WakeUpFlash),
            [BehaviorIds.IdleTwo] = (ClipIds.IdleTwo, BehaviorPriorities.IdleTwo, SimConstants.IdleTwoFlash),
            [BehaviorIds.WantDrink] = (ClipIds.WantDrink, BehaviorPriorities.Asking, TimeSpan.Zero)
        };

    public static ActiveReaction Custom(
        string behaviorId,
        string clipId,
        TimeSpan duration,
        DateTimeOffset utcNow,
        int priority = BehaviorPriorities.Secret) =>
        new(behaviorId, clipId, priority, utcNow + duration);

    public static ActiveReaction FromContentOrDefault(
        IContentCatalog? content,
        string behaviorId,
        string fallbackClipId,
        int fallbackPriority,
        TimeSpan fallbackDuration,
        DateTimeOffset utcNow)
    {
        if (content is not null && content.TryGetBehavior(behaviorId, out var def))
        {
            var clip = string.IsNullOrWhiteSpace(def.ClipId) ? fallbackClipId : def.ClipId;
            var priority = def.Priority > 0 ? def.Priority : fallbackPriority;
            var duration = def.Duration ?? fallbackDuration;
            return new ActiveReaction(behaviorId, clip, priority, utcNow + duration);
        }

        return new ActiveReaction(behaviorId, fallbackClipId, fallbackPriority, utcNow + fallbackDuration);
    }

    private static int PriorityOf(BaseBehavior baseBehavior) => baseBehavior switch
    {
        BaseBehavior.Sleep => BehaviorPriorities.Sleep,
        BaseBehavior.Asking => BehaviorPriorities.Asking,
        BaseBehavior.Repose => BehaviorPriorities.Repose,
        BaseBehavior.Bored => BehaviorPriorities.Bored,
        _ => BehaviorPriorities.Idle
    };
}

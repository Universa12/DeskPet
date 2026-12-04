using DeskPet.Core.Abstractions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Care;

public static class WakeReactionTable
{
    public readonly record struct Entry(
        TimeSpan MinSlept,
        string ReactionKey,
        string BehaviorId,
        string FallbackClipId,
        int Priority,
        TimeSpan Duration);

    public static readonly Entry MissedYou = new(
        SimConstants.MissedYouThreshold,
        SimConstants.ReactionMissedYou,
        BehaviorIds.MissedYou,
        ClipIds.Happy,
        BehaviorPriorities.MissedYou,
        SimConstants.MissedYouFlash);

    public static readonly Entry Rested = new(
        TimeSpan.Zero,
        SimConstants.ReactionRested,
        BehaviorIds.WakeUp,
        ClipIds.WakeUp,
        BehaviorPriorities.WakeUp,
        SimConstants.WakeUpFlash);

    public static readonly Entry[] Rows = [MissedYou, Rested];

    public static Entry Resolve(TimeSpan slept)
    {
        foreach (var row in Rows)
        {
            if (slept >= row.MinSlept)
                return row;
        }

        return Rested;
    }

    public static string ReactionKey(TimeSpan slept) => Resolve(slept).ReactionKey;

    public static ActiveReaction ToReaction(in Entry row, IContentCatalog? content, DateTimeOffset utcNow) =>
        BehaviorResolver.FromContentOrDefault(
            content,
            row.BehaviorId,
            row.FallbackClipId,
            row.Priority,
            row.Duration,
            utcNow);
}

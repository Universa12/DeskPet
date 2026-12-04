using DeskPet.Core.Abstractions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Economy;
using DeskPet.Core.Events;
using DeskPet.Core.Persistence;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Secrets;

public sealed class SecretRewardApplier
{
    private readonly IContentCatalog _content;
    private readonly PetEconomy _economy;
    private readonly Action<ActiveReaction> _pushReaction;
    private readonly Dictionary<string, SecretDefinition> _secretsById;
    private readonly Dictionary<string, DateTimeOffset> _secretDiscoveries =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset> _loreDiscoveries =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _secretEntryCounts =
        new(StringComparer.OrdinalIgnoreCase);

    public SecretRewardApplier(IContentCatalog content, PetEconomy economy, Action<ActiveReaction> pushReaction)
    {
        _content = content;
        _economy = economy;
        _pushReaction = pushReaction;
        _secretsById = content.Secrets.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);
    }

    public void LoadFrom(ProgressSave progress, DateTimeOffset savedAtUtc)
    {
        _secretDiscoveries.Clear();
        DiscoveryLog.Load(_secretDiscoveries, progress.SecretDiscoveries, progress.DiscoveredSecretIds, savedAtUtc);
        _loreDiscoveries.Clear();
        DiscoveryLog.Load(_loreDiscoveries, progress.LoreDiscoveries, progress.UnlockedLoreIds, savedAtUtc);
        _secretEntryCounts.Clear();
        foreach (var (id, count) in progress.SecretEntryCounts)
        {
            if (string.IsNullOrWhiteSpace(id) || count <= 0) continue;
            _secretEntryCounts[id] = count;
        }
    }

    public ProgressSave CaptureProgress(ProgressSave progress) => progress with
    {
        SecretDiscoveries = DiscoveryLog.Capture(_secretDiscoveries),
        SecretEntryCounts = CaptureEntryCounts(),
        LoreDiscoveries = DiscoveryLog.Capture(_loreDiscoveries),
        DiscoveredSecretIds = DiscoveryLog.SortedIds(_secretDiscoveries),
        UnlockedLoreIds = DiscoveryLog.SortedIds(_loreDiscoveries)
    };

    public void Apply(SecretMatch match, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        RecordEntry(match.SecretId);

        if (_secretDiscoveries.ContainsKey(match.SecretId))
            return;

        _secretDiscoveries[match.SecretId] = utcNow;
        PetEventLog.Add(ref events, new SecretUnlocked(match.SecretId, utcNow));

        if (!_secretsById.TryGetValue(match.SecretId, out var def))
            return;

        var reward = def.Reward;
        if (!string.IsNullOrWhiteSpace(reward.LoreId) &&
            !_loreDiscoveries.ContainsKey(reward.LoreId))
        {
            _loreDiscoveries[reward.LoreId] = utcNow;
            PetEventLog.Add(ref events, new LoreUnlocked(reward.LoreId, utcNow));
        }

        if (!string.IsNullOrWhiteSpace(reward.CosmeticId))
            _economy.UnlockCosmetic(reward.CosmeticId, utcNow, ref events);

        if (!string.IsNullOrWhiteSpace(reward.BlueprintId))
            _economy.UnlockBlueprint(reward.BlueprintId, utcNow, ref events);

        if (reward.Coins is { } coinAmount and > 0)
        {
            var resourceId = string.IsNullOrWhiteSpace(reward.ResourceId)
                ? SimConstants.DefaultResourceId
                : reward.ResourceId;
            _economy.GainResource(resourceId, coinAmount, utcNow, ref events);
        }

        var reactionId = reward.ReactionId ?? match.SecretId;
        var clipId = reward.ClipId ?? ClipIds.Happy;
        var duration = reward.ReactionDurationSec is > 0
            ? TimeSpan.FromSeconds(reward.ReactionDurationSec.Value)
            : SimConstants.HappyFlash;

        if (_content.TryGetBehavior(reactionId, out var behavior))
        {
            if (!string.IsNullOrWhiteSpace(behavior.ClipId))
                clipId = behavior.ClipId;
            if (behavior.Duration is { } d)
                duration = d;
            _pushReaction(new ActiveReaction(
                reactionId,
                clipId,
                behavior.Priority > 0 ? behavior.Priority : BehaviorPriorities.Secret,
                utcNow + duration));
        }
        else
        {
            _pushReaction(BehaviorResolver.Custom(reactionId, clipId, duration, utcNow));
        }
    }

    private void RecordEntry(string secretId)
    {
        _secretEntryCounts.TryGetValue(secretId, out var count);
        _secretEntryCounts[secretId] = count + 1;
    }

    private Dictionary<string, int> CaptureEntryCounts() =>
        _secretEntryCounts
            .Where(kv => kv.Value > 0)
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
}

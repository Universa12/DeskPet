using DeskPet.Core.Abstractions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Economy;
using DeskPet.Core.Events;
using DeskPet.Core.Model;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Care;

public sealed class CarePipeline
{
    private readonly IContentCatalog _content;
    private readonly PetEconomy _economy;
    private readonly Action<ActiveReaction> _pushReaction;
    private readonly TrustGrowth _trust;
    private readonly PetMoodGrowth _petMood;

    private PetPrompt? _activePrompt;
    private int _promptClicksRemaining;
    private DateTimeOffset _lastPromptUtc = DateTimeOffset.MinValue;

    public CarePipeline(IAppClock clock, IContentCatalog content, PetEconomy economy, Action<ActiveReaction> pushReaction)
    {
        _content = content;
        _economy = economy;
        _pushReaction = pushReaction;
        _trust = new TrustGrowth(clock.UtcNow);
        _petMood = new PetMoodGrowth(clock.UtcNow);
    }

    public PetPrompt? ActivePrompt => _activePrompt;

    public void Reset()
    {
        _activePrompt = null;
        _promptClicksRemaining = 0;
    }

    public void ClearPrompt()
    {
        _activePrompt = null;
        _promptClicksRemaining = 0;
    }

    public bool TryDismissPrompt(DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        if (_activePrompt is not { } prompt)
            return false;

        ClearPrompt();
        _lastPromptUtc = utcNow;
        PetEventLog.Add(ref events, new PetPromptDismissed(prompt.ActionId, utcNow));
        return true;
    }

    public bool CompleteCare(
        CareActionDefinition action,
        ref PetNeeds needs,
        DateTimeOffset utcNow,
        ref List<IPetEvent>? events)
    {
        if (action.Costs is { Count: > 0 } costs &&
            !_economy.TrySpend(costs, utcNow, ref events))
            return false;

        var picked = PickReaction(action);
        var hungerBonus = picked?.HungerBonus ?? 0f;
        var moodBonus = picked?.MoodBonus ?? 0f;
        var energyBonus = picked?.EnergyBonus ?? 0f;
        var thirstBonus = picked?.ThirstBonus ?? 0f;

        needs = needs with
        {
            Hunger = Clamp(needs.Hunger + action.HungerDelta + hungerBonus),
            Mood = Clamp(needs.Mood + action.MoodDelta + moodBonus),
            Energy = Clamp(needs.Energy + action.EnergyDelta + energyBonus),
            Thirst = Clamp(needs.Thirst + action.ThirstDelta + thirstBonus)
        };

        if (string.Equals(_activePrompt?.ActionId, action.Id, StringComparison.OrdinalIgnoreCase))
        {
            ClearPrompt();
            _lastPromptUtc = utcNow;
        }
        else if (_activePrompt is null && action.Ask is not null)
        {
            _lastPromptUtc = utcNow;
        }

        var reactionId = picked?.Id ?? action.ReactionId;
        if (!string.IsNullOrWhiteSpace(reactionId))
            _pushReaction(BehaviorResolver.ForBehaviorId(_content, reactionId, utcNow));

        TryApplyTrust(_trust.TryGainFromCare, ref needs, utcNow, ref events);
        if (action.GrantsCareToken)
            _economy.GainResource(ResourceIds.Care, SimConstants.CareTokensPerCareAction, utcNow, ref events);

        return true;
    }

    public void TryGainTrustFromPet(ref PetNeeds needs, DateTimeOffset utcNow, ref List<IPetEvent>? events) =>
        TryApplyTrust(_trust.TryGainFromPet, ref needs, utcNow, ref events);

    public void TryGainMoodFromPet(ref PetNeeds needs, DateTimeOffset utcNow)
    {
        var next = _petMood.TryGainFromPet(needs.Mood, utcNow, out var applied);
        if (applied <= 0f) return;
        needs = needs with { Mood = next };
    }

    public PetNeeds ApplyPromptProgress(
        PetNeeds needs,
        ActivitySample activity,
        bool doNotDisturb,
        bool isSleeping,
        DateTimeOffset utcNow,
        ref List<IPetEvent>? events)
    {
        if (_activePrompt is null || doNotDisturb || isSleeping) return needs;
        if (activity.Clicks <= 0) return needs;

        _promptClicksRemaining = Math.Max(0, _promptClicksRemaining - activity.Clicks);
        if (_promptClicksRemaining <= 0)
        {
            if (_content.TryGetCareAction(_activePrompt.ActionId, out var action))
                CompleteCare(action, ref needs, utcNow, ref events);
            return needs;
        }

        _activePrompt = _activePrompt with { RemainingClicks = _promptClicksRemaining };
        return needs;
    }

    public void MaybeAskForCare(
        PetNeeds needs,
        bool doNotDisturb,
        bool isSleeping,
        DateTimeOffset utcNow,
        ref List<IPetEvent>? events)
    {
        if (doNotDisturb || isSleeping || _activePrompt is not null) return;
        if (utcNow - _lastPromptUtc < SimConstants.PromptCooldown) return;
        if (!TrySelectAsk(needs, out var a)) return;

        _promptClicksRemaining = a.Ask?.ClickCost ?? SimConstants.PromptClickCost;
        _activePrompt = new PetPrompt(a.Id, _promptClicksRemaining, a.MessageKey);
        _lastPromptUtc = utcNow;
        PetEventLog.Add(ref events, new PetAskedForCare(a.Id, a.MessageKey, utcNow));
    }

    private bool TrySelectAsk(in PetNeeds needs, out CareActionDefinition action)
    {
        CareAskRule? best = null;
        CareActionDefinition? selected = null;
        foreach (var candidate in _content.CareActions)
        {
            if (candidate.Ask is not { } rule) continue;
            if (ReadNeed(needs, rule.Axis) > rule.MaxNeedInclusive) continue;
            if (best is { } b && b.Priority >= rule.Priority) continue;

            best = rule;
            selected = candidate;
        }

        action = selected!;
        return selected is not null;
    }

    private static float ReadNeed(in PetNeeds needs, NeedAxis axis) => axis switch
    {
        NeedAxis.Hunger => needs.Hunger,
        NeedAxis.Mood => needs.Mood,
        NeedAxis.Energy => needs.Energy,
        NeedAxis.Thirst => needs.Thirst,
        _ => 1f
    };

    private delegate float TrustGain(float current, DateTimeOffset utc, out float applied);

    private void TryApplyTrust(
        TrustGain gain,
        ref PetNeeds needs,
        DateTimeOffset utcNow,
        ref List<IPetEvent>? events)
    {
        var old = needs.Trust;
        var next = gain(old, utcNow, out var applied);
        if (applied <= 0f) return;

        needs = needs with { Trust = next };
        PetEventLog.Add(ref events, new PetTrustChanged(old, Clamp(next), utcNow));
    }

    private WeightedReaction? PickReaction(CareActionDefinition action)
    {
        var pool = action.ReactionPool;
        if (pool is not { Count: > 0 })
            return FallbackReaction(action);

        Span<int> eligible = stackalloc int[pool.Count];
        var eligibleCount = 0;
        var total = 0;
        for (var i = 0; i < pool.Count; i++)
        {
            var entry = pool[i];
            if (entry.Weight <= 0) continue;
            if (entry.RequiresOwnedItemId is { } required && !_economy.OwnsItem(required))
                continue;

            eligible[eligibleCount++] = i;
            total += entry.Weight;
        }

        if (eligibleCount == 0)
            return FallbackReaction(action);

        var roll = Random.Shared.Next(total);
        var acc = 0;
        for (var e = 0; e < eligibleCount; e++)
        {
            var entry = pool[eligible[e]];
            acc += entry.Weight;
            if (roll < acc)
                return entry;
        }

        return pool[eligible[eligibleCount - 1]];
    }

    private static WeightedReaction? FallbackReaction(CareActionDefinition action) =>
        string.IsNullOrWhiteSpace(action.ReactionId)
            ? null
            : new WeightedReaction(action.ReactionId, Weight: 1);

    private static float Clamp(float v) => PetNeedLimits.Clamp(v);
}

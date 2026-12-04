using DeskPet.Core.Abstractions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Care;
using DeskPet.Core.Economy;
using DeskPet.Core.Events;
using DeskPet.Core.Model;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Actions;

public enum InteractOutcome : byte
{
    NotMatched,
    Applied,

    AppliedDone,

    Rejected
}

public readonly struct InteractServices
{
    public required CarePipeline Care { get; init; }
    public required PetEconomy Economy { get; init; }
    public required IContentCatalog Content { get; init; }
    public required Action ClearAfk { get; init; }
    public required Action<ActiveReaction> PushReaction { get; init; }
}

public static class InteractRouter
{
    private delegate InteractOutcome ExactHandler(
        in InteractServices s,
        ref PetNeeds needs,
        DateTimeOffset utc,
        ref List<IPetEvent>? events);

    private delegate InteractOutcome PrefixHandler(
        string payload,
        in InteractServices s,
        ref PetNeeds needs,
        DateTimeOffset utc,
        ref List<IPetEvent>? events);

    private static readonly Dictionary<string, ExactHandler> Exact =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [PetActionIds.Unequip] = Unequip
        };

    private static readonly (string Prefix, PrefixHandler Handle)[] Prefixes =
    [
        (PetActionIds.EquipPrefix, Equip),
        (PetActionIds.BuyPrefix, Buy),
        (PetActionIds.CraftPrefix, Craft)
    ];

    public static InteractOutcome Dispatch(
        string actionId,
        in InteractServices services,
        ref PetNeeds needs,
        DateTimeOffset utc,
        ref List<IPetEvent>? events)
    {
        if (SocialActionTable.TryGet(actionId, out var social))
            return HandleSocial(social, in services, ref needs, utc, ref events);

        if (services.Content.TryGetCareAction(actionId, out var care))
            return services.Care.CompleteCare(care, ref needs, utc, ref events)
                ? InteractOutcome.Applied
                : InteractOutcome.Rejected;

        if (Exact.TryGetValue(actionId, out var exact))
            return exact(in services, ref needs, utc, ref events);

        foreach (var (prefix, handle) in Prefixes)
        {
            if (!PetActionIds.TryStrip(actionId, prefix, out var payload))
                continue;
            return handle(payload, in services, ref needs, utc, ref events);
        }

        return InteractOutcome.NotMatched;
    }

    private static InteractOutcome HandleSocial(
        SocialActionEffect social,
        in InteractServices s,
        ref PetNeeds needs,
        DateTimeOffset utc,
        ref List<IPetEvent>? events)
    {
        if (social.DismissPrompt)
            return s.Care.TryDismissPrompt(utc, ref events)
                ? InteractOutcome.AppliedDone
                : InteractOutcome.Rejected;

        if (social.TrustFromPet)
        {
            s.Care.TryGainMoodFromPet(ref needs, utc);
            if (social.ClearAfk)
                s.ClearAfk();
            s.Care.TryGainTrustFromPet(ref needs, utc, ref events);
        }
        else
        {
            if (social.MoodDelta > 0f)
                needs = needs with { Mood = PetNeedLimits.Clamp(needs.Mood + social.MoodDelta) };
            if (social.ClearAfk)
                s.ClearAfk();
        }

        if (!string.IsNullOrWhiteSpace(social.ReactionId))
            s.PushReaction(BehaviorResolver.ForBehaviorId(s.Content, social.ReactionId, utc));

        return InteractOutcome.Applied;
    }

    private static InteractOutcome Unequip(
        in InteractServices s,
        ref PetNeeds needs,
        DateTimeOffset utc,
        ref List<IPetEvent>? events)
    {
        s.Economy.EquipCosmetic(null, utc, ref events);
        return InteractOutcome.Applied;
    }

    private static InteractOutcome Equip(
        string cosmeticId,
        in InteractServices s,
        ref PetNeeds needs,
        DateTimeOffset utc,
        ref List<IPetEvent>? events)
    {
        if (!s.Economy.IsCosmeticUnlocked(cosmeticId))
            return InteractOutcome.Rejected;

        s.Economy.EquipCosmetic(cosmeticId, utc, ref events);
        return InteractOutcome.Applied;
    }

    private static InteractOutcome Buy(
        string shopItemId,
        in InteractServices s,
        ref PetNeeds needs,
        DateTimeOffset utc,
        ref List<IPetEvent>? events) =>
        EconomyHappy(
            s.Economy.TryBuyShopItem(shopItemId, ref needs, utc, ref events),
            in s,
            utc);

    private static InteractOutcome Craft(
        string recipeId,
        in InteractServices s,
        ref PetNeeds needs,
        DateTimeOffset utc,
        ref List<IPetEvent>? events) =>
        EconomyHappy(
            s.Economy.TryCraft(recipeId, utc, ref events),
            in s,
            utc);

    private static InteractOutcome EconomyHappy(bool ok, in InteractServices s, DateTimeOffset utc)
    {
        if (!ok) return InteractOutcome.Rejected;
        s.PushReaction(BehaviorResolver.Happy(utc, s.Content));
        return InteractOutcome.Applied;
    }
}

using DeskPet.Core.Model;

namespace DeskPet.Core.Events;

public interface IPetEvent
{
    DateTimeOffset UtcTimestamp { get; }
}

public sealed record PetAskedForCare(string ActionId, string MessageKey, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record PetPromptDismissed(string ActionId, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record PetTrustChanged(float OldTrust, float NewTrust, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record PetPhaseChanged(Abstractions.DayPhase Phase, string ToastKey, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record PetWokeFromSleep(TimeSpan Slept, string ReactionKey, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record PetEnteredAfk(TimeSpan Idle, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record PetLeftAfk(TimeSpan Idle, string? ReactionKey, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record SecretUnlocked(string SecretId, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record LoreUnlocked(string LoreId, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record DreamUnlocked(string DreamId, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record CosmeticUnlocked(string CosmeticId, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record ResourceGained(string ResourceId, int Amount, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record ResourceSpent(string ResourceId, int Amount, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record ItemPurchased(string ItemId, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record ItemCrafted(string RecipeId, string? ResultOwnedId, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record BlueprintUnlocked(string BlueprintId, DateTimeOffset UtcTimestamp) : IPetEvent;

public sealed record CosmeticEquipped(string? CosmeticId, DateTimeOffset UtcTimestamp) : IPetEvent;

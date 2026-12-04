namespace DeskPet.Core.Behavior;

public readonly record struct PetBehaviorRef(string Id, string ClipId);

public readonly record struct ActiveReaction(
    string BehaviorId,
    string ClipId,
    int Priority,
    DateTimeOffset UntilUtc)
{
    public bool IsActive(DateTimeOffset utcNow) => utcNow < UntilUtc;
}

public enum BaseBehavior : byte
{
    Idle = 0,
    Bored = 1,
    Sleep = 2,
    Asking = 3,
    Repose = 4
}

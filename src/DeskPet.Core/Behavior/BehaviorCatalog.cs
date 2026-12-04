namespace DeskPet.Core.Behavior;

public static class BehaviorCatalog
{
    public static readonly PetBehaviorRef Idle = new(BehaviorIds.Idle, ClipIds.Idle);
    public static readonly PetBehaviorRef Bored = new(BehaviorIds.Bored, ClipIds.Idle);
    public static readonly PetBehaviorRef Repose = new(BehaviorIds.Repose, ClipIds.Repose);
    public static readonly PetBehaviorRef Sleep = new(BehaviorIds.Sleep, ClipIds.Sleep);
    public static readonly PetBehaviorRef Asking = new(BehaviorIds.Asking, ClipIds.Idle);
    public static readonly PetBehaviorRef WantDrink = new(BehaviorIds.WantDrink, ClipIds.WantDrink);
    public static readonly PetBehaviorRef IdleTwo = new(BehaviorIds.IdleTwo, ClipIds.IdleTwo);

    public static PetBehaviorRef ForBase(BaseBehavior baseBehavior, string? promptActionId = null) =>
        baseBehavior switch
        {
            BaseBehavior.Sleep => Sleep,
            BaseBehavior.Asking => ForPrompt(promptActionId),
            BaseBehavior.Repose => Repose,
            BaseBehavior.Bored => Bored,
            _ => Idle
        };

    public static PetBehaviorRef ForPrompt(string? promptActionId) =>
        string.Equals(promptActionId, Actions.PetActionIds.Water, StringComparison.OrdinalIgnoreCase)
            ? WantDrink
            : Asking;
}

namespace DeskPet.Core.Lore;

public sealed record DreamDefinition(
    string Id,
    string Title,
    string Body,
    double MinSleepHours = 0.5);

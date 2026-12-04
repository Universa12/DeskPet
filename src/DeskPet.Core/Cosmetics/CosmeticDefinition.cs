namespace DeskPet.Core.Cosmetics;

public sealed record CosmeticDefinition(
    string Id,
    string DisplayName,
    float? MinTrust);

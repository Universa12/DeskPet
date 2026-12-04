using DeskPet.Core.Abstractions;

namespace DeskPet.Core.Shop;

public static class OwnedItemEffects
{
    public static (float HungerScale, float MoodScale) Scales(
        IReadOnlySet<string> ownedIds,
        IContentCatalog content)
    {
        var hunger = 1f;
        var mood = 1f;
        if (ownedIds.Count == 0)
            return (hunger, mood);

        foreach (var id in ownedIds)
        {
            if (!content.TryGetShopItem(id, out var item)) continue;
            hunger *= item.HungerDecayScale <= 0 ? 1f : item.HungerDecayScale;
            mood *= item.MoodDecayScale <= 0 ? 1f : item.MoodDecayScale;
        }

        return (hunger, mood);
    }
}

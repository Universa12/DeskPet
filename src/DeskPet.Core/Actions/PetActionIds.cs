namespace DeskPet.Core.Actions;

public static class PetActionIds
{
    public const string Pet = "pet";
    public const string Feed = "feed";
    public const string Water = "water";
    public const string Treat = "treat";
    public const string DismissPrompt = "dismiss_prompt";
    public const string Unequip = "unequip";

    public const string BuyPrefix = "buy.";
    public const string CraftPrefix = "craft.";
    public const string EquipPrefix = "equip.";

    public static string Buy(string shopItemId) => BuyPrefix + shopItemId;
    public static string Craft(string recipeId) => CraftPrefix + recipeId;
    public static string Equip(string cosmeticId) => EquipPrefix + cosmeticId;

    public static bool TryStrip(string actionId, string prefix, out string id)
    {
        id = "";
        if (string.IsNullOrWhiteSpace(actionId) || string.IsNullOrWhiteSpace(prefix))
            return false;
        if (!actionId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        id = actionId[prefix.Length..].Trim();
        return id.Length > 0;
    }
}
